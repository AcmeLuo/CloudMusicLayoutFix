"use strict";
const fs = require("fs");
const path = require("path");
const zlib = require("zlib");
const { computeBlockHash, createCompactDiff, normalizeCode } = require("./differ");

const BLOCKS_FILE = path.join(__dirname, "blocks.json");
const DB_CACHE_TTL_MS = 60 * 1000;

let dbCache = { ts: 0, data: null };
let tcbApp = null;

function getHeaders(extra) {
  return Object.assign(
    {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store",
      "Access-Control-Allow-Origin": "*",
      "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
      "Access-Control-Allow-Headers": "Content-Type, Accept-Encoding"
    },
    extra || {}
  );
}

function loadLocalStore() {
  const raw = fs.readFileSync(BLOCKS_FILE, "utf8");
  return JSON.parse(raw);
}

async function loadBlockStore(forceFresh) {
  // Prefer local file when running in local test mode (no TCB env vars)
  if (process.env.PPI_LOCAL_TEST === "1") {
    return loadLocalStore();
  }

  const now = Date.now();
  if (!forceFresh && dbCache.data && now - dbCache.ts < DB_CACHE_TTL_MS) {
    return dbCache.data;
  }

  // Try TCB Cloud Database collection if available
  const collectionName = process.env.PPI_DB_COLLECTION || "ppi_code_blocks";
  try {
    if (!tcbApp) {
      const cloudbase = require("@cloudbase/node-sdk");
      tcbApp = cloudbase.init({ env: cloudbase.SYMBOL_CURRENT_ENV });
    }
    const db = tcbApp.database();
    const res = await db.collection(collectionName).limit(100).get();
    if (res && Array.isArray(res.data) && res.data.length > 0) {
      const blocks = {};
      const history = {};
      let latestVer = "db";
      for (const doc of res.data) {
        const id = doc.blockId || doc._id;
        if (!id || typeof doc.code !== "string") continue;
        const code = normalizeCode(doc.code);
        const hash = doc.hash || computeBlockHash(code);
        blocks[id] = {
          id,
          hash,
          target: doc.target || inferTarget(id),
          code
        };
        if (doc.history && typeof doc.history === "object") {
          history[id] = doc.history;
        }
        if (doc.version && String(doc.version) > latestVer) {
          latestVer = String(doc.version);
        }
      }
      if (Object.keys(blocks).length > 0) {
        const store = { version: latestVer, blocks, history };
        dbCache = { ts: now, data: store };
        return store;
      }
    }
  } catch (_) {
    // Cloud DB not initialized yet or running outside TCB: seamlessly fall back to blocks.json
  }

  const fallback = loadLocalStore();
  dbCache = { ts: now, data: fallback };
  return fallback;
}

function inferTarget(blockId) {
  if (blockId.startsWith("ncm2-")) return "2";
  if (blockId.startsWith("ncm3-")) return "3";
  return "all";
}

function isBlockApplicable(block, ncmVersion) {
  if (!ncmVersion) return true;
  const target = block.target || inferTarget(block.id);
  if (target === "all") return true;
  if (ncmVersion.startsWith("2.") && target === "2") return true;
  if (ncmVersion.startsWith("3.") && target === "3") return true;
  return false;
}

function compressResponse(payloadObj, acceptEncoding) {
  const jsonBuf = Buffer.from(JSON.stringify(payloadObj), "utf8");
  const ae = String(acceptEncoding || "").toLowerCase();

  // Only compress if response benefits (avoids header bloat on tiny diffs)
  if (jsonBuf.length >= 160) {
    if (ae.includes("br")) {
      const brBuf = zlib.brotliCompressSync(jsonBuf, {
        params: {
          [zlib.constants.BROTLI_PARAM_QUALITY]: 6
        }
      });
      if (brBuf.length < jsonBuf.length) {
        return {
          body: brBuf.toString("base64"),
          isBase64Encoded: true,
          encoding: "br",
          rawBytes: jsonBuf.length,
          wireBytes: brBuf.length
        };
      }
    }
    if (ae.includes("gzip")) {
      const gzBuf = zlib.gzipSync(jsonBuf, { level: 9 });
      if (gzBuf.length < jsonBuf.length) {
        return {
          body: gzBuf.toString("base64"),
          isBase64Encoded: true,
          encoding: "gzip",
          rawBytes: jsonBuf.length,
          wireBytes: gzBuf.length
        };
      }
    }
  }

  return {
    body: jsonBuf.toString("utf8"),
    isBase64Encoded: false,
    encoding: null,
    rawBytes: jsonBuf.length,
    wireBytes: jsonBuf.length
  };
}

function parseEventBody(event) {
  if (!event || event.body == null) return {};
  let raw = event.body;
  if (event.isBase64Encoded && typeof raw === "string") {
    raw = Buffer.from(raw, "base64").toString("utf8");
  }
  if (typeof raw === "object") return raw;
  try {
    return JSON.parse(raw);
  } catch (_) {
    return {};
  }
}

exports.main = async (event) => {
  const method = String((event && event.httpMethod) || "POST").toUpperCase();
  const headers = (event && event.headers) || {};
  const acceptEncoding = headers["accept-encoding"] || headers["Accept-Encoding"] || "";
  const query = (event && event.queryStringParameters) || {};

  if (method === "OPTIONS") {
    return { statusCode: 204, headers: getHeaders(), body: "" };
  }

  const store = await loadBlockStore(query.fresh === "1");
  const allBlocks = store.blocks || {};
  const history = store.history || {};

  if (method === "GET") {
    const manifest = {};
    for (const id of Object.keys(allBlocks)) {
      manifest[id] = allBlocks[id].hash;
    }
    return {
      statusCode: 200,
      headers: getHeaders(),
      body: JSON.stringify({
        ok: 1,
        version: store.version || "1",
        count: Object.keys(allBlocks).length,
        manifest
      })
    };
  }

  const req = parseEventBody(event);
  const ncmVersion = typeof req.ncm === "string" ? req.ncm.trim() : "";
  const clientBlocks = req.b && typeof req.b === "object" ? req.b : {};
  const forceList = Array.isArray(req.force) ? req.force : [];
  const forceSet = new Set(forceList);

  const updates = [];
  const targetIds = new Set();

  for (const id of Object.keys(allBlocks)) {
    const blk = allBlocks[id];
    if (!isBlockApplicable(blk, ncmVersion)) continue;
    targetIds.add(id);

    const clientHash = typeof clientBlocks[id] === "string" ? clientBlocks[id].toLowerCase() : null;
    if (!forceSet.has(id) && clientHash === blk.hash) {
      continue;
    }

    // Try compact line-level patch if we know the exact old block code for clientHash
    const histForBlock = history[id] || {};
    if (!forceSet.has(id) && clientHash && typeof histForBlock[clientHash] === "string") {
      const ops = createCompactDiff(histForBlock[clientHash], blk.code);
      if (ops) {
        updates.push({ id, op: "patch", h: blk.hash, ops });
        continue;
      }
    }

    updates.push({ id, op: "replace", h: blk.hash, c: blk.code });
  }

  // Optional deletion signal for obsolete blocks no longer in server store
  for (const cid of Object.keys(clientBlocks)) {
    if (!allBlocks[cid]) {
      updates.push({ id: cid, op: "delete" });
    }
  }

  // Zero-byte response when client is already completely up to date
  if (updates.length === 0) {
    return {
      statusCode: 204,
      headers: getHeaders({ "X-Ppi-Status": "up-to-date" }),
      body: ""
    };
  }

  const respObj = {
    v: store.version || "1",
    u: updates
  };
  const packed = compressResponse(respObj, acceptEncoding);
  const respHeaders = getHeaders({
    "X-Ppi-Status": "updated",
    "X-Ppi-Updates": String(updates.length),
    "X-Ppi-Raw-Bytes": String(packed.rawBytes),
    "X-Ppi-Wire-Bytes": String(packed.wireBytes)
  });
  if (packed.encoding) {
    respHeaders["Content-Encoding"] = packed.encoding;
  }

  return {
    statusCode: 200,
    headers: respHeaders,
    isBase64Encoded: packed.isBase64Encoded,
    body: packed.body
  };
};

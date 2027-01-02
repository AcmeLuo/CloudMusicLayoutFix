"use strict";
const fs = require("fs");
const path = require("path");
const { computeBlockHash, normalizeCode, BLOCK_RE } = require("./functions/ncm-ppi-sync/differ");

const ROOT = path.resolve(__dirname, "..");
const BUNDLE_PATH = path.join(ROOT, "payload", "payload.bundle.js");
const BLOCKS_PATH = path.join(__dirname, "functions", "ncm-ppi-sync", "blocks.json");

function inferTarget(blockId) {
  if (blockId.startsWith("ncm2-")) return "2";
  if (blockId.startsWith("ncm3-")) return "3";
  return "all";
}

function cmdSync() {
  const original = fs.readFileSync(BUNDLE_PATH, "utf8");
  let prevStore = { version: "0", blocks: {}, history: {} };
  if (fs.existsSync(BLOCKS_PATH)) {
    try {
      prevStore = JSON.parse(fs.readFileSync(BLOCKS_PATH, "utf8"));
    } catch (_) {}
  }

  const nextBlocks = {};
  const nextHistory = Object.assign({}, prevStore.history || {});
  const summary = [];

  BLOCK_RE.lastIndex = 0;
  const updatedBundle = original.replace(BLOCK_RE, (full, id, oldDeclaredHash, body) => {
    const code = normalizeCode(body);
    const hash = computeBlockHash(code);

    // Record previous code into history for line-level patch generation
    const prevBlock = prevStore.blocks && prevStore.blocks[id];
    if (prevBlock && prevBlock.hash && prevBlock.hash !== hash && typeof prevBlock.code === "string") {
      nextHistory[id] = nextHistory[id] || {};
      nextHistory[id][prevBlock.hash] = normalizeCode(prevBlock.code);
      // Keep at most 5 historical snapshots per block
      const keys = Object.keys(nextHistory[id]);
      if (keys.length > 5) {
        delete nextHistory[id][keys[0]];
      }
    }

    nextBlocks[id] = {
      id,
      hash,
      target: inferTarget(id),
      code
    };
    summary.push({ id, hash, target: inferTarget(id), bytes: Buffer.byteLength(code, "utf8"), changed: oldDeclaredHash.toLowerCase() !== hash });

    return "/* @ppi-block:" + id + "@" + hash + " */\n" + code + "\n/* @ppi-end:" + id + " */";
  });

  if (summary.length === 0) {
    console.error("No @ppi-block anchors found in", BUNDLE_PATH);
    process.exit(1);
  }

  if (updatedBundle !== original) {
    fs.writeFileSync(BUNDLE_PATH, updatedBundle, "utf8");
  }

  for (const hk of Object.keys(nextHistory)) {
    if (!nextBlocks[hk]) delete nextHistory[hk];
  }

  const anyBlockChanged = summary.some((s) => s.changed) || !fs.existsSync(BLOCKS_PATH);
  const version = anyBlockChanged ? new Date().toISOString().replace(/[-:TZ.]/g, "").slice(0, 14) : (prevStore.version || "1");

  const nextStore = {
    version,
    blocks: nextBlocks,
    history: nextHistory
  };
  fs.writeFileSync(BLOCKS_PATH, JSON.stringify(nextStore, null, 2), "utf8");

  console.log("Synced", summary.length, "blocks | version:", version);
  for (const s of summary) {
    console.log("  -", s.id.padEnd(26), "@" + s.hash, "(" + s.target + ")", s.bytes + "B", s.changed ? "[hash updated]" : "");
  }
}

const cmd = process.argv[2] || "sync";
if (cmd === "sync") {
  cmdSync();
} else {
  console.error("Unknown command:", cmd);
  process.exit(1);
}

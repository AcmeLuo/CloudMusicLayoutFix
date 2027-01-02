"use strict";
const crypto = require("crypto");

function normalizeCode(code) {
  return String(code || "").replace(/\r\n/g, "\n").replace(/\r/g, "\n").replace(/^\s+|\s+$/g, "");
}

function computeBlockHash(code) {
  const norm = normalizeCode(code);
  return crypto.createHash("sha256").update(norm, "utf8").digest("hex").slice(0, 8);
}

const BLOCK_RE = /\/\*\s*@ppi-block:([a-zA-Z0-9_-]+)@([0-9a-fA-F]{8})\s*\*\/\r?\n([\s\S]*?)\r?\n\/\*\s*@ppi-end:\1\s*\*\//g;

function parseBundle(bundleText) {
  const blocks = {};
  const order = [];
  const text = String(bundleText || "");
  BLOCK_RE.lastIndex = 0;
  let m;
  while ((m = BLOCK_RE.exec(text)) !== null) {
    const id = m[1];
    const declaredHash = m[2].toLowerCase();
    const code = normalizeCode(m[3]);
    const actualHash = computeBlockHash(code);
    blocks[id] = { id, declaredHash, hash: actualHash, code };
    order.push(id);
  }
  return { blocks, order };
}

/**
 * Generates compact line-level patch instructions from oldCode -> newCode.
 * Format of ops:
 *   [startLine, lineCount] -> copy lineCount lines from oldCode starting at startLine
 *   "line text"            -> insert literal line text
 * Returns null if LCS exceeds budget or patch is not smaller than full replace.
 */
function createCompactDiff(oldCode, newCode) {
  const oldLines = normalizeCode(oldCode).split("\n");
  const newLines = normalizeCode(newCode).split("\n");

  // Guard for very large blocks to keep cloud function fast & low memory
  if (oldLines.length * newLines.length > 250000) {
    return null;
  }

  // Trim common prefix
  let prefix = 0;
  while (
    prefix < oldLines.length &&
    prefix < newLines.length &&
    oldLines[prefix] === newLines[prefix]
  ) {
    prefix++;
  }

  // Trim common suffix
  let oldEnd = oldLines.length - 1;
  let newEnd = newLines.length - 1;
  while (oldEnd >= prefix && newEnd >= prefix && oldLines[oldEnd] === newLines[newEnd]) {
    oldEnd--;
    newEnd--;
  }

  const ops = [];
  function pushCopy(start, count) {
    if (count <= 0) return;
    if (ops.length > 0 && Array.isArray(ops[ops.length - 1])) {
      const prev = ops[ops.length - 1];
      if (prev[0] + prev[1] === start) {
        prev[1] += count;
        return;
      }
    }
    ops.push([start, count]);
  }

  pushCopy(0, prefix);

  const midOldLen = oldEnd - prefix + 1;
  const midNewLen = newEnd - prefix + 1;

  if (midOldLen === 0) {
    for (let j = prefix; j <= newEnd; j++) ops.push(newLines[j]);
  } else if (midNewLen === 0) {
    // Pure deletion
  } else if (midOldLen * midNewLen <= 40000) {
    // LCS DP on the changed middle slice
    const rows = midOldLen + 1;
    const cols = midNewLen + 1;
    const dp = new Int32Array(rows * cols);
    for (let i = midOldLen - 1; i >= 0; i--) {
      for (let j = midNewLen - 1; j >= 0; j--) {
        if (oldLines[prefix + i] === newLines[prefix + j]) {
          dp[i * cols + j] = dp[(i + 1) * cols + (j + 1)] + 1;
        } else {
          const down = dp[(i + 1) * cols + j];
          const right = dp[i * cols + (j + 1)];
          dp[i * cols + j] = down >= right ? down : right;
        }
      }
    }
    let i = 0;
    let j = 0;
    while (i < midOldLen && j < midNewLen) {
      if (oldLines[prefix + i] === newLines[prefix + j]) {
        pushCopy(prefix + i, 1);
        i++;
        j++;
      } else if (dp[(i + 1) * cols + j] >= dp[i * cols + (j + 1)]) {
        i++;
      } else {
        ops.push(newLines[prefix + j]);
        j++;
      }
    }
    while (j < midNewLen) {
      ops.push(newLines[prefix + j]);
      j++;
    }
  } else {
    // Simple middle replacement when middle slice is huge
    for (let j = prefix; j <= newEnd; j++) ops.push(newLines[j]);
  }

  pushCopy(oldEnd + 1, oldLines.length - 1 - oldEnd);

  const patchJson = JSON.stringify({ op: "patch", ops });
  const replaceJson = JSON.stringify({ op: "replace", c: normalizeCode(newCode) });
  if (Buffer.byteLength(patchJson, "utf8") < Buffer.byteLength(replaceJson, "utf8")) {
    return ops;
  }
  return null;
}

function applyCompactDiff(oldCode, ops) {
  const oldLines = normalizeCode(oldCode).split("\n");
  const out = [];
  for (let k = 0; k < ops.length; k++) {
    const item = ops[k];
    if (Array.isArray(item)) {
      const start = item[0];
      const count = item[1];
      for (let i = 0; i < count; i++) {
        out.push(oldLines[start + i]);
      }
    } else {
      out.push(String(item));
    }
  }
  return out.join("\n");
}

module.exports = {
  normalizeCode,
  computeBlockHash,
  parseBundle,
  createCompactDiff,
  applyCompactDiff,
  BLOCK_RE
};

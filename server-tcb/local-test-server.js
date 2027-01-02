"use strict";
const http = require("http");
const url = require("url");

process.env.PPI_LOCAL_TEST = "1";
const fn = require("./functions/ncm-ppi-sync/index");

const PORT = parseInt(process.env.PORT || "18787", 10);

const server = http.createServer(async (req, res) => {
  const parsed = url.parse(req.url, true);
  if (parsed.pathname !== "/ncm-ppi-sync") {
    res.writeHead(404, { "Content-Type": "application/json" });
    res.end(JSON.stringify({ error: "Not Found" }));
    return;
  }

  const chunks = [];
  req.on("data", (c) => chunks.push(c));
  req.on("end", async () => {
    const bodyBuf = Buffer.concat(chunks);
    const event = {
      httpMethod: req.method,
      path: parsed.pathname,
      queryStringParameters: parsed.query,
      headers: req.headers,
      body: bodyBuf.toString("utf8"),
      isBase64Encoded: false
    };

    try {
      const result = await fn.main(event);
      const outBuf = result.isBase64Encoded
        ? Buffer.from(result.body || "", "base64")
        : Buffer.from(result.body || "", "utf8");
      const headers = Object.assign({}, result.headers || {}, {
        "Content-Length": String(outBuf.length)
      });
      res.writeHead(result.statusCode || 200, headers);
      res.end(outBuf);
      console.log(
        `[${new Date().toISOString().slice(11, 19)}] ${req.method} ${parsed.pathname} -> ${result.statusCode} | in=${bodyBuf.length}B out=${outBuf.length}B status=${headers["X-Ppi-Status"] || "-"} enc=${headers["Content-Encoding"] || "none"}`
      );
    } catch (err) {
      console.error("Handler error:", err);
      res.writeHead(500, { "Content-Type": "application/json" });
      res.end(JSON.stringify({ error: String(err) }));
    }
  });
});

server.listen(PORT, "127.0.0.1", () => {
  console.log(`Local TCB simulator listening on http://127.0.0.1:${PORT}/ncm-ppi-sync`);
});

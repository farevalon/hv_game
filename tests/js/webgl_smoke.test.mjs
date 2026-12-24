// scripts/webgl_smoke.mjs: console classification, content types, the static server, arguments and the log file
// (no browser needed).
import { test } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";

import { classify, contentType, parseArgs, serve, writeLog } from "../../scripts/webgl_smoke.mjs";

test("Boot's ready line passes, its load error and the template's error fail", () => {
  assert.equal(classify("[Boot] seed 42, slice C01-E04: C01 E04"), "ready");
  assert.equal(
    classify("[Boot] Could not start the game: pool JSON is invalid at voltages.hv24: Cannot deserialize"),
    "failed",
  );
  assert.equal(classify("[Template] unable to parse Build/WebGL.framework.js"), "failed");
  assert.equal(classify("Could not start the game: missing cases.json"), "failed");
  assert.equal(classify("Loading player data"), null);
});

test("wasm and JS get their types, Unity's data files are bytes", () => {
  assert.equal(contentType("Build/WebGL.wasm"), "application/wasm");
  assert.equal(contentType("Build/WebGL.loader.js"), "text/javascript");
  assert.equal(contentType("Build/WebGL.data.unityweb"), "application/octet-stream");
  assert.equal(contentType("index.html"), "text/html; charset=utf-8");
});

test("the server serves the build folder and nothing outside it", async () => {
  const root = mkdtempSync(path.join(tmpdir(), "webgl-smoke-"));
  writeFileSync(path.join(root, "index.html"), "<p>unity</p>");
  const { server, url } = await serve(root);
  try {
    const page = await fetch(url);
    assert.equal(page.status, 200);
    assert.equal(await page.text(), "<p>unity</p>");
    assert.equal((await fetch(`${url}missing.js`)).status, 404);
    assert.notEqual((await fetch(`${url}..%2F..%2Fetc%2Fpasswd`)).status, 200);
  } finally {
    server.close();
  }
});

test("--log names the console log file; without it there is none", () => {
  assert.deepEqual(parseArgs([]), { dir: "unity/Builds/WebGL", timeout: 180, log: null });
  assert.deepEqual(parseArgs(["build", "--timeout", "60", "--log", "webgl-playthrough/smoke-console.log"]), {
    dir: "build",
    timeout: 60,
    log: "webgl-playthrough/smoke-console.log",
  });
  assert.throws(() => parseArgs(["--log"]), /--log needs a file/);
  assert.throws(() => parseArgs(["--timeout", "0"]), /--timeout/);
});

test("writeLog creates the folder and writes every line (T-262: a failed smoke test leaves its log)", () => {
  const root = mkdtempSync(path.join(tmpdir(), "webgl-smoke-log-"));
  const file = path.join(root, "webgl-playthrough", "smoke-console.log");
  writeLog(file, ["[console.log] Loading", "::error::WebGL smoke test failed after 3.0 s: page error: boom"]);
  assert.equal(
    readFileSync(file, "utf-8"),
    "[console.log] Loading\n::error::WebGL smoke test failed after 3.0 s: page error: boom\n",
  );
  writeLog(null, ["ignored"]); // no file, no write, no throw
});

// scripts/webgl_smoke.mjs: console classification, content types and the static server (no browser needed).
import { test } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";

import { classify, contentType, serve } from "../../scripts/webgl_smoke.mjs";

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

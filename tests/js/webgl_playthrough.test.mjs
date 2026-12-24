// scripts/webgl_playthrough.mjs: console classification, Start click points, screenshot compare, summary, arguments
// and the pointer-lock shim (no browser needed).
import { test } from "node:test";
import assert from "node:assert/strict";

import {
  LOCK_POINT,
  POINTER_LOCK_SHIM,
  classifyPlay,
  panelScale,
  parsePlayArgs,
  shotsDiffer,
  startClickPoints,
  summarize,
} from "../../scripts/webgl_playthrough.mjs";

test("Boot's and GameRunner's lines mark the steps; errors, exceptions and load errors fail", () => {
  assert.equal(classifyPlay({ type: "log", text: "[Boot] seed 42, v2.0.0 slice: C01 E04" }), "boot");
  assert.equal(classifyPlay({ type: "log", text: "[Game] run: C01 E04" }), "game");
  assert.equal(classifyPlay({ type: "error", text: "anything at all" }), "error");
  assert.equal(classifyPlay({ type: "log", text: "NullReferenceException: Object reference not set" }), "error");
  assert.equal(classifyPlay({ type: "warning", text: "[Boot] Could not start the game: missing cases.json" }), "error");
  assert.equal(classifyPlay({ type: "error", text: "[Template] unable to parse Build/WebGL.framework.js" }), "error");
  assert.equal(classifyPlay({ type: "warning", text: "[Game] no station built yet for C02" }), null);
  assert.equal(classifyPlay({ type: "log", text: "Loading player data" }), null);
});

test("the browser's own favicon request is not a game error", () => {
  const favicon = { type: "error", text: "Failed to load resource: 404", url: "http://127.0.0.1:5000/favicon.ico" };
  assert.equal(classifyPlay(favicon), null);
  assert.equal(classifyPlay({ ...favicon, url: "http://127.0.0.1:5000/Build/WebGL.data" }), "error");
});

test("panel scale follows ScaleWithScreenSize (1366x768, match 0.5)", () => {
  assert.equal(panelScale(1366, 768), 1);
  assert.ok(Math.abs(panelScale(1280, 720) - Math.sqrt((1280 / 1366) * (720 / 768))) < 1e-12);
  assert.ok(Math.abs(panelScale(2732, 1536) - 2) < 1e-12);
});

test("Start click points run down the Start button's column, closer than the button's height", () => {
  const points = startClickPoints(1280, 720);
  const scale = panelScale(1280, 720);
  const card = 960 * scale; // 80 % of the panel width is more than 960
  const x = Math.round((1280 - card) / 2 + 94 * scale);
  assert.ok(points.length > 5);
  for (const point of points) {
    assert.equal(point.x, x);
    assert.ok(point.y >= 720 * 0.35 - 1 && point.y < 720);
  }
  for (let i = 1; i < points.length; i++) assert.ok(points[i].y - points[i - 1].y < 44 * scale);
  // A narrow window: the card is 80 % wide, so the button moves left with it.
  const narrow = startClickPoints(800, 600)[0];
  const s = panelScale(800, 600);
  assert.equal(narrow.x, Math.round((800 - 0.8 * 800) / 2 + 94 * s));
  assert.ok(LOCK_POINT.x > 640 && LOCK_POINT.x < 1280);
});

test("screenshots differ unless their bytes are equal", () => {
  assert.equal(shotsDiffer(Buffer.from([1, 2]), Buffer.from([1, 2])), false);
  assert.equal(shotsDiffer(Buffer.from([1, 2]), Buffer.from([1, 3])), true);
  assert.equal(shotsDiffer(null, Buffer.from([1])), true);
});

test("the summary lists each step and ends with the verdict", () => {
  const steps = [
    { name: "start", file: "01-start.png", status: "verified", note: "[Boot] seed line seen" },
    { name: "pause", file: "04-pause.png", status: "not verified", note: "screen changed since the last shot" },
  ];
  const passed = summarize(steps, []);
  assert.equal(passed.length, 3);
  assert.match(passed[0], /^start\s+verified\s+01-start\.png {2}\(\[Boot\] seed line seen\)$/);
  assert.match(passed[1], /not verified\s+04-pause\.png/);
  assert.match(passed[2], /^PASSED/);
  assert.match(summarize([], ["console error: boom", "page error: x"]).at(-1), /^FAILED: console error: boom \| page error: x$/);
});

test("arguments: defaults, options and bad values", () => {
  assert.deepEqual(parsePlayArgs([]), { dir: "unity/Builds/WebGL", out: "webgl-playthrough", timeout: 180, hold: 3 });
  assert.deepEqual(parsePlayArgs(["build", "--out", "shots", "--timeout", "60", "--hold", "2"]), {
    dir: "build",
    out: "shots",
    timeout: 60,
    hold: 2,
  });
  assert.throws(() => parsePlayArgs(["--timeout", "0"]), /--timeout/);
  assert.throws(() => parsePlayArgs(["--hold", "x"]), /--hold/);
  assert.throws(() => parsePlayArgs(["--out"]), /--out/);
});

test("the pointer-lock shim grants and releases the lock with pointerlockchange events", async () => {
  const saved = { Document: globalThis.Document, Element: globalThis.Element, document: globalThis.document };
  class FakeElement {}
  class FakeDocument extends EventTarget {}
  globalThis.Element = FakeElement;
  globalThis.Document = FakeDocument;
  globalThis.document = new FakeDocument();
  try {
    let changes = 0;
    document.addEventListener("pointerlockchange", () => changes++);
    new Function(POINTER_LOCK_SHIM)();
    const canvas = new FakeElement();
    assert.equal(document.pointerLockElement, null);
    await canvas.requestPointerLock();
    assert.equal(document.pointerLockElement, canvas);
    await new Promise((resolve) => setTimeout(resolve, 5));
    assert.equal(changes, 1);
    document.exitPointerLock();
    assert.equal(document.pointerLockElement, null);
    document.exitPointerLock(); // already free: no event
    await new Promise((resolve) => setTimeout(resolve, 5));
    assert.equal(changes, 2);
  } finally {
    Object.assign(globalThis, saved);
  }
});

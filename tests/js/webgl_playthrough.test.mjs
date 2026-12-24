// scripts/webgl_playthrough.mjs: console classification, Start click points, screenshot compare, summary, arguments
// the pointer-lock shim, the error-magenta guard and the [Player] movement and look checks (no browser needed).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { deflateSync } from "node:zlib";

import {
  LOCK_ON_LINE,
  LOCK_POINT,
  LOOK_MIN_DEG,
  LOOK_PIXELS,
  MAGENTA_MAX,
  MOVED_MIN_M,
  PAUSE_RESUME_LINE,
  POINTER_LOCK_SHIM,
  classifyPlay,
  decodePng,
  headingDifference,
  isErrorMagenta,
  lookCheck,
  magentaFailure,
  magentaShare,
  movedCheck,
  panelScale,
  parseHeading,
  parseLookLine,
  parsePauseOpen,
  parsePlayArgs,
  parsePlayerLine,
  parseViewLine,
  resumeCheck,
  resumePoint,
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

test("the pointer-lock shim is the browser's own until switched on, then grants and releases with events", async () => {
  const saved = {
    Document: globalThis.Document,
    Element: globalThis.Element,
    document: globalThis.document,
    window: globalThis.window,
  };
  const calls = [];
  class FakeElement {
    requestPointerLock() {
      calls.push("real request");
      return Promise.reject(new Error("refused (headless)"));
    }
  }
  class FakeDocument extends EventTarget {
    get pointerLockElement() {
      return "real";
    }
    exitPointerLock() {
      calls.push("real exit");
    }
  }
  globalThis.Element = FakeElement;
  globalThis.Document = FakeDocument;
  globalThis.document = new FakeDocument();
  globalThis.window = globalThis;
  try {
    let changes = 0;
    document.addEventListener("pointerlockchange", () => changes++);
    new Function(POINTER_LOCK_SHIM)();
    const canvas = new FakeElement();
    assert.equal(window.__hvLockShim, false, "off by default");
    assert.equal(document.pointerLockElement, "real", "off: the browser's own state");
    await assert.rejects(canvas.requestPointerLock(), /refused/, "off: the browser's own request");
    document.exitPointerLock();
    assert.deepEqual(calls, ["real request", "real exit"]);

    window.__hvLockShim = true;
    assert.equal(document.pointerLockElement, null, "on: nothing locked until the page asks");
    await canvas.requestPointerLock();
    assert.equal(document.pointerLockElement, canvas);
    await new Promise((resolve) => setTimeout(resolve, 5));
    assert.equal(changes, 1);
    document.exitPointerLock();
    assert.equal(document.pointerLockElement, null);
    document.exitPointerLock(); // already free: no event
    await new Promise((resolve) => setTimeout(resolve, 5));
    assert.equal(changes, 2);
    assert.deepEqual(calls, ["real request", "real exit"], "on: the browser is not asked");
  } finally {
    Object.assign(globalThis, saved);
    if (saved.window === undefined) delete globalThis.window;
    delete globalThis.__hvLockShim;
  }
});

// A minimal PNG writer (8-bit, one filter per row) for the decoder tests; the CRCs are not checked by decodePng.
function encodePng(width, height, channels, pixel, filter = 0) {
  const stride = width * channels;
  const rows = [];
  let previous = Buffer.alloc(stride);
  for (let y = 0; y < height; y += 1) {
    const line = Buffer.alloc(stride);
    for (let x = 0; x < width; x += 1) line.set(pixel(x, y).slice(0, channels), x * channels);
    const out = Buffer.alloc(stride);
    for (let i = 0; i < stride; i += 1) {
      const a = i >= channels ? line[i - channels] : 0;
      const b = previous[i];
      out[i] = (line[i] - [0, a, b, (a + b) >> 1][filter]) & 0xff;
    }
    rows.push(Buffer.from([filter]), out);
    previous = line;
  }
  const chunk = (type, body) => {
    const head = Buffer.alloc(8);
    head.writeUInt32BE(body.length, 0);
    head.write(type, 4, "latin1");
    return Buffer.concat([head, body, Buffer.alloc(4)]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr.set([8, channels === 4 ? 6 : 2, 0, 0, 0], 8);
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk("IHDR", ihdr),
    chunk("IDAT", deflateSync(Buffer.concat(rows))),
    chunk("IEND", Buffer.alloc(0)),
  ]);
}

const MAGENTA = [255, 0, 255, 255];
const SKY = [0xbf, 0xd4, 0xe6, 255];

test("error magenta is (255, 0, 255) with a small margin; the sky, the HUD and near-magenta tints are not", () => {
  assert.equal(isErrorMagenta(255, 0, 255), true);
  assert.equal(isErrorMagenta(241, 15, 241), true);
  assert.equal(isErrorMagenta(240, 0, 255), false);
  assert.equal(isErrorMagenta(255, 16, 255), false);
  assert.equal(isErrorMagenta(0xbf, 0xd4, 0xe6), false);
  assert.equal(isErrorMagenta(0xcc, 0x79, 0xa7), false); // Okabe-Ito reddish purple
  assert.equal(isErrorMagenta(0x0c, 0x13, 0x1b), false);
});

test("the magenta share counts RGBA pixels", () => {
  assert.equal(magentaShare(new Uint8Array(0)), 0);
  assert.equal(magentaShare(Uint8Array.from([...MAGENTA, ...SKY, ...MAGENTA, ...SKY])), 0.5);
  assert.equal(magentaShare(Uint8Array.from([...MAGENTA, ...MAGENTA])), 1);
});

test("decodePng reads RGB and RGBA with every row filter", () => {
  const pixel = (x, y) => [(x * 37 + y) & 0xff, (y * 91) & 0xff, (x * y) & 0xff, 200];
  for (const channels of [3, 4]) {
    for (const filter of [0, 1, 2, 3]) {
      const { width, height, rgba } = decodePng(encodePng(7, 5, channels, pixel, filter));
      assert.equal(width, 7);
      assert.equal(height, 5);
      for (let y = 0; y < 5; y += 1) {
        for (let x = 0; x < 7; x += 1) {
          const expected = pixel(x, y).slice(0, 3).concat(channels === 4 ? 200 : 255);
          assert.deepEqual([...rgba.subarray((y * 7 + x) * 4, (y * 7 + x + 1) * 4)], expected, `${channels} ${filter}`);
        }
      }
    }
  }
  assert.throws(() => decodePng(Buffer.from("not a png at all")), /not a PNG/);
});

test("a screenshot fails above 3 % error magenta, as the all-magenta WebGL build did", () => {
  assert.equal(MAGENTA_MAX, 0.03);
  // The failing CI shot: magenta everywhere except the HUD panels (here a dark band of 10 %).
  const broken = encodePng(40, 20, 3, (x, y) => (y < 2 ? [12, 19, 27] : MAGENTA));
  assert.match(magentaFailure("hud", broken), /^hud: 90\.0 % of the pixels are error magenta/);
  // A sky-and-greybox view with a magenta-free HUD passes; 3 % exactly passes too, 4 % (one object) fails.
  assert.equal(magentaFailure("moved", encodePng(40, 20, 3, () => SKY)), null);
  assert.equal(magentaFailure("moved", encodePng(100, 1, 4, (x) => (x < 3 ? MAGENTA : SKY))), null);
  assert.match(
    magentaFailure("moved", encodePng(100, 1, 4, (x) => (x < 4 ? MAGENTA : SKY))),
    /^moved: 4\.0 % of the pixels are error magenta .*limit 3 %\)$/,
  );
  // The old 20 % limit let a fifth of the view be magenta; that fails now.
  assert.notEqual(magentaFailure("moved", encodePng(10, 10, 4, (x, y) => (y < 2 ? MAGENTA : SKY))), null);
});

test("GameRunner's [Player] lines parse; anything else is null", () => {
  assert.deepEqual(parsePlayerLine("[Player] spawn x=0.00 z=8.50 yaw=-126.9"), { kind: "spawn", x: 0, z: 8.5, yaw: -126.9 });
  assert.deepEqual(parsePlayerLine("[Player] pos x=-1.25 z=7.00"), { kind: "pos", x: -1.25, z: 7 });
  assert.deepEqual(parsePlayerLine("UnityLoader: [Player] pos x=3.5 z=-2"), { kind: "pos", x: 3.5, z: -2 });
  assert.equal(parsePlayerLine("[Game] run: C01 E04"), null);
  assert.equal(parsePlayerLine("[Player] pos x=. z=1"), null);
  assert.equal(parsePlayerLine("[Player] teleport x=1 z=1"), null);
  // The movement check must not see a player line as a failure.
  assert.equal(classifyPlay({ type: "log", text: "[Player] spawn x=0.00 z=8.50 yaw=-126.9" }), null);
});

test("moved is verified only when the feet moved more than 0.3 m while W was held (else the run fails)", () => {
  const spawn = parsePlayerLine("[Player] spawn x=0.00 z=8.50 yaw=-126.9");
  const far = parsePlayerLine("[Player] pos x=-3.00 z=6.00");
  const near = parsePlayerLine("[Player] pos x=0.20 z=8.30");
  const slow = parsePlayerLine("[Player] pos x=0.25 z=8.25"); // 0.35 m: a slow runner still passes
  assert.equal(MOVED_MIN_M, 0.3);
  assert.equal(movedCheck(spawn, slow).verified, true);
  const ok = movedCheck(spawn, far);
  assert.equal(ok.verified, true);
  assert.match(ok.note, /3\.91 m/);
  assert.equal(movedCheck(spawn, near).verified, false);
  assert.match(movedCheck(spawn, near).note, /only/);
  assert.equal(movedCheck(spawn, spawn).verified, false, "no new line after W");
  assert.match(movedCheck(spawn, spawn).note, /no \[Player\] pos line after W/);
  assert.equal(movedCheck(null, far).verified, false);
  assert.match(movedCheck(null, far).note, /before W/);
  assert.equal(movedCheck(spawn, null).verified, false);
  // main() fails the run on an unverified "moved" (T-262).
  const script = readFileSync(new URL("../../scripts/webgl_playthrough.mjs", import.meta.url), "utf-8");
  assert.match(script, /if \(!moved\.verified\) \{[^}]*failures\.push\(`moved: \$\{moved\.note\}`\)/s);
});

test("PlayerView's view lines parse (T-265); the V step takes 07-first-person.png and never fails the run", () => {
  assert.equal(parseViewLine("[Player] view first"), "first");
  assert.equal(parseViewLine("UnityLoader: [Player] view third"), "third");
  assert.equal(parseViewLine("[Player] view firstly"), null);
  assert.equal(parseViewLine("[Player] pos x=1 z=1"), null);
  assert.equal(classifyPlay({ type: "log", text: "[Player] view first" }), null);
  const script = readFileSync(new URL("../../scripts/webgl_playthrough.mjs", import.meta.url), "utf-8");
  assert.match(script, /press\("v", "V \(first person\)"\)/);
  assert.match(script, /"07-first-person\.png"/);
  assert.match(script, /press\("v", "V \(back to third person\)"\)/);
  const step = script.slice(script.indexOf('press("v", "V (first person)")'), script.indexOf('V (back to third person)'));
  assert.doesNotMatch(step, /failures\.push/, "the V step is optional");
});

test("GameRunner's look lines parse to degrees; spawn lines carry the first heading", () => {
  assert.deepEqual(parseLookLine("[Player] look yaw=-126.9 pitch=10.0"), { kind: "look", yaw: -126.9, pitch: 10 });
  assert.deepEqual(parseLookLine("UnityLoader: [Player] look yaw=12"), { kind: "look", yaw: 12 });
  assert.equal(parseLookLine("[Player] look yaw=. pitch=1"), null);
  assert.equal(parseLookLine("[Player] pos x=1 z=2"), null);
  assert.equal(parseLookLine("[Player] pointer lock on"), null);
  assert.deepEqual(parseHeading("[Player] look yaw=5.5 pitch=0.0"), { kind: "look", yaw: 5.5, pitch: 0 });
  assert.deepEqual(parseHeading("[Player] spawn x=0.00 z=8.50 yaw=-126.9"), { kind: "spawn", x: 0, z: 8.5, yaw: -126.9 });
  assert.equal(parseHeading("[Player] pos x=-1.25 z=7.00"), null, "a position line has no heading");
  assert.equal(parseHeading("[Game] run: C01 E04"), null);
});

test("heading differences go the short way round", () => {
  assert.equal(headingDifference(10, 30), 20);
  assert.equal(headingDifference(170, -170), 20);
  assert.equal(headingDifference(-179, 179), 2);
  assert.equal(headingDifference(0, 180), 180);
  assert.equal(headingDifference(360, 0), 0);
});

test("the look check needs a new look line that turned more than the limit", () => {
  assert.ok(LOOK_PIXELS * 0.0022 * (180 / Math.PI) > 4 * LOOK_MIN_DEG, "the mouse move turns well past the limit");
  assert.ok(LOCK_POINT.x - LOOK_PIXELS > 0, "the mouse stays inside the viewport");
  const spawn = parseHeading("[Player] spawn x=0.00 z=8.50 yaw=-126.9");
  const turned = parseHeading("[Player] look yaw=-101.7 pitch=0.0");
  const nudged = parseHeading("[Player] look yaw=-124.0 pitch=0.0");
  const wrapped = parseHeading("[Player] look yaw=170.0 pitch=0.0");
  const ok = lookCheck(spawn, turned);
  assert.equal(ok.verified, true);
  assert.match(ok.note, /turned yaw -126\.9 -> -101\.7, 25\.2 deg/);
  assert.equal(lookCheck(spawn, nudged).verified, false);
  assert.match(lookCheck(spawn, nudged).note, /only/);
  assert.equal(lookCheck(parseHeading("[Player] look yaw=-175.0"), wrapped).verified, true, "across +-180");
  assert.equal(lookCheck(spawn, spawn).verified, false, "no new line after the move");
  assert.match(lookCheck(spawn, spawn).note, /no \[Player\] look line after the mouse move/);
  assert.equal(lookCheck(null, turned).verified, false);
  assert.match(lookCheck(null, turned).note, /before the mouse move/);
  assert.equal(lookCheck(spawn, null).verified, false);
});

test("the resume step clicks Resume where PausePanel says and checks the lock (T-269)", () => {
  assert.deepEqual(parsePauseOpen("[Pause] open resume=0.312,0.655"), { x: 0.312, y: 0.655 });
  assert.deepEqual(parsePauseOpen("UnityLoader: [Pause] open resume=0,1"), { x: 0, y: 1 });
  assert.equal(parsePauseOpen("[Pause] open resume=1.5,0.5"), null, "outside the panel");
  assert.equal(parsePauseOpen("[Pause] resume"), null);
  assert.ok(PAUSE_RESUME_LINE.test("[Pause] resume"));
  assert.ok(!PAUSE_RESUME_LINE.test("[Pause] open resume=0.5,0.5"));
  assert.ok(LOCK_ON_LINE.test("[Player] pointer lock on"));
  assert.ok(!LOCK_ON_LINE.test("[Player] pointer lock off"));
  assert.deepEqual(resumePoint({ x: 0.25, y: 0.5 }, { x: 0, y: 0, width: 1280, height: 720 }), { x: 320, y: 360 });
  assert.deepEqual(resumePoint({ x: 0.5, y: 0.5 }, { x: 10, y: 20, width: 100, height: 50 }), { x: 60, y: 45 });
  assert.equal(resumePoint(null, { x: 0, y: 0, width: 1280, height: 720 }), null);
  assert.equal(resumePoint({ x: 0.5, y: 0.5 }, { x: 0, y: 0, width: 0, height: 720 }), null);
  assert.equal(resumeCheck({ resumed: true, lockOn: true, requests: 1 }).verified, true);
  const refused = resumeCheck({ resumed: true, lockOn: false, requests: 1 });
  assert.equal(refused.verified, false);
  assert.match(refused.note, /refused/);
  assert.match(resumeCheck({ resumed: true, lockOn: false, requests: 0 }).note, /no requestPointerLock/);
  assert.match(resumeCheck({ resumed: false, lockOn: false, requests: 0 }).note, /did not press Resume/);
  // main(): the step takes 04b-resume.png, never fails the run, and the shim counts the game's requests.
  const script = readFileSync(new URL("../../scripts/webgl_playthrough.mjs", import.meta.url), "utf-8");
  assert.match(script, /shot\("resume", "04b-resume\.png", resumed\.verified, resumed\.note\)/);
  const step = script.slice(script.indexOf("const resume = async"), script.indexOf("const press = async"));
  assert.doesNotMatch(step, /failures\.push/, "the resume step is optional");
  assert.match(POINTER_LOCK_SHIM, /__hvLockRequests\+\+/);
});

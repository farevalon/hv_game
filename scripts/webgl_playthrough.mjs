// Scripted play-through of the built Unity WebGL player (version 2) in headless Chromium, with screenshots, so the
// slice can be looked at without a browser on the maintainer's laptop (software WebGL there runs at ~97 % CPU).
// It reuses the smoke test's server and launch (scripts/webgl_smoke.mjs) and, after Boot's "[Boot] seed" line:
//   01 start screen -> Start (Enter, Tab + Enter, then clicks down the Start button's column) -> GameRunner's
//   "[Game] run:" line -> 02 HUD -> I: 03 inventory, I -> Esc: 04 pause -> a click on Resume: 04b resume ->
//   click + mouse move: 05 look ->
//   hold W: 06 moved -> V: 07 first
//   person, V back to third person (T-265; the game starts in third person, so 02 and 06 show the worker).
// The start screen and the Game scene log a line, and GameRunner logs "[Player] spawn" and "[Player] pos" (at most
// once a second while moving, every 0.05 m): "moved" is verified when the feet moved more than 0.3 m while W was held,
// and an unverified "moved" (no "[Player] pos" line after W, or less than 0.3 m) fails the run (T-262). "look"
// (T-263): one click must take the pointer lock through the game's own code (the canvas mousedown listener of
// Plugins/WebGL/PointerLock.jslib), and a mouse move must turn the view: GameRunner's "[Player] look yaw=.." line
// (at most once a second after a turn of 2 degrees) must differ from the yaw before by more than 5 degrees. The lock
// is the browser's real one; if headless Chromium refuses it, an init script grants the game's own
// requestPointerLock (it never locks by itself, so the game's request path is still tested). A failed look fails the
// run. Inventory and pause have no console line: they keep their screenshot and are reported as "not verified"
// (with whether the screen changed), never failed. "resume" (T-269) clicks the pause screen's Resume button at the
// point PausePanel's "[Pause] open resume=<x>,<y>" line gives (fractions of the canvas) and is verified when
// "[Pause] resume" and then "[Player] pointer lock on" follow: one click resumes and locks, as on /play/. A browser
// that refuses the real lock (headless) or a missed click (then Esc resumes) leaves it "not verified", never failed.
// The "V" step is verified by PlayerView's "[Player] view first"
// line and never fails.
// The run also fails on a console error, an exception, Boot's "Could not start the game", the template's load error, a
// page error, a time limit, a failed look, or a 3D view with more than 3 % error magenta (a missing or stripped shader,
// T-260/T-262) in the HUD or moved screenshot.
//
// Usage: node scripts/webgl_playthrough.mjs [build dir] [--out <dir>] [--timeout <s>] [--hold <s>]
//        (defaults: unity/Builds/WebGL, webgl-playthrough, 180 s per wait, W held 3 s)
// Writes <out>/01-start.png ... 04b-resume.png, 05-look.png, 06-moved.png, 07-first-person.png, console.log (every console line) and summary.txt.
// Needs playwright like the smoke test (PW_NODE_MODULES). docs/unity-ci.md#webgl-play-through.

import { existsSync, mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";
import { inflateSync } from "node:zlib";

import { FAILURES, LAUNCH_ARGS, READY, loadPlaywright, serve } from "./webgl_smoke.mjs";

/** Boot's "Could not start the game: ..." warning and the template's load error (the smoke test's failures). */
export const LOAD_ERRORS = FAILURES.filter((pattern) => pattern.source !== "\\[Boot\\] ");
/** GameRunner.Awake's line once the Game scene has built the run. */
export const GAME_READY = /\[Game\] run: /;
/** Exceptions Unity prints (IL2CPP logs them as console errors, but a warning line may carry one too). */
export const EXCEPTION = /\b\w*Exception\b/;

/**
 * One console message -> "boot" (Boot's ready line), "game" (the Game scene is up), "error" (fails the run) or null.
 * A console error fails unless it is the browser's own favicon request (the build has no favicon).
 */
export function classifyPlay({ type, text, url = "" }) {
  if (READY.test(text)) return "boot";
  if (GAME_READY.test(text)) return "game";
  if (type === "error") return /\/favicon\.ico$/.test(url) ? null : "error";
  return EXCEPTION.test(text) || LOAD_ERRORS.some((pattern) => pattern.test(text)) ? "error" : null;
}

/** GameRunner's player lines (T-261): "[Player] spawn x=.. z=.. yaw=.." after spawn, "[Player] pos x=.. z=.." while moving. */
export const PLAYER_LINE = /\[Player\] (spawn|pos) x=(-?[\d.]+) z=(-?[\d.]+)(?: yaw=(-?[\d.]+))?/;

/** A console text -> { kind: "spawn" | "pos", x, z, yaw (degrees, spawn only) }, or null if it is no player line. */
export function parsePlayerLine(text) {
  const m = PLAYER_LINE.exec(text);
  if (!m) return null;
  const [x, z] = [Number(m[2]), Number(m[3])];
  if (!Number.isFinite(x) || !Number.isFinite(z)) return null;
  const line = { kind: m[1], x, z };
  if (m[1] === "spawn" && m[4] !== undefined) line.yaw = Number(m[4]);
  return line;
}

/** PlayerView's line when V switches the camera (T-265): "[Player] view first" or "[Player] view third". */
export const VIEW_LINE = /\[Player\] view (first|third)\b/;

/** A console text -> "first" | "third" if it is PlayerView's view line, else null. */
export function parseViewLine(text) {
  const m = VIEW_LINE.exec(text);
  return m ? m[1] : null;
}

/** GameRunner's heading line (T-263): "[Player] look yaw=.. pitch=.." (degrees) at most once a second after a turn. */
export const LOOK_LINE = /\[Player\] look yaw=(-?[\d.]+)(?: pitch=(-?[\d.]+))?/;

/** A console text -> { kind: "look", yaw, pitch } (degrees; pitch may be undefined), or null if it is no look line. */
export function parseLookLine(text) {
  const m = LOOK_LINE.exec(text);
  if (!m) return null;
  const yaw = Number(m[1]);
  if (!Number.isFinite(yaw)) return null;
  const line = { kind: "look", yaw };
  if (m[2] !== undefined && Number.isFinite(Number(m[2]))) line.pitch = Number(m[2]);
  return line;
}

/** A console text -> the heading it reports ({ kind: "spawn" | "look", yaw, ... }), or null. */
export function parseHeading(text) {
  const look = parseLookLine(text);
  if (look) return look;
  const player = parsePlayerLine(text);
  return player?.kind === "spawn" && player.yaw !== undefined && Number.isFinite(player.yaw) ? player : null;
}

/** The smallest difference between two headings in degrees, in [0, 180]. */
export function headingDifference(a, b) {
  const d = Math.abs(a - b) % 360;
  return d > 180 ? 360 - d : d;
}

/** Turn that verifies the "look" step, degrees (the mouse move below turns the view by about 25 degrees). */
export const LOOK_MIN_DEG = 5;

/** Pixels the mouse moves left for the "look" step (0.0022 rad a pixel in PlayerMotion: about 25 degrees; left keeps
 * the pointer inside the 1280 px viewport from LOCK_POINT). */
export const LOOK_PIXELS = 200;

/**
 * The "look" step from the headings before and after the mouse move: { verified, note }. Verified when both are known,
 * the one after came from a new line, and they differ by more than <min> degrees (the short way round).
 */
export function lookCheck(before, after, min = LOOK_MIN_DEG) {
  if (!before) return { verified: false, note: "no [Player] spawn or look line before the mouse move" };
  if (!after || after === before) return { verified: false, note: "no [Player] look line after the mouse move" };
  const turn = headingDifference(before.yaw, after.yaw);
  const where = `yaw ${before.yaw} -> ${after.yaw}, ${turn.toFixed(1)} deg`;
  return turn > min
    ? { verified: true, note: `[Player] turned ${where}` }
    : { verified: false, note: `[Player] turned only ${where} (limit ${min} deg)` };
}

/**
 * Movement that verifies the "moved" step, metres; less fails the run (T-262). Low enough for the slow software-WebGL
 * runner (GameRunner logs a position every 0.05 m, at most once a second).
 */
export const MOVED_MIN_M = 0.3;

/**
 * The "moved" step from the player positions before and after holding W: { verified, note }. Verified when both are
 * known and the feet moved more than <min> metres.
 */
export function movedCheck(before, after, min = MOVED_MIN_M) {
  if (!before) return { verified: false, note: "no [Player] line before W" };
  if (!after || after === before) return { verified: false, note: "no [Player] pos line after W" };
  const distance = Math.hypot(after.x - before.x, after.z - before.z);
  const where = `(${before.x}, ${before.z}) -> (${after.x}, ${after.z}), ${distance.toFixed(2)} m`;
  return distance > min
    ? { verified: true, note: `[Player] moved ${where}` }
    : { verified: false, note: `[Player] moved only ${where} (limit ${min} m)` };
}

/** UI Toolkit's ScaleWithScreenSize factor for the panel settings (reference 1366x768, match 0.5). */
export function panelScale(width, height, refWidth = 1366, refHeight = 768, match = 0.5) {
  const log = (1 - match) * Math.log2(width / refWidth) + match * Math.log2(height / refHeight);
  return 2 ** log;
}

/**
 * Points to click for Start when no key starts the run: the column through the middle of the Start button (the
 * card of Start.uss is min(80 %, 960 px) wide and centred, padding 24 px, the button 140 px wide on the left of the
 * actions row), from 35 % of the height down to the bottom in steps smaller than the button (44 px).
 */
export function startClickPoints(width, height) {
  const scale = panelScale(width, height);
  const card = Math.min(0.8 * (width / scale), 960) * scale;
  const x = Math.round((width - card) / 2 + (24 + 70) * scale);
  const step = Math.max(10, Math.floor(30 * scale));
  const points = [];
  for (let y = Math.round(height * 0.35); y < height; y += step) points.push({ x, y });
  return points;
}

/** Unity's error shader colour, (255, 0, 255), with a margin for dithering and colour space. */
export function isErrorMagenta(r, g, b) {
  return r > 240 && g < 16 && b > 240;
}

/** The share of an RGBA byte array's pixels that are error magenta (0 for no pixels). */
export function magentaShare(rgba) {
  const pixels = Math.floor(rgba.length / 4);
  let count = 0;
  for (let i = 0; i < pixels * 4; i += 4) {
    if (isErrorMagenta(rgba[i], rgba[i + 1], rgba[i + 2])) count += 1;
  }
  return pixels ? count / pixels : 0;
}

/**
 * A screenshot fails above this share of error-magenta pixels: 3 %, so a single object with a missing shader fails
 * too, not only a view that is mostly magenta (T-262). The greybox palette has no magenta.
 */
export const MAGENTA_MAX = 0.03;

const paeth = (a, b, c) => {
  const p = a + b - c;
  const pa = Math.abs(p - a);
  const pb = Math.abs(p - b);
  const pc = Math.abs(p - c);
  return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
};

/**
 * Decodes a PNG as Playwright writes it (8-bit RGB or RGBA, not interlaced) to { width, height, rgba }, so the
 * screenshot buffer can be checked without a PNG package. Other formats throw.
 */
export function decodePng(buffer) {
  const data = Buffer.from(buffer);
  if (data.readUInt32BE(0) !== 0x89504e47) throw new Error("not a PNG");
  let offset = 8;
  let width = 0;
  let height = 0;
  let channels = 0;
  const idat = [];
  while (offset < data.length) {
    const length = data.readUInt32BE(offset);
    const type = data.toString("latin1", offset + 4, offset + 8);
    const body = data.subarray(offset + 8, offset + 8 + length);
    if (type === "IHDR") {
      width = body.readUInt32BE(0);
      height = body.readUInt32BE(4);
      const [depth, colour, , , interlace] = body.subarray(8, 13);
      channels = { 2: 3, 6: 4 }[colour] ?? 0;
      if (depth !== 8 || !channels || interlace) {
        throw new Error(`unsupported PNG (depth ${depth}, colour type ${colour}, interlace ${interlace})`);
      }
    } else if (type === "IDAT") {
      idat.push(body);
    } else if (type === "IEND") {
      break;
    }
    offset += 12 + length;
  }
  const raw = inflateSync(Buffer.concat(idat));
  const stride = width * channels;
  const rows = Buffer.alloc(stride * height);
  for (let y = 0; y < height; y += 1) {
    const filter = raw[y * (stride + 1)];
    const line = raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1));
    for (let x = 0; x < stride; x += 1) {
      const a = x >= channels ? rows[y * stride + x - channels] : 0;
      const b = y > 0 ? rows[(y - 1) * stride + x] : 0;
      const c = x >= channels && y > 0 ? rows[(y - 1) * stride + x - channels] : 0;
      const predictor = [0, a, b, (a + b) >> 1, paeth(a, b, c)][filter];
      if (predictor === undefined) throw new Error(`bad PNG filter ${filter}`);
      rows[y * stride + x] = (line[x] + predictor) & 0xff;
    }
  }
  if (channels === 4) return { width, height, rgba: rows };
  const rgba = Buffer.alloc(width * height * 4, 0xff);
  for (let i = 0, j = 0; i < rows.length; i += 3, j += 4) rows.copy(rgba, j, i, i + 3);
  return { width, height, rgba };
}

/** A failure message when a screenshot is mostly error magenta, else null. */
export function magentaFailure(name, buffer, max = MAGENTA_MAX) {
  const share = magentaShare(decodePng(buffer).rgba);
  if (share <= max) return null;
  const percent = (share * 100).toFixed(1);
  return `${name}: ${percent} % of the pixels are error magenta (a missing or stripped shader; limit ${max * 100} %)`;
}

/** True when two screenshots differ (byte compare of the PNGs; equal bytes mean an unchanged picture). */
export function shotsDiffer(a, b) {
  return !(a && b && Buffer.compare(a, b) === 0);
}

/** The summary lines for the steps ({ name, file, status, note }) and the failures. */
export function summarize(steps, failures) {
  const lines = steps.map((s) => {
    const note = s.note ? `  (${s.note})` : "";
    return `${s.name.padEnd(10)} ${s.status.padEnd(13)} ${s.file ?? "-"}${note}`;
  });
  lines.push(failures.length ? `FAILED: ${failures.join(" | ")}` : "PASSED: no console error, exception or page error");
  return lines;
}

/**
 * Init script: a switchable stand-in for the pointer lock. Off (window.__hvLockShim false, the default) everything is
 * the browser's own. On, requestPointerLock is granted and exitPointerLock releases, with the events: only a page
 * call to requestPointerLock locks, so the game's own request path is still what the "look" step tests.
 */
export const POINTER_LOCK_SHIM = `(() => {
  const realElement = Object.getOwnPropertyDescriptor(Document.prototype, "pointerLockElement");
  const realRequest = Element.prototype.requestPointerLock;
  const realExit = Document.prototype.exitPointerLock;
  let locked = null;
  window.__hvLockShim = false;
  window.__hvLockRequests = 0; // every page call to requestPointerLock, granted or not (the resume step, T-269)
  const change = () => document.dispatchEvent(new Event("pointerlockchange"));
  Object.defineProperty(Document.prototype, "pointerLockElement", {
    configurable: true,
    get() { return window.__hvLockShim ? locked : realElement && realElement.get ? realElement.get.call(this) : null; },
  });
  Element.prototype.requestPointerLock = function (...args) {
    window.__hvLockRequests++;
    if (!window.__hvLockShim) return realRequest ? realRequest.apply(this, args) : undefined;
    locked = this;
    setTimeout(change, 0);
    return Promise.resolve();
  };
  Document.prototype.exitPointerLock = function (...args) {
    if (!window.__hvLockShim) return realExit ? realExit.apply(this, args) : undefined;
    if (locked) { locked = null; setTimeout(change, 0); }
  };
})();`;

export function parsePlayArgs(argv) {
  const options = { dir: "unity/Builds/WebGL", out: "webgl-playthrough", timeout: 180, hold: 3 };
  for (let i = 0; i < argv.length; i++) {
    if (argv[i] === "--timeout") options.timeout = Number(argv[++i]);
    else if (argv[i] === "--hold") options.hold = Number(argv[++i]);
    else if (argv[i] === "--out") options.out = argv[++i];
    else options.dir = argv[i];
  }
  if (!(options.timeout > 0)) throw new Error("--timeout must be a positive number of seconds");
  if (!(options.hold > 0)) throw new Error("--hold must be a positive number of seconds");
  if (!options.out) throw new Error("--out needs a folder");
  return options;
}

/** Where to click for the pointer lock in the Game scene. */
export const LOCK_POINT = { x: 1200, y: 360 };

/** PausePanel's line once the pause screen is laid out: Resume's centre as fractions of the panel (T-269). */
export const PAUSE_OPEN_LINE = /\[Pause\] open resume=([\d.]+),([\d.]+)/;
/** PausePanel's line when Resume closes the pause screen. */
export const PAUSE_RESUME_LINE = /\[Pause\] resume\b/;
/** GameRunner's line when the pointer lock is taken. */
export const LOCK_ON_LINE = /\[Player\] pointer lock on\b/;

/** { x, y } fractions (0..1) from a "[Pause] open resume=" line, or null. */
export function parsePauseOpen(text) {
  const m = PAUSE_OPEN_LINE.exec(text);
  if (!m) return null;
  const x = Number(m[1]);
  const y = Number(m[2]);
  return Number.isFinite(x) && Number.isFinite(y) && x >= 0 && x <= 1 && y >= 0 && y <= 1 ? { x, y } : null;
}

/** The page point to click for Resume: the fractions on the canvas's box ({ x, y, width, height }), or null. */
export function resumePoint(fraction, box) {
  if (!fraction || !box || !(box.width > 0) || !(box.height > 0)) return null;
  return { x: Math.round(box.x + fraction.x * box.width), y: Math.round(box.y + fraction.y * box.height) };
}

/**
 * The resume step's result (T-269), never a failure: verified when the click pressed Resume ("[Pause] resume") and
 * the pointer lock followed ("[Player] pointer lock on"); otherwise "not verified" with why (missed, refused by the
 * browser although the game asked, or no request at all).
 */
export function resumeCheck({ resumed, lockOn, requests }) {
  if (!resumed) return { verified: false, note: "the click did not press Resume (no [Pause] resume line); resumed with Esc" };
  if (lockOn) return { verified: true, note: "[Pause] resume, then [Player] pointer lock on: one click resumed and locked" };
  if (requests > 0) {
    return { verified: false, note: "Resume asked for the pointer lock, but the browser refused it (headless?)" };
  }
  return { verified: false, note: "[Pause] resume, but the game made no requestPointerLock after the click" };
}

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

async function main() {
  const options = parsePlayArgs(process.argv.slice(2));
  if (!existsSync(path.join(options.dir, "index.html"))) {
    console.error(`::error::no WebGL build at ${options.dir} (index.html missing)`);
    return 1;
  }
  mkdirSync(options.out, { recursive: true });
  const log = [];
  const failures = [];
  const seen = new Set();
  const steps = [];
  let lastPlayer = null; // the latest [Player] spawn or pos line
  let lastView = null; // the latest [Player] view line ("first" | "third")
  let lastHeading = null; // the latest [Player] spawn or look line
  let pauseOpen = null; // Resume's position from the latest [Pause] open line
  let resumeSeen = false; // a [Pause] resume line since the resume click
  let lockOnSeen = false; // a [Player] pointer lock on line since the resume click
  const record = (line) => {
    log.push(line);
    console.log(line);
  };

  const { chromium } = await loadPlaywright();
  const { server, url } = await serve(options.dir);
  const browser = await chromium.launch({ headless: true, args: LAUNCH_ARGS });
  const started = Date.now();
  const stamp = () => `${((Date.now() - started) / 1000).toFixed(1).padStart(6)} s`;
  try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    await context.addInitScript(POINTER_LOCK_SHIM);
    const page = await context.newPage();
    page.on("console", (message) => {
      const text = message.text();
      const where = message.location()?.url ?? "";
      record(`${stamp()} [console.${message.type()}] ${text.slice(0, 1000)}`);
      const player = parsePlayerLine(text);
      if (player) lastPlayer = player;
      lastView = parseViewLine(text) ?? lastView;
      const heading = parseHeading(text);
      if (heading) lastHeading = heading;
      pauseOpen = parsePauseOpen(text) ?? pauseOpen;
      if (PAUSE_RESUME_LINE.test(text)) resumeSeen = true;
      if (LOCK_ON_LINE.test(text)) lockOnSeen = true;
      const kind = classifyPlay({ type: message.type(), text, url: where });
      if (kind === "error") failures.push(`console ${message.type()}: ${text.slice(0, 300)}`);
      else if (kind) seen.add(kind);
    });
    page.on("pageerror", (error) => {
      record(`${stamp()} [pageerror] ${error.message}`);
      failures.push(`page error: ${error.message}`);
    });

    // Waits for a console kind; false on a failure or the time limit (both end the play-through).
    const waitFor = async (kind, seconds) => {
      const until = Date.now() + seconds * 1000;
      while (Date.now() < until) {
        if (failures.length) return false;
        if (seen.has(kind)) return true;
        await sleep(200);
      }
      return seen.has(kind);
    };
    let previous = null;
    const shot = async (name, file, verified, note = "", magenta = false) => {
      const buffer = await page.screenshot({ path: path.join(options.out, file) });
      if (magenta) {
        let failure;
        try {
          failure = magentaFailure(name, buffer);
        } catch (error) {
          failure = `${name}: magenta check could not read the screenshot (${error.message})`;
        }
        record(`${stamp()} [play] ${name}: ${failure ?? "magenta check passed"}`);
        if (failure) failures.push(failure);
      }
      const changed = shotsDiffer(previous, buffer);
      previous = buffer;
      const status = verified ? "verified" : "not verified";
      const screen = `screen ${changed ? "changed" : "unchanged"} since the last shot`;
      const extra = verified ? note : [note, screen].filter(Boolean).join("; ");
      steps.push({ name, file, status, note: extra });
      record(`${stamp()} [play] ${name}: ${file}, ${status}${extra ? ` (${extra})` : ""}`);
    };
    const lockHeld = () => page.evaluate(() => document.pointerLockElement !== null);
    const lock = async () => {
      // The Player map's LockCursor (left button). Right of the centre, where no panel has a button (a click on the
      // pause card could press Restart). Keys move without the lock (T-263), so its absence is no failure here.
      await page.mouse.click(LOCK_POINT.x, LOCK_POINT.y);
      await sleep(500);
      const held = await lockHeld();
      record(`${stamp()} [play] pointer lock ${held ? "held" : "not held (keys still move; not a failure here)"}`);
    };
    // T-263: one click takes the lock through the game's own request, and a mouse move turns the view.
    const look = async () => {
      await page.mouse.move(LOCK_POINT.x, LOCK_POINT.y);
      await page.mouse.click(LOCK_POINT.x, LOCK_POINT.y);
      await sleep(800);
      let how = "real pointer lock";
      if (!(await lockHeld())) {
        record(`${stamp()} [play] the browser refused the real pointer lock; granting the game's own request instead`);
        await page.evaluate(() => {
          window.__hvLockShim = true;
        });
        await page.mouse.click(LOCK_POINT.x, LOCK_POINT.y);
        await sleep(800);
        how = "emulated grant of the game's requestPointerLock";
      }
      if (!(await lockHeld())) {
        return { verified: false, note: "one click did not take the pointer lock (the game made no requestPointerLock)" };
      }
      record(`${stamp()} [play] pointer lock held (${how})`);
      await sleep(1200); // a [Player] look line still due from earlier turns comes out first
      const before = lastHeading;
      await page.mouse.move(LOCK_POINT.x - LOOK_PIXELS, LOCK_POINT.y, { steps: 10 });
      record(`${stamp()} [play] moved the mouse ${LOOK_PIXELS} px left`);
      await sleep(1500); // the look line comes at most a second after the previous one
      let check = lookCheck(before, lastHeading);
      if (!check.verified) {
        // Under a real pointer lock, headless Chromium's CDP mouse moves carry no movementX/Y, so the game sees no
        // delta. Send the same move as mousemove events with movementX (what a real mouse produces while locked).
        const sent = await page.evaluate((pixels) => {
          const target = document.pointerLockElement ?? document.querySelector("canvas");
          if (!target) return 0;
          const steps = 10;
          for (let i = 0; i < steps; i++) {
            const init = { bubbles: true, cancelable: true, movementX: -pixels / steps, movementY: 0 };
            target.dispatchEvent(new MouseEvent("mousemove", init));
          }
          return steps;
        }, LOOK_PIXELS);
        record(`${stamp()} [play] no turn from the CDP mouse move; sent ${sent} mousemove events with movementX`);
        await sleep(1500);
        check = lookCheck(before, lastHeading);
        how += ", movementX events";
      }
      return { ...check, note: `${check.note}; ${how}` };
    };
    // T-269: one click on Resume closes the pause screen and takes the pointer lock (main.js resume() on /play/).
    const resume = async () => {
      const box = await page.evaluate(() => {
        const canvas = document.querySelector("canvas");
        const r = canvas ? canvas.getBoundingClientRect() : null;
        return r ? { x: r.x, y: r.y, width: r.width, height: r.height } : null;
      });
      const point = resumePoint(pauseOpen, box ?? { x: 0, y: 0, width: 1280, height: 720 });
      resumeSeen = false;
      lockOnSeen = false;
      let requests = 0;
      if (point) {
        const before = await page.evaluate(() => window.__hvLockRequests ?? 0);
        await page.mouse.click(point.x, point.y);
        record(`${stamp()} [play] clicked Resume at ${point.x},${point.y}`);
        await sleep(1500);
        requests = (await page.evaluate(() => window.__hvLockRequests ?? 0)) - before;
      } else {
        record(`${stamp()} [play] no [Pause] open line: Resume's position is unknown`);
      }
      const check = resumeCheck({ resumed: resumeSeen, lockOn: lockOnSeen, requests });
      // A missed click may have opened a confirmation: Esc closes it, then Esc resumes.
      for (let i = 0; i < 2 && !resumeSeen; i++) await press("Escape", "Esc (resume)");
      return check;
    };
    const press = async (key, label) => {
      await page.keyboard.press(key);
      record(`${stamp()} [play] pressed ${label}`);
      await sleep(1500);
    };
    const finish = async (why) => {
      if (why) failures.push(why);
      try {
        await page.screenshot({ path: path.join(options.out, "99-failure.png") });
        steps.push({ name: "failure", file: "99-failure.png", status: "failed", note: why ?? failures[0] });
      } catch (error) {
        record(`${stamp()} [play] no failure screenshot: ${error.message}`);
      }
    };

    await page.goto(url, { waitUntil: "load" });
    if (!(await waitFor("boot", options.timeout))) {
      await finish(failures.length ? null : `timeout: no "[Boot] seed" line within ${options.timeout} s`);
      return 1;
    }
    await sleep(1500); // the start screen draws its stations on the frame after Boot finishes
    await shot("start", "01-start.png", true, "[Boot] seed line seen");

    // Start: the start screen has no key of its own; Enter is UI Submit on a focused Start button. Click the backdrop
    // first so the canvas has the keyboard focus, then keys, then clicks down the button's column.
    await page.mouse.click(8, 8);
    const attempts = [
      { label: "Enter", run: () => page.keyboard.press("Enter"), wait: 5 },
      {
        label: "Tab + Enter",
        run: async () => {
          await page.keyboard.press("Tab");
          await page.keyboard.press("Enter");
        },
        wait: 5,
      },
      ...startClickPoints(1280, 720).map((p) => ({
        label: `click ${p.x},${p.y}`,
        run: () => page.mouse.click(p.x, p.y),
        wait: 1,
      })),
    ];
    let how = null;
    for (const attempt of attempts) {
      await attempt.run();
      if (await waitFor("game", attempt.wait)) {
        how = attempt.label;
        break;
      }
      if (failures.length) break;
    }
    if (!how && !(await waitFor("game", options.timeout))) {
      await finish(failures.length ? null : `timeout: no "[Game] run:" line within ${options.timeout} s after Start`);
      return 1;
    }
    record(`${stamp()} [play] Game scene up (started by ${how ?? "an earlier attempt, line came late"})`);
    await sleep(3000); // panels attach and the first frames render

    await lock();
    await shot("hud", "02-hud.png", true, "[Game] run: line seen", true);
    await press("i", "I");
    await shot("inventory", "03-inventory.png", false, "no console line for the inventory");
    await press("i", "I (close)");
    await lock();
    pauseOpen = null;
    await press("Escape", "Esc");
    await shot("pause", "04-pause.png", false,
      pauseOpen ? "[Pause] open line seen" : "no [Pause] open line for the pause screen");
    const resumed = await resume();
    await shot("resume", "04b-resume.png", resumed.verified, resumed.note);
    const turned = await look();
    await shot("look", "05-look.png", turned.verified, turned.note);
    if (!turned.verified) {
      await finish(`look: ${turned.note}`);
      return 1;
    }
    const before = lastPlayer;
    await page.keyboard.down("w");
    record(`${stamp()} [play] holding W for ${options.hold} s`);
    await sleep(options.hold * 1000);
    await page.keyboard.up("w");
    await sleep(1500); // the last [Player] pos line comes at most a second after the previous one
    const moved = movedCheck(before, lastPlayer);
    await shot("moved", "06-moved.png", moved.verified, moved.note, true);
    if (!moved.verified) {
      // T-262: walking is the one step with a console line, so no movement fails the run.
      steps[steps.length - 1].status = "failed";
      failures.push(`moved: ${moved.note}`);
    }
    // T-265: V shows the first-person view, V again goes back to third person. Optional: never fails the run.
    lastView = null;
    await press("v", "V (first person)");
    const first = lastView === "first";
    await shot("first person", "07-first-person.png", first,
      first ? "[Player] view first line seen" : "no [Player] view first line after V");
    await press("v", "V (back to third person)");
    await sleep(1000); // late console errors still count
    if (failures.length) {
      await finish(null);
      return 1;
    }
    return 0;
  } finally {
    const summary = summarize(steps, failures);
    const seconds = ((Date.now() - started) / 1000).toFixed(1);
    writeFileSync(path.join(options.out, "console.log"), `${log.join("\n")}\n`, "utf-8");
    writeFileSync(path.join(options.out, "summary.txt"), `${summary.join("\n")}\nduration: ${seconds} s\n`, "utf-8");
    for (const line of summary) console.log(line);
    if (failures.length) console.error(`::error::WebGL play-through failed after ${seconds} s: ${failures[0]}`);
    await browser.close();
    server.close();
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  main().then((code) => process.exit(code), (error) => {
    console.error(`::error::WebGL play-through crashed: ${error.stack ?? error}`);
    process.exit(1);
  });
}

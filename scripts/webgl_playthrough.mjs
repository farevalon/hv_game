// Scripted play-through of the built Unity WebGL player (version 2) in headless Chromium, with screenshots, so the
// slice can be looked at without a browser on the maintainer's laptop (software WebGL there runs at ~97 % CPU).
// It reuses the smoke test's server and launch (scripts/webgl_smoke.mjs) and, after Boot's "[Boot] seed" line:
//   01 start screen -> Start (Enter, Tab + Enter, then clicks down the Start button's column) -> GameRunner's
//   "[Game] run:" line -> 02 HUD -> I: 03 inventory, I -> Esc: 04 pause, Esc -> hold W: 05 moved.
// Only the start screen and the Game scene log a line; the other steps keep their screenshot and are reported as
// "not verified" (with whether the screen changed), never failed. The run fails on a console error, an exception,
// Boot's "Could not start the game", the template's load error, a page error, or a time limit.
// The pointer lock is emulated with an init script (headless Chromium may refuse it); its absence never fails.
//
// Usage: node scripts/webgl_playthrough.mjs [build dir] [--out <dir>] [--timeout <s>] [--hold <s>]
//        (defaults: unity/Builds/WebGL, webgl-playthrough, 180 s per wait, W held 3 s)
// Writes <out>/01-start.png ... 05-moved.png, console.log (every console line) and summary.txt.
// Needs playwright like the smoke test (PW_NODE_MODULES). docs/unity-ci.md#webgl-play-through.

import { existsSync, mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";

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

/** Init script: a fake pointer lock that requestPointerLock grants and exitPointerLock releases, with the events. */
export const POINTER_LOCK_SHIM = `(() => {
  let locked = null;
  const change = () => document.dispatchEvent(new Event("pointerlockchange"));
  Object.defineProperty(Document.prototype, "pointerLockElement", { configurable: true, get: () => locked });
  Element.prototype.requestPointerLock = function () {
    locked = this;
    setTimeout(change, 0);
    return Promise.resolve();
  };
  Document.prototype.exitPointerLock = function () { if (locked) { locked = null; setTimeout(change, 0); } };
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
    const shot = async (name, file, verified, note = "") => {
      const buffer = await page.screenshot({ path: path.join(options.out, file) });
      const changed = shotsDiffer(previous, buffer);
      previous = buffer;
      const status = verified ? "verified" : "not verified";
      const screen = `screen ${changed ? "changed" : "unchanged"} since the last shot`;
      const extra = verified ? note : [note, screen].filter(Boolean).join("; ");
      steps.push({ name, file, status, note: extra });
      record(`${stamp()} [play] ${name}: ${file}, ${status}${extra ? ` (${extra})` : ""}`);
    };
    const lock = async () => {
      // The Player map's LockCursor (left button); the shim grants the lock. Right of the centre, where no panel has a
      // button (a click on the pause card could press Restart).
      await page.mouse.click(LOCK_POINT.x, LOCK_POINT.y);
      await sleep(500);
      const held = await page.evaluate(() => document.pointerLockElement !== null);
      record(`${stamp()} [play] pointer lock ${held ? "held" : "not held (movement may be ignored; not a failure)"}`);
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
    await shot("hud", "02-hud.png", true, "[Game] run: line seen");
    await press("i", "I");
    await shot("inventory", "03-inventory.png", false, "no console line for the inventory");
    await press("i", "I (close)");
    await lock();
    await press("Escape", "Esc");
    await shot("pause", "04-pause.png", false, "no console line for the pause screen");
    await press("Escape", "Esc (resume)");
    await lock();
    await page.keyboard.down("w");
    record(`${stamp()} [play] holding W for ${options.hold} s`);
    await sleep(options.hold * 1000);
    await page.keyboard.up("w");
    await sleep(500);
    await shot("moved", "05-moved.png", false, "no console line for movement");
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

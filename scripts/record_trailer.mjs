// Record the trailer of the HV Safety Trainer: about 45 s of one good run, in six captioned scenes, with music.
//
// What it does: opens the served game in headless Chromium (Playwright), plays one route by script (seed 42 by
// default: C08, C06, the E04 emergency, C11, C10, C02), captures it frame by frame (Chrome's screencast, each frame
// stamped with its arrival time) and marks each moment on the same clock. Then ffmpeg cuts the scenes listed in
// SCENES out of the recording (windows relative to the marks, walking at 2x, key moments at 1x), adds a caption and a
// short fade to each, lays the music under them and encodes an H.264/AAC MP4 under 1,850 KiB (below the repo's
// 2,000 KB large-file limit) plus a JPG poster.
//
// Test instrumentation only: the script rewrites the *served* copy of js/main.js (page.route) to expose the game
// objects as window.__t and to skip the pointer lock, which headless Chromium refuses. No file on disk changes.
//
// Needs:
//   - the game served:            uv run python main.py --port 8768
//   - playwright-core (npm), installed in a folder of your choice (not in the repo), e.g.
//       mkdir D:\tools\pw && cd D:\tools\pw && npm i playwright-core && npx playwright-core install chromium
//     then point PW_NODE_MODULES at its node_modules (or run the script from a folder that has it);
//   - Chromium: CHROME_PATH (default: Playwright's own download);
//   - a full ffmpeg (with libx264 and drawtext): FFMPEG, e.g. the one of the Python package imageio-ffmpeg:
//       uv run --no-project --with imageio-ffmpeg python -c "import imageio_ffmpeg; print(imageio_ffmpeg.get_ffmpeg_exe())"
//   - the caption font: TRAILER_FONT (default Arial Bold on Windows);
//   - the music, optional: TRAILER_MUSIC = an audio file under CC0 only (the project is proprietary). The trailer uses
//     "Tense Future Loop" by gmason (https://opengameart.org/content/tense-future-loop, CC0 1.0), credited in
//     docs/assets.md; the audio file is not in the repo. Without TRAILER_MUSIC the trailer has no sound.
//
// Run:
//   PW_NODE_MODULES=D:/tools/pw/node_modules FFMPEG=<path to ffmpeg> node scripts/record_trailer.mjs <port> <outDir> [seed]
//   TRAILER_MUSIC=<file> FFMPEG=<path> node scripts/record_trailer.mjs --encode-only <outDir>  # re-cut (frames/ + marks.json)
//
// Writes to <outDir>: frames/ (the recording, JPEG), marks.json (frame times and moments), trailer.mp4 and poster.jpg.
// Copy the last two to web/assets/trailer/.
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import { createRequire } from "node:module";
import path from "node:path";

const args = process.argv.slice(2);
const encodeOnly = args[0] === "--encode-only";
const [port, outArg, seed = "42"] = encodeOnly ? [null, args[1]] : args;
if (!outArg || (!encodeOnly && !port)) {
  console.error("usage: node scripts/record_trailer.mjs <port> <outDir> [seed] | --encode-only <outDir>");
  process.exit(2);
}
const OUT = path.resolve(outArg);
fs.mkdirSync(OUT, { recursive: true });
const FFMPEG = process.env.FFMPEG ?? "ffmpeg";
const MAX_KB = 1850; // KiB: under 1,950 KB in decimal units too, below the 2,000 KB large-file hook
const FONT = process.env.TRAILER_FONT ?? "C:/Windows/Fonts/arialbd.ttf";

const MUSIC = process.env.TRAILER_MUSIC ?? "";
const FADE_S = 0.3; // fade through black between scenes

/**
 * The trailer's clips, in order: the window [from, to] seconds after the `n`-th mark called `mark` (to = null: up to
 * the next mark), its playback speed and caption. A scene is one or more clips; `fadeIn`/`fadeOut` mark its ends.
 */
const SCENES = [
  { mark: "start", from: 0.5, to: null, speed: 1, caption: "HV Safety Trainer: version 1", bottom: true, fadeIn: true },
  { mark: "walk", from: 0, to: null, speed: 2, caption: "Follow the yellow route" },
  { mark: "equip", from: 0, to: 5.5, speed: 1, caption: "Equip the PPE and the tools", fadeOut: true },
  { mark: "thermal", from: 0, to: 8.1, speed: 1, caption: "Thermal camera: find the hot joint", fadeIn: true, fadeOut: true },
  { mark: "emergency", from: 0, to: null, speed: 2, caption: "Emergency! Go to the kiosk", fadeIn: true },
  { mark: "scada", from: 0, to: 4.7, speed: 1, caption: "SCADA: read the alarm", fadeOut: true },
  { mark: "fire", from: 0.2, to: 4.7, speed: 1, caption: "Fire: alarm, isolate, then CO2", fadeIn: true },
  { mark: "fire", from: 17.7, to: 24.2, speed: 1, caption: "Fire: alarm, isolate, then CO2", fadeOut: true },
  { mark: "report", from: 0, to: 6, speed: 1, caption: "Final report", fadeIn: true, fadeOut: true },
];

if (!fs.existsSync(FONT)) {
  console.error(`caption font not found: ${FONT} (set TRAILER_FONT to a .ttf file)`);
  process.exit(2);
}
if (MUSIC && !fs.existsSync(MUSIC)) {
  console.error(`music file not found: ${MUSIC} (TRAILER_MUSIC)`);
  process.exit(2);
}
if (!encodeOnly) await record();
encode();

// ---------------------------------------------------------------------------------------------------------------
async function loadPlaywright() {
  try {
    return await import("playwright-core");
  } catch {
    const dir = process.env.PW_NODE_MODULES;
    if (!dir) throw new Error("playwright-core not found: set PW_NODE_MODULES to a node_modules folder that has it");
    return createRequire(path.join(dir, "noop.js"))("playwright-core");
  }
}

async function record() {
  const { chromium } = await loadPlaywright();
  const browser = await chromium.launch({
    executablePath: process.env.CHROME_PATH || undefined,
    headless: true,
    args: ["--enable-gpu", "--use-angle=d3d11", "--ignore-gpu-blocklist"],
  });
  const context = await browser.newContext({
    viewport: { width: 1280, height: 720 },
  });
  // The local http.server has a short listen queue: the burst of module requests at load can be refused, so every
  // request goes through a fetch with retries.
  const fetchRetry = async (route) => {
    for (let i = 0; ; i++) {
      try {
        return await route.fetch();
      } catch (e) {
        if (i >= 8) throw e;
        await new Promise((r) => setTimeout(r, 150 * (i + 1)));
      }
    }
  };
  await context.route(`http://127.0.0.1:${port}/**`, async (route) => {
    if (route.request().url().split("?")[0].endsWith("/js/main.js")) return route.fallback();
    const res = await fetchRetry(route).catch(() => null);
    if (res) await route.fulfill({ response: res });
    else await route.abort();
  });
  await context.route("**/js/main.js", async (route) => {
    const res = await fetchRetry(route);
    const body = (await res.text()).replace(
      "  const clock = new THREE.Clock();",
      "  controls.lock = () => {}; // trailer recording: headless Chromium refuses the pointer lock\n" +
        "  window.__t = { game, controls, player, ui, hud, routeStations, kiosk, scadaScreen, layout, openScada: () => { controls.enabled = false; ui.scada(scadaModel(game), resume); } };\n" +
        "  const clock = new THREE.Clock();",
    );
    const headers = Object.fromEntries(Object.entries({ ...res.headers(), "content-type": "text/javascript" }).filter(([k]) => k.toLowerCase() !== "content-length"));
    await route.fulfill({ response: res, body, headers });
  });
  const p = await context.newPage();
  const t0 = Date.now();
  // Capture: Chrome's screencast sends each composited frame (the 3D view and the HTML overlays); each is stamped with
  // its arrival time, the clock of the marks (Playwright's video recorder drifts by seconds over a run, and the
  // screencast's own timestamps jitter by up to 0.7 s).
  const FRAMES = path.join(OUT, "frames");
  fs.rmSync(FRAMES, { recursive: true, force: true });
  fs.mkdirSync(FRAMES);
  const frames = [];
  const cdp = await context.newCDPSession(p);
  cdp.on("Page.screencastFrame", ({ data, sessionId }) => {
    const t = Date.now() / 1000;
    const file = `${String(frames.length).padStart(6, "0")}.jpg`;
    fs.writeFileSync(path.join(FRAMES, file), Buffer.from(data, "base64"));
    frames.push({ file, t });
    cdp.send("Page.screencastFrameAck", { sessionId }).catch(() => {});
  });
  const logs = [];
  p.on("console", (m) => { if (m.type() === "error") logs.push(`console: ${m.text()}`); });
  p.on("pageerror", (e) => logs.push(`pageerror: ${e.message}`));
  const marks = [];
  const mark = (name) => { marks.push({ name, t: Date.now() / 1000 }); console.log(`${((Date.now() - t0) / 1000).toFixed(1)} s  ${name}`); };
  const wait = (ms) => p.waitForTimeout(ms);
  const play = () => p.evaluate(() => { const t = window.__t; t.ui.hide(); t.controls.enabled = true; });
  const info = () => p.evaluate(() => {
    const t = window.__t; const g = t.game;
    return { ci: g.caseIndex, si: g.stepIndex, id: g.kase?.id, step: g.step, finished: g.finished, ui: t.ui.open, elev: g.elevation, dying: g.dying, emergency: Boolean(g.kase?.emergency) };
  });

  await p.goto(`http://127.0.0.1:${port}/?seed=${seed}&view=third`);
  await p.waitForFunction(() => window.__t && !document.getElementById("start").hidden, null, { timeout: 90000 });
  await p.evaluate(async () => {
    await window.__t.player.modelReady;
    // Walk along a list of points by holding W and steering the yaw (so the worker plays its walk animation).
    window.__walk = (points, { run = true, pitch = -0.18 } = {}) => new Promise((resolve) => {
      const c = window.__t.controls;
      let i = 0; let last = performance.now(); let stuckT = 0; let prev = { x: c.position.x, z: c.position.z };
      const startPitch = c.pitch;
      const tick = (now) => {
        const dt = Math.min(0.1, (now - last) / 1000); last = now;
        c.pitch += (pitch - c.pitch) * Math.min(1, dt * 3);
        const goal = points[i];
        const dx = goal.x - c.position.x; const dz = goal.z - c.position.z;
        if (Math.hypot(dx, dz) < 0.3) {
          i++;
          if (i >= points.length) { c.keys.delete("KeyW"); c.keys.delete("ShiftLeft"); resolve("ok"); return; }
          requestAnimationFrame(tick); return;
        }
        const want = Math.atan2(-dx, -dz);
        let diff = want - c.rig.rotation.y; diff = Math.atan2(Math.sin(diff), Math.cos(diff));
        c.rig.rotation.y += diff * Math.min(1, dt * 7);
        if (Math.abs(diff) < 1.2) c.keys.add("KeyW"); else c.keys.delete("KeyW");
        if (run && Math.hypot(dx, dz) > 1.2) c.keys.add("ShiftLeft"); else c.keys.delete("ShiftLeft");
        const moved = Math.hypot(c.position.x - prev.x, c.position.z - prev.z);
        prev = { x: c.position.x, z: c.position.z };
        stuckT = moved < 0.004 && Math.abs(diff) < 0.3 ? stuckT + dt : 0;
        if (stuckT > 1.0 || window.__t.game.dying || !c.enabled) { c.keys.delete("KeyW"); c.keys.delete("ShiftLeft"); resolve(`stopped at point ${i}`); return; }
        requestAnimationFrame(tick);
      };
      void startPitch;
      requestAnimationFrame(tick);
    });
    // Turn smoothly towards (x, z) and pitch towards height y.
    window.__aim = (x, z, y = 1.2, ms = 500) => new Promise((resolve) => {
      const c = window.__t.controls;
      const want = Math.atan2(-(x - c.position.x), -(z - c.position.z));
      const d = Math.max(Math.hypot(x - c.position.x, z - c.position.z), 0.3);
      const wantPitch = Math.max(-0.9, Math.min(0.9, Math.atan2(y - 1.6 - c.position.y, d)));
      const y0 = c.rig.rotation.y; const p0 = c.pitch;
      let diff = want - y0; diff = Math.atan2(Math.sin(diff), Math.cos(diff));
      const t0 = performance.now();
      const tick = (now) => {
        const f = Math.min(1, (now - t0) / ms); const s = f * f * (3 - 2 * f);
        c.rig.rotation.y = y0 + diff * s; c.pitch = p0 + (wantPitch - p0) * s;
        if (f < 1) requestAnimationFrame(tick); else resolve();
      };
      requestAnimationFrame(tick);
    });
  });

  /** Walk to (x, z), straight or via the station's approach, on a path that never enters a zone where it would be
   * penalised (live working zone, or vicinity zone without the PPE); if there is none, cut (teleport). */
  const goTo = async (x, z) => {
    const path = await p.evaluate(({ x, z }) => {
      const { game: g, controls: c } = window.__t;
      const clear = (pts) => {
        let from = { x: c.position.x, z: c.position.z };
        for (const to of pts) {
          const n = Math.ceil(Math.hypot(to.x - from.x, to.z - from.z) / 0.1);
          for (let k = 1; k <= n; k++) {
            if (g.verdictAt(from.x + ((to.x - from.x) * k) / n, from.z + ((to.z - from.z) * k) / n).startsWith("violation")) return false;
          }
          from = to;
        }
        return true;
      };
      const a = g.station?.approach;
      const options = [[{ x, z }], ...(a ? [[{ x: a.x, z: a.z }, { x, z }]] : [])];
      return options.find(clear) ?? null;
    }, { x, z });
    if (path) {
      const r = await p.evaluate((pts) => window.__walk(pts), path);
      if (r === "ok") return;
    }
    await p.evaluate(({ x, z }) => window.__t.controls.teleport(x, z), { x, z });
    await wait(200);
  };

  /** A free spot outside live working zones, within the step's reach of its target, nearest the approach side. */
  const spotFor = (step) => p.evaluate((step) => {
    const { game: g, controls: c } = window.__t;
    const st = g.station; const a = st.approach;
    const t = st.targets[step.target];
    if (!t) return { x: a.x, z: a.z, t: null };
    const lo = step.min_m ?? 0; const hi = step.max_m ?? 1.5;
    for (let r = Math.max(lo + 0.15, 0.45); r <= hi - 0.05; r += 0.1) {
      for (let k = 0; k < 72; k++) {
        const ang = Math.atan2(a.z - t.z, a.x - t.x) + (k % 2 ? 1 : -1) * Math.ceil(k / 2) * (Math.PI / 36);
        const x = t.x + r * Math.cos(ang); const z = t.z + r * Math.sin(ang);
        if (!c.isFree(x, z) || g.verdictAt(x, z).startsWith("violation") || !g.atStation(x, z)) continue;
        if (g.targetDistance(t, x, z) > hi || g.targetDistance(t, x, z) < lo || g.wrongSide(step, t, x, z, g.targetDistance(t, x, z))) continue;
        return { x, z, t };
      }
    }
    return { x: a.x, z: a.z, t };
  }, step);

  const inventory = async (ids) => {
    if (!ids.length) return;
    await p.keyboard.press("KeyI");
    await wait(700);
    for (const id of ids) { await p.click(`#inventory .item[data-id="${id}"]`); await wait(450); }
    await wait(500);
    await p.click("#inv-close");
    await wait(300);
    await play();
  };
  const missing = (ids) => p.evaluate((ids) => ids.filter((i) => !window.__t.game.equipped.has(i)), ids ?? []);
  const holdTool = async (ids) => {
    const slot = await p.evaluate((ids) => {
      const g = window.__t.game;
      const tool = (ids ?? []).find((id) => g.items[id]?.kind === "tool");
      return tool && g.held !== tool ? g.toolSlots.indexOf(tool) + 1 : 0;
    }, ids);
    if (slot > 0) { await p.keyboard.press(`Digit${slot}`); await wait(400); }
  };

  /** Play the current case to its summary. `moments` maps "stepIndex" or "q" to a mark name; `before` runs first. */
  const playCase = async ({ moments = {}, before } = {}) => {
    const s0 = await info();
    const ci = s0.ci;
    if (before) await before();
    let guard = 0;
    while (guard++ < 60) {
      const s = await info();
      if (s.finished || s.ci !== ci) return;
      if (s.dying) { await wait(500); continue; }
      if (s.ui === "summary") {
        await wait(600);
        mark("summary");
        await wait(3200);
        await p.click("#sum-continue");
        await wait(500);
        if (!(await info()).finished) await play(); // after the last station the report is open: keep it
        return;
      }
      if (s.ui === "question") {
        if (moments.q && !moments.qDone) { mark(moments.q); moments.qDone = true; }
        await wait(1800); // read the question
        await p.keyboard.press(`Digit${s.step.answer + 1}`);
        await wait(2000); // feedback
        await p.click("#q-continue");
        await wait(400);
        await play();
        continue;
      }
      if (s.ui) { await play(); continue; }
      const step = s.step;
      if (!step) { await wait(400); continue; }
      if (moments[s.si]) mark(moments[s.si]);
      if (step.type === "equip") {
        await inventory([...(await missing(step.items)), ...(await p.evaluate(() => window.__t.game.unsafeEquipped()))]);
        await p.evaluate(() => window.__t.game.checkEquip());
        await holdTool(step.items);
        await wait(600);
        continue;
      }
      if (step.type === "choose") {
        await p.keyboard.press("KeyE");
        await wait(400);
        if ((await info()).ui !== "question") await p.evaluate(() => { const { game: g, controls: c } = window.__t; g.interact(c.position.x, c.position.z); });
        await wait(300);
        continue;
      }
      // interact or use
      const spot = await spotFor(step);
      if (s.elev === 0) await goTo(spot.x, spot.z);
      if (spot.t) await p.evaluate(({ x, z, y }) => window.__aim(x, z, y), { x: spot.t.x, z: spot.t.z, y: spot.t.y ?? 1.2 });
      const need = await missing([...(step.requires ?? []), ...(step.tool ? [step.tool] : [])]);
      if (need.length) await inventory(need);
      await holdTool([...(step.requires ?? []), ...(step.tool ? [step.tool] : [])]);
      await wait(350);
      await p.keyboard.press(step.type === "use" ? "KeyX" : "KeyE");
      await wait(250);
      let a = await info();
      if (a.si === s.si && a.ci === s.ci && !a.ui) {
        // the ray missed the target: act on it directly (same game call as the key, with the target as the hit)
        await p.evaluate((use) => {
          const { game: g, controls: c } = window.__t; const st = g.step;
          const hit = { station: g.caseIndex, target: st.target, label: st.target, info: "" };
          if (use) g.useHeldTool(hit, c.position.x, c.position.z); else g.interactWith(hit, c.position.x, c.position.z);
        }, step.type === "use");
        await wait(250);
        a = await info();
        if (a.si === s.si && a.ci === s.ci && !a.ui) {
          await p.evaluate(() => { const { game: g, controls: c } = window.__t; g.interact(c.position.x, c.position.z); });
          a = await info();
          if (a.si === s.si && a.ci === s.ci && !a.ui) logs.push(`stuck at ${s.id} step ${s.si} (${step.target})`);
        }
      }
      await wait(step.climb_to_m > 0 ? 2200 : 1500); // let the clip and the effect play
    }
  };

  /** Walk from the current spot to the current station's approach along the route. */
  const walkToStation = async () => {
    const a = await p.evaluate(() => window.__t.game.station.approach);
    await goTo(a.x, a.z);
    await wait(300);
  };

  // ---- the run ----
  await cdp.send("Page.startScreencast", { format: "jpeg", quality: 85, maxWidth: 1280, maxHeight: 720, everyNthFrame: 1 });
  await wait(1500);
  mark("start");
  await p.evaluate(() => { const el = document.querySelector("#start .card"); if (el) el.scrollTop = 0; });
  await wait(3500);
  mark("walk");
  await p.click("#start-button");
  await wait(300);
  await play();
  await walkToStation(); // C08
  await playCase({ moments: { 0: "equip", 1: "prove" } });
  mark("walk");
  await walkToStation(); // C06
  await playCase({ moments: { q: "question", 1: "equip", 2: "thermal" } });
  // the emergency starts on Continue
  mark("emergency");
  await wait(1500);
  const kioskApproach = await p.evaluate(() => window.__t.game.station.approach);
  await goTo(kioskApproach.x, kioskApproach.z);
  await wait(300);
  mark("scada");
  await p.evaluate(() => window.__t.openScada());
  await wait(4500);
  await p.keyboard.press("Escape");
  mark("firstQuestion"); // the emergency's first step is a question
  await wait(400);
  await play();
  await playCase({ moments: { 1: "smoke" } });
  mark("walk");
  await walkToStation(); // C11
  await playCase({ moments: { 1: "fire" } });
  mark("walk");
  await walkToStation(); // C10
  await playCase({
    moments: { 1: "rescue" },
    before: async () => {
      // A short dramatic beat: grab the casualty while the supply is still on.
      const spot = await p.evaluate(() => {
        const { game: g, controls: c } = window.__t;
        const part = g.station.live.find((pt) => pt.victim);
        if (!part) return null;
        const cx = (part.box.min.x + part.box.max.x) / 2; const cz = (part.box.min.z + part.box.max.z) / 2;
        for (let r = 0.2; r < 1.2; r += 0.05) {
          for (let k = 0; k < 36; k++) {
            const ang = (k * Math.PI) / 18; const x = cx + r * Math.cos(ang); const z = cz + r * Math.sin(ang);
            if (c.isFree(x, z) && g.distanceTo(x, z, part) <= 0.6 && g.atStation(x, z) && !g.verdictAt(x, z).startsWith("violation")) return { x, z, cx, cz, target: part.target };
          }
        }
        return null;
      });
      if (!spot) return;
      await goTo(spot.x, spot.z);
      await p.evaluate(({ cx, cz }) => window.__aim(cx, cz, 1.0), spot);
      mark("touch");
      await wait(500);
      // E on the casualty (the same game call as the key, with the casualty as the aimed object: the ray from the
      // third-person camera may hit the panel first, and E then opens the station's question instead).
      await p.evaluate((target) => { const { game: g, controls: c } = window.__t; g.interactWith({ station: g.caseIndex, target, label: "casualty", info: "" }, c.position.x, c.position.z); }, spot.target);
      await p.waitForFunction(() => !window.__t.game.dying, null, { timeout: 15000 });
      await wait(1200);
      await play();
    },
  });
  mark("walk");
  await walkToStation(); // C02
  await playCase({ moments: { 0: "equip", q: "question", 2: "isolate", 7: "climb" } });
  await p.waitForSelector("#report:not([hidden])", { timeout: 15000 });
  await wait(500);
  mark("report");
  await wait(6000);
  mark("end");
  const result = await p.evaluate(() => ({ score: window.__t.game.score, lives: window.__t.game.lives }));
  await cdp.send("Page.stopScreencast");
  await context.close();
  await browser.close();
  fs.writeFileSync(path.join(OUT, "marks.json"), JSON.stringify({ seed, marks, frames, result, logs }, null, 1));
  console.log("result", JSON.stringify(result), "logs", logs.length ? logs.join("\n") : "none");
}

// ---------------------------------------------------------------------------------------------------------------
function ff(argv) {
  const r = spawnSync(FFMPEG, ["-hide_banner", "-loglevel", "error", "-y", ...argv], { encoding: "utf8" });
  if (r.status !== 0) throw new Error(`ffmpeg failed: ${r.stderr}`);
}

function escPath(p) {
  return p.replace(/\\/g, "/").replace(/:/g, "\\:");
}

function encode() {
  const { marks, frames } = JSON.parse(fs.readFileSync(path.join(OUT, "marks.json"), "utf8"));
  const FRAMES = path.join(OUT, "frames");
  const parts = SCENES.map((scene) => {
    const k = marks.findIndex((m) => m.name === scene.mark);
    if (k < 0) throw new Error(`no mark "${scene.mark}" in marks.json`);
    const start = marks[k].t + scene.from;
    const end = scene.to === null ? marks[k + 1].t : Math.min(marks[k].t + scene.to, marks.at(-1).t);
    return { ...scene, start, end, out: (end - start) / scene.speed };
  });
  const total = parts.reduce((sum, x) => sum + x.out, 0);
  console.log(`trailer length ${total.toFixed(1)} s from ${parts.length} clips`);
  const list = [];
  parts.forEach((part, i) => {
    const file = path.join(OUT, `part${String(i).padStart(2, "0")}.mp4`);
    const textFile = path.join(OUT, `caption${i}.txt`);
    fs.writeFileSync(textFile, part.caption);
    // Top centre, between the task panel and the status panel (the game's own messages use the bottom); the start
    // screen card covers the top, so its caption goes to the bottom.
    const y = part.bottom ? "h-54" : "16";
    const caption = part.caption
      ? `,drawtext=fontfile='${escPath(FONT)}':textfile='${escPath(textFile)}':fontsize=24:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=10:x=(w-text_w)/2:y=${y}`
      : "";
    const fades = [
      part.fadeIn ? `,fade=t=in:st=0:d=${FADE_S}` : "",
      part.fadeOut ? `,fade=t=out:st=${(part.out - FADE_S).toFixed(3)}:d=${FADE_S}` : "",
    ].join("");
    // The frames shown during the clip, each for its time on screen divided by the clip's speed.
    const at = frames.findLastIndex((f) => f.t <= part.start);
    const shown = frames.slice(Math.max(at, 0)).filter((f, k) => k === 0 || f.t < part.end);
    const lines = shown.map((f, k) => {
      const from = Math.max(f.t, part.start);
      const to = Math.min(shown[k + 1]?.t ?? part.end, part.end);
      return `file '${path.join(FRAMES, f.file).replace(/\\/g, "/")}'\nduration ${Math.max((to - from) / part.speed, 0.001).toFixed(4)}`;
    });
    lines.push(`file '${path.join(FRAMES, shown.at(-1).file).replace(/\\/g, "/")}'`); // the concat demuxer needs the last file twice
    const listFile = path.join(OUT, `part${String(i).padStart(2, "0")}.txt`);
    fs.writeFileSync(listFile, lines.join("\n"));
    ff([
      "-f", "concat", "-safe", "0", "-i", listFile,
      "-vf", `fps=24,scale=960:540:flags=lanczos:out_range=tv,format=yuv420p${caption}${fades}`,
      "-t", part.out.toFixed(3),
      "-an", "-c:v", "libx264", "-preset", "veryfast", "-crf", "12", "-pix_fmt", "yuv420p", file,
    ]);
    list.push(`file '${file.replace(/\\/g, "/")}'`);
  });
  fs.writeFileSync(path.join(OUT, "parts.txt"), list.join("\n"));
  const joined = path.join(OUT, "joined.mp4");
  ff(["-f", "concat", "-safe", "0", "-i", path.join(OUT, "parts.txt"), "-c", "copy", joined]);
  // Music: the start of the track, 1 s fade-in and 2 s fade-out, at a moderate level, AAC stereo.
  const AUDIO_KBPS = MUSIC ? 80 : 0;
  const duration = total;
  const audio = MUSIC
    ? ["-i", MUSIC, "-filter_complex", `[1:a]atrim=0:${duration.toFixed(3)},asetpts=PTS-STARTPTS,afade=t=in:d=1,afade=t=out:st=${(duration - 2).toFixed(3)}:d=2,volume=0.55,aformat=channel_layouts=stereo[a]`,
      "-map", "0:v", "-map", "[a]", "-c:a", "aac", "-b:a", `${AUDIO_KBPS}k`, "-shortest"]
    : ["-an"];
  // Two-pass video to a bitrate that keeps the file under MAX_KB (5 % margin for the container).
  const kbps = Math.floor(((MAX_KB * 8 * 1024) / 1000 / total) * 0.95) - AUDIO_KBPS;
  const target = path.join(OUT, "trailer.mp4");
  const video = ["-c:v", "libx264", "-preset", "slow", "-b:v", `${kbps}k`, "-pix_fmt", "yuv420p"];
  const passlog = path.join(OUT, "pass");
  ff(["-i", joined, "-an", ...video, "-pass", "1", "-passlogfile", passlog, "-f", "mp4", process.platform === "win32" ? "NUL" : "/dev/null"]);
  ff(["-i", joined, ...audio, ...video, "-pass", "2", "-passlogfile", passlog, "-movflags", "+faststart", target]);
  const kb = fs.statSync(target).size / 1024;
  console.log(`trailer.mp4 ${kb.toFixed(0)} KB, video ${kbps} kbit/s${MUSIC ? `, music ${AUDIO_KBPS} kbit/s` : ", no music"}`);
  if (kb > MAX_KB) throw new Error(`trailer.mp4 is ${kb.toFixed(0)} KB, over ${MAX_KB} KB`);
  // Poster: an uncaptioned frame of the recording, early in the thermal camera moment (heat image and viewfinder on
  // screen, no dialog), with the title on top.
  const thermal = marks.findIndex((m) => m.name === "thermal");
  const posterAt = thermal >= 0 ? marks[thermal].t + 0.3 * (marks[thermal + 1].t - marks[thermal].t) : marks[0].t + 1;
  const frame = frames.findLast((f) => f.t <= posterAt) ?? frames[0];
  const title = path.join(OUT, "poster.txt");
  fs.writeFileSync(title, "HV Safety Trainer: trailer");
  ff([
    "-i", path.join(FRAMES, frame.file), "-frames:v", "1", "-q:v", "4",
    "-vf", `scale=960:540:flags=lanczos,drawtext=fontfile='${escPath(FONT)}':textfile='${escPath(title)}':fontsize=30:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=12:x=(w-text_w)/2:y=16`,
    path.join(OUT, "poster.jpg"),
  ]);
  console.log(`poster.jpg ${(fs.statSync(path.join(OUT, "poster.jpg")).size / 1024).toFixed(0)} KB`);
}

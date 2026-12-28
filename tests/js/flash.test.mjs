// Electrocution flash schedule (web/js/flash.js, T-230): at most 3 flashes in any one-second window over the whole
// electrocution sequence (WCAG 2.3.1), and "Reduce flashing" is one steady fade.
import { test } from "node:test";
import assert from "node:assert/strict";
import { register } from "node:module";
import { BURN_ADVICE, DEATH_SECONDS } from "../../web/js/game.js";
import {
  flashOpacity, flashColour, chooseReduceFlash, boltShape, FLASH_SECONDS, FLASH_PERIOD_S, REDUCE_FLASH_STORAGE_KEY,
} from "../../web/js/flash.js";

const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
register(`data:text/javascript,${encodeURIComponent(`export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`)}`);
const THREE = await import("three");
const { Hud, HUD_ORDER, messageLayout } = await import("../../web/js/hud.js");
const { Lightning } = await import("../../web/js/scene.js");

const STEP = 0.001; // 1 ms samples
const THRESHOLD = 0.1; // a change of 10 % of full opacity counts (WCAG: 10 % relative luminance)

/** Times of the changes of at least THRESHOLD in `values` (sampled every STEP from 0), each opposite to the one
 * before (hysteresis on the last extreme). A flash is a pair of opposing changes. */
function transitions(values) {
  const times = [];
  let extreme = values[0];
  let direction = 0; // +1 rising, -1 falling, 0 none yet
  values.forEach((v, i) => {
    if (direction === 0 ? Math.abs(v - extreme) >= THRESHOLD : direction * (extreme - v) >= THRESHOLD) {
      direction = Math.sign(v - extreme);
      times.push(i * STEP);
      extreme = v;
    } else if (direction * (v - extreme) > 0) extreme = v; // further in the same direction
  });
  return times;
}

/** Most flashes (pairs of opposing changes) in any one-second window. */
function maxFlashesPerSecond(times) {
  let most = 0;
  for (let i = 0; i < times.length; i++) {
    const inWindow = times.filter((t) => t >= times[i] && t < times[i] + 1).length;
    most = Math.max(most, Math.ceil(inWindow / 2));
  }
  return most;
}

/** Opacity samples over the whole electrocution sequence, starting at rest (0) one sample before the flash. */
function sequence(options) {
  const values = [0];
  for (let t = 0; t <= DEATH_SECONDS + 0.2; t += STEP) values.push(flashOpacity(t, options));
  return values;
}

test("the strobe never exceeds 3 flashes in any second over the whole DEATH_SECONDS (WCAG 2.3.1)", () => {
  for (const seconds of [FLASH_SECONDS, 0.6, 1.2, DEATH_SECONDS]) {
    const times = transitions(sequence({ seconds }));
    assert.ok(times.length >= 2, `the strobe still flashes (${seconds} s)`);
    assert.ok(maxFlashesPerSecond(times) <= 3, `${seconds} s: ${maxFlashesPerSecond(times)} flashes in a second`);
  }
  assert.ok(1 / FLASH_PERIOD_S < 3, "the strobe period alone is under 3 Hz");
});

test("the strobe is capped at every frame rate (the HUD samples it once per frame)", () => {
  for (const fps of [30, 60, 90, 144]) {
    const values = [0];
    for (let t = 0; t <= DEATH_SECONDS; t += 1 / fps) values.push(flashOpacity(t));
    // Spread the frame samples onto the 1 ms grid the counter expects.
    const grid = [];
    values.forEach((v, i) => { const until = Math.round((i * 1000) / fps); while (grid.length <= until) grid.push(v); });
    const times = transitions(grid);
    assert.ok(times.length >= 4, `${fps} fps: the strobe flashes (at least 2 pulses seen)`);
    assert.ok(maxFlashesPerSecond(times) <= 3, `${fps} fps`);
  }
});

test("Reduce flashing is one steady fade: one rise, one fall, never brighter than its peak", () => {
  const values = sequence({ reduced: true });
  const times = transitions(values);
  assert.equal(times.length, 2, "one rise and one fall");
  const peak = values.indexOf(Math.max(...values));
  for (let i = 1; i < values.length; i++) {
    if (i <= peak) assert.ok(values[i] >= values[i - 1] - 1e-12, "rising until the peak");
    else assert.ok(values[i] <= values[i - 1] + 1e-12, "then falling only");
  }
  assert.ok(Math.max(...values) < 0.6);
});

test("the flash is off before it starts and after FLASH_SECONDS", () => {
  for (const reduced of [false, true]) {
    assert.equal(flashOpacity(-0.01, { reduced }), 0);
    assert.equal(flashOpacity(FLASH_SECONDS, { reduced }), 0);
    assert.equal(flashOpacity(DEATH_SECONDS, { reduced }), 0);
    assert.equal(flashOpacity(Number.NaN, { reduced }), 0);
  }
  assert.equal(flashOpacity(0), 1, "the strobe starts bright");
});

test("the setting is off by default and persists as on/off; the reduced fade is red", () => {
  assert.equal(REDUCE_FLASH_STORAGE_KEY, "hv-reduce-flashing");
  assert.equal(chooseReduceFlash(null), false);
  assert.equal(chooseReduceFlash("off"), false);
  assert.equal(chooseReduceFlash("on"), true);
  // Nothing stored: prefers-reduced-motion decides; a stored choice always wins.
  assert.equal(chooseReduceFlash(null, true), true);
  assert.equal(chooseReduceFlash("garbage", true), true);
  assert.equal(chooseReduceFlash("off", true), false);
  assert.equal(chooseReduceFlash("on", false), true);
  assert.equal(flashColour(true), "rgba(179, 71, 0, 1)", "the palette's fill-danger (dark vermillion)");
  assert.notEqual(flashColour(false), flashColour(true));
});

test("the counter catches version 1's random per-frame flicker (it would fail the limit)", () => {
  let state = 42; // deterministic stand-in for Math.random()
  const random = () => ((state = (state * 1103515245 + 12345) % 2147483648) / 2147483648);
  const grid = [0];
  let frame = 1;
  for (let ms = 0; ms < 800; ms++) {
    if (ms % 16 === 0) frame = random() > 0.4 ? 1 : 0.15; // v1 at 60 fps: base * (random > 0.4 ? 1 : 0.15)
    grid.push(Math.min(1, (800 - ms) / 300) * frame);
  }
  assert.ok(maxFlashesPerSecond(transitions(grid)) > 3);
});

/** A canvas whose 2D context accepts every call (Node has no canvas). */
function stubDocument() {
  const g = new Proxy({}, { get: (_, name) => (name === "measureText" ? () => ({ width: 0 }) : () => {}), set: () => true });
  globalThis.document = { createElement: () => ({ width: 0, height: 0, getContext: () => g }) };
}

/** Run a Hud's flash: `electrocuted` then `alarm` in the same tick (as game.js emits them), then frames of `dt`.
 * Returns the flash opacity every 1 ms (0 once the flash panel is hidden). */
function hudFlash(reduced, dt = 0.001) {
  stubDocument();
  const hud = new Hud(new THREE.PerspectiveCamera(70, 16 / 9, 0.05, 80));
  hud.reduceFlash = reduced;
  hud.electrocuted();
  hud.alarm(); // must not replace the electrocution flash
  const values = [0];
  for (let t = 0; t <= DEATH_SECONDS; t += dt) {
    hud.update(dt);
    values.push(hud.flash.mesh.visible ? hud.flash.mesh.material.opacity : 0);
  }
  delete globalThis.document;
  return values;
}

test("Hud: the alarm emitted with an electrocution leaves its flash schedule alone; the two modes differ", () => {
  const strobe = hudFlash(false);
  const reduced = hudFlash(true);
  const strobeTimes = transitions(strobe);
  assert.ok(strobeTimes.length >= 4, "the strobe pulses (the alarm did not replace it with one fade)");
  assert.ok(maxFlashesPerSecond(strobeTimes) <= 3);
  assert.equal(transitions(reduced).length, 2, "Reduce flashing: one rise and one fall");
  assert.ok(Math.max(...reduced) < 0.6, "the reduced fade keeps its own peak");
  // Same as the pure schedule, sample by sample (the HUD adds dt before it reads the opacity).
  for (const [i, v] of strobe.entries()) if (i > 0 && i < 790) assert.ok(Math.abs(v - flashOpacity(i * 0.001)) < 1e-6, `strobe at ${i} ms`);
  assert.notDeepEqual(strobe.slice(0, 800), reduced.slice(0, 800));
});

test("Hud: every layer has its own draw order, the flash and the fade under the panels, the message on top (T-387)", () => {
  // All layers are at the same distance: a shared order would be decided by rounding, anew in each frame of the shake.
  stubDocument();
  const camera = new THREE.PerspectiveCamera(70, 16 / 9, 0.05, 80);
  const hud = new Hud(camera);
  delete globalThis.document;
  const orders = camera.children.map((mesh) => mesh.renderOrder);
  assert.equal(orders.length, Object.keys(HUD_ORDER).length);
  assert.equal(new Set(orders).size, orders.length, `orders ${orders}`);
  const panels = [hud.cross, hud.legend, hud.status, hud.viewfinder, hud.prompt, hud.message].map((p) => p.mesh.renderOrder);
  assert.ok(hud.flash.mesh.renderOrder < Math.min(...panels));
  assert.ok(hud.fader.mesh.renderOrder < Math.min(...panels));
  assert.equal(hud.message.mesh.renderOrder, Math.max(...orders));
  assert.ok(Math.min(...orders) > 900, "the guide markers (guide.js, 900) lie under the HUD");
});

test("Hud: a message is never wider than the view and grows with its lines, also at 360 x 640 (T-389)", () => {
  assert.deepEqual(messageLayout(16 / 9), { width: 1400, font: 36, line: 44, pad: 32 }); // wide views as before
  const lines = [];
  const g = new Proxy({ font: "" }, {
    get: (t, k) => {
      if (k === "measureText") return (s) => ({ width: s.length * Number.parseInt(t.font.match(/(\d+)px/)[1], 10) * 0.62 });
      if (k === "fillText") return (s, x, y) => lines.push({ s, x, y, size: Number.parseInt(t.font.match(/(\d+)px/)[1], 10) });
      return k in t ? t[k] : () => {};
    },
    set: (t, k, v) => ((t[k] = v), true),
  });
  globalThis.document = { createElement: () => ({ width: 0, height: 0, getContext: () => g }) };
  const camera = new THREE.PerspectiveCamera(70, 16 / 9, 0.05, 80);
  const hud = new Hud(camera);
  delete globalThis.document;
  const text = `You restart at this station. ${BURN_ADVICE} Press E to answer the question at this station.`;
  hud.say(text, "info", 9);
  for (const [w, h] of [[1280, 720], [600, 720], [360, 640], [320, 480]]) {
    camera.aspect = w / h;
    lines.length = 0;
    hud.layout(); // as main.js on a resize: the shown message is wrapped again
    const { canvas, mesh } = hud.message;
    assert.equal(lines.map((l) => l.s).join(" "), text, "every word is drawn");
    for (const l of lines) {
      assert.ok(l.x + l.s.length * l.size * 0.62 <= canvas.width && l.y + l.size * 0.3 <= canvas.height, `${w}x${h}: "${l.s}" inside the panel`);
    }
    const viewHeight = 2 * 0.5 * Math.tan(THREE.MathUtils.degToRad(35));
    assert.ok(mesh.scale.x <= viewHeight * camera.aspect, `${w}x${h}: the panel fits the view`);
    const typePx = (lines[0].size / canvas.height) * (mesh.scale.y / viewHeight) * h;
    assert.ok(typePx >= 11.5, `${w}x${h}: type of ${typePx.toFixed(1)} px`);
    assert.ok(mesh.scale.y / viewHeight < 0.4, `${w}x${h}: not over the middle of the view`);
  }
});

test("Hud: an alarm on its own (vicinity zone without PPE) is still one vermillion fade", () => {
  stubDocument();
  const hud = new Hud(new THREE.PerspectiveCamera(70, 16 / 9, 0.05, 80));
  hud.alarm();
  assert.equal(hud.flicker, false);
  assert.ok(hud.flash.mesh.visible);
  delete globalThis.document;
});

test("lightning bolts change shape at most 3 times a second, never with Reduce flashing, and fade with the flash", () => {
  for (const reduced of [false, true]) {
    for (const seconds of [0.6, DEATH_SECONDS]) {
      const bolt = new Lightning({ add() {} });
      bolt.strike({ x: 0, y: 2, z: 0 }, { x: 1, y: 1, z: 0 }, seconds, { reduced });
      const changes = [];
      let last = 0;
      for (let ms = 1; ms <= seconds * 1000; ms++) {
        bolt.update(0.001);
        if (bolt.shapes !== last) { changes.push(ms / 1000); last = bolt.shapes; }
        if (bolt.time > 0) assert.ok(Math.abs(bolt.light.intensity - 70 * flashOpacity(seconds - bolt.time, { reduced, seconds })) < 1e-9);
      }
      if (reduced) assert.equal(changes.length, 1, "one shape for the whole strike");
      for (const t of changes) assert.ok(changes.filter((u) => u >= t && u < t + 1).length <= 3, `${seconds} s strike`);
    }
  }
  assert.equal(boltShape(0.39), 0);
  assert.equal(boltShape(0.41), 1);
  assert.equal(boltShape(2.5, { reduced: true }), 0);
});

test("tests/parity/flash.json (Unity's FlashSchedule fixture) is up to date with flash.js", async () => {
  const { readFileSync } = await import("node:fs");
  const { flashFixture, FIXTURE } = await import("../../scripts/flash_fixture.mjs");
  const current = readFileSync(FIXTURE, "utf8").replace(/\r\n/g, "\n");
  assert.equal(current, flashFixture(), "stale: run node scripts/flash_fixture.mjs");
});

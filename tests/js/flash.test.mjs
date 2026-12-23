// Electrocution flash schedule (web/js/flash.js, T-230): at most 3 flashes in any one-second window over the whole
// electrocution sequence (WCAG 2.3.1), and "Reduce flashing" is one steady fade.
import { test } from "node:test";
import assert from "node:assert/strict";
import { DEATH_SECONDS } from "../../web/js/game.js";
import {
  flashOpacity, flashColour, chooseReduceFlash, FLASH_SECONDS, FLASH_PERIOD_S, REDUCE_FLASH_STORAGE_KEY,
} from "../../web/js/flash.js";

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
    assert.ok(maxFlashesPerSecond(transitions(grid)) <= 3, `${fps} fps`);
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

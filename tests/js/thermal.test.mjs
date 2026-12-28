// Node tests for the C12 live viewfinder of web/js/thermal.js and the pool values it reads.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { viewfinderLabels, viewfinderViewFor, viewfinderSpotRadius, VIEWFINDER_ASPECT, VIEWFINDER_CROP } from "../../web/js/thermal.js";

const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));

/** C#'s StringComparer.Ordinal: UTF-16 code units, as JS's < and > compare strings. */
const ordinal = (a, b) => (a < b ? -1 : a > b ? 1 : 0);

test("every pool thermal label sorts the same with localeCompare and ordinally (T-354)", () => {
  // thermal.js orders the viewfinder's readout row with localeCompare, Thermal.cs with StringComparer.Ordinal; they
  // agree only for labels such as L1-L3. A new label that sorts differently would make the twins drift.
  const labels = [...new Set(pool.cases.flatMap((c) => c.thermal?.phases ?? []).map((p) => p.label))];
  assert.ok(labels.length >= 3, "the pool has thermal phase labels");
  for (const a of labels) {
    for (const b of labels) {
      assert.equal(Math.sign(a.localeCompare(b)), ordinal(a, b), `"${a}" vs "${b}" sorts differently in JS and C#`);
    }
  }
  const spots = labels.map((label, i) => ({ label, c: 30 + i, u: 0.5, v: 0.5, r: 0.05 }));
  const { readouts } = viewfinderLabels(spots, 400, 360, (text) => text.length);
  assert.deepEqual(readouts.map((r) => r.label), [...labels].sort(ordinal));
});

test("the label guard catches a label that sorts differently", () => {
  // Lower case sorts before upper case in the locale order and after it ordinally.
  assert.notEqual(Math.sign("a".localeCompare("B")), ordinal("a", "B"));
});

test("viewfinderViewFor sets the colour scale and the hint as main.js did (T-357)", () => {
  const spots = [{ label: "L1", c: 29, u: 0.4, v: 0.5, r: 0.05 }, { label: "L2", c: 95, u: 0.5, v: 0.5, r: 0.05 }];
  const view = viewfinderViewFor(spots, 20, false);
  assert.deepEqual(view, {
    ambientC: 20, minC: 20, maxC: 100, aspect: VIEWFINDER_ASPECT, spots, saved: false, hint: "Compare the phases. X saves the reading.",
  });
  assert.equal(viewfinderViewFor(spots, 20, true).hint, "Reading stored with ambient and load.");
  const empty = viewfinderViewFor([], 24.5, false);
  assert.deepEqual([empty.minC, empty.maxC, empty.hint], [20, 50, "Point the camera at the equipment."]); // ambient + 20 + 5, up to ten
  assert.deepEqual([viewfinderViewFor([], -5, false).minC, viewfinderViewFor([], -5, false).maxC], [-10, 20]);
  assert.equal(viewfinderViewFor([{ label: "L1", c: 45, u: 0.5, v: 0.5, r: 0.05 }], 20, false).maxC, 50);
  assert.equal(VIEWFINDER_ASPECT, (480 * 0.84) / 360);
  assert.equal(VIEWFINDER_CROP, 0.6);
});

test("viewfinderSpotRadius is 0.18 / distance clamped to [0.015, 0.1] (T-357)", () => {
  assert.equal(viewfinderSpotRadius(0), 0.1);
  assert.equal(viewfinderSpotRadius(1), 0.1);
  const near = (a, b) => assert.ok(Math.abs(a - b) < 1e-12, `${a} vs ${b}`);
  near(viewfinderSpotRadius(1.8), 0.1);
  near(viewfinderSpotRadius(6), 0.03);
  near(viewfinderSpotRadius(12), 0.015);
  assert.equal(viewfinderSpotRadius(100), 0.015);
});

test("main.js composes the viewfinder only through thermal.js (T-357)", () => {
  const main = readFileSync(new URL("../../web/js/main.js", import.meta.url), "utf8");
  assert.match(main, /viewfinderViewFor\(/);
  assert.match(main, /viewfinderSpotRadius\(/);
  assert.doesNotMatch(main, /Reading stored with ambient and load|0\.18 \/ distance|Math\.ceil\(\(hottest/);
});

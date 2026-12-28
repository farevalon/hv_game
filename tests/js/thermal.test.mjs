// Node tests for the C12 live viewfinder of web/js/thermal.js and the pool values it reads.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { viewfinderLabels } from "../../web/js/thermal.js";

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

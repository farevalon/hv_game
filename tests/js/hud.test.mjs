// Pure text of the in-scene HUD (web/js/hud.js), the legend VR keeps when the HTML task panel is not available.
import { test } from "node:test";
import assert from "node:assert/strict";
import { register } from "node:module";

const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
register(`data:text/javascript,${encodeURIComponent(`export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`)}`);
const { handLines } = await import("../../web/js/hud.js");

test("the IN HAND line of the in-scene HUD names Q: next tool (T-205, T-248); an empty hand offers Q too (it takes slot 1)", () => {
  assert.deepEqual(handLines({ id: "hv_detector", label: "HV voltage detector", slot: 2 }), [
    "IN HAND 2 · Q: next tool",
    "HV voltage detector",
  ]);
  assert.deepEqual(handLines(null), ["", "HAND EMPTY (1-9 / wheel / Q)"]);
  const [, long] = handLines({ id: "x", label: "A tool with a very long name indeed, too long", slot: 9 });
  assert.equal(long.length, 28);
  assert.ok(long.endsWith("…"));
});

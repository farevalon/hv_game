// The yellow route line of scene.js: every strip and its walkway must join the two points it is drawn between.
import { test } from "node:test";
import assert from "node:assert/strict";
import { register } from "node:module";

const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
register(`data:text/javascript,${encodeURIComponent(`export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`)}`);
const ctx = new Proxy({}, { get: (t, k) => (k === "measureText" ? () => ({ width: 10 }) : () => {}), set: () => true });
globalThis.document ??= { createElement: () => ({ getContext: () => ctx, width: 0, height: 0, style: {} }), addEventListener: () => {} };
globalThis.window ??= { addEventListener: () => {} };
const THREE = await import(three);
const { buildRoute } = await import("../../web/js/scene.js");

test("route strips join their points in every direction (T-373)", () => {
  for (let degrees = 0; degrees < 360; degrees += 15) {
    const angle = degrees * Math.PI / 180;
    const a = { x: 1, z: 2 }, b = { x: 1 + 5 * Math.sin(angle), z: 2 + 5 * Math.cos(angle) };
    const scene = new THREE.Scene();
    buildRoute(scene, [a, b]);
    assert.equal(scene.children.length, 2, "a line and its walkway");
    for (const mesh of scene.children) {
      mesh.updateMatrixWorld(true);
      const half = mesh.geometry.parameters.height / 2;
      const ends = [half, -half].map((y) => new THREE.Vector3(0, y, 0).applyMatrix4(mesh.matrixWorld));
      const extra = half - 2.5; // the walkway is longer than the line at both ends
      for (const p of [a, b]) {
        const gap = Math.min(...ends.map((e) => Math.hypot(e.x - p.x, e.z - p.z)));
        assert.ok(Math.abs(gap - extra) < 1e-6, `${degrees} degrees: an end is ${gap.toFixed(2)} m from its point`);
      }
      assert.ok(new THREE.Vector3(0, 0, 1).transformDirection(mesh.matrixWorld).y > 0.999, "it faces up");
    }
  }
});

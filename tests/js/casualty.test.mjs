// The C10 casualty drawn with the real CC0 worker model (web/assets/models/Worker.glb), parsed in Node with the
// vendored GLTFLoader: the bones' world positions are checked for the grip on the busbar and the recovery position.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { register } from "node:module";

const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
register(`data:text/javascript,${encodeURIComponent(`export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`)}`);
const ctx = new Proxy({}, { get: (t, k) => (k === "measureText" ? () => ({ width: 10 }) : () => {}), set: () => true });
globalThis.document ??= { createElement: () => ({ getContext: () => ctx, width: 0, height: 0, style: {} }), addEventListener: () => {} };
globalThis.window ??= { addEventListener: () => {} };
const THREE = await import(three);
const { GLTFLoader } = await import("../../web/vendor/three/addons/loaders/GLTFLoader.js");
const { clone } = await import("../../web/vendor/three/addons/utils/SkeletonUtils.js");
const { buildStation, CASUALTY_POSES } = await import("../../web/js/stations.js");

/** The C10 station with the worker model attached as in the browser (a SkeletonUtils clone, posed by the builder). */
async function casualtyStation() {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const s = buildStation(pool.cases.find((k) => k.id === "C10"), pool.layout.slots[0]);
  const buf = readFileSync(new URL("../../web/assets/models/Worker.glb", import.meta.url));
  const gltf = await new Promise((ok, fail) => new GLTFLoader().parse(buf.buffer.slice(buf.byteOffset, buf.byteOffset + buf.byteLength), "", ok, fail));
  const scene = clone(gltf.scene);
  s.group.updateMatrixWorld(true);
  assert.equal(s.casualty.figure.attach(scene), true);
  /** Station-local position of a bone ("Wrist.R" etc.; three.js drops the dot). */
  const at = (name) => {
    s.group.updateMatrixWorld(true);
    return s.group.worldToLocal(scene.getObjectByName(name.replace(/\./g, "")).getWorldPosition(new THREE.Vector3()));
  };
  /** Station-local vertices of the skinned meshes whose name matches `re`. */
  const vertices = (re) => {
    s.group.updateMatrixWorld(true);
    const out = [];
    scene.traverse((o) => {
      if (!o.isSkinnedMesh || !re.test(o.name)) return;
      for (let i = 0; i < o.geometry.attributes.position.count; i++) out.push(s.group.worldToLocal(o.getVertexPosition(i, new THREE.Vector3()).applyMatrix4(o.matrixWorld)));
    });
    return out;
  };
  return { s, at, vertices, pose: (name) => s.casualty.figure.apply(CASUALTY_POSES[name]) };
}

const degrees = (a, b) => THREE.MathUtils.radToDeg(a.angleTo(b));

test("C10 casualty model: the right fist closes on the lowest busbar, the left is clenched, sparks at the contact", async () => {
  const { s, at, vertices } = await casualtyStation();
  const bar = s.live.filter((p) => !p.victim).map((p) => {
    p.mesh.updateMatrixWorld(true);
    return new THREE.Box3().setFromObject(p.mesh).applyMatrix4(s.group.matrixWorld.clone().invert());
  }).sort((a, b) => a.min.y - b.min.y)[0];
  assert.ok(Math.abs(bar.min.y - 1.45) < 1e-6 && Math.abs(bar.max.z + 0.08) < 1e-6, "the lowest busbar is the one the pose grips");
  for (const tip of ["Index4.R", "Middle4.R"]) {
    const d = bar.distanceToPoint(at(tip));
    assert.ok(d <= 0.03, `${tip} ends ${d.toFixed(3)} m from the busbar`);
  }
  // Fingers hooked over the top: the tips are behind the bar's front face, the knuckles above the bar.
  assert.ok(at("Middle4.R").z < -0.1 && at("Middle2.R").y > bar.max.y, "fingers wrap over the top of the bar");
  // Both hands closed: each fingertip much nearer its wrist than in the open hand (about 0.2 m).
  for (const side of ["R", "L"]) {
    for (const f of ["Index", "Middle", "Ring"]) assert.ok(at(`${f}4.${side}`).distanceTo(at(`Wrist.${side}`)) < 0.15, `${f} ${side} curled`);
  }
  // The sparks start where the palm meets the bar, and the feet stand on the floor.
  const spark = s.casualty.sparks.position;
  assert.ok(bar.distanceToPoint(spark) < 0.01 && Math.min(spark.distanceTo(at("Index2.R")), spark.distanceTo(at("Middle2.R"))) < 0.08, "sparks at the hand's contact");
  const lowest = Math.min(...vertices(/Feet/).map((v) => v.y));
  assert.ok(Math.abs(lowest) < 0.01, `soles at ${lowest.toFixed(3)} m`);
});

test("C10 casualty model: the recovery position is the textbook one", async () => {
  const { at, vertices, pose } = await casualtyStation();
  pose("recovery");
  const torso = at("Neck").sub(at("Hips"));
  const thighUp = at("LowerLeg.R").sub(at("UpperLeg.R"));
  const shinUp = at("Foot.R").sub(at("LowerLeg.R"));
  const thighDown = at("LowerLeg.L").sub(at("UpperLeg.L"));
  const shinDown = at("Foot.L").sub(at("LowerLeg.L"));
  assert.ok(Math.abs(torso.y) / torso.length() < 0.1, "the torso lies flat");
  // On the side: the line through the shoulders (and the hips) is vertical, the right (upper) side on top.
  const shoulders = at("UpperArm.R").sub(at("UpperArm.L")).normalize();
  const hips = at("UpperLeg.R").sub(at("UpperLeg.L")).normalize();
  assert.ok(shoulders.y > 0.95 && hips.y > 0.95, `side axis ${shoulders.y.toFixed(2)} ${hips.y.toFixed(2)}`);
  assert.ok(Math.abs(degrees(thighUp, torso) - 90) < 15, `upper hip ${degrees(thighUp, torso).toFixed(0)} degrees`);
  assert.ok(Math.abs(degrees(thighUp, shinUp) - 90) < 15, `upper knee ${degrees(thighUp, shinUp).toFixed(0)} degrees`);
  assert.ok(degrees(thighDown, shinDown) < 15 && degrees(thighDown, torso) > 160, "the lower leg is straight, in line with the body");
  // The upper knee rests on the floor in front of the body; the face turns the same way.
  assert.ok(at("LowerLeg.R").y < 0.15 && at("LowerLeg.R").x < at("UpperLeg.R").x - 0.25, "upper knee on the floor in front");
  const eyes = vertices(/Head_4/);
  assert.ok(eyes.every((v) => v.x < at("Head").x), "the face looks forward, the same way as the knee");
  // The upper hand under the cheek: within 10 cm of the head (its skin).
  const skin = vertices(/Head_2/);
  for (const bone of ["Wrist.R", "Middle2.R"]) {
    const d = Math.min(...skin.map((v) => v.distanceTo(at(bone))));
    assert.ok(d < 0.1, `${bone} is ${d.toFixed(3)} m from the head`);
  }
  // Lying on the floor, not in it or above it.
  const all = vertices(/./);
  const lowest = Math.min(...all.map((v) => v.y));
  assert.ok(Math.abs(lowest) < 0.01, `lowest point at ${lowest.toFixed(3)} m`);
});

test("the dry wooden broom has its own mesh in hand and a first-person pose", async () => {
  const { Player } = await import("../../web/js/player.js");
  const player = new Player(new THREE.Object3D(), new THREE.Scene());
  const broom = player.makeTool(new THREE.Object3D(), "wooden_broom");
  const size = new THREE.Box3().setFromObject(broom).getSize(new THREE.Vector3());
  assert.ok(size.length() > 1.2 && size.x > 0.25, "a long handle and a wide head, not the plain case of an unknown tool");
  const bounds = new THREE.Box3().setFromObject(broom);
  assert.ok(bounds.max.y < 0.1 && bounds.min.y < -0.5, "held forward and down: the head stays low, clear of an open cabinet's busbars");
  player.attachViewModel(new THREE.PerspectiveCamera());
  player.look = { tool: "wooden_broom" };
  player.updateViewModel();
  assert.equal(player.viewTools.wooden_broom.visible, true);
  assert.deepEqual(player.viewTools.wooden_broom.position.toArray(), player.viewTools.fuse_tongs.position.toArray()); // held like the tongs
});

// Scene: renderer, lights, ground, the always-live background installation and the route line.
import * as THREE from "three";

export const MAT = {
  ground: new THREE.MeshLambertMaterial({ color: 0x8a8577 }),
  path: new THREE.MeshLambertMaterial({ color: 0xb9b4a6 }),
  route: new THREE.MeshBasicMaterial({ color: 0xffd400 }),
  steel: new THREE.MeshLambertMaterial({ color: 0x8d949c }),
  galvanised: new THREE.MeshLambertMaterial({ color: 0xa9b0b6 }),
  cabinet: new THREE.MeshLambertMaterial({ color: 0xd3d6da }),
  cabinetDark: new THREE.MeshLambertMaterial({ color: 0x2b2f33 }),
  live: new THREE.MeshLambertMaterial({ color: 0xc57b3c, emissive: 0x3a1400 }),
  earthed: new THREE.MeshLambertMaterial({ color: 0x3aa655, emissive: 0x0b2a12 }),
  insulator: new THREE.MeshLambertMaterial({ color: 0x7a4a2a }),
  transformer: new THREE.MeshLambertMaterial({ color: 0x6f7f73 }),
  yellow: new THREE.MeshLambertMaterial({ color: 0xf2c200 }),
  red: new THREE.MeshLambertMaterial({ color: 0xc62828 }),
  cover: new THREE.MeshLambertMaterial({ color: 0xff8f00, transparent: true, opacity: 0.8 }),
  skin: new THREE.MeshLambertMaterial({ color: 0xd9a07a }),
  workwear: new THREE.MeshLambertMaterial({ color: 0x1f4e8c }),
  marker: new THREE.MeshBasicMaterial({ color: 0x00e5ff, transparent: true, opacity: 0.85 }),
};

/** A box whose `y` is its bottom, so heights read like real dimensions. */
export function box(w, h, d, mat, x = 0, y = 0, z = 0) {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  mesh.position.set(x, y + h / 2, z);
  return mesh;
}

/** A vertical cylinder whose `y` is its bottom. */
export function cylinder(r, h, mat, x = 0, y = 0, z = 0) {
  const mesh = new THREE.Mesh(new THREE.CylinderGeometry(r, r, h, 12), mat);
  mesh.position.set(x, y + h / 2, z);
  return mesh;
}

/** Canvas-texture sign. kind: "hv" (ISO 7010 W012-style triangle) or "text". */
export function sign(text, w = 0.4, h = 0.4, kind = "hv") {
  const canvas = document.createElement("canvas");
  canvas.width = 256;
  canvas.height = Math.round((256 * h) / w);
  const g = canvas.getContext("2d");
  g.fillStyle = kind === "hv" ? "#ffffff" : "#1d3557";
  g.fillRect(0, 0, canvas.width, canvas.height);
  if (kind === "hv") {
    const cx = 128, top = 18, size = 150;
    g.beginPath();
    g.moveTo(cx, top);
    g.lineTo(cx + size / 1.6, top + size);
    g.lineTo(cx - size / 1.6, top + size);
    g.closePath();
    g.fillStyle = "#f9c80e";
    g.fill();
    g.lineWidth = 12;
    g.strokeStyle = "#000";
    g.stroke();
    g.beginPath(); // lightning flash
    g.moveTo(cx + 8, top + 45); g.lineTo(cx - 22, top + 105); g.lineTo(cx + 2, top + 100);
    g.lineTo(cx - 12, top + 145); g.lineTo(cx + 26, top + 85); g.lineTo(cx + 2, top + 90); g.closePath();
    g.fillStyle = "#000";
    g.fill();
  }
  g.fillStyle = kind === "hv" ? "#000" : "#fff";
  g.font = "bold 26px sans-serif";
  g.textAlign = "center";
  const lines = text.split("\n");
  const y0 = kind === "hv" ? 200 : canvas.height / 2 - (lines.length - 1) * 16 + 8;
  lines.forEach((line, i) => g.fillText(line, 128, y0 + i * 32));
  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  return new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ map: tex }));
}

export function createRenderer(container) {
  const renderer = new THREE.WebGLRenderer({ antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
  renderer.setSize(window.innerWidth, window.innerHeight);
  container.appendChild(renderer.domElement);
  return renderer;
}

export function createScene() {
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0xbfd4e6);
  scene.fog = new THREE.Fog(0xbfd4e6, 14, 32); // only a partial view of the installation is visible
  scene.add(new THREE.HemisphereLight(0xffffff, 0x6b6250, 1.6));
  const sun = new THREE.DirectionalLight(0xffffff, 1.4);
  sun.position.set(6, 12, 4);
  scene.add(sun);
  return scene;
}

/**
 * Ground, the open central 24 kV installation (transformer + 5 m portal with conductors at 4.4 m; no fence: the
 * site is for skilled persons, and the bushings at 2.3 m are an open hazard within reach of a raised hand), and
 * the perimeter fence with its gate. Returns {live, obstacles, fence, transformerMaterial, tank}: live parts as world
 * boxes, obstacles as meshes (footprints used for collision; they include the fence panels, also listed in
 * `fence`) and the transformer's own material (an emergency can make it glow without touching stations).
 */
export function buildBackground(scene, layout) {
  const half = layout.area_m / 2;
  const live = [];
  const obstacles = [];

  const ground = new THREE.Mesh(new THREE.PlaneGeometry(60, 60), MAT.ground);
  ground.rotation.x = -Math.PI / 2;
  scene.add(ground);

  // Transformer (tank z -0.1 to 1.3) with its bushings on the rear edge of the cover, towards the portal:
  // terminals at 2.3 m, droppers up to the portal conductors. Standing behind the tank, a raised hand reaches the
  // terminals' live working zone; the route keeps more than 4 m away.
  const transformerMaterial = MAT.transformer.clone();
  const tank = box(2.0, 1.8, 1.4, transformerMaterial, 0, 0, 0.6);
  scene.add(tank);
  obstacles.push(tank);
  for (const [x, z, rot] of [[0, 1.305, 0], [1.005, 0.6, Math.PI / 2], [-1.005, 0.6, -Math.PI / 2]]) {
    const s = sign("DANGER\n24 kV", 0.45, 0.6);
    s.position.set(x, 1.1, z);
    s.rotation.y = rot;
    scene.add(s);
  }
  const bushingZ = 0.0;
  for (const x of [-0.6, 0, 0.6]) {
    scene.add(cylinder(0.08, 0.5, MAT.insulator, x, 1.8, bushingZ));
    const terminal = box(0.12, 0.2, 0.12, MAT.live, x, 2.3, bushingZ);
    scene.add(terminal);
    live.push({ label: "transformer bushing", voltage: "hv24", mesh: terminal });
    const dropper = box(0.03, 2.0, 0.03, MAT.live, x, 2.5, bushingZ - 0.02);
    scene.add(dropper);
    live.push({ label: "24 kV dropper", voltage: "hv24", mesh: dropper });
  }

  // 5 m portal: two masts, cross-beam, insulator strings, three conductors at 4.4 m (from the portal to the droppers).
  const portalZ = -1.4;
  for (const x of [-2.6, 2.6]) {
    const mast = box(0.25, 5.0, 0.25, MAT.galvanised, x, 0, portalZ);
    scene.add(mast);
    obstacles.push(mast);
  }
  scene.add(box(5.45, 0.2, 0.2, MAT.galvanised, 0, 4.8, portalZ));
  const span = bushingZ - portalZ;
  for (const x of [-0.6, 0, 0.6]) {
    scene.add(cylinder(0.06, 0.35, MAT.insulator, x, 4.45, portalZ));
    const conductor = box(0.04, 0.04, span, MAT.live, x, 4.4, portalZ + span / 2);
    scene.add(conductor);
    live.push({ label: "24 kV conductor", voltage: "hv24", mesh: conductor });
  }

  const fence = buildPerimeterFence(scene, half, layout.start);
  obstacles.push(...fence);
  return { live, obstacles, fence, transformerMaterial, tank };
}

export const FENCE_HEIGHT_M = 2.0; // yard fence (docs/safety-basis.md: >= 1.8 m, IEC 61936-1)
const FENCE_POST_SPACING_M = 2.5;
const GATE_WIDTH_M = 4.0;

/** Chain-link mesh: a procedural diamond pattern with transparent holes (no image files). */
function chainLinkMaterial() {
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = 64;
  const g = canvas.getContext("2d");
  g.clearRect(0, 0, 64, 64);
  g.strokeStyle = "rgba(190, 198, 204, 0.95)";
  g.lineWidth = 3;
  g.beginPath();
  g.moveTo(0, 32); g.lineTo(32, 0); g.lineTo(64, 32); g.lineTo(32, 64); g.closePath(); // one diamond per tile
  g.stroke();
  const tex = new THREE.CanvasTexture(canvas);
  tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
  tex.colorSpace = THREE.SRGBColorSpace;
  return new THREE.MeshLambertMaterial({ map: tex, transparent: true, alphaTest: 0.2, side: THREE.DoubleSide });
}

/** One straight run of fence from a to b (same x or same z): posts at most 2.5 m apart, top rail, mesh panels. */
function fenceRun(scene, a, b, mesh) {
  const length = Math.hypot(b.x - a.x, b.z - a.z);
  const bays = Math.max(1, Math.ceil(length / FENCE_POST_SPACING_M - 1e-6));
  const alongX = Math.abs(b.x - a.x) > Math.abs(b.z - a.z);
  const panels = [];
  for (let i = 0; i <= bays; i++) {
    const t = i / bays;
    scene.add(box(0.08, FENCE_HEIGHT_M, 0.08, MAT.galvanised, a.x + (b.x - a.x) * t, 0, a.z + (b.z - a.z) * t));
  }
  const mid = { x: (a.x + b.x) / 2, z: (a.z + b.z) / 2 };
  scene.add(box(alongX ? length : 0.04, 0.04, alongX ? 0.04 : length, MAT.galvanised, mid.x, FENCE_HEIGHT_M - 0.04, mid.z));
  for (let i = 0; i < bays; i++) {
    const w = length / bays;
    const t = (i + 0.5) / bays;
    const panel = new THREE.Mesh(new THREE.PlaneGeometry(w, FENCE_HEIGHT_M - 0.1), mesh);
    panel.position.set(a.x + (b.x - a.x) * t, 0.05 + (FENCE_HEIGHT_M - 0.1) / 2, a.z + (b.z - a.z) * t);
    if (!alongX) panel.rotation.y = Math.PI / 2;
    scaleUv(panel.geometry, w / 0.12, (FENCE_HEIGHT_M - 0.1) / 0.12); // 12 cm diamonds
    scene.add(panel);
    panels.push(panel);
  }
  return panels;
}

function scaleUv(geometry, u, v) {
  const uv = geometry.attributes.uv;
  for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * u, uv.getY(i) * v);
  uv.needsUpdate = true;
}

/** Warning signs on both faces of the fence at (x, z): `outward` is the unit normal pointing out of the site. */
function fenceSigns(scene, x, z, outward, signs) {
  const rot = Math.atan2(outward.x, outward.z);
  signs.forEach(([text, w, h, kind], i) => {
    const offset = (i - (signs.length - 1) / 2) * 0.75; // side by side along the fence
    const along = { x: outward.z, z: -outward.x };
    for (const face of [1, -1]) { // outside and inside
      const s = sign(text, w, h, kind);
      s.position.set(x + along.x * offset + outward.x * 0.03 * face, 1.35, z + along.z * offset + outward.z * 0.03 * face);
      s.rotation.y = face === 1 ? rot : rot + Math.PI;
      scene.add(s);
    }
  });
}

/**
 * 2.0 m chain-link fence around the whole section (the closed electrical operating area), with a 4 m sliding gate
 * closed (kept locked) at the entrance behind the route start, and warning signs. Returns the mesh panels and the
 * gate leaf (collision).
 */
function buildPerimeterFence(scene, half, start) {
  const mesh = chainLinkMaterial();
  const gx = Math.min(Math.max(start.x, -half + GATE_WIDTH_M), half - GATE_WIDTH_M); // gate centre on the entrance side
  const g0 = gx - GATE_WIDTH_M / 2, g1 = gx + GATE_WIDTH_M / 2;
  const panels = [
    ...fenceRun(scene, { x: -half, z: -half }, { x: half, z: -half }, mesh),
    ...fenceRun(scene, { x: -half, z: -half }, { x: -half, z: half }, mesh),
    ...fenceRun(scene, { x: half, z: -half }, { x: half, z: half }, mesh),
    ...fenceRun(scene, { x: -half, z: half }, { x: g0, z: half }, mesh),
    ...fenceRun(scene, { x: g1, z: half }, { x: half, z: half }, mesh),
  ];
  for (const x of [g0, g1]) scene.add(box(0.14, FENCE_HEIGHT_M + 0.1, 0.14, MAT.galvanised, x, 0, half)); // gate posts
  // Sliding gate leaf, closed in the opening on its track just outside the fence line (the player starts inside).
  const leaf = new THREE.Group();
  leaf.add(box(GATE_WIDTH_M, 0.06, 0.06, MAT.galvanised, 0, 0.1, 0));
  leaf.add(box(GATE_WIDTH_M, 0.06, 0.06, MAT.galvanised, 0, FENCE_HEIGHT_M - 0.06, 0));
  for (const x of [-GATE_WIDTH_M / 2, GATE_WIDTH_M / 2]) leaf.add(box(0.06, FENCE_HEIGHT_M, 0.06, MAT.galvanised, x, 0, 0));
  const leafMesh = new THREE.Mesh(new THREE.PlaneGeometry(GATE_WIDTH_M, FENCE_HEIGHT_M - 0.2), mesh);
  scaleUv(leafMesh.geometry, GATE_WIDTH_M / 0.12, (FENCE_HEIGHT_M - 0.2) / 0.12);
  leafMesh.position.y = FENCE_HEIGHT_M / 2;
  leaf.add(leafMesh);
  const hvGate = sign("DANGER\nHIGH VOLTAGE", 0.45, 0.5);
  hvGate.position.set(-0.4, 1.35, 0.04);
  leaf.add(hvGate);
  const authorised = sign("Authorised\n(skilled)\npersons only", 0.6, 0.45, "text");
  authorised.position.set(0.4, 1.35, 0.04);
  leaf.add(authorised);
  leaf.position.set(gx, 0, half + 0.05);
  scene.add(leaf);
  leaf.updateMatrixWorld(true); // the leaf mesh is an obstacle: its box needs the group's position
  panels.push(leafMesh);

  const entrance = [["DANGER\nHIGH VOLTAGE", 0.45, 0.5, "hv"], ["Authorised\n(skilled)\npersons only", 0.6, 0.45, "text"]];
  fenceSigns(scene, g0 - 1.0, half, { x: 0, z: 1 }, entrance); // the leaf carries the same signs on its outside
  const hv = [["DANGER\nHIGH VOLTAGE", 0.45, 0.5, "hv"]];
  fenceSigns(scene, 0, -half, { x: 0, z: -1 }, hv);
  fenceSigns(scene, -half, 0, { x: -1, z: 0 }, hv);
  fenceSigns(scene, half, 0, { x: 1, z: 0 }, hv);
  return panels;
}

/** Yellow floor line through the given points, so the player can follow the route. */
export function buildRoute(scene, points) {
  for (let i = 0; i < points.length - 1; i++) {
    const a = points[i], b = points[i + 1];
    const len = Math.hypot(b.x - a.x, b.z - a.z);
    const strip = new THREE.Mesh(new THREE.PlaneGeometry(0.12, len), MAT.route);
    strip.rotation.x = -Math.PI / 2;
    strip.rotation.z = -Math.atan2(b.x - a.x, b.z - a.z);
    strip.position.set((a.x + b.x) / 2, 0.01, (a.z + b.z) / 2);
    scene.add(strip);
    const walkway = new THREE.Mesh(new THREE.PlaneGeometry(1.2, len + 1.2), MAT.path);
    walkway.rotation.copy(strip.rotation);
    walkway.position.set(strip.position.x, 0.005, strip.position.z);
    scene.add(walkway);
  }
}

/**
 * Lightning arc for an electrocution: jagged, flickering bolts (thin emissive cylinders) from a live part to the
 * player, with a flash light. `strike(from, to, seconds)` starts it; call `update(dt)` every frame.
 */
export class Lightning {
  constructor(scene, { bolts = 3, segments = 14 } = {}) {
    this.group = new THREE.Group();
    this.group.visible = false;
    scene.add(this.group);
    const core = new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.95, blending: THREE.AdditiveBlending, depthWrite: false });
    const glow = new THREE.MeshBasicMaterial({ color: 0x6fb7ff, transparent: true, opacity: 0.55, blending: THREE.AdditiveBlending, depthWrite: false });
    const geometry = new THREE.CylinderGeometry(1, 1, 1, 6, 1, true);
    this.bolts = Array.from({ length: bolts }, (_, b) => Array.from({ length: segments }, () => {
      const pair = [new THREE.Mesh(geometry, core), new THREE.Mesh(geometry, glow)];
      pair[0].userData.radius = b === 0 ? 0.018 : 0.009;
      pair[1].userData.radius = b === 0 ? 0.06 : 0.03;
      for (const m of pair) this.group.add(m);
      return pair;
    }));
    this.light = new THREE.PointLight(0xb3d9ff, 0, 12);
    this.group.add(this.light);
    this.time = 0;
    this.flicker = 0;
  }

  strike(from, to, seconds = 0.6) {
    this.from = new THREE.Vector3(from.x, from.y, from.z);
    this.to = new THREE.Vector3(to.x, to.y, to.z);
    this.time = seconds;
    this.flicker = 0;
    this.group.visible = true;
  }

  update(dt) {
    if (this.time <= 0) return;
    this.time -= dt;
    if (this.time <= 0) {
      this.group.visible = false;
      this.light.intensity = 0;
      return;
    }
    this.flicker -= dt;
    if (this.flicker > 0) return;
    this.flicker = 0.045; // re-jag about 20 times a second
    this.group.visible = Math.random() > 0.15; // short dark frames read as flicker
    const length = this.from.distanceTo(this.to);
    const up = new THREE.Vector3(0, 1, 0);
    this.bolts.forEach((segments, b) => {
      const jag = length * (b === 0 ? 0.08 : 0.14);
      let prev = this.from.clone();
      segments.forEach((pair, i) => {
        const t = (i + 1) / segments.length;
        const next = this.from.clone().lerp(this.to, t);
        if (i < segments.length - 1) next.add(new THREE.Vector3((Math.random() - 0.5) * jag, (Math.random() - 0.5) * jag, (Math.random() - 0.5) * jag));
        const mid = prev.clone().add(next).multiplyScalar(0.5);
        const dir = next.clone().sub(prev);
        for (const m of pair) {
          m.position.copy(mid);
          m.quaternion.setFromUnitVectors(up, dir.clone().normalize());
          m.scale.set(m.userData.radius, dir.length(), m.userData.radius);
        }
        prev = next;
      });
    });
    this.light.position.copy(this.from).lerp(this.to, 0.5);
    this.light.intensity = 30 + Math.random() * 40;
  }
}

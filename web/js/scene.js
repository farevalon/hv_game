// Scene: renderer, lights, ground, the always-live background installation and the route line.
import * as THREE from "three";
import { pbr, metricUv, placeProp, setMaxAnisotropy, texture } from "./assets.js";
import { flashOpacity, boltShape } from "./flash.js";

// Metalness stays low: there is no environment map, so metallic surfaces (the steel maps are fully metallic) would
// reflect nothing and render almost black; 0.12 keeps a slight sheen on galvanised steel.
// Surfaces are physically based and textured from the CC0 sets in web/assets (plain colours in Node). Only the
// look changes: every helper keeps its exact dimensions, so collision boxes and zone checks are the same.
// Mean linear RGB of the albedo maps: the Concrete set is warm brown, the GalvanisedSteel set dark blue-grey.
const ALBEDO_MEAN = { Concrete: [0.188, 0.155, 0.104], GalvanisedSteel: [0.205, 0.246, 0.296] };

/**
 * Tint that turns a texture set's albedo into neutral grey of the given mean linear albedo (concrete ~0.3,
 * galvanised steel ~0.5). Components above 1 are allowed: the colour only multiplies the texture.
 */
function greyTint(set, level) {
  const [r, g, b] = ALBEDO_MEAN[set];
  return new THREE.Color().setRGB(level / r, level / g, level / b, THREE.LinearSRGBColorSpace);
}

export const MAT = {
  ground: pbr("Gravel", { color: 0xb8b2a4, roughness: 1 }),
  path: pbr("Concrete", { color: greyTint("Concrete", 0.36), roughness: 1 }),
  concrete: pbr("Concrete", { color: greyTint("Concrete", 0.3), roughness: 1 }),
  route: new THREE.MeshBasicMaterial({ color: 0xffd400, toneMapped: false }),
  steel: pbr("GalvanisedSteel", { color: greyTint("GalvanisedSteel", 0.38), roughness: 1, metalness: 0.12 }),
  galvanised: pbr("GalvanisedSteel", { color: greyTint("GalvanisedSteel", 0.5), roughness: 1, metalness: 0.12 }),
  cabinet: pbr("PaintedSteel_Cabinet", { color: 0xe6e8ea, roughness: 0.75, metalness: 0.2 }), // RAL 7035 light grey
  cabinetDark: pbr("PaintedSteel_Cabinet", { color: 0x3a3f45, roughness: 0.7, metalness: 0.2 }),
  live: new THREE.MeshStandardMaterial({ color: 0xc57b3c, emissive: 0x3a1400, roughness: 0.4, metalness: 0.4 }),
  earthed: new THREE.MeshStandardMaterial({ color: 0x3aa655, emissive: 0x0b2a12, roughness: 0.5 }),
  insulator: new THREE.MeshStandardMaterial({ color: 0x7a4a2a, roughness: 0.25 }), // glazed porcelain
  transformer: pbr("PaintedSteel_Weathered", { color: 0x7d8c80, roughness: 0.8, metalness: 0.3 }), // RAL 7033
  yellow: new THREE.MeshStandardMaterial({ color: 0xf2c200, roughness: 0.6 }),
  hazard: pbr("HazardStripes", { color: 0xffffff, roughness: 0.6 }),
  red: new THREE.MeshStandardMaterial({ color: 0xc62828, roughness: 0.55 }),
  cover: new THREE.MeshStandardMaterial({ color: 0xff8f00, transparent: true, opacity: 0.8, roughness: 0.5 }),
  skin: new THREE.MeshStandardMaterial({ color: 0xd9a07a, roughness: 0.8 }),
  workwear: new THREE.MeshStandardMaterial({ color: 0x1f4e8c, roughness: 0.9 }),
  marker: new THREE.MeshBasicMaterial({ color: 0x00e5ff, transparent: true, opacity: 0.85, toneMapped: false }),
};
// Housings drawn with rounded vertical edges and bevelled tops (cabinets, tanks); the bounding box is unchanged.
for (const name of ["cabinet", "transformer"]) MAT[name].userData.rounded = 0.035;

/**
 * Box geometry w × h × d centred on the origin; with `radius` > 0 its vertical edges are rounded and the top and
 * bottom edges bevelled (an extruded rounded rectangle), with exactly the same extents.
 */
export function boxGeometry(w, h, d, radius = 0) {
  const r = Math.min(radius, w / 4, d / 4, h / 4);
  if (r < 0.01) return metricUv(new THREE.BoxGeometry(w, h, d));
  const bevel = Math.min(0.012, r / 2);
  const hw = w / 2 - bevel, hd = d / 2 - bevel, rr = r - bevel;
  const shape = new THREE.Shape();
  shape.moveTo(-hw + rr, -hd);
  shape.lineTo(hw - rr, -hd);
  shape.absarc(hw - rr, -hd + rr, rr, -Math.PI / 2, 0);
  shape.lineTo(hw, hd - rr);
  shape.absarc(hw - rr, hd - rr, rr, 0, Math.PI / 2);
  shape.lineTo(-hw + rr, hd);
  shape.absarc(-hw + rr, hd - rr, rr, Math.PI / 2, Math.PI);
  shape.lineTo(-hw, -hd + rr);
  shape.absarc(-hw + rr, -hd + rr, rr, Math.PI, Math.PI * 1.5);
  const geometry = new THREE.ExtrudeGeometry(shape, {
    depth: h - 2 * bevel, bevelEnabled: true, bevelThickness: bevel, bevelSize: bevel, bevelSegments: 2, curveSegments: 4,
  });
  geometry.rotateX(-Math.PI / 2); // extrude upwards
  geometry.center();
  return metricUv(geometry);
}

const shaded = (mesh) => {
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  return mesh;
};

/** A box whose `y` is its bottom, so heights read like real dimensions. */
export function box(w, h, d, mat, x = 0, y = 0, z = 0) {
  const mesh = shaded(new THREE.Mesh(boxGeometry(w, h, d, mat.userData?.rounded ?? 0), mat));
  mesh.position.set(x, y + h / 2, z);
  return mesh;
}

/** A vertical cylinder whose `y` is its bottom. */
export function cylinder(r, h, mat, x = 0, y = 0, z = 0) {
  const mesh = shaded(new THREE.Mesh(metricUv(new THREE.CylinderGeometry(r, r, h, 20)), mat));
  mesh.position.set(x, y + h / 2, z);
  return mesh;
}

const insulatorGeometries = new Map();

/**
 * A post insulator of radius `r` (core) and height `h` whose `y` is its bottom: a lathe profile with stacked sheds
 * (about 2.2 × the core radius, every ~9 cm) and metal caps at both ends. Not a live part, not an obstacle.
 */
export function insulator(r, h, x = 0, y = 0, z = 0) {
  const key = `${r}:${h}`;
  if (!insulatorGeometries.has(key)) {
    const sheds = Math.max(2, Math.round((h - 0.08) / 0.09));
    const pitch = (h - 0.08) / sheds;
    const shed = Math.max(r * 2.2, r + 0.04);
    const points = [new THREE.Vector2(0, 0), new THREE.Vector2(r * 1.15, 0), new THREE.Vector2(r * 1.15, 0.04)];
    for (let i = 0; i < sheds; i++) {
      const y0 = 0.04 + i * pitch;
      points.push(new THREE.Vector2(r, y0 + pitch * 0.2), new THREE.Vector2(shed, y0 + pitch * 0.45),
        new THREE.Vector2(shed * 0.96, y0 + pitch * 0.6), new THREE.Vector2(r, y0 + pitch * 0.75));
    }
    points.push(new THREE.Vector2(r * 1.15, h - 0.04), new THREE.Vector2(r * 1.15, h), new THREE.Vector2(0, h));
    insulatorGeometries.set(key, new THREE.LatheGeometry(points, 20));
  }
  const mesh = shaded(new THREE.Mesh(insulatorGeometries.get(key), MAT.insulator));
  mesh.position.set(x, y, z);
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
  return new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ map: tex, toneMapped: false }));
}

export function createRenderer(container) {
  const renderer = new THREE.WebGLRenderer({ antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
  renderer.setSize(window.innerWidth, window.innerHeight);
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.05;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  setMaxAnisotropy(renderer.capabilities.getMaxAnisotropy());
  container.appendChild(renderer.domElement);
  return renderer;
}

export const SHADOW_MAP_SIZE = 2048;

/** Sky, fog, a hemisphere light and a sun casting soft shadows over the whole 20 m section (one 2048 px map). */
export function createScene() {
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0xbfd4e6);
  scene.fog = new THREE.Fog(0xbfd4e6, 14, 32); // only a partial view of the installation is visible
  scene.add(new THREE.HemisphereLight(0xe8f1ff, 0x6b6250, 1.25));
  const sun = new THREE.DirectionalLight(0xfff4e0, 2.6);
  sun.position.set(7, 14, 5);
  sun.castShadow = true;
  sun.shadow.mapSize.set(SHADOW_MAP_SIZE, SHADOW_MAP_SIZE);
  Object.assign(sun.shadow.camera, { left: -13, right: 13, top: 13, bottom: -13, near: 1, far: 40 });
  sun.shadow.bias = -0.0004;
  sun.shadow.normalBias = 0.03;
  sun.shadow.radius = 3;
  scene.add(sun, sun.target);
  return scene;
}

/**
 * Ground, the open central 24 kV installation (transformer + 5 m portal with conductors at 4.4 m; no fence: the
 * site is for skilled persons, and the bushing terminals at 2.7 m are above a raised hand and its 0.22 m), and
 * the perimeter fence with its gate. Returns {live, obstacles, fence, transformerMaterial, tank}: live parts as world
 * boxes, obstacles as meshes (footprints used for collision; they include the fence panels, also listed in
 * `fence`) and the transformer's own material (an emergency can make it glow without touching stations).
 */
export function buildBackground(scene, layout) {
  const half = layout.area_m / 2;
  const live = [];
  const obstacles = [];

  const ground = new THREE.Mesh(metricUv(new THREE.PlaneGeometry(60, 60)), MAT.ground);
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  scene.add(ground);

  // Transformer (tank z -0.1 to 1.3) with its bushings on the rear edge of the cover, towards the portal:
  // terminals at 2.7 m, droppers up to the portal conductors. Nobody on the ground reaches their live working zone (T-397),
  // but behind the tank one stands in the vicinity zone; the route keeps more than 4 m away.
  const transformerMaterial = MAT.transformer.clone();
  const tank = box(2.0, 1.8, 1.4, transformerMaterial, 0, 0, 0.6);
  scene.add(tank);
  obstacles.push(tank);
  scene.add(box(2.7, 0.04, 2.1, MAT.concrete, 0, 0, 0.6)); // foundation slab (flush with the ground: not an obstacle)
  buildRadiators(scene, transformerMaterial);
  for (const [x, z, rot] of [[0, 1.305, 0], [1.005, 0.6, Math.PI / 2], [-1.005, 0.6, -Math.PI / 2]]) {
    const s = sign("DANGER\n24 kV", 0.45, 0.6);
    s.position.set(x, 1.1, z);
    s.rotation.y = rot;
    scene.add(s);
  }
  const bushingZ = 0.0;
  for (const x of [-0.6, 0, 0.6]) {
    scene.add(insulator(0.06, 0.9, x, 1.8, bushingZ));
    const terminal = box(0.12, 0.2, 0.12, MAT.live, x, 2.7, bushingZ);
    scene.add(terminal);
    live.push({ label: "transformer bushing", voltage: "hv24", mesh: terminal });
    const dropper = box(0.03, 1.6, 0.03, MAT.live, x, 2.9, bushingZ - 0.02);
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
    scene.add(insulator(0.04, 0.35, x, 4.45, portalZ));
    const conductor = box(0.04, 0.04, span, MAT.live, x, 4.4, portalZ + span / 2);
    scene.add(conductor);
    live.push({ label: "24 kV conductor", voltage: "hv24", mesh: conductor });
  }

  const fence = buildPerimeterFence(scene, half, layout.start);
  obstacles.push(...fence);
  placeProps(scene, half);
  return { live, obstacles, fence, transformerMaterial, tank };
}

/**
 * Corrugated radiator banks on both short sides of the background tank (sharing its material, so an overheating
 * alarm makes them glow too). They stand out 0.14 m, less than the body radius kept from the tank, and leave the
 * side signs free. Decoration only: the tank box stays the obstacle.
 */
function buildRadiators(scene, material) {
  for (const side of [-1, 1]) {
    for (const [z0, z1] of [[-0.02, 0.3], [0.9, 1.22]]) {
      for (let i = 0; i < 5; i++) scene.add(box(0.14, 1.3, 0.016, material, side * 1.07, 0.25, z0 + ((z1 - z0) * i) / 4));
      for (const y of [0.22, 1.55]) scene.add(box(0.06, 0.05, z1 - z0 + 0.04, material, side * 1.03, y, (z0 + z1) / 2)); // headers
    }
  }
}

/**
 * CC0 props (traffic cones, an A-frame warning sign, a toolbox) in the corners of the section: outside every zone,
 * more than 3 m from any station slot and off the route and its walkway. Decoration only, loaded asynchronously;
 * nothing is placed outside a browser.
 */
function placeProps(scene, half) {
  const c = half - 0.75;
  placeProp(scene, "props/TrafficCone.glb", { height: 0.5, x: -c, z: -c + 0.6 });
  placeProp(scene, "props/TrafficCone.glb", { height: 0.5, x: -c + 0.6, z: -c });
  placeProp(scene, "props/Sign_AFrame.glb", { height: 0.9, x: c - 0.2, z: -c + 0.2, rotY: -Math.PI / 4 });
  placeProp(scene, "props/TrafficCone.glb", { height: 0.5, x: c, z: -c + 1.2 });
  placeProp(scene, "props/Toolbox.glb", { height: 0.25, x: -c + 0.1, z: c - 0.4, rotY: 0.4 });
  placeProp(scene, "props/TrafficCone.glb", { height: 0.5, x: -c + 0.9, z: c - 0.1 });
}

export const FENCE_HEIGHT_M = 2.0; // yard fence (docs/safety-basis.md: >= 1.8 m, IEC 61936-1)
const FENCE_POST_SPACING_M = 2.5;
const GATE_WIDTH_M = 4.0;

export const CHAIN_LINK_COLOR = 0xc3c9ce; // galvanised wire
const CHAIN_LINK_MIP_BOOST = 0.6;

/**
 * Chain-link mesh from the CC0 texture (alpha = wire), or a procedural diamond pattern without images.
 *
 * Only the texture's alpha is used, with a flat wire colour (the texels around the wires are dark, and mipmapping
 * would mix them into the wire: black fringes). Mipmapping also averages the thin wires away: about 9 % of the
 * texels are wire, so an alpha test drops them beyond ~1 m. The shader therefore raises the alpha with the mip level
 * it samples (alpha × (1 + 0.6 × level)) and the panels are alpha-blended: up close the wires are crisp, further
 * away the diamonds blend into a grey veil that still reads as fencing across the 20 m section.
 */
function chainLinkMaterial() {
  let map = texture("Fence_ChainLink", "albedo");
  if (!map) {
    const canvas = document.createElement("canvas");
    canvas.width = canvas.height = 64;
    const g = canvas.getContext("2d");
    g.clearRect(0, 0, 64, 64);
    g.strokeStyle = "rgba(190, 198, 204, 0.95)";
    g.lineWidth = 3;
    g.beginPath();
    g.moveTo(0, 32); g.lineTo(32, 0); g.lineTo(64, 32); g.lineTo(32, 64); g.closePath(); // one diamond per tile
    g.stroke();
    map = new THREE.CanvasTexture(canvas);
    map.wrapS = map.wrapT = THREE.RepeatWrapping;
    map.repeat.set(1 / 0.12, 1 / 0.12); // UVs are in metres: 12 cm diamonds
  }
  const material = new THREE.MeshStandardMaterial({
    map, color: CHAIN_LINK_COLOR, transparent: true, alphaTest: 0.02, side: THREE.DoubleSide, roughness: 0.7, metalness: 0.12,
  });
  material.userData.mipBoost = CHAIN_LINK_MIP_BOOST;
  material.onBeforeCompile = (shader) => {
    shader.uniforms.mipBoost = { value: CHAIN_LINK_MIP_BOOST };
    shader.fragmentShader = shader.fragmentShader
      .replace("void main() {", "uniform float mipBoost;\nvoid main() {")
      .replace("#include <map_fragment>", `
        vec2 texel = vMapUv * vec2(textureSize(map, 0));
        vec2 ddx = dFdx(texel), ddy = dFdy(texel);
        float mipLevel = max(0.0, 0.5 * log2(max(dot(ddx, ddx), dot(ddy, ddy))));
        diffuseColor.a *= clamp(texture2D(map, vMapUv).a * (1.0 + mipBoost * mipLevel), 0.0, 1.0);`);
  };
  material.customProgramCacheKey = () => "chain-link-mip-alpha";
  return material;
}

/** One straight run of fence from a to b (same x or same z): posts at most 2.5 m apart, top rail, mesh panels. */
function fenceRun(scene, a, b, mesh) {
  const length = Math.hypot(b.x - a.x, b.z - a.z);
  const bays = Math.max(1, Math.ceil(length / FENCE_POST_SPACING_M - 1e-6));
  const alongX = Math.abs(b.x - a.x) > Math.abs(b.z - a.z);
  const panels = [];
  for (let i = 0; i <= bays; i++) {
    const t = i / bays;
    scene.add(cylinder(0.04, FENCE_HEIGHT_M, MAT.galvanised, a.x + (b.x - a.x) * t, 0, a.z + (b.z - a.z) * t));
  }
  const mid = { x: (a.x + b.x) / 2, z: (a.z + b.z) / 2 };
  scene.add(box(alongX ? length : 0.04, 0.04, alongX ? 0.04 : length, MAT.galvanised, mid.x, FENCE_HEIGHT_M - 0.04, mid.z));
  for (let i = 0; i < bays; i++) {
    const w = length / bays;
    const t = (i + 0.5) / bays;
    const panel = new THREE.Mesh(new THREE.PlaneGeometry(w, FENCE_HEIGHT_M - 0.1), mesh);
    panel.position.set(a.x + (b.x - a.x) * t, 0.05 + (FENCE_HEIGHT_M - 0.1) / 2, a.z + (b.z - a.z) * t);
    if (!alongX) panel.rotation.y = Math.PI / 2;
    scaleUv(panel.geometry, w, FENCE_HEIGHT_M - 0.1); // UVs in metres, the texture repeats at its real size
    // No shadow: the depth pass would alpha-test the averaged texture (a solid or speckled wall, not a mesh).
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
  for (const x of [g0, g1]) scene.add(cylinder(0.07, FENCE_HEIGHT_M + 0.1, MAT.galvanised, x, 0, half)); // gate posts
  // Sliding gate leaf, closed in the opening on its track just outside the fence line (the player starts inside).
  const leaf = new THREE.Group();
  leaf.add(box(GATE_WIDTH_M, 0.06, 0.06, MAT.galvanised, 0, 0.1, 0));
  leaf.add(box(GATE_WIDTH_M, 0.06, 0.06, MAT.galvanised, 0, FENCE_HEIGHT_M - 0.06, 0));
  for (const x of [-GATE_WIDTH_M / 2, GATE_WIDTH_M / 2]) leaf.add(box(0.06, FENCE_HEIGHT_M, 0.06, MAT.galvanised, x, 0, 0));
  const leafMesh = new THREE.Mesh(new THREE.PlaneGeometry(GATE_WIDTH_M, FENCE_HEIGHT_M - 0.2), mesh);
  scaleUv(leafMesh.geometry, GATE_WIDTH_M, FENCE_HEIGHT_M - 0.2);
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
    strip.rotation.z = Math.atan2(b.x - a.x, b.z - a.z); // about the local axis that points up after the x turn
    strip.position.set((a.x + b.x) / 2, 0.01, (a.z + b.z) / 2);
    scene.add(strip);
    const walkway = new THREE.Mesh(new THREE.PlaneGeometry(1.2, len + 1.2), MAT.path);
    scaleUv(walkway.geometry, 1.2, len + 1.2);
    walkway.receiveShadow = true;
    walkway.rotation.copy(strip.rotation);
    walkway.position.set(strip.position.x, 0.005, strip.position.z);
    scene.add(walkway);
  }
}

/**
 * Lightning arc for an electrocution: jagged bolts (thin emissive cylinders) from a live part to the
 * player, with a flash light. `strike(from, to, seconds)` starts it; call `update(dt)` every frame.
 */
export class Lightning {
  constructor(scene, { bolts = 3, segments = 14 } = {}) {
    this.group = new THREE.Group();
    this.group.visible = false;
    scene.add(this.group);
    const core = new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.95, blending: THREE.AdditiveBlending, depthWrite: false });
    const glow = new THREE.MeshBasicMaterial({ color: 0x6fb7ff, transparent: true, opacity: 0.55, blending: THREE.AdditiveBlending, depthWrite: false });
    this.materials = [[core, 0.95], [glow, 0.55]]; // with their full opacity, scaled by the flash schedule
    this.shapes = 0; // bolt shapes drawn since the last strike (re-jags), for tests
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
  }

  /** `reduced` ("Reduce flashing"): the flash light fades once instead of pulsing (flash.js). */
  strike(from, to, seconds = 0.6, { reduced = false } = {}) {
    this.from = new THREE.Vector3(from.x, from.y, from.z);
    this.to = new THREE.Vector3(to.x, to.y, to.z);
    this.time = seconds;
    this.duration = seconds;
    this.reduced = reduced;
    this.shape = -1;
    this.shapes = 0;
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
    // Light and bolts follow the capped flash schedule (at most 3 flashes a second, WCAG 2.3.1): their brightness is
    // flashOpacity, and the bolts take a new jagged shape only once per strobe pulse (boltShape), never with
    // "Reduce flashing" (one shape that fades).
    const elapsed = this.duration - this.time;
    const level = flashOpacity(elapsed, { reduced: this.reduced, seconds: this.duration });
    this.light.intensity = 70 * level;
    for (const [material, full] of this.materials) material.opacity = full * level;
    const shape = boltShape(elapsed, { reduced: this.reduced });
    if (shape === this.shape) return;
    this.shape = shape;
    this.shapes += 1;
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
  }
}

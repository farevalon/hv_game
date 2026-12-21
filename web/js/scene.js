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
  fence: new THREE.MeshLambertMaterial({ color: 0x9aa1a6, transparent: true, opacity: 0.55 }),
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
 * Ground, central fenced 24 kV area (transformer + 5 m portal with conductors at 4.4 m), outer fence posts.
 * Returns {live, obstacles, transformerMaterial}: live parts as world boxes, obstacles as meshes (footprints used
 * for collision) and the transformer's own material (an emergency can make it glow without touching stations).
 */
export function buildBackground(scene, layout) {
  const half = layout.area_m / 2;
  const live = [];
  const obstacles = [];

  const ground = new THREE.Mesh(new THREE.PlaneGeometry(60, 60), MAT.ground);
  ground.rotation.x = -Math.PI / 2;
  scene.add(ground);

  // Central closed electrical operating area: fence 2.0 m high.
  const fx = 3.2, fz = 2.6, fh = 2.0;
  for (const [w, d, x, z] of [
    [2 * fx, 0.06, 0, fz], [2 * fx, 0.06, 0, -fz], [0.06, 2 * fz, fx, 0], [0.06, 2 * fz, -fx, 0],
  ]) {
    const f = box(w, fh, d, MAT.fence, x, 0, z);
    scene.add(f);
    obstacles.push(f);
  }
  for (const [x, z, rot] of [[0, fz + 0.04, 0], [0, -fz - 0.04, Math.PI], [fx + 0.04, 0, Math.PI / 2], [-fx - 0.04, 0, -Math.PI / 2]]) {
    const s = sign("DANGER\n24 kV", 0.45, 0.6);
    s.position.set(x, 1.4, z);
    s.rotation.y = rot;
    scene.add(s);
  }

  // Transformer with bushings (terminals at 2.3 m and droppers up to the portal, all inside the 2.0 m fence,
  // at least 1.5 m from any point a person outside the fence can reach).
  const transformerMaterial = MAT.transformer.clone();
  scene.add(box(2.0, 1.8, 1.4, transformerMaterial, 0, 0, 0.6));
  for (const x of [-0.6, 0, 0.6]) {
    scene.add(cylinder(0.08, 0.5, MAT.insulator, x, 1.8, 0.6));
    const terminal = box(0.12, 0.2, 0.12, MAT.live, x, 2.3, 0.6);
    scene.add(terminal);
    live.push({ label: "transformer bushing", voltage: "hv24", mesh: terminal });
    const dropper = box(0.03, 2.0, 0.03, MAT.live, x, 2.5, 0.6 - 0.02);
    scene.add(dropper);
    live.push({ label: "24 kV dropper", voltage: "hv24", mesh: dropper });
  }

  // 5 m portal: two masts, cross-beam, insulator strings, three conductors at 4.4 m.
  const portalZ = -1.4;
  for (const x of [-2.6, 2.6]) scene.add(box(0.25, 5.0, 0.25, MAT.galvanised, x, 0, portalZ));
  scene.add(box(5.45, 0.2, 0.2, MAT.galvanised, 0, 4.8, portalZ));
  for (const x of [-0.6, 0, 0.6]) {
    scene.add(cylinder(0.06, 0.35, MAT.insulator, x, 4.45, portalZ));
    const conductor = box(0.04, 0.04, 2.0, MAT.live, x, 4.4, portalZ + 1.0);
    scene.add(conductor);
    live.push({ label: "24 kV conductor", voltage: "hv24", mesh: conductor });
  }

  // Outer fence posts at the edge of the visible area (the installation continues beyond the fog).
  for (let t = -half; t <= half; t += 2.5) {
    for (const [x, z] of [[t, -half], [t, half], [-half, t], [half, t]]) {
      scene.add(box(0.08, 2.0, 0.08, MAT.steel, x, 0, z));
    }
  }
  return { live, obstacles, transformerMaterial };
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

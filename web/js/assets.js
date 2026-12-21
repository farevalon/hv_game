// Third-party assets (web/assets/, CC0, credits in docs/assets.md): PBR materials from texture sets, glTF models.
// Every loader is cached and only runs in a browser; in Node (tests, simulations) the materials are plain colours and
// models resolve to null, so the procedural fallbacks are used and nothing needs a canvas or the network.
import * as THREE from "three";

const ROOT = new URL("../assets/", import.meta.url);

/** True where images and modules can be fetched (a browser), false in Node. */
export const canLoadAssets = () =>
  typeof Image === "function" && typeof document !== "undefined" && typeof document.createElementNS === "function";

/**
 * Texture sets in web/assets/textures/<name>/: albedo (sRGB), normal (OpenGL) and rm (G = roughness, B = metalness).
 * `tile` is the real size of one texture tile in metres; geometry UVs are in metres (see metricUv).
 */
export const TEXTURE_SETS = {
  Gravel: { tile: 2.0 },
  Concrete: { tile: 2.0 },
  PaintedSteel_Cabinet: { tile: 2.5 },
  PaintedSteel_Weathered: { tile: 1.0 },
  GalvanisedSteel: { tile: 1.0 },
  HazardStripes: { tile: 1.0 },
  Fence_ChainLink: { tile: 0.5, albedo: "png", normal: false, rm: false },
};

const textures = new Map();
let loader = null;
let anisotropy = 4;

/** Set the anisotropic filtering used for textures loaded from now on (call with the renderer's maximum). */
export function setMaxAnisotropy(value) {
  anisotropy = Math.max(1, Math.min(8, value || 1));
}

/** One map of a texture set, repeating every `tile` metres; null outside a browser. Cached per file. */
export function texture(set, kind) {
  if (!canLoadAssets()) return null;
  const info = TEXTURE_SETS[set];
  if (!info || info[kind] === false) return null;
  const file = `textures/${set}/${set}_${kind}.${kind === "albedo" ? info.albedo ?? "jpg" : "jpg"}`;
  if (!textures.has(file)) {
    loader ??= new THREE.TextureLoader();
    const tex = loader.load(new URL(file, ROOT).href, undefined, undefined, () => console.warn(`texture missing: ${file}`));
    tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
    tex.repeat.set(1 / info.tile, 1 / info.tile);
    tex.anisotropy = anisotropy;
    tex.colorSpace = kind === "albedo" ? THREE.SRGBColorSpace : THREE.NoColorSpace;
    textures.set(file, tex);
  }
  return textures.get(file);
}

/**
 * A physically based material from a texture set, tinted by `color`. Without textures (Node) it is the same
 * material with only the colour, roughness and metalness, so the scene looks the same as before, just plain.
 * `options` are passed to MeshStandardMaterial (e.g. emissive, transparent, side, alphaTest).
 */
export function pbr(set, { color = 0xffffff, roughness = 0.8, metalness = 0, normalScale = 1, ...options } = {}) {
  const map = texture(set, "albedo");
  const normalMap = texture(set, "normal");
  const rm = texture(set, "rm");
  const material = new THREE.MeshStandardMaterial({ color, roughness, metalness, ...options });
  if (map) material.map = map;
  if (normalMap) {
    material.normalMap = normalMap;
    material.normalScale.set(normalScale, normalScale);
  }
  if (rm) {
    // The map holds the surface's own roughness and metalness; the factors scale it.
    material.roughnessMap = rm;
    material.metalnessMap = rm;
  }
  material.userData.textureSet = set;
  return material;
}

/**
 * Replace a geometry's UVs by a box projection in metres: each vertex uses the two axes across its dominant normal,
 * so a texture with repeat 1/tile shows at its real size on boxes, extrusions and cylinders of any dimension.
 */
export function metricUv(geometry) {
  const pos = geometry.attributes.position;
  const nor = geometry.attributes.normal;
  if (!pos || !nor) return geometry;
  const uv = new Float32Array(pos.count * 2);
  for (let i = 0; i < pos.count; i++) {
    const nx = Math.abs(nor.getX(i)), ny = Math.abs(nor.getY(i)), nz = Math.abs(nor.getZ(i));
    const x = pos.getX(i), y = pos.getY(i), z = pos.getZ(i);
    if (nx >= ny && nx >= nz) uv.set([z, y], i * 2);
    else if (ny >= nz) uv.set([x, z], i * 2);
    else uv.set([x, y], i * 2);
  }
  geometry.setAttribute("uv", new THREE.BufferAttribute(uv, 2));
  return geometry;
}

const models = new Map();

/**
 * Load a glTF/GLB model from web/assets (e.g. "models/Worker.glb"): resolves to the loader's result
 * ({scene, animations}) or null outside a browser or on error. The GLTFLoader is imported on first use only, so
 * Node never needs it. Each call for the same file shares one download; callers that need several copies clone.
 */
export function loadModel(file) {
  if (!canLoadAssets()) return Promise.resolve(null);
  if (!models.has(file)) {
    const promise = import("three/addons/loaders/GLTFLoader.js")
      .then(({ GLTFLoader }) => new GLTFLoader().loadAsync(new URL(file, ROOT).href))
      .catch((error) => {
        console.warn(`model not loaded, using the fallback: ${file}`, error);
        return null;
      });
    models.set(file, promise);
  }
  return models.get(file);
}

/**
 * Place a static CC0 prop: load `file`, scale it uniformly to `height` metres, stand it on the floor at (x, z),
 * turned by `rotY`, and add it to `parent`. Decoration only (not an obstacle, not interactable). Returns a promise
 * of the placed object, or null when no model could be loaded.
 */
export async function placeProp(parent, file, { height, x, z, rotY = 0, tint = null }) {
  const gltf = await loadModel(file);
  if (!gltf) return null;
  const prop = gltf.scene.clone(true);
  const size = new THREE.Box3().setFromObject(prop).getSize(new THREE.Vector3());
  prop.scale.multiplyScalar(height / Math.max(size.y, 1e-6));
  const box = new THREE.Box3().setFromObject(prop);
  const centre = box.getCenter(new THREE.Vector3());
  const holder = new THREE.Group();
  prop.position.sub(new THREE.Vector3(centre.x, box.min.y, centre.z));
  holder.add(prop);
  holder.position.set(x, 0, z);
  holder.rotation.y = rotY;
  prop.traverse((o) => {
    if (!o.isMesh) return;
    o.castShadow = o.receiveShadow = true;
    if (tint) {
      o.material = o.material.clone();
      o.material.color.setHex(tint);
    }
  });
  parent.add(holder);
  return holder;
}

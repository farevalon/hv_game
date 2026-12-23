// "Guide me" markers: a numbered canvas sprite above each station of the run, in route order, and the same numbers
// as a strip for the in-scene legend (VR). Labels come from guideLabels() in taskpanel.js; this file only draws them.
// Display only: the sprites are added to the scene (not to a station group), are not raycast targets or obstacles,
// and never reach the game rules.
import * as THREE from "three";
import { PALETTE, textOn } from "./palette.js";

const SIZE = 128; // canvas pixels per marker
const SCALE_M = 1.0; // marker size in the scene
const LIFT_M = 0.7; // above the top of the station
const MIN_HEIGHT_M = 2.6; // never lower than this, so it floats above the player's head
// Okabe-Ito fills of palette.js with the text colour of the contrast table; the state is also in the text (✓, ✗,
// the number) and the size, so colour is never the only signal.
const STYLE = {
  current: { fill: PALETTE["accent-current"], ring: PALETTE.text, text: textOn(PALETTE["accent-current"]), opacity: 1 },
  done: { fill: PALETTE["fill-success"], ring: PALETTE["zone-safe"], text: textOn(PALETTE["fill-success"]), opacity: 0.92 },
  missed: { fill: PALETTE["fill-danger"], ring: PALETTE["zone-live"], text: textOn(PALETTE["fill-danger"]), opacity: 0.92 },
  todo: { fill: "#37474f", ring: PALETTE["zone-none"], text: "#eceff1", opacity: 0.55 },
};

/** Draw one round label (`text` in the colours of `state`) centred at (cx, cy) with radius r on a 2D context. */
export function drawGuideBadge(g, text, state, cx, cy, r) {
  const s = STYLE[state] ?? STYLE.todo;
  g.save();
  g.globalAlpha = s.opacity;
  g.fillStyle = s.fill;
  g.strokeStyle = s.ring;
  g.lineWidth = Math.max(2, r * 0.12);
  g.beginPath();
  g.arc(cx, cy, r - g.lineWidth / 2, 0, Math.PI * 2);
  g.fill();
  g.stroke();
  g.fillStyle = s.text;
  g.font = `bold ${Math.round(r * 1.15)}px sans-serif`;
  g.textAlign = "center";
  g.textBaseline = "middle";
  g.fillText(text, cx, cy + r * 0.06);
  g.restore();
}

/** Legend strip: "GUIDE" and one badge per visible label, left to right from (x, y) (y = the strip's centre). */
export function drawGuideStrip(g, labels, x, y, r = 15) {
  g.fillStyle = PALETTE["text-muted"];
  g.font = "bold 18px sans-serif";
  g.textBaseline = "middle";
  g.fillText("GUIDE", x, y);
  g.textBaseline = "alphabetic";
  let cx = x + 76 + r;
  for (const label of labels) {
    if (label.state === "hidden") continue;
    drawGuideBadge(g, label.text, label.state, cx, y, label.state === "current" ? r + 3 : r);
    cx += 2 * r + 12;
  }
}

/**
 * One sprite per route station. `stations` are the visual stations in route order (routeStations in main.js), each
 * with a `group`; the marker floats above the group's top when it is built (before any effect moves a part).
 */
export class GuideMarkers {
  constructor(scene, stations) {
    this.markers = stations.map((station) => {
      const box = new THREE.Box3().setFromObject(station.group);
      const centre = box.getCenter(new THREE.Vector3());
      const canvas = document.createElement("canvas");
      canvas.width = canvas.height = SIZE;
      const texture = new THREE.CanvasTexture(canvas);
      texture.colorSpace = THREE.SRGBColorSpace;
      const material = new THREE.SpriteMaterial({ map: texture, transparent: true, depthTest: false, depthWrite: false, toneMapped: false });
      const sprite = new THREE.Sprite(material);
      sprite.scale.set(SCALE_M, SCALE_M, 1);
      sprite.position.set(centre.x, Math.max(box.max.y + LIFT_M, MIN_HEIGHT_M), centre.z);
      sprite.renderOrder = 900; // over the scene, under the HUD panels (1000)
      sprite.raycast = () => {}; // never an aim target
      sprite.visible = false;
      scene.add(sprite);
      return { sprite, canvas, texture, baseY: sprite.position.y, key: "" };
    });
  }

  /** Show `labels` (guideLabels(game)) when `on`; `time` in seconds bobs the current marker. */
  update(labels, on, time = 0) {
    this.markers.forEach((m, i) => {
      const label = labels[i];
      m.sprite.visible = Boolean(on && label && label.state !== "hidden");
      if (!m.sprite.visible) return;
      const key = `${label.state}|${label.text}`;
      if (key !== m.key) {
        m.key = key;
        const g = m.canvas.getContext("2d");
        g.clearRect(0, 0, SIZE, SIZE);
        drawGuideBadge(g, label.text, label.state, SIZE / 2, SIZE / 2, SIZE / 2 - 4);
        m.texture.needsUpdate = true;
      }
      const current = label.state === "current";
      const scale = current ? SCALE_M * 1.3 : SCALE_M;
      m.sprite.scale.set(scale, scale, 1);
      m.sprite.position.y = m.baseY + (current ? Math.sin(time * 3) * 0.08 : 0);
    });
  }
}

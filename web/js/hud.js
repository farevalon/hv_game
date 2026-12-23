// HUD drawn on canvases mapped onto planes in front of the camera (in-scene panels, so the same HUD can be
// placed in the world for VR later). Panels: legend (left), status (right), message (bottom), crosshair.
import * as THREE from "three";
import { drawIcon } from "./icons.js";
import { drawGuideStrip } from "./guide.js";
import { guideProgress, runLabel } from "./taskpanel.js";
import { drawViewfinder } from "./thermal.js";
import { flashOpacity, flashColour, FLASH_SECONDS } from "./flash.js";

const DIST = 0.5; // panels sit 0.5 m in front of the eye

class Panel {
  constructor(camera, width, height) {
    this.canvas = document.createElement("canvas");
    this.canvas.width = width;
    this.canvas.height = height;
    this.g = this.canvas.getContext("2d");
    this.texture = new THREE.CanvasTexture(this.canvas);
    this.texture.colorSpace = THREE.SRGBColorSpace;
    const material = new THREE.MeshBasicMaterial({ map: this.texture, transparent: true, depthTest: false, depthWrite: false, toneMapped: false });
    this.mesh = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), material);
    this.mesh.renderOrder = 1000;
    this.mesh.frustumCulled = false;
    camera.add(this.mesh);
  }

  /** Place the panel: `h` is its height as a fraction of the view height; anchor in [-1, 1] view coordinates. */
  place(camera, h, ax, ay) {
    const halfH = DIST * Math.tan(THREE.MathUtils.degToRad(camera.fov / 2));
    const halfW = halfH * camera.aspect;
    const height = h * 2 * halfH;
    const width = (height * this.canvas.width) / this.canvas.height;
    this.mesh.scale.set(width, height, 1);
    const margin = 0.03 * halfH;
    const x = ax < 0 ? -halfW + margin + width / 2 : ax > 0 ? halfW - margin - width / 2 : 0;
    const y = ay > 0 ? halfH - margin - height / 2 : ay < 0 ? -halfH + margin + height / 2 : 0;
    this.mesh.position.set(x, y, -DIST);
  }

  clear() {
    this.g.clearRect(0, 0, this.canvas.width, this.canvas.height);
  }

  box(color = "rgba(12, 18, 28, 0.78)") {
    const g = this.g;
    g.fillStyle = color;
    g.beginPath();
    g.roundRect(0, 0, this.canvas.width, this.canvas.height, 18);
    g.fill();
  }

  commit() {
    this.texture.needsUpdate = true;
  }
}

const HAND_LABEL_CHARS = 28; // the tool name fits the status panel's right half at 16 px

/** Text of the tool-in-hand lines of the status panel (pure): [top, bottom], drawn above each other at the right of
 * EQUIPPED. With a tool: its slot and the Q hint, then its name; with an empty hand, how to pick one (Q does nothing
 * then, so it is not offered). */
export function handLines(held) {
  if (!held) return ["", "HAND EMPTY (1-9 / wheel)"];
  const label = held.label.length > HAND_LABEL_CHARS ? `${held.label.slice(0, HAND_LABEL_CHARS - 1)}…` : held.label;
  return [`IN HAND ${held.slot} · Q: last tool`, label];
}

/** Draw `text` wrapped to `maxWidth`; returns the y below the last line. */
function wrap(g, text, x, y, maxWidth, lineHeight) {
  let line = "";
  for (const word of text.split(" ")) {
    const test = line ? `${line} ${word}` : word;
    if (g.measureText(test).width > maxWidth && line) {
      g.fillText(line, x, y);
      line = word;
      y += lineHeight;
    } else line = test;
  }
  if (line) g.fillText(line, x, y);
  return y + lineHeight;
}

const ZONE_COLOURS = { safe: "#4caf50", vicinity: "#ffb300", live: "#e53935", none: "#90a4ae" };

export class Hud {
  constructor(camera) {
    this.camera = camera;
    this.legend = new Panel(camera, 620, 760);
    this.status = new Panel(camera, 560, 330);
    this.message = new Panel(camera, 1400, 170);
    this.cross = new Panel(camera, 64, 64);
    this.prompt = new Panel(camera, 900, 64);
    this.prompt.mesh.visible = false;
    this.promptText = "";
    this.flash = new Panel(camera, 16, 16);
    this.fader = new Panel(camera, 16, 16);
    this.fader.mesh.renderOrder = 999; // under the message and legend, over the scene
    this.fader.mesh.visible = false;
    this.viewfinder = new Panel(camera, 480, 360); // thermographic camera in hand (C12): live heat map
    this.viewfinder.mesh.visible = false;
    this.flicker = false;
    this.reduceFlash = false; // "Reduce flashing": a steady fade instead of the strobe (set by main.js)
    this.messageTime = 0;
    this.flashTime = 0;
    this.flashElapsed = 0;
    this.flashLength = 0;
    this.drawCross();
    this.layout();
  }

  layout() {
    const c = this.camera;
    this.legend.place(c, 0.62, -1, 1);
    this.status.place(c, 0.27, 1, 1);
    this.message.place(c, 0.14, 0, -1);
    this.viewfinder.place(c, 0.34, 1, 0); // right edge, between the status panel and the message line
    this.cross.place(c, 0.035, 0, 0);
    this.prompt.place(c, 0.045, 0, 0);
    this.prompt.mesh.position.y = -DIST * Math.tan(THREE.MathUtils.degToRad(c.fov / 2)) * 0.22; // just below the crosshair
    const halfH = DIST * Math.tan(THREE.MathUtils.degToRad(c.fov / 2));
    this.flash.mesh.scale.set(4 * halfH * c.aspect, 4 * halfH, 1);
    this.flash.mesh.position.set(0, 0, -DIST);
    this.fader.mesh.scale.copy(this.flash.mesh.scale);
    this.fader.mesh.position.set(0, 0, -DIST - 0.001);
  }

  drawCross(active = false) {
    const p = this.cross;
    p.clear();
    p.g.fillStyle = active ? "#00e5ff" : "rgba(255,255,255,0.9)";
    p.g.beginPath();
    p.g.arc(32, 32, active ? 7 : 4, 0, Math.PI * 2); // centre dot
    p.g.fill();
    p.g.strokeStyle = active ? "rgba(0,229,255,0.9)" : "rgba(255,255,255,0.55)";
    p.g.lineWidth = 5;
    p.g.beginPath();
    p.g.moveTo(32, 8); p.g.lineTo(32, 20); p.g.moveTo(32, 44); p.g.lineTo(32, 56);
    p.g.moveTo(8, 32); p.g.lineTo(20, 32); p.g.moveTo(44, 32); p.g.lineTo(56, 32);
    p.g.stroke();
    p.commit();
  }

  /** state: {routeIndex, routeTotal, kase, steps:[{text, done, current}], hint, requires:[labels], seed, release (or null), score, lives, maxLives,
   * guide (optional guideLabels() result: a strip of route numbers under the header)} */
  drawLegend(state) {
    const p = this.legend;
    const g = p.g;
    p.clear();
    p.box();
    const pr = state.progress;
    g.fillStyle = pr.emergency ? "#ff5252" : "#ffd400";
    g.font = "bold 30px sans-serif";
    // With Guide me on, number the header like the markers (the kiosk counts once inserted), so they never disagree.
    const gp = state.guide ? guideProgress(state.guide) : null;
    const [num, total] = gp && gp.number !== null ? [gp.number, gp.total] : [pr.number, pr.total];
    g.fillText(pr.emergency ? "⚠ EMERGENCY" : `Station ${num} of ${total}`, 28, 50);
    g.fillStyle = "#cfd8dc";
    g.font = "22px sans-serif";
    g.fillText(`Score ${state.score}`, 330, 50);
    g.fillStyle = "#ef5350";
    g.font = "30px sans-serif";
    g.fillText("♥".repeat(state.lives) + "♡".repeat(Math.max(state.maxLives - state.lives, 0)), 480, 52);
    let y = 98;
    if (state.guide) { // Guide me: the route numbers of the markers (guideLabels), for VR where the task panel is absent
      drawGuideStrip(g, state.guide, 28, 84);
      y = 138;
    }
    if (state.kase) {
      g.fillStyle = "#ffffff";
      g.font = "bold 28px sans-serif";
      y = wrap(g, state.kase.title, 28, y, 560, 34);
      g.fillStyle = "#90caf9";
      g.font = "22px sans-serif";
      y = wrap(g, `${state.voltageLabel} · ${state.briefing}`, 28, y + 2, 560, 28) + 6;
      g.font = "bold 22px sans-serif";
      g.fillStyle = "#b0bec5";
      g.fillText("STEPS HERE", 28, y);
      y += 34;
      for (const step of state.steps) {
        g.font = step.current ? "bold 24px sans-serif" : "22px sans-serif";
        g.fillStyle = step.done ? "#66bb6a" : step.current ? "#ffd400" : "#cfd8dc";
        g.fillText(step.done ? "✔" : step.current ? "▶" : "○", 28, y);
        y = wrap(g, step.text, 62, y, 530, 29) + 4;
        if (y > 640) break;
      }
    }
    if (state.requires?.length) {
      g.fillStyle = "#ffcc80";
      g.font = "20px sans-serif";
      y = wrap(g, `Needs: ${state.requires.join(", ")}`, 28, Math.min(y + 4, 690), 560, 26);
    }
    g.fillStyle = "#90a4ae";
    g.font = "18px sans-serif";
    const run = runLabel(state.seed, state.release); // with the release, so a v2.0 run can be replayed
    g.textAlign = "right";
    g.fillText(`${run[0].toUpperCase()}${run.slice(1)}`, 592, 748);
    g.textAlign = "left";
    g.fillStyle = "#ffffff";
    g.font = "italic 22px sans-serif";
    wrap(g, state.hint, 28, Math.max(Math.min(y + 6, 735), 700), 560, 26);
    p.commit();
  }

  /** state: {nearest: {label, distance, zone} | null, items: [{id, unsafe}] (equipped), held: {id, label, slot} |
   * null (the tool in hand), clock: {seconds, total, emergency}, view: "first" | "third", sound: boolean} */
  drawStatus(state) {
    const p = this.status;
    const g = p.g;
    p.clear();
    p.box();
    const n = state.nearest;
    const zone = n ? n.zone : "none";
    g.fillStyle = ZONE_COLOURS[zone];
    g.fillRect(20, 20, 18, 120);
    g.fillStyle = "#ffffff";
    g.font = "bold 26px sans-serif";
    g.fillText("Nearest live part", 54, 48);
    if (n) {
      g.font = "bold 44px sans-serif";
      g.fillStyle = ZONE_COLOURS[zone];
      g.fillText(`${n.distance.toFixed(2)} m`, 54, 100);
      g.font = "22px sans-serif";
      g.fillStyle = "#cfd8dc";
      g.fillText(n.label.slice(0, 40), 54, 134);
      g.fillStyle = ZONE_COLOURS[zone];
      if (zone === "vicinity") {
        g.font = "bold 18px sans-serif";
        g.fillText("VICINITY ZONE: keep out unless", 230, 86);
        g.fillText("your task needs it (PPE)", 230, 108);
      } else {
        g.font = "bold 22px sans-serif";
        g.fillText({ safe: "SAFE", live: "LIVE WORKING ZONE!" }[zone], 230, 100);
      }
    } else {
      g.font = "24px sans-serif";
      g.fillText("none in range", 54, 100);
    }
    g.fillStyle = "#b0bec5";
    g.font = "bold 20px sans-serif";
    g.fillText("EQUIPPED (I = inventory)", 20, 180);
    // Tool in hand (1-9 or the mouse wheel select it, Q = last tool, X uses it).
    g.fillStyle = state.held ? "#00e5ff" : "#78909c";
    g.font = "bold 16px sans-serif";
    const [handTop, handBottom] = handLines(state.held);
    if (handTop) g.fillText(handTop, 282, 160);
    g.fillText(handBottom, 282, 180);
    const items = state.items ?? [];
    if (items.length) {
      // One icon per equipped item (two rows of up to 11); unsuitable items are struck through in red.
      items.slice(0, 22).forEach((item, i) => drawIcon(g, item.id, 20 + (i % 11) * 47, 192 + Math.floor(i / 11) * 46, 40, { dark: true, unsafe: item.unsafe }));
      const at = items.slice(0, 22).findIndex((item) => item.id === state.held?.id);
      if (at >= 0) { // the tool in hand gets a cyan frame
        g.strokeStyle = "#00e5ff";
        g.lineWidth = 3;
        g.strokeRect(20 + (at % 11) * 47 - 3, 192 + Math.floor(at / 11) * 46 - 3, 46, 46);
      }
    } else {
      g.fillStyle = "#ffffff";
      g.font = "20px sans-serif";
      g.fillText("nothing", 20, 208);
    }
    // Toggles: view mode (V) and sound (M).
    if (state.view) drawIcon(g, state.view === "first" ? "view_first" : "view_third", 512, 14, 32, { dark: true });
    if (state.sound !== undefined) drawIcon(g, state.sound ? "sound_on" : "sound_off", 512, 54, 32, { dark: true, active: state.sound });
    const c = state.clock;
    if (c && Number.isFinite(c.seconds)) {
      const t = Math.ceil(c.seconds);
      const text = `${String(Math.floor(t / 60)).padStart(2, "0")}:${String(t % 60).padStart(2, "0")}`;
      const low = c.seconds < Math.min(60, c.total * 0.25);
      g.fillStyle = c.emergency ? "#ff5252" : low ? "#ffb300" : "#ffffff";
      g.font = "bold 34px sans-serif";
      g.fillText(`⏱ ${text}`, 20, 310);
      g.font = "20px sans-serif";
      g.fillStyle = "#b0bec5";
      g.fillText(c.emergency ? "emergency countdown" : "route clock", 170, 308);
    }
    p.commit();
  }

  /** Prompt under the crosshair for the aimed object ("E: …"); empty hides it. `primary` = the current step. */
  setPrompt(text, primary = false) {
    const key = `${text}|${primary}`;
    if (key === this.promptText) return;
    this.promptText = key;
    this.drawCross(Boolean(text));
    const p = this.prompt;
    p.mesh.visible = Boolean(text);
    if (!text) return;
    p.clear();
    p.g.font = "bold 34px sans-serif";
    const width = Math.min(p.g.measureText(text).width + 40, p.canvas.width);
    p.g.fillStyle = primary ? "rgba(0,120,140,0.88)" : "rgba(12,18,28,0.78)";
    p.g.beginPath();
    p.g.roundRect((p.canvas.width - width) / 2, 0, width, 64, 14);
    p.g.fill();
    p.g.fillStyle = "#ffffff";
    p.g.textAlign = "center";
    p.g.fillText(text, p.canvas.width / 2, 44, p.canvas.width - 40);
    p.g.textAlign = "left";
    p.commit();
  }

  /** Show a message at the bottom; kind: info | success | warning | danger. */
  say(text, kind = "info", seconds = 4) {
    const colours = { info: "rgba(21,101,192,0.88)", success: "rgba(46,125,50,0.9)", warning: "rgba(239,108,0,0.9)", danger: "rgba(183,28,28,0.92)" };
    const p = this.message;
    p.clear();
    p.box(colours[kind]);
    p.g.fillStyle = "#ffffff";
    p.g.font = "bold 36px sans-serif";
    wrap(p.g, text, 32, 62, 1336, 44);
    p.commit();
    p.mesh.visible = true;
    this.messageTime = seconds;
  }

  /** Red full-view flash for a violation. */
  alarm() {
    this.flashColour("rgba(229,57,53,0.45)", 0.6);
  }

  /** Full-view flash in `colour` for `seconds`; `flicker` makes it strobe (electrocution, on the capped schedule of
   * flash.js: at most 3 flashes a second). */
  flashColour(colour, seconds, flicker = false) {
    const p = this.flash;
    p.clear();
    p.g.fillStyle = colour;
    p.g.fillRect(0, 0, 16, 16);
    p.commit();
    p.mesh.visible = true;
    this.flashTime = seconds;
    this.flashElapsed = 0;
    this.flashLength = seconds;
    this.flicker = flicker;
  }

  /** Electrocution flash: the white-blue strobe, or with "Reduce flashing" a steady red fade (flash.js). */
  electrocuted(seconds = FLASH_SECONDS) {
    this.flashColour(flashColour(this.reduceFlash), seconds, true);
  }

  /** Black overlay with opacity `alpha` (0 = none): death fade-out and fade-in. */
  fade(alpha) {
    const p = this.fader;
    if (!p.drawn) {
      p.g.fillStyle = "#000";
      p.g.fillRect(0, 0, 16, 16);
      p.commit();
      p.drawn = true;
    }
    p.mesh.material.opacity = Math.min(Math.max(alpha, 0), 1);
    p.mesh.visible = alpha > 0.001;
  }

  update(dt) {
    if (this.messageTime > 0 && (this.messageTime -= dt) <= 0) this.message.mesh.visible = false;
    if (this.flashTime > 0 && (this.flashTime -= dt) <= 0) this.flash.mesh.visible = false;
    if (this.flashTime > 0) {
      this.flashElapsed += dt;
      this.flash.mesh.material.opacity = this.flicker
        ? flashOpacity(this.flashElapsed, { reduced: this.reduceFlash, seconds: this.flashLength })
        : Math.min(1, this.flashTime / 0.3);
    }
  }

  /** Live viewfinder of the thermographic camera: `view` as for thermal.js drawViewfinder, or null to hide it. */
  drawViewfinder(view) {
    const p = this.viewfinder;
    p.mesh.visible = Boolean(view) && this.visible !== false;
    if (!view) return;
    drawViewfinder(p.g, p.canvas.width, p.canvas.height, view);
    p.commit();
  }

  /** Show or hide the in-scene legend (hidden on flat screen while the HTML task panel is shown; kept for VR). */
  showLegend(on) {
    this.legendShown = on;
    this.legend.mesh.visible = on && this.visible !== false;
  }

  setVisible(visible) {
    this.visible = visible;
    for (const p of [this.status, this.cross]) p.mesh.visible = visible;
    this.legend.mesh.visible = visible && this.legendShown !== false;
    if (!visible) this.prompt.mesh.visible = this.viewfinder.mesh.visible = false;
    if (!visible) this.message.mesh.visible = this.flash.mesh.visible = false;
  }
}

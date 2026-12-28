// False-colour thermal images (pure: draws on any 2D canvas context, no three.js): the C06 panel thermogram and the C12 live viewfinder.
// The temperatures illustrate the case text ("one terminal shows 78 °C, far above the others"); they are an
// example reading, not a normative limit, so the image labels only what was measured (max and ΔT).

export const THERMOGRAM = {
  minC: 20,
  maxC: 80,
  ambientC: 24.5, // panel surface away from the terminals
  // Terminal row seen through the IR window (u, v in [0, 1] of the image; v = 0 at the top).
  terminals: [
    { label: "T1", u: 0.25, v: 0.3, c: 78.4 }, // the loose connection (terminals of a 240 V circuit)
    { label: "T2", u: 0.5, v: 0.3, c: 41.2 },
    { label: "T3", u: 0.75, v: 0.3, c: 40.6 },
  ],
};

/** Hottest terminal, and its ΔT to the warmest other terminal (K). */
export function hotSpot(t = THERMOGRAM) {
  const sorted = [...t.terminals].sort((a, b) => b.c - a.c);
  return { ...sorted[0], deltaK: sorted[0].c - sorted[1].c, neighbour: sorted[1] };
}

/** Temperature (°C) at (u, v): ambient, a little warmer towards the top, plus a warm blob around each terminal. */
export function temperatureAt(u, v, t = THERMOGRAM) {
  let c = t.ambientC + 3 * (1 - v);
  for (const k of t.terminals) {
    const d2 = ((u - k.u) / 0.07) ** 2 + ((v - k.v) / 0.05) ** 2;
    c = Math.max(c, t.ambientC + (k.c - t.ambientC) * Math.exp(-d2));
  }
  return c;
}

const IRON = [ // "iron" palette stops: black, purple, red, orange, yellow, white
  [0, [0, 0, 20]], [0.25, [90, 0, 140]], [0.5, [205, 30, 60]], [0.7, [250, 120, 0]], [0.88, [255, 220, 40]], [1, [255, 255, 235]],
];

/** Iron-palette colour for x in [0, 1] as [r, g, b]. */
export function ironColour(x) {
  const v = Math.min(Math.max(x, 0), 1);
  for (let i = 1; i < IRON.length; i++) {
    const [x1, c1] = IRON[i];
    const [x0, c0] = IRON[i - 1];
    if (v <= x1) {
      const f = (v - x0) / (x1 - x0);
      return c0.map((a, j) => Math.round(a + (c1[j] - a) * f));
    }
  }
  return IRON.at(-1)[1];
}

const css = ([r, g, b]) => `rgb(${r},${g},${b})`;

/**
 * Draw the thermogram on a 2D context of size w × h: the image (left), a colour scale with °C labels (right)
 * and the readings. Uses only fillRect/fillText/strokeRect, cell by cell.
 */
export function drawThermogram(g, w, h, t = THERMOGRAM, cell = 4) {
  const scaleW = Math.round(w * 0.22);
  const imgW = w - scaleW;
  const norm = (c) => (c - t.minC) / (t.maxC - t.minC);
  g.fillStyle = "#000";
  g.fillRect(0, 0, w, h);
  for (let y = 0; y < h; y += cell) {
    for (let x = 0; x < imgW; x += cell) {
      g.fillStyle = css(ironColour(norm(temperatureAt((x + cell / 2) / imgW, (y + cell / 2) / h, t))));
      g.fillRect(x, y, cell, cell);
    }
  }
  const spot = hotSpot(t);
  const sx = spot.u * imgW;
  const sy = spot.v * h;
  g.strokeStyle = "#ffffff";
  g.lineWidth = 3;
  g.strokeRect(sx - 18, sy - 18, 36, 36); // crosshair box on the hot spot
  g.font = "bold 18px sans-serif";
  g.textAlign = "center";
  g.fillStyle = "#ffffff";
  for (const k of t.terminals) {
    g.fillText(k.label, k.u * imgW, k.v * h - 28);
    g.fillText(k.c.toFixed(1), k.u * imgW, k.v * h + 40);
  }
  g.textAlign = "left";
  g.font = "bold 26px sans-serif";
  g.fillText(`Max ${spot.c.toFixed(1)} °C (${spot.label})`, 10, 34);
  g.font = "bold 22px sans-serif";
  g.fillText(`ΔT ${spot.deltaK.toFixed(1)} K vs terminal ${spot.neighbour.label}`, 10, 64);
  g.font = "18px sans-serif";
  g.fillText("Thermal image through the IR window", 10, h - 14);
  // Colour scale bar with labels.
  const barX = imgW + 12;
  const barW = 24;
  const top = 40;
  const bottom = h - 40;
  for (let y = top; y < bottom; y += 2) {
    g.fillStyle = css(ironColour(1 - (y - top) / (bottom - top)));
    g.fillRect(barX, y, barW, 2);
  }
  g.fillStyle = "#ffffff";
  g.font = "18px sans-serif";
  for (let c = t.minC; c <= t.maxC; c += 10) {
    const y = bottom - ((c - t.minC) / (t.maxC - t.minC)) * (bottom - top);
    g.fillRect(barX + barW, y - 1, 6, 2);
    g.fillText(`${c}`, barX + barW + 8, y + 6);
  }
  g.fillText("°C", barX, top - 12);
}

// ---- C12: live viewfinder of the thermographic camera (docs/safety-basis.md § Thermography of a loose bolted joint) ----
// The readings come from the case's `thermal` block and the bands from the pool's `thermography` (cases/pool.yaml).

/** The hottest phase of a case's `thermal` block against the warmest other phase (the reference) and ambient. */
export function jointReading(thermal) {
  const sorted = [...thermal.phases].sort((a, b) => b.c - a.c);
  const [hot, reference] = sorted;
  return {
    hot,
    reference,
    deltaK: hot.c - reference.c,
    aboveAmbientK: hot.c - thermal.ambient_c,
    ambientC: thermal.ambient_c,
    loadPct: thermal.load_pct,
  };
}

/**
 * Severity band (from `thermography.bands`) for a temperature rise `deltaK` over a similar component: the first band
 * whose upper limit holds it (`below_k` excludes the limit, `up_to_k` includes it), else the last (open) band. A joint
 * at `hotC` above `critical_above_c` is in the last band whatever its ΔT.
 */
export function deltaClass(deltaK, thermography, hotC = -Infinity) {
  const { bands } = thermography;
  if (hotC > thermography.critical_above_c) return bands.at(-1);
  return bands.find((b) => (b.below_k != null && deltaK < b.below_k) || (b.up_to_k != null && deltaK <= b.up_to_k)) ?? bands.at(-1);
}

/** Fraction of the view width the camera image covers (main.js projects the spots into it). */
export const VIEWFINDER_CROP = 0.6;
/** Width / height of the image part of the 480 × 360 hud.js viewfinder canvas. */
export const VIEWFINDER_ASPECT = (480 * 0.84) / 360;

/** A spot's blob radius in u at `distance` metres from the eye: 0.18 / distance, clamped to [0.015, 0.1]. */
export function viewfinderSpotRadius(distance) {
  return Math.min(Math.max(0.18 / distance, 0.015), 0.1);
}

/**
 * The viewfinder's `view` for drawViewfinder from the visible `spots` (already in u, v), the `ambientC` of the station
 * they belong to and whether its reading is `saved`: the colour scale (from ambient down to its ten, up to 5 °C above
 * the hottest spot or ambient + 20, rounded up to ten) and the bottom hint.
 */
export function viewfinderViewFor(spots, ambientC, saved) {
  const hottest = Math.max(ambientC + 20, ...spots.map((sp) => sp.c));
  return {
    ambientC, minC: Math.floor(ambientC / 10) * 10, maxC: Math.ceil((hottest + 5) / 10) * 10, aspect: VIEWFINDER_ASPECT, spots, saved,
    hint: saved ? "Reading stored with ambient and load." : spots.length ? "Compare the phases. X saves the reading." : "Point the camera at the equipment.",
  };
}

/** Temperature (°C) at (u, v) of the viewfinder: ambient (a little warmer at the bottom) plus a blob per spot. */
export function viewfinderTemperature(u, v, view) {
  let c = view.ambientC + 1.5 * v;
  for (const s of view.spots) {
    const d2 = ((u - s.u) / s.r) ** 2 + ((v - s.v) / (s.r * view.aspect)) ** 2;
    c = Math.max(c, view.ambientC + (s.c - view.ambientC) * Math.exp(-d2));
  }
  return c;
}

const TAG_FONT_PX = 16;
const READOUT_FONT_PX = 15;
const TAG_GAP_PX = 6;

/** Text width in px on `g` with its current font; a fixed estimate where the context cannot measure (Node tests). */
function textWidth(g, text, px) {
  const width = g.measureText?.(text)?.width;
  return Number.isFinite(width) ? width : text.length * px * 0.6;
}

/**
 * Where the viewfinder writes each phase (pure). `spots` as for drawViewfinder, `imgW` × `h` the image part,
 * `measure(text, px)` the text width. Returns
 * - `tags`: the label of each visible spot above its blob, {label, x (centre), y (baseline), w}, pushed apart
 *   left to right so no two overlap however close the blobs are (far away, the phases sit a few pixels apart);
 * - `readouts`: one fixed slot per spot in the row at the bottom, ordered by label, {label, text, x (centre), y, w}:
 *   "L2 95.0 °C", or "L2 --" while the spot is out of the image, so the readings never run together.
 */
export function viewfinderLabels(spots, imgW, h, measure) {
  const inside = (s) => s.u >= 0 && s.u <= 1 && s.v >= 0 && s.v <= 1;
  const tags = spots.filter(inside).sort((a, b) => a.u - b.u).map((s) => {
    const w = measure(s.label, TAG_FONT_PX);
    return { label: s.label, x: s.u * imgW, y: Math.min(Math.max(s.v * h - 22, TAG_FONT_PX + 2), h - 64), w };
  });
  // Sweep right, then back left from the image edge, keeping the gap; a row that cannot fit starts at the left edge.
  for (let i = 1; i < tags.length; i++) {
    const min = tags[i - 1].x + (tags[i - 1].w + tags[i].w) / 2 + TAG_GAP_PX;
    if (tags[i].x < min) tags[i].x = min;
  }
  for (let i = tags.length - 1; i >= 0; i--) {
    const max = i === tags.length - 1 ? imgW - 4 - tags[i].w / 2 : tags[i + 1].x - (tags[i].w + tags[i + 1].w) / 2 - TAG_GAP_PX;
    if (tags[i].x > max) tags[i].x = max;
  }
  for (let i = 0; i < tags.length; i++) {
    const min = i === 0 ? 4 + tags[0].w / 2 : tags[i - 1].x + (tags[i - 1].w + tags[i].w) / 2 + TAG_GAP_PX;
    if (tags[i].x < min) tags[i].x = min;
  }
  const ordered = [...spots].sort((a, b) => a.label.localeCompare(b.label));
  const slot = imgW / Math.max(ordered.length, 1);
  const readouts = ordered.map((s, i) => {
    const text = inside(s) ? `${s.label} ${s.c.toFixed(1)} °C` : `${s.label} --`;
    return { label: s.label, text, x: (i + 0.5) * slot, y: h - 36, w: measure(text, READOUT_FONT_PX) };
  });
  return { tags, readouts };
}

/**
 * Draw the live viewfinder on a 2D context of size w × h. `view` = {ambientC, minC, maxC, aspect (w/h of the image),
 * spots: [{label, u, v, r, c}] (u, v in [0, 1], v = 0 at the top; r = blob radius in u), saved (the reading is
 * stored), hint (bottom line)}. Shows the heat map with a scale bar, each visible spot's label over its blob and its
 * temperature in a fixed readout row (viewfinderLabels), and the camera's ΔT between the hottest and the warmest
 * other visible spot (no classification: the player does that). Uses only fillRect/fillText/strokeRect.
 */
export function drawViewfinder(g, w, h, view, cell = 6) {
  const scaleW = Math.round(w * 0.16);
  const imgW = w - scaleW;
  const norm = (c) => (c - view.minC) / (view.maxC - view.minC);
  g.fillStyle = "#000";
  g.fillRect(0, 0, w, h);
  for (let y = 0; y < h; y += cell) {
    for (let x = 0; x < imgW; x += cell) {
      g.fillStyle = css(ironColour(norm(viewfinderTemperature((x + cell / 2) / imgW, (y + cell / 2) / h, view))));
      g.fillRect(x, y, cell, cell);
    }
  }
  g.strokeStyle = "rgba(255,255,255,0.8)";
  g.lineWidth = 2;
  g.strokeRect(imgW / 2 - 14, h / 2 - 14, 28, 28); // centre spot meter
  const visible = view.spots.filter((s) => s.u >= 0 && s.u <= 1 && s.v >= 0 && s.v <= 1).sort((a, b) => b.c - a.c);
  const fonts = { [TAG_FONT_PX]: `bold ${TAG_FONT_PX}px sans-serif`, [READOUT_FONT_PX]: `bold ${READOUT_FONT_PX}px sans-serif` };
  const measure = (text, px) => {
    g.font = fonts[px];
    return textWidth(g, text, px);
  };
  const { tags, readouts } = viewfinderLabels(view.spots, imgW, h, measure);
  g.textAlign = "center";
  g.font = fonts[TAG_FONT_PX];
  g.fillStyle = "#ffffff";
  for (const t of tags) g.fillText(t.label, t.x, t.y);
  if (readouts.length) {
    g.fillStyle = "rgba(0,0,0,0.6)"; // backing for the readout row, legible over any colour
    g.fillRect(0, h - 36 - READOUT_FONT_PX - 4, imgW, READOUT_FONT_PX + 10);
    g.fillStyle = "#ffffff";
    g.font = fonts[READOUT_FONT_PX];
    for (const r of readouts) g.fillText(r.text, r.x, r.y);
  }
  g.textAlign = "left";
  g.font = "bold 20px sans-serif";
  if (visible.length) g.fillText(`Max ${visible[0].c.toFixed(1)} °C (${visible[0].label})`, 10, 28);
  else g.fillText(`Background ${view.ambientC.toFixed(0)} °C`, 10, 28);
  g.font = "bold 17px sans-serif";
  if (visible.length > 1) g.fillText(`ΔT ${(visible[0].c - visible[1].c).toFixed(1)} K vs ${visible[1].label}`, 10, 52);
  if (view.saved) {
    g.fillStyle = "#00e676";
    g.fillText("● Reading saved", 10, visible.length > 1 ? 76 : 52);
  }
  g.fillStyle = "#ffffff";
  g.font = "15px sans-serif";
  g.fillText(view.hint ?? "", 10, h - 10);
  const barX = imgW + 8;
  const barW = 16;
  const top = 30;
  const bottom = h - 30;
  for (let y = top; y < bottom; y += 2) {
    g.fillStyle = css(ironColour(1 - (y - top) / (bottom - top)));
    g.fillRect(barX, y, barW, 2);
  }
  g.fillStyle = "#ffffff";
  g.font = "14px sans-serif";
  const span = view.maxC - view.minC;
  const stepC = span > 60 ? 20 : 10;
  for (let c = Math.ceil(view.minC / stepC) * stepC; c <= view.maxC; c += stepC) {
    const y = bottom - ((c - view.minC) / span) * (bottom - top);
    g.fillRect(barX + barW, y - 1, 4, 2);
    g.fillText(`${c}`, barX + barW + 6, y + 5);
  }
  g.fillText("°C", barX, top - 10);
}

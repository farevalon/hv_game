// False-colour thermal image of the C06 panel (pure: draws on any 2D canvas context, no three.js).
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

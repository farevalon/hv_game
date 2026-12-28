// Draws a scadaModel() (scada.js) on any 2D canvas context: header, single-line diagram and alarm list.
// Pure drawing (no three.js, no DOM lookups): stations.js uses it for the kiosk screen texture, ui.js for the
// full-screen view, and tests/js run it in Node with a fake context.

const BG = "#0d1b24";
const PANEL = "#132733";
const GRID = "#1d3a4a";
const TEXT = "#d7e3ea";
const MUTED = "#7f98a6";
const DEAD = "#5f7682";
const ALERT = "#ff5252";
const AMBER = "#ffb300";
/** Display colours of energised lines per voltage key (SCADA convention, not a safety value). */
const LIVE = { hv24: "#ff6e6e", lv460: "#ffab40", lv240: "#ffee58" };
const SEVERITY = { trip: ALERT, alarm: ALERT, warning: AMBER, info: "#4fc3f7" };

/** Positions of the diagram devices in the diagram area (u across, v down, both 0..1). */
const POS = {
  feeder24: { u: 0.1, v: 0.02 }, q1: { u: 0.1, v: 0.1 }, q2: { u: 0.1, v: 0.2 },
  bus24: { v: 0.3, from: 0.04, to: 0.96 },
  f3: { u: 0.3, v: 0.39, end: 0.47 }, t1: { u: 0.52, v: 0.44, end: 0.58 },
  bus460: { v: 0.58, from: 0.04, to: 0.96 },
  f5: { u: 0.1, v: 0.67, end: 0.75 }, panel: { u: 0.3, v: 0.67, end: 0.75 }, t2: { u: 0.54, v: 0.71, end: 0.84 },
  bus240: { v: 0.84, from: 0.44, to: 0.96 },
};
/** The work bay per busbar. `stacked`: its label in two lines, as one line would run into the alarm list; on the 240 V
 * busbar there is no room above it, but more to the left. */
const BAY = {
  bus24: { u: 0.78, v: 0.39, end: 0.47, stacked: true }, bus460: { u: 0.78, v: 0.67, end: 0.75, stacked: true },
  bus240: { u: 0.7, v: 0.9, end: 0.97, stacked: false },
};

/** m:ss for a clock in seconds. */
function clockText(seconds) {
  if (!Number.isFinite(seconds)) return "–";
  const s = Math.max(0, Math.ceil(seconds));
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
}

/** Split `text` into lines that fit `width` at the current font, at most `max` lines (the last one ellipsised). */
export function wrap(ctx, text, width, max = 2) {
  const words = String(text).split(/\s+/).filter(Boolean);
  const lines = [];
  let line = "";
  for (const word of words) {
    const next = line ? `${line} ${word}` : word;
    if (ctx.measureText(next).width <= width || !line) line = next;
    else {
      lines.push(line);
      line = word;
    }
  }
  if (line) lines.push(line);
  if (lines.length > max) {
    lines.length = max;
    let last = lines[max - 1];
    while (last.length > 1 && ctx.measureText(`${last}…`).width > width) last = last.slice(0, -1);
    lines[max - 1] = `${last}…`;
  }
  return lines;
}

function colour(device, energised = device.energised) {
  return energised ? LIVE[device.voltage] ?? TEXT : DEAD;
}

/**
 * Line style of a device ({stroke, dashed}): solid in its voltage colour when energised, dashed in that colour when
 * switched off but not proven dead (`unproven`), grey only when proven dead. `below` gives the style beyond the
 * device's own switch.
 */
function look(device, below = false) {
  const unproven = below ? device.unprovenBelow : device.unproven;
  const energised = below ? device.energised && (device.state === null || device.state === "closed") : device.energised;
  if (unproven) return { stroke: colour(device, true), dashed: true };
  return { stroke: colour(device, energised), dashed: false };
}

/**
 * Draw `model` (a scadaModel()) into a w × h area of `ctx`. `blink` (boolean) flashes active alarms and the
 * emergency tag; callers toggle it a few times a second.
 */
export function drawScada(ctx, model, w, h, { blink = false } = {}) {
  const unit = Math.min(w / 2, h);
  const font = (size, bold = false) => `${bold ? "bold " : ""}${Math.round(size * unit)}px system-ui, "Segoe UI", sans-serif`;
  ctx.save();
  ctx.fillStyle = BG;
  ctx.fillRect(0, 0, w, h);

  // Header: title, station progress and the running clock.
  const head = Math.round(h * 0.09);
  ctx.fillStyle = PANEL;
  ctx.fillRect(0, 0, w, head);
  ctx.textBaseline = "middle";
  ctx.textAlign = "left";
  ctx.fillStyle = TEXT;
  ctx.font = font(0.042, true);
  ctx.fillText(model.title, unit * 0.03, head / 2);
  ctx.textAlign = "right";
  const s = model.status;
  const where = s.finished ? "Route finished" : `Station ${s.station} of ${s.total}`;
  ctx.fillStyle = s.emergency ? (blink ? ALERT : AMBER) : TEXT;
  ctx.fillText(`${s.emergency ? "EMERGENCY · " : ""}${where} · ${clockText(s.clockSeconds)}`, w - unit * 0.03, head / 2);

  // Diagram (left 60 %) and alarm list (right 40 %).
  const split = Math.round(w * 0.6);
  drawDiagram(ctx, model, { x: unit * 0.02, y: head + unit * 0.02, w: split - unit * 0.04, h: h - head - unit * 0.1 }, unit, font);
  drawLegend(ctx, { x: unit * 0.03, y: h - unit * 0.04 }, unit, font);
  drawAlarms(ctx, model, { x: split, y: head, w: w - split, h: h - head }, unit, font, blink);
  ctx.restore();
}

function drawDiagram(ctx, model, area, unit, font) {
  const d = model.devices;
  const X = (u) => area.x + u * area.w;
  const Y = (v) => area.y + v * area.h;
  const size = unit * 0.035; // switch symbol size
  const lw = Math.max(2, unit * 0.008);
  const line = (x1, y1, x2, y2, stroke, dashed = false, width = lw) => {
    ctx.strokeStyle = stroke;
    ctx.lineWidth = width;
    ctx.setLineDash(dashed ? [lw * 2, lw * 2] : []);
    ctx.beginPath();
    ctx.moveTo(x1, y1);
    ctx.lineTo(x2, y2);
    ctx.stroke();
    ctx.setLineDash([]);
  };
  const label = (text, x, y, { align = "left", colour: fill = TEXT, bold = false, scale = 0.03 } = {}) => {
    ctx.font = font(scale, bold);
    ctx.textAlign = align;
    ctx.textBaseline = "middle";
    ctx.fillStyle = fill;
    ctx.fillText(text, x, y);
  };
  const flags = (device, x, y, align = "left") => {
    device.flags.forEach((f, i) => label(f, x, y + (i + 1) * unit * 0.034, { align, colour: /not proven/.test(f) ? AMBER : /ISOLATED|EARTHED|LOCKED/.test(f) ? "#81c784" : ALERT, bold: true, scale: 0.026 }));
  };
  /**
   * Breaker (square: filled closed, hollow open, amber when tripped) or disconnector (blade) at (x, y). A work bay's
   * supply side (the segment and fixed contact above its switch) keeps the busbar's look: isolating the bay makes
   * only the part below the switch dead.
   */
  const switchSymbol = (device, x, y) => {
    const { stroke: up, dashed } = look(device.kind === "bay" ? d[device.parent] : device);
    const down = look(device, true);
    if (device.kind === "breaker" || device.kind === "feeder") {
      line(x, y - size * 1.6, x, y - size / 2, up, dashed);
      ctx.lineWidth = lw;
      ctx.strokeStyle = device.state === "tripped" ? AMBER : up;
      ctx.fillStyle = device.state === "closed" ? up : BG;
      ctx.fillRect(x - size / 2, y - size / 2, size, size);
      ctx.strokeRect(x - size / 2, y - size / 2, size, size);
      return { y: y + size / 2, ...down };
    }
    // Disconnector or bay switch: a blade, straight when closed, swung out when open.
    line(x, y - size * 1.6, x, y - size * 0.6, up, dashed);
    line(x - size * 0.4, y - size * 0.6, x + size * 0.4, y - size * 0.6, up);
    const closed = device.state === "closed";
    line(x, y + size * 0.6, closed ? x : x + size * 0.9, closed ? y - size * 0.6 : y - size * 0.5, closed ? up : MUTED);
    return { y: y + size * 0.6, ...down };
  };
  const arrow = (x, y, stroke) => {
    ctx.fillStyle = stroke;
    ctx.beginPath();
    ctx.moveTo(x - size * 0.35, y - size * 0.4);
    ctx.lineTo(x + size * 0.35, y - size * 0.4);
    ctx.lineTo(x, y + size * 0.2);
    ctx.closePath();
    ctx.fill();
  };
  const earth = (x, y, stroke) => {
    line(x, y, x + size, y, stroke);
    line(x + size, y, x + size, y + size * 0.5, stroke);
    for (let i = 0; i < 3; i++) line(x + size - size * (0.5 - i * 0.15), y + size * (0.5 + i * 0.2), x + size + size * (0.5 - i * 0.15), y + size * (0.5 + i * 0.2), stroke);
  };
  const transformer = (device, lower, x, y) => {
    const r = size * 0.75;
    ctx.lineWidth = lw;
    for (const [part, cy] of [[device, y - r * 0.55], [lower, y + r * 0.55]]) {
      const style = look(part);
      ctx.strokeStyle = style.stroke;
      ctx.setLineDash(style.dashed ? [lw * 2, lw * 2] : []);
      ctx.beginPath();
      ctx.arc(x, cy, r, 0, Math.PI * 2);
      ctx.stroke();
    }
    ctx.setLineDash([]);
    if (device.flags.length) {
      ctx.strokeStyle = ALERT;
      ctx.strokeRect(x - r * 1.5, y - r * 1.9, r * 3, r * 3.8);
    }
    return r * 1.55;
  };
  const bus = (device, p) => {
    const style = look(device);
    line(X(p.from), Y(p.v), X(p.to), Y(p.v), style.stroke, style.dashed, lw * 2.2);
    label(device.label, X(p.to), Y(p.v) - unit * 0.025, { align: "right", colour: MUTED, scale: 0.026 });
  };
  /** Outgoing feeder or bay: from the busbar down through the switch to an arrow, label on the right (`above`: a line
   * over it). */
  const outgoing = (device, p, name = device.label, above = null) => {
    const x = X(p.u);
    const feed = look(model.devices[device.parent]); // the stub above the switch belongs to the busbar
    line(x, Y(POS[device.parent].v), x, Y(p.v) - size * 1.6, feed.stroke, feed.dashed);
    // Beyond an open or tripped switch (or below a tripped Q2): dashed in its live colour, not proven dead, unless
    // a work bay's steps isolated it.
    const out = switchSymbol(device, x, Y(p.v));
    line(x, out.y, x, Y(p.end), out.stroke, out.dashed);
    arrow(x, Y(p.end), out.stroke);
    if (device.earthed) earth(x, (out.y + Y(p.end)) / 2, "#81c784");
    if (above) label(above, x + size, Y(p.v) - unit * 0.034, { bold: true });
    label(name, x + size, Y(p.v), { bold: device.kind === "bay" });
    flags(device, x + size, Y(p.v));
  };

  // Incoming 24 kV feeder, Q1 and Q2 down to the 24 kV busbar.
  const xIn = X(POS.feeder24.u);
  arrow(xIn, Y(POS.feeder24.v) + size * 0.3, look(d.feeder24).stroke);
  label(d.feeder24.label, xIn + size, Y(POS.feeder24.v) + size * 0.2, { bold: true });
  line(xIn, Y(POS.feeder24.v) + size * 0.5, xIn, Y(POS.q1.v) - size * 1.6, look(d.feeder24).stroke);
  const q1 = switchSymbol(d.q1, xIn, Y(POS.q1.v));
  label(d.q1.label, xIn + size, Y(POS.q1.v));
  line(xIn, q1.y, xIn, Y(POS.q2.v) - size * 1.6, q1.stroke, q1.dashed);
  const q2 = switchSymbol(d.q2, xIn, Y(POS.q2.v));
  label(d.q2.label, xIn + size, Y(POS.q2.v));
  flags(d.q2, xIn + size, Y(POS.q2.v));
  line(xIn, q2.y, xIn, Y(POS.bus24.v), q2.stroke, q2.dashed);
  bus(d.bus24, POS.bus24);

  outgoing(d.f3, POS.f3);
  // T1 down to the 460 V busbar.
  const xT1 = X(POS.t1.u);
  const lineOf = (device, x1, y1, x2, y2) => {
    const style = look(device);
    line(x1, y1, x2, y2, style.stroke, style.dashed);
  };
  lineOf(d.t1, xT1, Y(POS.bus24.v), xT1, Y(POS.t1.v) - size * 1.2);
  const r1 = transformer(d.t1, d.bus460, xT1, Y(POS.t1.v));
  lineOf(d.bus460, xT1, Y(POS.t1.v) + r1 * 0.75, xT1, Y(POS.bus460.v));
  label(d.t1.label, xT1 + size * 1.3, Y(POS.t1.v));
  flags(d.t1, xT1 + size * 1.3, Y(POS.t1.v));
  bus(d.bus460, POS.bus460);
  outgoing(d.f5, POS.f5);
  outgoing(d.panel, POS.panel);
  const xT2 = X(POS.t2.u);
  lineOf(d.t2, xT2, Y(POS.bus460.v), xT2, Y(POS.t2.v) - size * 1.2);
  const r2 = transformer(d.t2, d.bus240, xT2, Y(POS.t2.v));
  lineOf(d.bus240, xT2, Y(POS.t2.v) + r2 * 0.75, xT2, Y(POS.bus240.v));
  label(d.t2.label, xT2 + size * 1.3, Y(POS.t2.v));
  bus(d.bus240, POS.bus240);

  // Work bay of the current case on the busbar of its voltage (the case title is in the task panel).
  if (model.bay) {
    const at = BAY[model.bay.parent];
    if (at.stacked) outgoing(model.bay, at, model.bay.caseId, "WORK BAY");
    else outgoing(model.bay, at, `WORK BAY ${model.bay.caseId}`);
  }
}

function drawLegend(ctx, at, unit, font) {
  ctx.font = font(0.024);
  ctx.textAlign = "left";
  ctx.textBaseline = "middle";
  ctx.fillStyle = MUTED;
  ctx.fillText("■ closed  □ open (amber: tripped)  ─ live (colour = voltage)  ┄ off, not proven dead  ─ grey: isolated", at.x, at.y);
}

function drawAlarms(ctx, model, area, unit, font, blink) {
  const pad = unit * 0.025;
  ctx.fillStyle = PANEL;
  ctx.fillRect(area.x, area.y, area.w, area.h);
  ctx.strokeStyle = GRID;
  ctx.lineWidth = 2;
  ctx.strokeRect(area.x, area.y, area.w, area.h);
  ctx.textAlign = "left";
  ctx.textBaseline = "top";
  ctx.font = font(0.034, true);
  ctx.fillStyle = model.activeAlarms ? ALERT : TEXT;
  ctx.fillText(`ALARMS AND EVENTS${model.activeAlarms ? ` · ${model.activeAlarms} active` : ""}`, area.x + pad, area.y + pad);
  let y = area.y + pad + unit * 0.06;
  if (!model.alarms.length) {
    ctx.font = font(0.028);
    ctx.fillStyle = MUTED;
    ctx.fillText("No alarms. All systems normal.", area.x + pad, y);
    return;
  }
  const bottom = area.y + area.h - pad - unit * 0.035; // room for the "+ N older" line
  const textW = area.w - pad * 2 - unit * 0.05;
  let shown = 0;
  for (const a of model.alarms) {
    ctx.font = font(0.03, a.state === "active");
    const lines = wrap(ctx, a.state === "logged" || a.state === "active" ? a.text : `${a.text} (${a.state})`, textW, 3);
    const rowH = lines.length * unit * 0.036 + unit * 0.016;
    if (y + rowH > bottom) break;
    const tone = SEVERITY[a.severity] ?? TEXT;
    const dim = a.state === "cleared" || a.state === "logged";
    ctx.fillStyle = a.state === "active" ? (blink ? PANEL : tone) : dim ? GRID : tone; // active rows flash their marker
    ctx.fillRect(area.x + pad, y, unit * 0.025, rowH - unit * 0.012);
    ctx.fillStyle = a.state === "cleared" ? MUTED : a.state === "logged" ? "#a9bcc7" : a.state === "active" ? tone : TEXT;
    lines.forEach((text, i) => ctx.fillText(text, area.x + pad + unit * 0.045, y + i * unit * 0.036));
    y += rowH;
    shown += 1;
  }
  // Entries the model capped plus the rows that did not fit the height.
  const more = model.more + model.alarms.length - shown;
  if (more) {
    ctx.font = font(0.024);
    ctx.fillStyle = MUTED;
    ctx.fillText(`+ ${more} older`, area.x + pad, y);
  }
}

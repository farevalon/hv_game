// How to play (T-241): the controls list and the zone meter legend, ONE source for the start and pause screens, so
// the two lists cannot drift (docs/unity-ui.md screen 16, Help). Pure: no DOM, no three.js; ui.js renders it.
import { ZONE_STYLES } from "./palette.js";

/**
 * The controls, in reading order: {keys: [key labels, each drawn as a key cap], text}. Change a key's meaning here
 * only (e.g. Q); the start and pause screens both render this list. A key may have a second line for another
 * context (E on the SCADA screen, T-244).
 */
export const CONTROLS = Object.freeze([
  { keys: ["W", "A", "S", "D"], text: "move" },
  { keys: ["Shift"], text: "walk faster" },
  { keys: ["Mouse"], text: "look around" },
  { keys: ["E"], text: "interact / answer / climb; on the blue flame (if shown): ask the safety assistant" },
  { keys: ["1–4"], text: "answer a question (or click the answer)" },
  { keys: ["E"], text: "on the kiosk's SCADA screen: open it full screen; Esc or E closes it" },
  { keys: ["1–9", "Wheel"], text: "tool in hand" },
  { keys: ["Q"], text: "next tool" },
  { keys: ["X"], text: "use the tool in hand" },
  { keys: ["C"], text: "climb down a ladder" },
  { keys: ["I"], text: "inventory (PPE and tools)" },
  { keys: ["V"], text: "first / third person" },
  { keys: ["M"], text: "sound on/off" },
  { keys: ["T"], text: "task panel" },
  { keys: ["Esc"], text: "pause" },
].map((c) => Object.freeze({ keys: Object.freeze(c.keys), text: c.text })));

const PATTERN_TEXT = { solid: "solid", hatch: "hatched", crosshatch: "cross-hatched", dotted: "dotted" };
const MEANING = {
  safe: "outside every zone",
  vicinity: "keep out unless your task needs it, then only with the PPE",
  live: "never allowed: you are electrocuted",
};

/**
 * The distance meter's legend from palette.js ZONE_STYLES: [{zone, symbol, label, pattern, patternText, colour,
 * meaning}] for safe, vicinity and live. label is the meter's word up to the first ":" ("VICINITY ZONE").
 */
export function zoneLegend() {
  return ["safe", "vicinity", "live"].map((zone) => {
    const style = ZONE_STYLES[zone];
    return {
      zone,
      symbol: style.symbol,
      label: style.word.split(":")[0].trim(),
      pattern: style.pattern,
      patternText: PATTERN_TEXT[style.pattern],
      colour: style.colour,
      meaning: MEANING[zone],
    };
  });
}

function escape(text) {
  return String(text).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
}

/** The controls as <li> items (key caps plus text) for a <ul class="keys">. */
export function controlsHtml(controls = CONTROLS) {
  return controls
    .map((c) => `<li>${c.keys.map((k) => `<kbd>${escape(k)}</kbd>`).join(" ")} <span>${escape(c.text)}</span></li>`)
    .join("");
}

/** The zone legend as <li> items: a patterned badge (symbol and word, classes of style.css) and its meaning. */
export function zoneLegendHtml(legend = zoneLegend()) {
  return legend
    .map((z) => `<li><b class="zone-badge ${z.zone}">${escape(z.symbol)} ${escape(z.label)}</b>
      <span>${escape(z.patternText)}: ${escape(z.meaning)}</span></li>`)
    .join("");
}

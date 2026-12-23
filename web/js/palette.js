// Colour-blind-safe palette of the game UI (T-231): the Okabe-Ito tokens and contrast table of docs/unity-ui.md
// (#palette), in one place for the HUD canvas, the task panel (as CSS custom properties) and the Guide-me markers,
// so Unity (version 2.0) uses the same values. Pure: no DOM, no three.js. Colour is never the only signal: every
// zone and the low clock also get a pattern or symbol and a word (zoneStyle, clockStyle).

/** The tokens, named as the USS custom properties of docs/unity-ui.md without the leading "--". */
export const PALETTE = Object.freeze({
  panel: "#0C121C", // HUD and task panel background (panels at least 85 % opaque)
  "zone-safe": "#009E73", // bluish green: SAFE, done, ✓
  "zone-vicinity": "#E69F00", // orange: VICINITY ZONE, warning, low clock
  "zone-live": "#D55E00", // vermillion: LIVE WORKING ZONE, danger, missed, outage
  "zone-none": "#9E9E9E", // grey: no live part in range, to do
  "accent-current": "#F0E442", // yellow: current station and step
  "accent-held": "#56B4E9", // sky blue: tool in hand, active crosshair, info
  "fill-info": "#0072B2", // blue: info message fill (white text)
  "fill-success": "#007A59", // dark bluish green: success message fill (white text)
  "fill-danger": "#B34700", // dark vermillion: danger message fill, emergency (white text)
  text: "#FFFFFF",
  "text-muted": "#B0BEC5",
});

/** Opacity of the HUD and task panel backgrounds. At 0.97 every text token keeps >= 4.5:1 over white and over the
 * sky (#BFD4E6); at 0.88 --zone-live drops to 3.5 (tests/js/palette.test.mjs blends it). */
export const PANEL_ALPHA = 0.97;

/** Opacity of the message-line and prompt fills (text keeps >= 4.5:1 over white, the sky and black). */
export const FILL_ALPHA = 0.95;

/** `hex` drawn at `alpha` over the opaque `background` (sRGB blending, as canvas and CSS do): "#RRGGBB". */
export function blend(hex, alpha, background) {
  const ch = (h, i) => Number.parseInt(h.slice(i, i + 2), 16);
  return `#${[1, 3, 5].map((i) => Math.round(alpha * ch(hex, i) + (1 - alpha) * ch(background, i)).toString(16).padStart(2, "0")).join("").toUpperCase()}`;
}

/** The panel colour as an rgba() string at PANEL_ALPHA (or `alpha`). */
export function panelFill(alpha = PANEL_ALPHA) {
  return rgba(PALETTE.panel, alpha);
}

/** "#RRGGBB" → "rgba(r, g, b, alpha)". */
export function rgba(hex, alpha) {
  const [r, g, b] = [1, 3, 5].map((i) => Number.parseInt(hex.slice(i, i + 2), 16));
  return `rgba(${r}, ${g}, ${b}, ${alpha})`;
}

/** WCAG 2.x relative luminance of "#RRGGBB". */
export function relativeLuminance(hex) {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const c = Number.parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** WCAG 2.x contrast ratio of two "#RRGGBB" colours (1 to 21). */
export function contrastRatio(a, b) {
  const [hi, lo] = [relativeLuminance(a), relativeLuminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

/** Text colour for a fill: white on the dark fills (info, success, danger), the panel colour on the light ones. */
export function textOn(fill) {
  return contrastRatio(fill, PALETTE.text) >= contrastRatio(fill, PALETTE.panel) ? PALETTE.text : PALETTE.panel;
}

/**
 * Zone meter states, colour plus pattern plus symbol plus word (docs/unity-ui.md, "Never colour alone"):
 * safe = solid bar, vicinity = diagonal hatching and ⚠, live = cross-hatching and ⛔, none = dotted outline.
 */
export const ZONE_STYLES = Object.freeze({
  safe: { colour: PALETTE["zone-safe"], pattern: "solid", symbol: "✓", word: "SAFE" },
  vicinity: {
    colour: PALETTE["zone-vicinity"], pattern: "hatch", symbol: "⚠",
    word: "VICINITY ZONE: keep out unless your task needs it (PPE)",
  },
  live: { colour: PALETTE["zone-live"], pattern: "crosshatch", symbol: "⛔", word: "LIVE WORKING ZONE!" },
  none: { colour: PALETTE["zone-none"], pattern: "dotted", symbol: "", word: "none in range" },
});

/** Style of a zone ("safe" | "vicinity" | "live"; anything else, e.g. null, is "none"). */
export function zoneStyle(zone) {
  return ZONE_STYLES[zone] ?? ZONE_STYLES.none;
}

/** True when the clock is low: less than min(60 s, 25 % of its total) left (version 1's rule). */
export function clockLow(seconds, total) {
  return Number.isFinite(seconds) && seconds < Math.min(60, total * 0.25);
}

/**
 * How to draw a clock {seconds, total, emergency}: {colour, caption, low, outline (px; 0 = none)}. Low time adds the
 * word LOW TIME to the caption and an outline that pulses with the seconds (2 or 4 px, once a second: far below any
 * flash limit); the emergency countdown is vermillion with its caption.
 */
export function clockStyle({ seconds, total, emergency = false }) {
  const low = clockLow(seconds, total);
  const caption = emergency ? "emergency countdown" : "route clock";
  return {
    colour: emergency ? PALETTE["zone-live"] : low ? PALETTE["zone-vicinity"] : PALETTE.text,
    caption: low ? `${caption} · LOW TIME` : caption,
    low,
    outline: low ? (Math.ceil(seconds) % 2 ? 4 : 2) : 0,
  };
}

/** The palette as CSS custom properties ({"--zone-safe": "#009E73", ...}) for the HTML overlays and task panel. */
export function cssVariables() {
  const vars = Object.fromEntries(Object.entries(PALETTE).map(([name, value]) => [`--${name}`, value]));
  vars["--panel-fill"] = panelFill();
  return vars;
}

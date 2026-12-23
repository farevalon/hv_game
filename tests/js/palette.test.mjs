// Colour-blind-safe palette (web/js/palette.js, T-231): the tokens and contrast table of docs/unity-ui.md, text
// contrast >= 4.5:1 on every fill the game uses, and a pattern or symbol plus a word for each zone and the low clock.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { register } from "node:module";
import {
  PALETTE, PANEL_ALPHA, FILL_ALPHA, ZONE_STYLES, zoneStyle, clockStyle, clockLow, contrastRatio, relativeLuminance,
  textOn, cssVariables, rgba, blend,
} from "../../web/js/palette.js";

const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
register(`data:text/javascript,${encodeURIComponent(`export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`)}`);
const { drawZoneBar } = await import("../../web/js/hud.js");
const { taskPanelHtml } = await import("../../web/js/ui.js");

const read = (path) => readFileSync(new URL(path, import.meta.url), "utf8");
const BLACK = "#000000";
const WHITE = "#FFFFFF";

/** Rows of the contrast table in docs/unity-ui.md: {token, colour, panel, white, black} (numbers or null). */
function docTable() {
  const rows = [];
  for (const line of read("../../docs/unity-ui.md").split("\n")) {
    const m = line.match(/^\| `--([a-z-]+)` \| `(#[0-9A-F]{6})`[^|]*\|[^|]*\| ([\d.]+) \|([^|]*)\|([^|]*)\|/);
    if (m) {
      const num = (s) => (s.trim() ? Number(s) : null);
      rows.push({ token: m[1], colour: m[2], panel: Number(m[3]), white: num(m[4]), black: num(m[5]) });
    }
  }
  return rows;
}

test("the palette module holds exactly the tokens and colours of docs/unity-ui.md (one source for Unity too)", () => {
  const rows = docTable();
  assert.equal(rows.length, 11, "eleven tokens in the table");
  for (const row of rows) assert.equal(PALETTE[row.token], row.colour, row.token);
  assert.equal(PALETTE.panel, "#0C121C");
  assert.deepEqual(Object.keys(PALETTE).sort(), [...rows.map((r) => r.token), "panel"].sort());
});

test("computed contrast ratios match the table (WCAG 2.x relative luminance)", () => {
  for (const row of docTable()) {
    assert.ok(Math.abs(contrastRatio(row.colour, PALETTE.panel) - row.panel) < 0.01, `${row.token} vs panel`);
    if (row.white !== null) assert.ok(Math.abs(contrastRatio(row.colour, WHITE) - row.white) < 0.01, `${row.token} white`);
    if (row.black !== null) assert.ok(Math.abs(contrastRatio(row.colour, BLACK) - row.black) < 0.01, `${row.token} black`);
  }
  assert.equal(relativeLuminance("#000000"), 0);
  assert.equal(relativeLuminance("#FFFFFF"), 1);
  assert.ok(PANEL_ALPHA >= 0.97, "panels at least 97 % opaque (docs/unity-ui.md)");
});

test("coloured text on the dark panel is >= 4.5:1 for every token the HUD and task panel use as text", () => {
  for (const token of ["zone-safe", "zone-vicinity", "zone-live", "zone-none", "accent-current", "accent-held", "text", "text-muted"]) {
    assert.ok(contrastRatio(PALETTE[token], PALETTE.panel) >= 4.5, token);
  }
  assert.ok(contrastRatio(PALETTE["fill-info"], PALETTE.panel) < 4.5, "fill-info blue is a fill, never text on the panel");
});

test("text on every fill is >= 4.5:1: messages, Guide-me badges, start-screen zone badges", () => {
  // Message line (hud.say): info, success, warning (orange, dark text), danger; prompt (fill-info).
  for (const fill of ["fill-info", "fill-success", "zone-vicinity", "fill-danger", "accent-current"]) {
    const text = textOn(PALETTE[fill]);
    assert.ok(contrastRatio(PALETTE[fill], text) >= 4.5, `${fill}: ${contrastRatio(PALETTE[fill], text).toFixed(2)}`);
  }
  assert.equal(textOn(PALETTE["zone-vicinity"]), PALETTE.panel, "the warning message has dark text");
  assert.equal(textOn(PALETTE["fill-danger"]), WHITE);
  // Start-screen zone badges: panel-coloured text on the zone fill and on its light stripes (style.css).
  for (const fill of [PALETTE["zone-safe"], PALETTE["zone-vicinity"], PALETTE["zone-live"], "#F6D58C", "#F2A679"]) {
    assert.ok(contrastRatio(fill, PALETTE.panel) >= 4.5, fill);
  }
  const css = read("../../web/css/style.css").toUpperCase();
  for (const stripe of ["#F6D58C", "#F2A679"]) assert.ok(css.includes(stripe), `style.css uses the checked stripe ${stripe}`);
});

test("each zone has its own colour, pattern, symbol and word (never colour alone)", () => {
  const zones = ["safe", "vicinity", "live", "none"];
  for (const key of ["colour", "pattern", "word"]) {
    assert.equal(new Set(zones.map((z) => ZONE_STYLES[z][key])).size, 4, `${key} differs per zone`);
  }
  assert.deepEqual(zones.map((z) => zoneStyle(z).pattern), ["solid", "hatch", "crosshatch", "dotted"]);
  assert.equal(zoneStyle("vicinity").symbol, "⚠");
  assert.equal(zoneStyle("live").symbol, "⛔");
  assert.equal(zoneStyle("live").word, "LIVE WORKING ZONE!");
  assert.equal(zoneStyle(null), ZONE_STYLES.none);
  assert.equal(zoneStyle("unknown").word, "none in range");
  // In greyscale the bar colours alone still differ in lightness (the pattern is the main cue).
  const grey = zones.map((z) => relativeLuminance(zoneStyle(z).colour));
  for (let i = 0; i < grey.length; i++) for (let j = i + 1; j < grey.length; j++) assert.ok(Math.abs(grey[i] - grey[j]) > 0.03);
});

/** A 2D context that records the method calls drawZoneBar makes (property sets are ignored). */
function recorder() {
  const calls = [];
  const g = new Proxy({}, {
    get: (_, name) => (...args) => calls.push([name, ...args]),
    set: () => true,
  });
  return { g, calls };
}

test("the zone bar is drawn solid, hatched, cross-hatched or dotted", () => {
  const drawn = {};
  for (const zone of ["safe", "vicinity", "live", "none"]) {
    const { g, calls } = recorder();
    drawZoneBar(g, zone, 20, 20, 18, 120);
    drawn[zone] = { lines: calls.filter((c) => c[0] === "lineTo").length, dashed: calls.some((c) => c[0] === "setLineDash"),
      filled: calls.some((c) => c[0] === "fillRect") };
  }
  assert.deepEqual(drawn.safe, { lines: 0, dashed: false, filled: true });
  assert.ok(drawn.vicinity.lines > 5 && drawn.vicinity.filled && !drawn.vicinity.dashed);
  assert.equal(drawn.live.lines, 2 * drawn.vicinity.lines, "cross-hatching: both diagonals");
  assert.deepEqual(drawn.none, { lines: 0, dashed: true, filled: false });
});

test("the low clock gets orange, a pulsing outline and the words LOW TIME; the emergency stays vermillion", () => {
  const normal = clockStyle({ seconds: 300, total: 600, emergency: false });
  assert.deepEqual(normal, { colour: PALETTE.text, caption: "route clock", low: false, outline: 0 });
  const low = clockStyle({ seconds: 59.5, total: 600, emergency: false });
  assert.equal(low.colour, PALETTE["zone-vicinity"]);
  assert.equal(low.caption, "route clock · LOW TIME");
  assert.ok(low.outline > 0);
  assert.notEqual(clockStyle({ seconds: 58.5, total: 600 }).outline, low.outline, "the outline pulses once a second");
  const emergency = clockStyle({ seconds: 20, total: 90, emergency: true });
  assert.equal(emergency.colour, PALETTE["zone-live"]);
  assert.equal(emergency.caption, "emergency countdown · LOW TIME");
  assert.equal(clockStyle({ seconds: 80, total: 90, emergency: true }).caption, "emergency countdown");
  // Version 1's rule: less than min(60 s, 25 % of the total).
  assert.equal(clockLow(29, 120), true);
  assert.equal(clockLow(31, 120), false);
  assert.equal(clockLow(Number.POSITIVE_INFINITY, 120), false);
});

test("the task panel marks a low clock with an outline class and the word LOW", () => {
  const model = (routeSeconds, emergencySeconds = null) => ({
    lives: 3, maxLives: 3, score: 0, routeSeconds, routeTotal: 600, emergencySeconds, emergencyTotal: 90,
    finished: false, route: [], current: null,
  });
  assert.doesNotMatch(taskPanelHtml(model(300)), /tp-low|LOW/);
  assert.match(taskPanelHtml(model(30)), /class="tp-clock tp-low"[^>]*>.*<b>LOW<\/b>/s);
  assert.match(taskPanelHtml(model(300, 10)), /class="tp-emergency tp-low"/);
});

test("version 1's red and green are gone from the HUD, the legend, the markers and the task panel", () => {
  const v1 = /#(e53935|4caf50|ffb300|66bb6a|ef5350|ff5252|2e7d32|b71c1c|a5d6a7|ef9a9a|c62828|ff8a80|ffd400|00e5ff)\b/i;
  for (const file of ["hud.js", "guide.js"]) assert.doesNotMatch(read(`../../web/js/${file}`), v1, file);
  const css = read("../../web/css/style.css");
  const panel = css.slice(css.indexOf("/* Task panel"));
  assert.doesNotMatch(panel, v1, "task panel CSS");
  assert.match(read("../../web/js/icons.js"), /const STRIKE = UI_PALETTE\["zone-live"\]/);
});

test("the palette reaches the CSS as custom properties", () => {
  const vars = cssVariables();
  assert.equal(vars["--zone-safe"], "#009E73");
  assert.equal(vars["--fill-danger"], "#B34700");
  assert.equal(vars["--panel-fill"], rgba(PALETTE.panel, PANEL_ALPHA));
  assert.equal(rgba("#0C121C", 0.5), "rgba(12, 18, 28, 0.5)");
});

const TEXT_TOKENS = ["zone-safe", "zone-vicinity", "zone-live", "zone-none", "accent-current", "accent-held", "text", "text-muted"];
const SKY = "#BFD4E6"; // the scene's sky behind the HUD and task panel
const BACKGROUNDS = ["#FFFFFF", SKY, "#000000"];

test("text tokens keep >= 4.5:1 on the panel at PANEL_ALPHA over white, the sky and black", () => {
  for (const bg of BACKGROUNDS) {
    const panel = blend(PALETTE.panel, PANEL_ALPHA, bg);
    for (const token of TEXT_TOKENS) {
      const ratio = contrastRatio(PALETTE[token], panel);
      assert.ok(ratio >= 4.5, `${token} over ${bg}: ${ratio.toFixed(2)}`);
    }
  }
  // The reviewer's case: at 0.88 over the sky --zone-live fails, so the alpha matters.
  assert.ok(contrastRatio(PALETTE["zone-live"], blend(PALETTE.panel, 0.88, SKY)) < 4.5);
  assert.equal(blend("#000000", 0.5, "#FFFFFF"), "#808080");
});

test("message and prompt fills at FILL_ALPHA keep >= 4.5:1 for their text over white, the sky and black", () => {
  for (const bg of BACKGROUNDS) {
    for (const token of ["fill-info", "fill-success", "zone-vicinity", "fill-danger"]) {
      const ratio = contrastRatio(textOn(PALETTE[token]), blend(PALETTE[token], FILL_ALPHA, bg));
      assert.ok(ratio >= 4.5, `${token} over ${bg}: ${ratio.toFixed(2)}`);
    }
  }
});

test("the current task-panel row is marked by a side bar, not a tinted fill behind coloured text", () => {
  const css = read("../../web/css/style.css");
  const rule = css.split("\n").find((l) => l.startsWith(".tp-route .tp-current, .tp-steps .tp-current {"));
  assert.match(rule, /box-shadow: inset 3px 0 0 var\(--accent-current\)/);
  assert.doesNotMatch(rule, /background/);
});

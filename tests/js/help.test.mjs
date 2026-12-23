// How to play (web/js/help.js, T-241): one controls list for the start and pause screens, the zone legend from
// palette.js, and the pause screen's task summary (taskpanel.js pauseSummary, ui.js pauseTaskHtml).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { CONTROLS, controlsHtml, zoneLegend, zoneLegendHtml } from "../../web/js/help.js";
import { ZONE_STYLES, PALETTE, contrastRatio } from "../../web/js/palette.js";
import { Game } from "../../web/js/game.js";
import { taskPanelModel, pauseSummary } from "../../web/js/taskpanel.js";

const read = (path) => readFileSync(new URL(path, import.meta.url), "utf8");
const html = read("../../web/index.html");

test("the start and pause screens render the controls from help.js, not from their own copies", () => {
  const lists = html.match(/<ul class="keys"[^>]*>(.*?)<\/ul>/gs) ?? [];
  assert.equal(lists.length, 2, "one controls list on the start screen and one on the pause screen");
  for (const list of lists) {
    assert.match(list, /data-controls/);
    assert.doesNotMatch(list, /<li>/, "the list is filled by ui.js from help.js, not written in the HTML");
  }
  assert.ok(html.indexOf("data-controls") < html.indexOf('id="pause"'), "start screen list");
  assert.ok(html.lastIndexOf("data-controls") > html.indexOf('id="pause"'), "pause screen list");
  assert.doesNotMatch(html, /<kbd>Q<\/kbd>/, "the Q line lives only in help.js");
  assert.match(read("../../web/js/ui.js"), /querySelectorAll\("\[data-controls\]"\)\) list\.innerHTML = controlsHtml\(\)/);
});

test("the controls list names each key main.js handles once, Q included", () => {
  const keys = CONTROLS.flatMap((c) => c.keys);
  const twice = keys.filter((k, i) => keys.indexOf(k) !== i);
  assert.deepEqual(twice, ["E"], "no key twice, except E's second line for the SCADA screen");
  for (const key of ["W", "A", "S", "D", "Shift", "E", "1–4", "1–9", "Wheel", "Q", "X", "C", "I", "V", "M", "T", "Esc"]) {
    assert.ok(keys.includes(key), key);
  }
  // Every key code main.js reacts to has a line (Escape → Esc, Digit → 1–9, NEXT_TOOL_KEY → Q).
  const main = read("../../web/js/main.js");
  const codes = new Set([...main.matchAll(/e\.code === "Key([A-Z])"/g)].map((m) => m[1]));
  for (const letter of codes) assert.ok(keys.includes(letter), `main.js handles Key${letter}`);
  assert.match(read("../../web/js/controls.js"), /NEXT_TOOL_KEY = "KeyQ"/);
  assert.equal(CONTROLS.filter((c) => c.keys.includes("Q")).length, 1);
});

test("the help list names the answer keys 1–4 and the SCADA screen controls (T-244)", () => {
  const answer = CONTROLS.find((c) => c.keys.includes("1–4"));
  assert.match(answer.text, /answer a question/);
  const scada = CONTROLS.find((c) => c.keys.includes("E") && /SCADA/.test(c.text));
  assert.ok(scada, "a line for the SCADA screen");
  assert.match(scada.text, /open it full screen/);
  assert.match(scada.text, /Esc or E closes/);
  // main.js really handles them: Digit keys for answers (ui.js), Escape and KeyE close the SCADA view.
  assert.match(read("../../web/js/main.js"), /ui\.open === "scada" && \(e\.code === "Escape" \|\| e\.code === "KeyE"\)/);
  const out = controlsHtml();
  assert.match(out, /<kbd>1–4<\/kbd> <span>answer a question/);
  assert.match(out, /<kbd>E<\/kbd> <span>on the kiosk&#39;s SCADA screen/);
});

test("controlsHtml draws key caps and escapes the text", () => {
  const out = controlsHtml();
  assert.equal(out.match(/<li>/g).length, CONTROLS.length);
  assert.match(out, /<kbd>Q<\/kbd> <span>next tool/);
  assert.match(controlsHtml([{ keys: ["<"], text: "a & b" }]), /<kbd>&lt;<\/kbd> <span>a &amp; b<\/span>/);
});

test("the zone legend comes from palette.js: symbol, short word, pattern and colour", () => {
  const legend = zoneLegend();
  assert.deepEqual(legend.map((z) => `${z.symbol} ${z.label}`), ["✓ SAFE", "⚠ VICINITY ZONE", "⛔ LIVE WORKING ZONE!"]);
  assert.deepEqual(legend.map((z) => z.patternText), ["solid", "hatched", "cross-hatched"]);
  for (const z of legend) {
    assert.equal(z.colour, ZONE_STYLES[z.zone].colour);
    assert.equal(z.pattern, ZONE_STYLES[z.zone].pattern);
    assert.ok(z.meaning);
    // The badges draw panel-coloured text on the zone colour (style.css .zone-badge): >= 4.5:1.
    assert.ok(contrastRatio(z.colour, PALETTE.panel) >= 4.5, z.zone);
  }
  const out = zoneLegendHtml();
  assert.match(out, /class="zone-badge vicinity">⚠ VICINITY ZONE<\/b>/);
  assert.match(out, /class="zone-badge live">⛔ LIVE WORKING ZONE!<\/b>/);
});

const pool = JSON.parse(read("../../web/data/cases.json"));
const plain = (k) => ({
  live: [],
  targets: Object.fromEntries(k.steps.filter((s) => s.type === "interact" || s.type === "use").map((s) => [s.target, { x: 0, y: 1, z: 0 }])),
  approach: { x: 0, z: 0 },
});
function makeGame(ids = ["C01", "C07", "C04"], emergencyId = "E02") {
  const cases = ids.map((id) => pool.cases.find((c) => c.id === id));
  const emergency = emergencyId ? pool.emergencies.find((e) => e.id === emergencyId) : null;
  return new Game({
    pool, cases, stations: cases.map(plain), seed: 1, start: { x: 0, z: 0 },
    emergency, emergencyStation: emergency && plain(emergency),
  });
}

test("pauseSummary: station, case, voltage, goal, current step, needs, progress and clocks from taskPanelModel", () => {
  const game = makeGame();
  const m = taskPanelModel(game);
  const p = pauseSummary(m);
  const first = game.cases[0];
  assert.equal(p.station, `Station 1 of ${m.route.filter((r) => !r.emergency).length}`);
  assert.equal(p.title, first.title);
  assert.equal(p.voltage, pool.voltages[first.voltage].label);
  assert.equal(p.goal, first.briefing);
  assert.deepEqual(p.step, { number: 1, total: first.steps.length, text: first.steps[0].text });
  assert.deepEqual(p.needs, m.current.needs);
  assert.equal(p.done, 0);
  assert.equal(p.outage, 0);
  assert.equal(p.missed, 0);
  assert.equal(p.total, game.cases.length);
  assert.equal(p.stations, 3);
  assert.equal(p.score, game.score);
  assert.equal(p.lives, game.lives);
  assert.equal(p.maxLives, m.maxLives);
  assert.equal(p.routeSeconds, game.routeTime);
  assert.equal(p.routeTotal, game.routeTimeTotal);
  assert.equal(p.emergencySeconds, null);
});

test("pauseSummary: the second step and the emergency entry", () => {
  const game = makeGame();
  const m = taskPanelModel(game);
  m.current.steps[0].status = "done";
  m.current.steps[1].status = "current";
  assert.equal(pauseSummary(m).step.number, 2);
  // An emergency entry is current: "Emergency", with its countdown.
  const em = m.route.findIndex((r) => r.emergency);
  m.route = m.route.map((r, i) => ({ ...r, status: i < em ? "done" : i === em ? "current" : "todo" }));
  Object.assign(m, { emergencySeconds: 30, emergencyTotal: 120 });
  m.current.emergency = true;
  const p = pauseSummary(m);
  assert.equal(p.station, "Emergency");
  assert.equal(p.emergency, true);
  assert.equal(p.done, em);
  assert.equal(p.emergencySeconds, 30);
});

test("pauseSummary and pauseTaskHtml count outage and missed entries apart from done (T-245)", async () => {
  const { pauseTaskHtml } = await import("../../web/js/ui.js");
  const m = taskPanelModel(makeGame());
  const statuses = ["done", "missed", "outage", "current"];
  m.route = m.route.map((r, i) => ({ ...r, status: statuses[i] ?? "todo" }));
  const p = pauseSummary(m);
  assert.deepEqual([p.done, p.outage, p.missed, p.total], [1, 1, 1, 4]);
  assert.match(pauseTaskHtml(p), /Done <b>1 of 4<\/b>, <b>1<\/b> outage, <b>1<\/b> missed/);
  // Only what happened is named.
  assert.doesNotMatch(pauseTaskHtml({ ...p, outage: 0, missed: 0 }), /outage|missed/);
});

test("pauseSummary: game.outage() at the emergency counts an outage, the stations skipped before it as missed", () => {
  const game = makeGame();
  game.caseIndex = game.emergencyIndex; // the stations before it were passed without completing them
  game.outage(); // the rule the emergency countdown calls at 0
  const p = pauseSummary(taskPanelModel(game));
  assert.deepEqual([p.done, p.outage, p.missed], [0, 1, game.emergencyIndex]);
});

test("pauseSummary: a finished run has no station, step or goal", () => {
  const game = makeGame();
  const m = { ...taskPanelModel(game), current: null };
  m.route = m.route.map((r) => ({ ...r, status: "done" }));
  const p = pauseSummary(m);
  assert.equal(p.station, null);
  assert.equal(p.title, null);
  assert.equal(p.step, null);
  assert.equal(p.done, p.total);
});

test("pauseTaskHtml escapes pool text, marks the clocks as stopped and flags low time with a word", async () => {
  const { pauseTaskHtml } = await import("../../web/js/ui.js");
  const p = pauseSummary(taskPanelModel(makeGame()));
  p.title = "<script>x</script>";
  p.goal = "a & b";
  p.routeSeconds = 10;
  const out = pauseTaskHtml(p);
  assert.ok(!out.includes("<script>"));
  assert.match(out, /&lt;script&gt;/);
  assert.match(out, /a &amp; b/);
  assert.match(out, /Step 1 of \d+:/);
  assert.match(out, /Route clock <b>0:10<\/b> <b class="low">LOW<\/b> \(stopped\)/);
  assert.match(out, /Done <b>0 of 4<\/b> \(3 stations \+ the emergency\)/);
  assert.match(pauseTaskHtml({ ...p, title: null }), /route is finished/);
});

test("trapFocus keeps Tab and Shift+Tab inside the pause dialog (T-246)", async () => {
  const { trapFocus } = await import("../../web/js/ui.js");
  const [a, b, c, outside] = ["resume", "restart", "flash", "body"];
  const stops = [a, b, c];
  assert.equal(trapFocus(stops, c, false), a, "Tab on the last stop wraps to the first");
  assert.equal(trapFocus(stops, a, true), c, "Shift+Tab on the first stop wraps to the last");
  assert.equal(trapFocus(stops, a, false), null, "inside: the browser moves the focus");
  assert.equal(trapFocus(stops, b, true), null);
  assert.equal(trapFocus(stops, outside, false), a, "focus outside the dialog comes back in");
  assert.equal(trapFocus(stops, outside, true), c);
  assert.equal(trapFocus([], a, false), null);
  assert.equal(trapFocus([a], a, false), a);
  // The pause card is declared modal, and ui.js traps the focus only while it is open.
  assert.match(html, /id="pause"[^]*?role="dialog" aria-modal="true"/);
  assert.match(read("../../web/js/ui.js"), /e\.key !== "Tab" \|\| this\.open !== "pause"/);
});

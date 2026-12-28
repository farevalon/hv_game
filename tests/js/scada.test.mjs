// Node tests for the kiosk SCADA screen: the view model (web/js/scada.js) and its drawing (web/js/scadadraw.js).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { Game } from "../../web/js/game.js";
import { scadaModel, MAX_ALARMS } from "../../web/js/scada.js";
import { drawScada, wrap } from "../../web/js/scadadraw.js";

const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
const byId = (id) => pool.cases.find((c) => c.id === id);
const emergencyById = (id) => pool.emergencies.find((e) => e.id === id);
const plain = (k) => ({
  live: [],
  targets: Object.fromEntries(k.steps.filter((s) => s.type === "interact" || s.type === "use").map((s) => [s.target, { x: 0, y: 1, z: 0 }])),
  approach: { x: 0, z: 0 },
});

function makeGame(ids = ["C01", "C07", "C05"], emergencyId = "E04") {
  const cases = ids.map(byId);
  const emergency = emergencyId ? emergencyById(emergencyId) : null;
  return new Game({
    pool, cases, stations: cases.map(plain), seed: 1, start: { x: 0, z: 0 },
    emergency, emergencyStation: emergency && plain(emergency),
  });
}

/** Complete the current step (answers questions correctly, equips what is needed). */
function doStep(game) {
  const step = game.step;
  if (step.type === "choose") {
    game.interact(0, 0);
    game.answer(step.answer);
    game.closeQuestion();
  } else if (step.type === "equip") {
    for (const id of step.items) if (!game.equipped.has(id)) game.toggleItem(id);
    game.checkEquip();
  } else {
    for (const id of [...(step.requires ?? []), ...(step.tool ? [step.tool] : [])]) if (!game.equipped.has(id)) game.toggleItem(id);
    if (step.type === "use") {
      game.hold(step.tool);
      game.useHeldTool({ station: game.caseIndex, target: step.target, label: step.target }, 0, 0);
    } else game.interact(((step.min_m ?? 0) + (step.max_m ?? 0)) / 2, 0); // within the step's distance band
  }
}

function finishCase(game) {
  while (game.step) doStep(game);
  game.nextCase();
}

/** Do steps of the current case until the step with target `target` is done. */
function doUntil(game, target) {
  for (;;) {
    const { target: t } = game.step;
    const before = game.stepIndex;
    doStep(game);
    assert.notEqual(game.stepIndex, before, `step with target ${t} did not complete`);
    if (t === target) return;
  }
}

test("labels and voltages come from the pool", () => {
  const m = scadaModel(makeGame());
  const v = pool.voltages;
  assert.equal(m.devices.t1.label, `T1 ${v.hv24.label} / ${v.lv460.label}`);
  assert.equal(m.devices.t2.label, `T2 ${v.lv460.label} / ${v.lv240.label}`);
  assert.equal(m.devices.bus240.voltageLabel, v.lv240.label);
  assert.match(m.title, new RegExp(v.hv24.label));
  for (const id of ["feeder24", "q1", "q2", "bus24", "f3", "t1", "bus460", "f5", "panel", "t2", "bus240"]) {
    assert.ok(m.devices[id], id);
    assert.equal(m.devices[id].energised, true, `${id} energised in normal operation`);
  }
  assert.deepEqual(m.alarms, []);
  assert.equal(m.activeAlarms, 0);
});

test("work bay follows the current case: open, locked, earthed, isolated by its steps", () => {
  const game = makeGame(["C07", "C01", "C05"], "E04");
  let m = scadaModel(game);
  assert.equal(m.bay.label, `C07 ${byId("C07").title}`);
  assert.equal(m.bay.parent, "bus24");
  assert.equal(m.bay.state, "closed");
  assert.equal(m.bay.energised, true);
  doUntil(game, "isolator");
  m = scadaModel(game);
  assert.equal(m.bay.state, "open");
  assert.ok(m.bay.flags.includes("not proven dead"));
  assert.equal(m.bay.energised, true, "still treated as live until the isolation step is done");
  doUntil(game, "lock");
  assert.ok(scadaModel(game).bay.flags.includes("LOCKED"));
  doUntil(game, "earth_switch");
  m = scadaModel(game);
  assert.equal(m.bay.earthed, true);
  assert.equal(m.bay.isolated, true);
  assert.equal(m.bay.energised, false);
  assert.ok(m.bay.flags.includes("ISOLATED"));
  assert.ok(m.alarms.some((a) => a.severity === "info" && a.text.startsWith("C07")));
  finishCase(game);
  m = scadaModel(game);
  assert.equal(m.bay.label, `C01 ${byId("C01").title}`); // the next case's bay, back to closed
  assert.equal(m.bay.state, "closed");
});

test("the work bay hangs from the busbar of the case's voltage", () => {
  assert.equal(scadaModel(makeGame(["C05"], null)).bay.parent, "bus460");
  assert.equal(scadaModel(makeGame(["C08"], null)).bay.parent, "bus240");
});

test("E04 smoke: alarm appears, panel FIRE flag, the remote switch opens the panel feeder, the alarm clears", () => {
  const game = makeGame();
  finishCase(game);
  finishCase(game);
  let m = scadaModel(game);
  assert.equal(m.bay, null, "no work bay during the emergency");
  assert.equal(m.status.emergency, true);
  assert.equal(m.alarms[0].text, emergencyById("E04").alarm);
  assert.equal(m.alarms[0].state, "active");
  assert.equal(m.activeAlarms, 1);
  assert.deepEqual(m.devices.panel.flags, ["FIRE"]);
  assert.equal(m.devices.panel.state, "closed");
  doStep(game); // the first decision acknowledges the alarm
  assert.equal(scadaModel(game).alarms[0].state, "acknowledged");
  doUntil(game, "breaker_control");
  m = scadaModel(game);
  assert.equal(m.devices.panel.state, "open");
  assert.equal(m.devices.f5.state, "closed");
  assert.deepEqual(m.devices.panel.flags, ["FIRE"], "isolated but still burning");
  doUntil(game, "smoke_panel");
  m = scadaModel(game);
  assert.deepEqual(m.devices.panel.flags, []);
  game.nextCase();
  m = scadaModel(game);
  assert.equal(m.alarms[0].state, "cleared");
  assert.equal(m.activeAlarms, 0);
  assert.equal(m.status.emergency, false);
  assert.equal(m.devices.panel.state, "open", "the panel stays switched off");
});

test("E01 overheat flags T1 and the remote switch sheds F5", () => {
  const game = makeGame(["C01", "C05", "C08"], "E01");
  finishCase(game);
  finishCase(game);
  let m = scadaModel(game);
  assert.deepEqual(m.devices.t1.flags, ["OVERTEMPERATURE"]);
  doUntil(game, "breaker_control");
  m = scadaModel(game);
  assert.equal(m.devices.f5.state, "open");
  assert.equal(m.devices.panel.state, "closed");
  finishCase(game);
  assert.deepEqual(scadaModel(game).devices.t1.flags, []);
});

test("E02 trips F3 and E03 blocks Q2 from the start of the emergency, not before", () => {
  const e02 = makeGame(["C01", "C05", "C08"], "E02");
  finishCase(e02);
  assert.equal(scadaModel(e02).devices.f3.state, "closed");
  finishCase(e02);
  const m = scadaModel(e02);
  assert.equal(m.devices.f3.state, "tripped");
  assert.equal(m.alarms[0].severity, "trip");
  assert.equal(m.devices.bus24.energised, true, "only the feeder is lost");
  const e03 = makeGame(["C01", "C05", "C08"], "E03");
  finishCase(e03);
  finishCase(e03);
  assert.deepEqual(scadaModel(e03).devices.q2.flags, ["SF6 LOW: blocked"]);
  assert.equal(scadaModel(e03).devices.q2.state, "closed");
});

test("an emergency time-out trips Q2 and de-energises everything downstream", () => {
  const game = makeGame();
  finishCase(game);
  finishCase(game);
  game.tick(game.emergencyTime + 1);
  const m = scadaModel(game);
  assert.equal(m.devices.q2.state, "tripped");
  assert.equal(m.devices.feeder24.energised, true);
  for (const id of ["bus24", "t1", "bus460", "panel", "bus240"]) assert.equal(m.devices[id].energised, false, id);
  assert.ok(m.alarms.some((a) => a.severity === "trip" && a.state === "active" && /outage/.test(a.text)));
});

test("violations and a route time-out are listed; the list is capped", () => {
  const game = makeGame();
  for (let i = 0; i < MAX_ALARMS + 3; i++) game.penalise("no_ppe", `warning ${i}`);
  game.penalise("live_zone", "ELECTROCUTED: test");
  game.tick(game.routeTime + 1);
  const m = scadaModel(game);
  assert.equal(m.alarms[0].severity, "warning");
  assert.match(m.alarms[0].text, /time is up/);
  assert.equal(m.alarms[1].severity, "alarm");
  assert.match(m.alarms[1].text, /^C01: ELECTROCUTED/);
  assert.equal(m.alarms.length, MAX_ALARMS);
  assert.equal(m.more, MAX_ALARMS + 5 - MAX_ALARMS);
  assert.equal(m.status.finished, true);
  assert.equal(m.bay, null);
});

/** A 2D context that records the text, strokes and filled rectangles drawn; measureText approximates widths. */
function fakeContext() {
  const texts = [];
  const placed = []; // {text, x, y, align, size} per fillText()
  const strokes = []; // {style, dashed, points} per stroke()
  const fills = []; // fillStyle per fillRect()
  let dash = [];
  let points = [];
  const ctx = new Proxy({ texts, placed, strokes, fills, font: "10px x" }, {
    get(target, key) {
      if (key in target) return target[key];
      if (key === "fillText") return (t, x, y) => { texts.push(String(t)); placed.push({ text: String(t), x, y, align: target.textAlign, size: Number.parseInt(target.font.match(/(\d+)px/)?.[1] ?? "10", 10) }); };
      if (key === "setLineDash") return (d) => { dash = d; };
      if (key === "beginPath") return () => { points = []; };
      if (key === "moveTo" || key === "lineTo") return (x, y) => points.push({ x, y });
      if (key === "stroke") return () => strokes.push({ style: target.strokeStyle, dashed: dash.length > 0, points });
      if (key === "fillRect") return () => fills.push(target.fillStyle);
      if (key === "measureText") return (t) => ({ width: String(t).length * Number.parseInt(target.font.match(/(\d+)px/)?.[1] ?? "10", 10) * 0.55 });
      return () => {};
    },
    set(target, key, value) {
      target[key] = value;
      return true;
    },
  });
  return ctx;
}

test("drawScada writes the labels, the bay and the alarms without a browser", () => {
  const game = makeGame(["C07", "C01", "C05"], "E04");
  const ctx = fakeContext();
  drawScada(ctx, scadaModel(game), 1024, 440, { blink: true });
  const all = ctx.texts.join("\n");
  assert.match(all, /T1 24 kV \/ 460 V/);
  assert.match(all, /Q2 breaker/);
  assert.match(all, /WORK BAY\nC07/);
  assert.match(all, /No alarms/);
  finishCase(game);
  finishCase(game);
  const ctx2 = fakeContext();
  drawScada(ctx2, scadaModel(game), 1920, 1080);
  assert.match(ctx2.texts.join(" "), /FIRE ALARM/);
  assert.match(ctx2.texts.join(" "), /EMERGENCY/);
});

test("wrap splits text into lines that fit and ellipsises the last", () => {
  const ctx = fakeContext();
  ctx.font = "10px x";
  const lines = wrap(ctx, "one two three four five six seven eight nine ten", 60, 2);
  assert.equal(lines.length, 2);
  assert.ok(lines[1].endsWith("…"));
  for (const line of lines) assert.ok(ctx.measureText(line).width <= 60);
});

const LIVE_24 = "#ff6e6e"; // scadadraw.js display colour of 24 kV lines
const LIVE_460 = "#ffab40";

test("a tripped feeder is drawn dashed in its live colour, not proven dead (E02)", () => {
  const game = makeGame(["C01", "C05", "C08"], "E02");
  finishCase(game);
  const before = fakeContext();
  drawScada(before, scadaModel(game), 1024, 440);
  assert.ok(!before.strokes.some((s) => s.dashed), "nothing dashed in normal operation");
  finishCase(game);
  const m = scadaModel(game);
  assert.equal(m.devices.f3.unprovenBelow, true);
  assert.equal(m.devices.q2.unprovenBelow, false);
  const ctx = fakeContext();
  drawScada(ctx, m, 1024, 440);
  assert.ok(ctx.strokes.some((s) => s.dashed && s.style === LIVE_24), "dashed 24 kV line below F3");
});

test("remotely opened feeders are not proven dead (E01 F5, E04 panel)", () => {
  const e01 = makeGame(["C01", "C05", "C08"], "E01");
  finishCase(e01);
  finishCase(e01);
  doUntil(e01, "breaker_control");
  let m = scadaModel(e01);
  assert.equal(m.devices.f5.unprovenBelow, true);
  assert.equal(m.devices.panel.unprovenBelow, false);
  const ctx = fakeContext();
  drawScada(ctx, m, 1024, 440);
  assert.ok(ctx.strokes.some((s) => s.dashed && s.style === LIVE_460), "dashed 460 V line below F5");
  const e04 = makeGame();
  finishCase(e04);
  finishCase(e04);
  doUntil(e04, "breaker_control");
  m = scadaModel(e04);
  assert.equal(m.devices.panel.unprovenBelow, true);
  assert.equal(m.devices.f5.unprovenBelow, false);
});

test("after an outage everything below Q2 is not proven dead; only an isolated work bay is dead", () => {
  const game = makeGame(["C01", "C05", "C07"], "E04");
  finishCase(game);
  finishCase(game);
  game.tick(game.emergencyTime + 1);
  let m = scadaModel(game);
  assert.equal(m.devices.q2.unprovenBelow, true);
  assert.equal(m.devices.feeder24.unproven, false);
  for (const id of ["bus24", "f3", "t1", "bus460", "f5", "panel", "t2", "bus240"]) {
    assert.equal(m.devices[id].energised, false, id);
    assert.equal(m.devices[id].unproven, true, `${id} not proven dead`);
  }
  for (const id of ["f3", "f5", "panel"]) assert.equal(m.devices[id].unprovenBelow, true, `beyond closed ${id}`);
  game.nextCase(); // C07 after the outage: its bay hangs from a busbar that is off but not proven dead
  m = scadaModel(game);
  assert.equal(m.bay.unproven, true);
  doUntil(game, "earth_switch");
  m = scadaModel(game);
  assert.equal(m.bay.isolated, true);
  assert.equal(m.bay.unproven, false);
  assert.equal(m.bay.unprovenBelow, false);
});

test("an isolated work bay is dead, an opened one is not proven dead", () => {
  const game = makeGame(["C07", "C01", "C05"], "E04");
  doUntil(game, "isolator");
  assert.equal(scadaModel(game).bay.unprovenBelow, true);
  doUntil(game, "earth_switch");
  assert.equal(scadaModel(game).bay.unprovenBelow, false);
});

test("the emergency stops running when the route ends (route time-out or game over)", () => {
  const game = makeGame(["C01", "C05", "C08"], "E01");
  finishCase(game);
  finishCase(game);
  assert.equal(scadaModel(game).status.emergency, true);
  // The route clock does not run during an emergency, so set the end state a route time-out or game over leaves.
  game.timeUp = true;
  game.finished = true;
  const m = scadaModel(game);
  assert.equal(m.status.emergency, false);
  assert.deepEqual(m.devices.t1.flags, []);
  const e04 = makeGame();
  finishCase(e04);
  finishCase(e04);
  e04.finished = true;
  const fire = scadaModel(e04);
  assert.equal(fire.status.emergency, false);
  assert.deepEqual(fire.devices.panel.flags, ["FIRE"], "the fire was never put out");
  assert.equal(fire.alarms[0].state, "active", "and its alarm row is not cleared either");
});

test("an E04 outage keeps the FIRE flag while the fire alarm row is active", () => {
  const game = makeGame();
  finishCase(game);
  finishCase(game);
  game.tick(game.emergencyTime + 1);
  const m = scadaModel(game);
  assert.equal(m.status.emergency, false);
  const fire = m.alarms.find((a) => a.text === emergencyById("E04").alarm);
  assert.equal(fire.state, "active");
  assert.deepEqual(m.devices.panel.flags, ["FIRE"]);
  // Put out before the time-out: no flag, and the row is acknowledged, not active.
  const out = makeGame();
  finishCase(out);
  finishCase(out);
  doUntil(out, "smoke_panel");
  out.tick(out.emergencyTime + 1);
  const m2 = scadaModel(out);
  assert.deepEqual(m2.devices.panel.flags, []);
  assert.notEqual(m2.alarms.find((a) => a.text === emergencyById("E04").alarm).state, "active");
});

test("an isolated work bay is grey only below its switch; the supply side keeps the busbar's colour", () => {
  const game = makeGame(["C07", "C01", "C05"], "E04");
  const DEAD = "#5f7682"; // scadadraw.js colour of proven-dead lines
  doUntil(game, "earth_switch");
  const m = scadaModel(game);
  assert.equal(m.bay.isolated, true);
  const ctx = fakeContext();
  drawScada(ctx, m, 1024, 440);
  const dead = ctx.strokes.filter((s) => s.style === DEAD);
  assert.equal(dead.length, 1, "only the line below the bay's switch is dead");
  const yOf = (s) => Math.min(...s.points.map((p) => p.y));
  const bayX = dead[0].points[0].x;
  const supply = ctx.strokes.filter((s) => s.style === LIVE_24 && s.points.length && s.points.every((p) => Math.abs(p.x - bayX) < 30));
  assert.ok(supply.length >= 3, "busbar stub, switch segment and fixed contact stay 24 kV live");
  for (const s of supply) assert.ok(yOf(s) < yOf(dead[0]), "the live parts are above the dead part");
});

test("blinking only while the emergency runs or an alarm is active; active rows flash", () => {
  const game = makeGame();
  assert.equal(scadaModel(game).blinking, false);
  game.penalise("no_ppe", "logged warning");
  assert.equal(scadaModel(game).blinking, false, "logged entries do not flash");
  finishCase(game);
  finishCase(game);
  const m = scadaModel(game);
  assert.equal(m.blinking, true);
  const on = fakeContext();
  const off = fakeContext();
  drawScada(on, m, 1024, 440, { blink: true });
  drawScada(off, m, 1024, 440, { blink: false });
  assert.notDeepEqual(on.fills, off.fills, "the active row's marker changes with the blink");
  while (game.step) doStep(game);
  game.nextCase();
  assert.equal(scadaModel(game).blinking, false, "cleared alarm, emergency over");
});

test("the model clock is in whole seconds, so the redraw key changes once a second", () => {
  const game = makeGame();
  game.tick(0.3);
  assert.ok(Number.isInteger(scadaModel(game).status.clockSeconds));
});

test("'+ N older' counts the capped entries and the rows that do not fit the height", () => {
  const game = makeGame();
  for (let i = 0; i < MAX_ALARMS + 2; i++) game.penalise("no_ppe", `warning ${i} ${"with a long text that wraps onto three lines ".repeat(8)}`);
  const m = scadaModel(game);
  assert.equal(m.more, 2);
  const ctx = fakeContext();
  drawScada(ctx, m, 600, 300); // every row wraps to three lines, only some fit
  const rows = ctx.texts.filter((t) => /^C01: warning/.test(t)).length;
  assert.ok(rows < MAX_ALARMS, "the small screen hides some rows");
  const older = ctx.texts.find((t) => /^\+ \d+ older$/.test(t));
  assert.equal(older, `+ ${m.more + MAX_ALARMS - rows} older`);
});

test("the pool's emergency texts name the devices the diagram draws (F3, F5, Q2, T1)", () => {
  // The diagram's device names are fixed in scada.js; the pool's alarm and step texts must use the same names.
  const d = scadaModel(makeGame()).devices;
  const name = (id) => d[id].label.split(" ")[0];
  assert.deepEqual(["f3", "f5", "q2", "t1"].map(name), ["F3", "F5", "Q2", "T1"]);
  const texts = (e) => [e.alarm, ...e.steps.flatMap((s) => [s.text, s.done_text])].filter(Boolean).join(" ");
  const has = (e, n) => assert.match(texts(e), new RegExp(`\\b${n}\\b`), `${e.id} mentions ${n}`);
  let checked = 0;
  for (const e of pool.emergencies) {
    const targets = new Set(e.steps.map((s) => s.target));
    if (targets.has("relay")) { has(e, name("f3")); checked += 1; }
    if (targets.has("gas_gauge")) { has(e, name("q2")); checked += 1; }
    if (e.effect === "overheat") { has(e, name("t1")); checked += 1; }
    if (targets.has("breaker_control") && e.effect !== "smoke") { has(e, name("f5")); checked += 1; }
    if (e.effect === "smoke") { assert.match(texts(e), /LV panel/, `${e.id} names the LV panel`); checked += 1; }
  }
  assert.ok(checked >= 4, "the pool still has the emergencies the diagram models");
});

test("a station's own transformer never has the name of one on the diagram (T-383)", () => {
  // The diagram draws its transformers in service, so a route case that isolates "T2" would contradict the kiosk screen.
  // Only an emergency works on the diagram's transformers, and then on the one of its voltage.
  const drawn = new Map(Object.values(scadaModel(makeGame()).devices)
    .filter((d) => d.kind === "transformer").map((d) => [d.label.split(" ")[0], d.label]));
  assert.deepEqual([...drawn.keys()], ["T1", "T2"]);
  const strings = (v) => (typeof v === "string" ? [v] : v && typeof v === "object" ? Object.values(v).flatMap(strings) : []);
  const named = (v) => [...new Set(strings(v).flatMap((s) => s.match(/\bT\d+\b/g) ?? []))];
  for (const kase of pool.cases) {
    for (const name of named(kase)) assert.ok(!drawn.has(name), `${kase.id} names ${name}, the diagram's ${drawn.get(name)}`);
  }
  for (const e of pool.emergencies) {
    for (const name of named(e)) {
      assert.ok(drawn.get(name)?.startsWith(`${name} ${pool.voltages[e.voltage].label} /`), `${e.id} names ${name}, the diagram has ${drawn.get(name)}`);
    }
  }
  assert.deepEqual(named(byId("C09")), ["T3"]);
  // The signs and target labels of the stations, in the browser game and in version 3.
  for (const file of ["web/js/stations.js", "godot/src/Stations/StationTemplates.cs", "godot/src/Stations/PoolStationTemplates.cs"]) {
    const source = readFileSync(new URL(`../../${file}`, import.meta.url), "utf8").replaceAll("\\n", " ");
    for (const name of named(source)) assert.ok(!drawn.has(name), `${file} names ${name}, the diagram's ${drawn.get(name)}`);
  }
});

test("the work bay's label and flags end before the alarm list for every case (T-389)", () => {
  for (const kase of pool.cases) {
    const game = makeGame([kase.id, "C01", "C07"].filter((id, i, all) => all.indexOf(id) === i));
    for (const isolated of [false, true]) {
      if (isolated) game.deenergised.add(0);
      // The kiosk's canvas and the full-screen view, which style.css keeps at 2.2 : 1 at every size.
      for (const [w, h] of [[1024, 440], [1246, 566], [1914, 870]]) {
        const ctx = fakeContext();
        const model = scadaModel(game);
        model.bay.flags = isolated ? ["ISOLATED", "EARTHED"] : ["LOCKED", "not proven dead"]; // the longest pair
        drawScada(ctx, model, w, h);
        const at = `${kase.id} ${w}x${h}`;
        assert.match(ctx.texts.join(" "), new RegExp(`WORK BAY ${kase.id}`), at);
        const bay = ctx.placed.filter((t) => t.text.includes("WORK BAY") || t.text === kase.id || model.bay.flags.includes(t.text));
        for (const t of bay) assert.ok(t.x + t.text.length * t.size * 0.62 < w * 0.6, `${at}: "${t.text}" runs into the alarm list`);
        // Nothing of it lies on a busbar.
        for (const s of ctx.strokes.filter((l) => l.points.length === 2 && l.points[0].y === l.points[1].y && l.points[1].x - l.points[0].x > w * 0.2)) {
          for (const t of bay) assert.ok(Math.abs(t.y - s.points[0].y) > t.size * 0.5, `${at}: "${t.text}" on a busbar`);
        }
      }
    }
  }
});

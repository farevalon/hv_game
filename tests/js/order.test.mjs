// The player chooses the order of the stations (T-438): start, change, lock, emergency, report, and no change without it.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { Game, STATION_RADIUS } from "../../web/js/game.js";
import { runContext } from "../../web/js/flameoffer.js";
import { taskPanelModel, guideLabels, guideProgress } from "../../web/js/taskpanel.js";
import { scadaModel } from "../../web/js/scada.js";
import { freeRun } from "../../scripts/traces.mjs";

const POOL = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
const IDS = ["C08", "C07", "C03", "C06", "C01"];
const at = (i) => 20 * i; // the approach of route entry i: far from every other
const hit = (station, extra = {}) => ({ station, target: null, label: "housing", info: "A housing.", ...extra });

function permutations(list) {
  return list.length < 2 ? [list] : list.flatMap((x, i) => permutations(list.toSpliced(i, 1)).map((rest) => [x, ...rest]));
}

/** Five stations (route indices 0, 1, 3, 4, 5; 2 is the emergency) 20 m apart, without live parts. */
function play({ freeOrder = true, weather = null, ids = IDS, emergency = POOL.emergencies[0] } = {}) {
  const cases = ids.map((id) => POOL.cases.find((c) => c.id === id));
  const plain = (k, i) => ({ live: [], approach: { x: at(i), z: 0 }, targets: Object.fromEntries(k.steps.filter((s) => s.target).map((s) => [s.target, { x: at(i), y: 1, z: 0 }])) });
  const stations = cases.map((k, i) => plain(k, emergency && i > 1 ? i + 1 : i));
  const game = new Game({
    pool: POOL, cases, stations, seed: 1, start: { x: -50, z: 0 }, freeOrder,
    ...(emergency ? { emergency, emergencyStation: plain(emergency, 2) } : {}),
    ...(weather ? { weather: POOL.weather.find((w) => w.id === weather) } : {}),
  });
  const events = [];
  const emit = game.emit.bind(game);
  game.emit = (...e) => { events.push(e); emit(...e); };
  return { game, events, said: () => events.filter(([n]) => n === "say").at(-1)?.[1] };
}

const start = (game, i) => game.interactWith(hit(i), at(i), 0);

function finish(game) {
  while (game.step) {
    if (game.step.type === "choose") {
      game.paused = true;
      game.answer(game.step.answer);
      game.closeQuestion();
    } else game.completeStep();
  }
}

test("every order of the five stations can be finished with the player's inputs; the emergency comes after two", () => {
  const orders = permutations([0, 1, 3, 4, 5]);
  assert.equal(orders.length, 120);
  for (const order of orders) {
    const game = freeRun(POOL, 1, order);
    const report = game.report();
    assert.deepEqual([report.passed, report.percent, report.completed, report.lives], [true, 100, 6, 3], `${order}`);
    assert.deepEqual(game.played, [...order.slice(0, 2), 2, ...order.slice(2)], `${order}`);
    assert.deepEqual(report.cases.map((c) => c.id), game.played.map((i) => game.cases[i].id), `${order}`);
    assert.ok(report.routeTimeLeft > 0 && report.routeTimeLeft < game.routeTimeTotal);
  }
});

test("nothing starts by itself: gear on, clocks running, no step before E at a station", () => {
  const { game, said } = play({ ids: ["C07", "C08", "C03", "C06", "C01"] });
  for (const item of POOL.items.filter((i) => !i.unsafe)) game.toggleItem(item.id);
  for (let i = 0; i < 5; i++) {
    game.update(1, at(0), 0);
    game.checkEquip();
  }
  assert.deepEqual([game.started, game.step, game.stepIndex, game.arrived], [false, null, 0, false]);
  assert.equal(game.routeTime, game.routeTimeTotal - 5);
  assert.equal(game.hint(at(0), 0), "Choose a station: go there, aim at it and press E. Still open: 1, 2, 3, 4, 5.");
  assert.equal(game.interactWith(null, -50, 0).kind, "none"); // nothing near
  assert.equal(said(), game.hint(-50, 0));
  assert.equal(game.interactWith(hit(3), at(0), 0).kind, "inspect"); // aimed at from too far away
  assert.equal(said(), "Housing: A housing. This is station 3. Go closer and press E to start it.");
  game.interactWith(hit(0), -50, 0); // the suggested station is not started either
  assert.equal(said(), "Housing: A housing. This is station 1. Go closer and press E to start it.");
  assert.equal(game.useAction(hit(0), at(0), 0).kind, "idle");
  assert.deepEqual([taskPanelModel(game).current, taskPanelModel(game).free.text], [null, "Choose a station: go there, aim at it and press E."]);
  assert.equal(taskPanelModel(game).route[0].status, "next");
  assert.equal(scadaModel(game).bay, null);
});

test("E starts the aimed station, or the nearest one if nothing is aimed at; the emergency cannot be chosen", () => {
  const { game, events, said } = play();
  assert.deepEqual(game.actionFor(hit(4), at(4), 0), { kind: "start", prompt: `E: start station 4 — ${game.cases[4].title}`, station: 4 });
  assert.equal(game.actionFor(null, at(4) + STATION_RADIUS - 0.1, 0).station, 4);
  assert.equal(game.actionFor(null, at(4) + STATION_RADIUS + 0.1, 0).kind, "none");
  assert.equal(game.actionFor(hit(2), at(2), 0).kind, "inspect");
  start(game, 4);
  assert.deepEqual(events.filter(([n]) => n === "stationStarted"), [["stationStarted", 4]]);
  assert.equal(said(), `Station 4 started: ${game.cases[4].title}. Now: ${game.cases[4].steps[0].text}.`);
  assert.deepEqual([game.caseIndex, game.started, game.progress.number, game.kase], [4, true, 4, game.cases[4]]);
  assert.equal(game.hint(-50, 0), `Go back to station 4: ${game.cases[4].title}.`);
  assert.equal(taskPanelModel(game).current.title, game.cases[4].title);
});

test("another station can be chosen until the first step is done; then the message and the panel name the current one", () => {
  const { game, said } = play();
  start(game, 4);
  assert.deepEqual([taskPanelModel(game).free.locked, taskPanelModel(game).free.number], [false, 4]);
  start(game, 1);
  assert.equal(game.caseIndex, 1);
  game.interactWith(hit(4), at(0), 0); // from too far away, no step done yet: still free to go there
  assert.deepEqual([game.caseIndex, said()], [1, "Housing: A housing. This is station 4. Go closer and press E to start it."]);
  game.completeStep();
  assert.equal(start(game, 4).kind, "inspect");
  assert.deepEqual([game.caseIndex, game.stepIndex], [1, 1]);
  assert.equal(said(), `Housing: A housing. This is station 4. Station 2 is the current one: ${game.cases[1].title}. Finish it first.`);
  assert.deepEqual(taskPanelModel(game).free, { started: true, locked: true, number: 2, open: [1, 2, 3, 4, 5], text: "Station 2 is the current one: finish it first." });
  finish(game);
  game.nextCase();
  assert.equal(start(game, 1).kind, "inspect"); // finished: not again
  assert.equal(said(), "Housing: A housing.");
});

test("the emergency comes after two finished stations, blocks the choice and stays hidden before", () => {
  const { game, said } = play();
  for (const i of [5, 4]) {
    assert.equal(taskPanelModel(game).route[2].title, "Emergency (the alarm comes during the route)");
    assert.equal(guideLabels(game)[2].state, "hidden");
    start(game, i);
    finish(game);
    assert.equal(game.lastStation, false);
    game.nextCase();
  }
  assert.deepEqual([game.caseIndex, game.kase.emergency, game.started, game.clock.emergency], [2, true, true, true]);
  start(game, 0);
  assert.equal(said(), "Housing: A housing. First the emergency: go to the control kiosk.");
  assert.equal(taskPanelModel(game).free.text, "First the emergency, then choose the next station.");
  assert.deepEqual(guideLabels(game).map((l) => l.text), ["1", "2", "!", "3", "✓", "✓"]);
  finish(game);
  game.nextCase();
  assert.deepEqual([game.caseIndex, game.started], [0, false], "the first open station is only suggested");
  assert.equal(guideProgress(guideLabels(game)).number, 1);
  assert.deepEqual(game.openStations.map((i) => game.stationNumber(i)), [1, 2, 3]);
});

test("with one station the emergency comes after it, without an emergency there is none", () => {
  const one = play({ ids: ["C08"] }).game;
  one.stations[1].approach.x = at(5);
  start(one, 0);
  finish(one);
  one.nextCase();
  assert.equal(one.kase.emergency, true);
  const { game } = play({ emergency: null });
  for (const i of [4, 3, 2, 1, 0]) {
    start(game, i);
    finish(game);
    assert.equal(game.lastStation, i === 0);
    game.nextCase();
  }
  assert.equal(game.report().passed, true);
});

test("the respawn point is the last finished station until another one is started", () => {
  const { game } = play();
  assert.deepEqual(game.respawnPoint(), { x: -50, z: 0 });
  start(game, 4);
  assert.deepEqual(game.respawnPoint(), { x: at(4), z: 0 });
  finish(game);
  game.nextCase();
  game.update(0.1, at(0), 0); // walks through the suggested station: not started
  assert.deepEqual(game.respawnPoint(), { x: at(4), z: 0 });
});

test("the report of an aborted run lists the stations in the order played, then the rest", () => {
  const { game } = play();
  start(game, 5);
  finish(game);
  game.nextCase();
  game.routeTime = 1;
  game.tick(2);
  const report = game.report();
  assert.deepEqual([report.timeUp, report.passed, report.completed, report.score], [true, false, 1, 100]);
  assert.deepEqual(report.cases.map((c) => c.id), ["C01", "C08", "C07", game.cases[2].id, "C03", "C06"]);
  assert.equal(scadaModel(game).alarms.length > 0, true);
});

test("the assistant gets the finished stations in the order played, and nothing of the stations still open", () => {
  const { game } = play();
  const ids = () => game.played.map((i) => game.cases[i].title);
  const titles = (phase) => runContext(game, phase).run.map((r) => r.title);
  start(game, 5);
  assert.deepEqual(titles("play"), [], "stations 1 to 4 are still open");
  finish(game);
  assert.deepEqual(titles("between_stations"), [game.cases[5].title]);
  game.nextCase();
  start(game, 1);
  assert.deepEqual(titles("play"), [game.cases[5].title]);
  assert.equal(runContext(game, "play").current_case, "C07");
  for (const i of [0, 3, 4]) assert.ok(!JSON.stringify(runContext(game, "play")).includes(game.cases[i].recommendation), `${i}`);
  finish(game);
  assert.deepEqual(titles("between_stations"), [game.cases[5].title, game.cases[1].title]);
  game.nextCase();
  assert.deepEqual(titles("report").slice(0, 2), ids());
  assert.equal(titles("report").length, 6);
});

test("the one question of a hot day goes to the station that is really played", () => {
  const { game } = play({ weather: "extreme_heat", ids: ["C08", "C07", "C02", "C06", "C01"] });
  start(game, 1); // C07
  assert.equal(game.step.id, "heat-ppe");
  start(game, 3); // C02
  assert.deepEqual([game.step.id, game.cases[1].steps[0].id === "heat-ppe"], ["heat-ppe", false]);
  finish(game);
  game.nextCase();
  start(game, 1);
  assert.notEqual(game.step.id, "heat-ppe");
});

test("rain stops at the station that was started, wherever it is in the route", () => {
  const { game, events } = play({ weather: "heavy_rain" });
  const rain = POOL.weather.find((w) => w.id === "heavy_rain");
  assert.equal(game.weatherAdvice, rain.advice);
  start(game, 3); // C03
  assert.equal(game.step.id, "rain-live-terminals");
  finish(game);
  assert.deepEqual(events.filter(([n]) => n === "weatherStopped"), [["weatherStopped", 3]]);
  game.nextCase();
  assert.deepEqual([game.weatherStopped, game.weatherAdvice], [false, rain.advice]);
});

test("a casualty in contact cannot be used to start the station: grabbing them is still touching them", () => {
  const { game } = play({ ids: ["C10", "C07", "C03", "C06", "C01"] });
  game.stations[0].live = [{ label: "casualty", voltage: "lv460", victim: true, target: "victim", deenergisable: true, stationIndex: 0, box: { min: { x: -0.2, y: 0, z: -0.9 }, max: { x: 0.2, y: 1.8, z: -0.6 } } }];
  assert.equal(game.actionFor(hit(0, { target: "victim" }), 0, 0).kind, "touch");
  assert.equal(game.actionFor(hit(0), 0, 0).kind, "start");
});

test("in the fixed order nothing can be chosen, and E at a later station says which one is current", () => {
  const { game, events, said } = play({ freeOrder: false });
  assert.deepEqual([game.started, game.step.id], [true, game.cases[0].steps[0].id]);
  assert.equal(start(game, 4).kind, "inspect");
  assert.equal(said(), `Housing: A housing. This is station 4. Station 1 is the current one: ${game.cases[0].title}. Go there first.`);
  assert.equal(game.caseIndex, 0);
  assert.ok(!("free" in taskPanelModel(game)));
  for (let i = 0; i < 6; i++) {
    assert.equal(game.lastStation, i === 5);
    finish(game);
    game.nextCase();
  }
  assert.ok(!events.some(([n]) => n === "stationStarted"));
  assert.deepEqual(game.report().cases.map((c) => c.id), game.cases.map((k) => k.id));
});

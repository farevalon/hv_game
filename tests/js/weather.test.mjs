// The weather of a run (T-433): the draw, the question that comes first, the stop at one station, and no change without it.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { selectWeather, runWeather, UnknownWeatherError } from "../../web/js/random.js";
import { Game, PENALTY, caseInWeather } from "../../web/js/game.js";
import { taskPanelModel } from "../../web/js/taskpanel.js";
import { scadaModel } from "../../web/js/scada.js";
import { failureContext, runContext } from "../../web/js/flameoffer.js";

const read = (path) => JSON.parse(readFileSync(new URL(path, import.meta.url), "utf8"));
const SEEDS = read("../parity/seeds.json");
const POOL = read("../../web/data/cases.json");
const kind = (id) => runWeather(POOL, 1, id);

/** A game of the cases `ids` with every target at the origin and no live parts. */
function play(weather, ...ids) {
  const cases = ids.map((id) => POOL.cases.find((c) => c.id === id));
  const plain = (k) => ({ live: [], approach: { x: 0, z: 0 }, targets: Object.fromEntries(k.steps.filter((s) => s.target).map((s) => [s.target, { x: 0, y: 1, z: 0 }])) });
  const game = new Game({ pool: POOL, cases, stations: cases.map(plain), seed: 1, start: { x: 0, z: 0 }, ...(weather ? { weather: kind(weather) } : {}) });
  const events = [];
  const emit = game.emit.bind(game);
  game.emit = (...e) => { events.push(e); emit(...e); };
  return { game, events, cases };
}

function answer(game, right = true) {
  const step = game.step;
  game.interact(0, 0);
  const result = game.answer(right ? step.answer : (step.answer + 1) % step.options.length);
  game.closeQuestion();
  return result;
}

function finishCase(game) {
  while (game.step) {
    const step = game.step;
    if (step.type === "choose") answer(game);
    else game.completeStep();
  }
}

test("parity fixture: the weather of a seed matches the Python generator; an unknown id throws", () => {
  for (const { weights, seed, index } of SEEDS.select_weather) assert.equal(selectWeather(weights, seed), index, `${weights} ${seed}`);
  for (const { seed, weather } of SEEDS.weathers) assert.equal(runWeather(POOL, seed).id, weather, `seed ${seed}`);
  assert.deepEqual(new Set(SEEDS.weathers.map((w) => w.weather)), new Set(POOL.weather.map((w) => w.id)));
  for (const { id } of POOL.weather) assert.equal(runWeather(POOL, 42, id).id, id);
  for (const name of SEEDS.unknown_weathers) assert.throws(() => runWeather(POOL, 42, name), UnknownWeatherError, name);
  for (const weights of [[], [1, 0]]) assert.throws(() => selectWeather(weights, 1), /weather list/);
});

test("the weather question comes first, then the rain stops at this station only", () => {
  const { game, events, cases } = play("heavy_rain", "C08", "C12");
  assert.equal(game.step.id, "rain-lv-tester");
  assert.equal(game.weatherAdvice, kind("heavy_rain").advice);
  assert.equal(answer(game).correct, true);
  assert.deepEqual(events.filter(([n]) => n === "weatherStopped"), [["weatherStopped", 0]]);
  assert.ok(events.some(([n, text]) => n === "say" && text === kind("heavy_rain").stop_text));
  assert.deepEqual([game.weatherStopped, game.weatherAdvice], [true, kind("heavy_rain").stop_text]);
  assert.equal(game.step, cases[0].steps[0]);
  finishCase(game);
  assert.equal(game.results[0].points, 100);
  game.nextCase();
  assert.deepEqual([game.weatherStopped, game.step.id], [false, "rain-thermography"]);
});

test("a wrong weather answer costs points like any other and explains itself to the assistant, without the answer", () => {
  const { game } = play("snow", "C09");
  const question = game.step;
  assert.equal(answer(game, false).correct, false);
  const [event] = game.results[0].events;
  assert.deepEqual([game.results[0].points, event.kind], [100 - PENALTY.wrong_answer, "wrong_answer"]);
  assert.equal(failureContext(game, 0, event).explanation, question.explanation);
  const context = runContext(game, "play");
  assert.equal(context.current_case, "C09");
  assert.ok(!JSON.stringify(context).includes(question.options[question.answer]));
});

test("extreme heat asks once per run, at the first station played that needs the question, and never stops", () => {
  const { game, events } = play("extreme_heat", "C03", "C07", "C02");
  const first = [];
  while (!game.finished) {
    first.push(game.step.id);
    finishCase(game);
    game.nextCase();
  }
  assert.deepEqual(first, ["c03-first", "heat-ppe", "c02-ppe"]);
  assert.ok(!events.some(([n]) => n === "weatherStopped"));
  assert.equal(game.routeTimeTotal, play(null, "C03", "C07", "C02").game.routeTimeTotal + POOL.timing.route_per_step_s);
});

test("task panel, SCADA and report follow: one step more, the advice line, the weather's id", () => {
  const { game, cases } = play("heavy_rain", "C08");
  const panel = taskPanelModel(game);
  assert.equal(panel.current.steps.length, cases[0].steps.length + 1);
  assert.deepEqual(panel.weather, { id: "heavy_rain", label: "Heavy rain", advice: kind("heavy_rain").advice, short: "Check at every station whether the work and your tools allow it.", stopped: false });
  const dry = play(null, "C08").game;
  assert.deepEqual(scadaModel(game).devices, scadaModel(dry).devices);
  finishCase(game);
  finishCase(dry);
  assert.deepEqual(scadaModel(game).devices, scadaModel(dry).devices);
  assert.equal(taskPanelModel(game).weather.stopped, true);
  game.nextCase();
  dry.nextCase();
  const { weather, routeTimeLeft, ...rest } = game.report();
  const { routeTimeLeft: dryTime, ...without } = dry.report();
  assert.equal(weather, "heavy_rain");
  assert.ok(routeTimeLeft > dryTime);
  assert.deepEqual(rest, without);
});

test("without a weather the cases are the pool's own objects and nothing about weather shows", () => {
  const { game, cases } = play(null, "C08", "C12");
  assert.ok(game.cases.every((kase, i) => kase === cases[i]));
  assert.ok(!("weather" in taskPanelModel(game)) && !("weather" in game.report()));
  assert.equal(game.weatherAdvice, "");
});

test("no line of advice names the right answer of a weather question, and texts fit the weather", () => {
  for (const w of POOL.weather) {
    const lines = [w.advice, ...Object.values(w.cases).map((c) => c.advice ?? "")];
    for (const q of w.questions) assert.ok(lines.every((line) => !/\bwait\b/i.test(line)), `${w.id} ${q.step.id}`);
  }
  for (const id of ["snow", "extreme_heat"]) {
    const c12 = POOL.cases.find((c) => c.id === "C12");
    const text = (kase) => JSON.stringify(kase.steps);
    assert.ok(/ambient 20/.test(text(c12)) && !/ambient 20/.test(text(caseInWeather(c12, kind(id)))), id);
    const played = play(id, "C12").game.cases[0];
    assert.ok(!/ambient 20/.test(text(played)), `${id}: the game plays the changed texts`);
    // No temperature of a joint: 28 °C on a loaded phase would contradict the air of a very hot day and of snow. (90 °C is NETA's limit.)
    const [scan, rating] = ["c12-scan", "c12-class"].map((step) => played.steps.find((s) => s.id === step));
    for (const line of [scan.done_text, rating.question, rating.explanation]) {
      assert.deepEqual(line.replaceAll("over 90 °C", "").match(/\d+ °C/g), null, `${id}: ${line}`);
      assert.match(line, /66 K/);
    }
    const { L2, ...others } = Object.fromEntries(c12.thermal.phases.map((p) => [p.label, p.c]));
    assert.equal(L2 - Math.max(...Object.values(others)), 66, "the difference comes from the pool's own readings");
    assert.equal(rating.answer, c12.steps.find((s) => s.id === "c12-class").answer);
  }
});

test("heat asks only where the station's equipment has arc-rated clothing", () => {
  const needs = (kase) => kase.steps.some((s) => s.type === "equip" && s.items.includes("arc_suit"));
  assert.deepEqual([...kind("extreme_heat").questions[0].cases].sort(), POOL.cases.filter(needs).map((c) => c.id).sort());
});

test("a wet broom is not called insulating: rain, snow and after the storm, at the same price", () => {
  const push = (weather) => {
    const { game, events } = play(weather, "C10");
    game.stations[0].live.push({ label: "casualty", voltage: "lv240", victim: true, target: "casualty", box: { min: { x: 1, y: 0, z: -0.1 }, max: { x: 1.2, y: 0.3, z: 0.1 } } });
    game.toggleItem("wooden_broom");
    game.selectSlot(1);
    assert.equal(game.useHeldTool({ station: 0, target: "casualty", label: "casualty", info: "", live: 0 }, 0, 0).kind, "pushFree");
    return { text: events.filter(([n]) => n === "say").at(-1)[1], points: game.results[0].points };
  };
  const dry = push(null);
  assert.match(dry.text, / insulates, but /);
  for (const { id } of POOL.weather) {
    const { text, points } = push(id);
    assert.equal(points, dry.points, id);
    if (["heavy_rain", "thunderstorm", "snow"].includes(id)) assert.match(text, /In this weather the broom may be wet and then does not insulate reliably\. The main switch is within reach: switch it off first\.$/, id);
    else assert.equal(text, dry.text, id);
  }
});

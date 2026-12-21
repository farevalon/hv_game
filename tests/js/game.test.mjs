// Node tests for the pure game logic (run by tests/test_js.py, or directly: node --test tests/js).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { mulberry32, selectIndices } from "../../web/js/random.js";
import { classify, judge, distanceToBox } from "../../web/js/zones.js";
import { Game, PENALTY, DEATH_SECONDS, strikePoint } from "../../web/js/game.js";
import { THERMOGRAM, hotSpot, temperatureAt, ironColour, drawThermogram } from "../../web/js/thermal.js";

const hv = { label: "24 kV", dl_m: 0.22, dv_m: 1.5, required_ppe: ["arc_suit", "helmet"] };
const lv = { label: "460 V", dl_m: 0, dv_m: 0.5, required_ppe: ["gloves"] };

test("selection matches the Python generator", () => {
  // Expected values printed by `hv_game.cases.generator.select_indices` (see tests/test_generator.py).
  const expected = JSON.parse(process.env.HV_EXPECTED_SELECTIONS ?? "null");
  if (expected) {
    for (const [seed, indices] of Object.entries(expected)) assert.deepEqual(selectIndices(10, 5, Number(seed)), indices);
  }
  assert.deepEqual(selectIndices(10, 5, 42), [6, 5, 8, 7, 1]);
  assert.deepEqual(selectIndices(10, 5, 1), [6, 1, 0, 9, 3]);
});

test("selection gives distinct indices in range", () => {
  for (let seed = 0; seed < 200; seed++) {
    const picked = selectIndices(10, 5, seed);
    assert.equal(new Set(picked).size, 5);
    assert.ok(picked.every((i) => i >= 0 && i < 10));
  }
  assert.throws(() => selectIndices(10, 11, 1));
});

test("mulberry32 stays in [0, 1)", () => {
  const rand = mulberry32(7);
  for (let i = 0; i < 1000; i++) {
    const v = rand();
    assert.ok(v >= 0 && v < 1);
  }
});

test("zones and verdicts", () => {
  assert.equal(classify(0.1, hv), "live");
  assert.equal(classify(1.0, hv), "vicinity");
  assert.equal(classify(2.0, hv), "safe");
  assert.equal(classify(0, lv), "live");
  assert.equal(judge(1.0, hv, new Set()), "violation_no_ppe");
  assert.equal(judge(1.0, hv, new Set(["arc_suit", "helmet"])), "warning");
  assert.equal(judge(0.2, hv, new Set(["arc_suit", "helmet"])), "violation_live_zone");
  assert.equal(judge(3, hv, new Set()), "ok");
});

test("distance to a box measures from the body surface and the raised hand", () => {
  const box = { min: { x: -0.5, y: 3.0, z: -0.5 }, max: { x: 0.5, y: 3.2, z: 0.5 } };
  assert.ok(Math.abs(distanceToBox(0, 0, box) - 0.75) < 1e-9); // standing below: 3.0 - 2.25
  const wall = { min: { x: 1, y: 0, z: -1 }, max: { x: 2, y: 2, z: 1 } };
  assert.ok(Math.abs(distanceToBox(0, 0, wall) - 0.75) < 1e-9); // 1 m away minus 0.25 m body radius
});

test("distance from a ladder: body and raised hand measured from the elevated feet (parity with zones.py)", () => {
  // Same numbers as tests/test_zones.py::test_distance_from_a_ladder.
  const conductor = { min: { x: -1, y: 3.0, z: -0.05 }, max: { x: 1, y: 3.2, z: 0.05 } };
  const close = (a, b) => assert.ok(Math.abs(a - b) < 1e-9, `${a} != ${b}`);
  close(distanceToBox(0, 0.45, conductor), Math.hypot(0.15, 0.75));
  close(distanceToBox(0, 0.45, conductor, undefined, undefined, 1.5), 0.15);
  const plinth = { min: { x: -1, y: 0, z: -1 }, max: { x: 1, y: 1.0, z: 1 } };
  close(distanceToBox(0, 0, plinth, undefined, undefined, 1.5), 0.5);
  // A negative elevation is a bug in the caller, as in zones.py (tests/test_zones.py::test_negative_elevation).
  assert.throws(() => distanceToBox(0, 0, plinth, undefined, undefined, -0.1), RangeError);
});

function makeGame() {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C07"); // five safety rules: equip, choose, interact, de-energise
  const targets = Object.fromEntries(
    kase.steps.filter((s) => s.type === "interact").map((s, i) => [s.target, { x: i * 0.1, y: 1, z: 0 }]),
  );
  const station = {
    live: [{ label: "feeder", voltage: "hv24", deenergisable: true, box: { min: { x: -0.5, y: 3.05, z: -0.2 }, max: { x: 0.5, y: 3.15, z: 0.2 } } }],
    targets,
    approach: { x: 0, z: 0 },
  };
  const events = [];
  const game = new Game({ pool, cases: [kase], stations: [station], seed: 1, start: { x: 0, z: 8 } });
  for (const name of ["say", "alarm", "electrocuted", "respawn", "vicinity", "question", "caseDone", "finished", "effect"]) {
    game.on(name, (...args) => events.push([name, ...args]));
  }
  return { game, kase, events };
}

test("vicinity without PPE costs points once per station and part; the player keeps control", () => {
  const { game, events } = makeGame();
  game.update(0.1, 0, 8); // safe at the start
  game.update(0.1, 0, 0); // below the live feeder: 0.65 m < 1.5 m without PPE
  assert.ok(events.some(([name]) => name === "alarm"));
  assert.ok(events.some(([name, , withoutPpe]) => name === "vicinity" && withoutPpe === true));
  assert.equal(game.results[0].points, 100 - PENALTY.no_ppe);
  assert.equal(game.lives, 3);
  assert.equal(game.dying, false);
  for (let i = 0; i < 20; i++) game.update(0.5, 0, 0); // staying there: no repeated charge, no push-back
  game.update(0.1, 0, 8);
  game.update(0.1, 0, 0); // leaving and entering again at the same station
  assert.equal(game.results[0].points, 100 - PENALTY.no_ppe);
  assert.ok(!events.some(([name]) => name === "electrocuted" || name === "respawn"));
});

test("a full case: choose, equip, interact in order, de-energise, finish", () => {
  const { game, kase, events } = makeGame();
  game.update(0.1, 0, 3);
  game.interact(0, 0); // choose step opens a question
  assert.ok(events.some(([name]) => name === "question"));
  assert.equal(game.answer(0).correct, true);
  game.closeQuestion();
  assert.equal(game.step.type, "equip");
  game.toggleItem("fleece_jacket"); // unsuitable: penalty, blocks the equip step
  for (const id of game.step.items) game.toggleItem(id);
  game.checkEquip();
  assert.equal(game.step.type, "equip");
  game.toggleItem("fleece_jacket");
  game.checkEquip();
  assert.equal(game.step.id, "c07-disconnect");
  while (game.step) {
    const target = game.station.targets[game.step.target];
    game.interact(target.x, target.z);
  }
  assert.ok(game.deenergised.has(0));
  assert.equal(game.results[0].points, 100 - PENALTY.unsafe_item);
  assert.ok(events.some(([name]) => name === "caseDone"));
  game.nextCase();
  assert.equal(game.finished, true);
  const report = events.find(([name]) => name === "finished")[1];
  assert.equal(report.max, 100);
  assert.equal(report.cases[0].recommendation, kase.recommendation);
});

test("missing tools and wrong answers cost points once per step", () => {
  const { game } = makeGame();
  game.interact(0, 0);
  assert.equal(game.answer(2).correct, false);
  game.closeQuestion();
  for (const id of game.step.items) game.toggleItem(id);
  game.checkEquip();
  game.toggleItem("arc_suit"); // take the suit off again: disconnect needs it
  game.interact(0, 0);
  game.interact(0, 0);
  assert.equal(game.step.id, "c07-disconnect");
  assert.equal(game.results[0].points, 100 - PENALTY.wrong_answer - PENALTY.missing_items);
});

test("walking past a later station's live part without PPE charges that station once, whatever the case", () => {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C07");
  const station = (z, live = []) => ({ live, targets: { isolator: { x: 0, y: 1, z } }, approach: { x: 0, z } });
  const part = { label: "open cell", voltage: "hv24", deenergisable: false, box: { min: { x: 4, y: 0, z: -0.2 }, max: { x: 5, y: 2, z: 0.2 } } };
  const stations = [station(-20), station(-30), station(-40), station(0, [part])];
  const game = new Game({ pool, cases: [kase, kase, kase, kase], stations, seed: 1, start: { x: 0, z: 8 } });
  for (let i = 0; i < 3; i++) {
    game.caseIndex = i; // cases 1-3 in turn
    game.update(0.1, 3, 0); // 1 m from station 4's part: its vicinity zone, without the PPE
    game.update(0.1, 0, 8); // away again
    game.update(0.1, 3, 0); // and back past it
  }
  assert.deepEqual(game.results.map((r) => r.points), [100, 100, 100, 100 - PENALTY.no_ppe]);
});

function electrocutionGame() {
  const made = makeGame();
  const live = { min: { x: -0.5, y: 0, z: -0.2 }, max: { x: 0.5, y: 2, z: 0.2 } }; // a reachable live part
  made.game.stations[0].live = [{ label: "open cell", voltage: "hv24", deenergisable: false, stationIndex: 0, box: live }];
  for (const id of made.game.pool.voltages.hv24.required_ppe) made.game.equipped.add(id);
  return made;
}

test("entering a live working zone electrocutes: life lost, frozen sequence, respawn", () => {
  const { game, events } = electrocutionGame();
  game.update(0.1, 0, 8); // on the way: not yet at the station
  game.update(0.1, 0, 0.3); // inside 0.22 m of the live part
  const [, info] = events.find(([name]) => name === "electrocuted");
  assert.equal(info.name, "24 kV open cell");
  assert.equal(info.voltage, "24 kV");
  assert.equal(info.gameOver, false);
  assert.deepEqual(info.point, { x: 0, y: 2, z: 0.2 }); // nearest point of the part to the raised hand
  assert.equal(game.lives, 2);
  assert.equal(game.results[0].points, 100 - PENALTY.live_zone);
  assert.match(events.findLast(([name]) => name === "say")[1], /ELECTROCUTED \(24 kV\).*2 lives left/);
  assert.equal(game.dying, true);
  // During the sequence: clocks paused, no input, no zone checks.
  const clock = game.routeTime;
  game.interact(0, 0);
  assert.ok(!events.some(([name]) => name === "question"));
  game.update(DEATH_SECONDS - 0.1, 0, 0.3);
  assert.equal(game.routeTime, clock);
  assert.equal(game.lives, 2);
  game.update(0.2, 0, 0.3);
  assert.equal(game.dying, false);
  // Reached the station's area before the accident (0, 0.3 is within its radius): restart at its approach.
  assert.deepEqual(events.find(([name]) => name === "respawn").slice(1), [0, 0]);
});

test("respawn before reaching the station goes back to the previous station or the route start", () => {
  const { game } = makeGame();
  assert.deepEqual(game.respawnPoint(), { x: 0, z: 8 }); // route start
  game.update(0.1, 0, 4);
  assert.equal(game.arrived, true);
  assert.deepEqual(game.respawnPoint(), { x: 0, z: 0 }); // the station's approach once reached
});

test("the third electrocution ends the game after the sequence; only completed stations score", () => {
  const { game, events } = electrocutionGame();
  assert.equal(game.lives, 3);
  for (let i = 0; i < 3; i++) {
    game.update(0.1, 0, 5); // safe (or finishing the previous sequence)
    game.update(0.1, 0, 0.3); // inside the live working zone
    game.update(DEATH_SECONDS, 0, 0.3); // the sequence ends: respawn (not after the last life)
  }
  assert.equal(game.lives, 0);
  assert.equal(game.gameOver, true);
  assert.equal(events.filter(([name]) => name === "electrocuted").length, 3);
  assert.equal(events.filter(([name]) => name === "respawn").length, 2);
  assert.equal(events.filter(([name]) => name === "electrocuted").at(-1)[1].gameOver, true);
  const report = events.find(([name]) => name === "finished")[1];
  assert.equal(report.gameOver, true);
  assert.equal(report.completed, 0);
  assert.equal(report.score, 0); // the station was not completed
  game.update(2, 0, 0.3);
  assert.equal(game.lives, 0); // nothing happens after game over
});

test("the arc strikes from the point of the part nearest the raised hand", () => {
  const box = { min: { x: 1, y: 2.3, z: -0.1 }, max: { x: 1.2, y: 2.5, z: 0.1 } };
  assert.deepEqual(strikePoint(0, 0, box), { x: 1, y: 2.3, z: 0 });
});

test("the thermogram shows the C06 hot terminal with a neutral ΔT reading", () => {
  const spot = hotSpot();
  assert.equal(spot.label, "T1");
  assert.equal(Math.round(spot.c), 78); // the case text: "one terminal shows 78 °C, far above the others"
  assert.ok(Math.abs(spot.deltaK - (78.4 - 41.2)) < 1e-9);
  assert.ok(Math.abs(temperatureAt(spot.u, spot.v) - spot.c) < 1e-9);
  assert.ok(temperatureAt(0.05, 0.95) < 30); // the panel away from the terminals is near ambient
  assert.deepEqual(ironColour(0), [0, 0, 20]);
  assert.deepEqual(ironColour(1), [255, 255, 235]);
  const texts = [];
  let rects = 0;
  const g = new Proxy({}, { get: (t, k) => (k === "fillText" ? (text) => texts.push(text) : k === "fillRect" ? () => rects++ : k in t ? t[k] : () => {}), set: (t, k, v) => ((t[k] = v), true) });
  drawThermogram(g, 384, 640, THERMOGRAM);
  assert.ok(texts.includes("Max 78.4 °C (T1)"));
  assert.ok(texts.some((t) => t.startsWith("ΔT 37.2 K")));
  assert.ok(texts.includes("20") && texts.includes("80")); // scale labels
  assert.ok(rects > 1000);
});

import { selectEmergency } from "../../web/js/random.js";
import { allowedSeconds, partName } from "../../web/js/game.js";

test("emergency selection matches the Python generator", () => {
  // Same table as tests/test_generator.py::EMERGENCY_KNOWN.
  const known = { 1: 1, 2: 2, 3: 3, 4: 2, 42: 3 };
  for (const [seed, index] of Object.entries(known)) assert.equal(selectEmergency(4, Number(seed)), index);
  assert.throws(() => selectEmergency(0, 1));
});

test("clocks scale with the number of steps", () => {
  const cases = [{ steps: [1, 2, 3] }, { steps: [1, 2] }];
  assert.equal(allowedSeconds(cases, 100, 10), 150);
});

test("part names do not repeat the voltage", () => {
  const level = { label: "24 kV" };
  assert.equal(partName({ label: "24 kV feeder conductors" }, level), "24 kV feeder conductors");
  assert.equal(partName({ label: "busbar" }, level), "24 kV busbar");
});

function makeEmergencyGame() {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C01"); // choose, interact, choose: no PPE or tools needed
  const emergency = pool.emergencies.find((e) => e.id === "E02");
  const station = (c) => ({
    live: [],
    targets: Object.fromEntries(c.steps.filter((s) => s.type === "interact").map((s) => [s.target, { x: 0, y: 1, z: 0 }])),
    approach: { x: 0, z: 0 },
  });
  const events = [];
  const game = new Game({ pool, cases: [kase], stations: [station(kase)], seed: 1, start: { x: 0, z: 0 }, emergency, emergencyStation: station(emergency) });
  for (const name of ["emergency", "outage", "caseDone", "finished", "say"]) game.on(name, (...args) => events.push([name, ...args]));
  return { game, pool, kase, emergency, events };
}

function finishCurrentCase(game) {
  while (game.step) {
    if (game.step.type === "choose") {
      game.interact(0, 0);
      game.answer(game.step.answer);
      game.closeQuestion();
    } else if (game.step.type === "equip") {
      for (const id of game.step.items) game.toggleItem(id);
      game.checkEquip();
    } else {
      game.interact(0, 0);
    }
  }
}

test("the emergency follows the route stations and has its own countdown", () => {
  const { game, pool, emergency, events } = makeEmergencyGame();
  assert.equal(game.cases.length, 2);
  assert.equal(game.progress.total, 1);
  const expected = pool.timing.emergency_base_s + pool.timing.emergency_per_step_s * emergency.steps.length;
  assert.equal(game.emergencyTimeTotal, expected);
  finishCurrentCase(game);
  game.nextCase();
  assert.ok(events.some(([name]) => name === "emergency"));
  assert.equal(game.clock.emergency, true);
  const routeBefore = game.routeTime;
  game.update(10, 0, 0);
  assert.equal(game.routeTime, routeBefore); // the route clock waits during the emergency
  assert.equal(game.emergencyTime, expected - 10);
  finishCurrentCase(game);
  assert.equal(game.results[1].completed, true);
  game.nextCase();
  const report = events.find(([name]) => name === "finished")[1];
  assert.equal(report.completed, 2);
  assert.equal(report.max, 200);
  assert.equal(report.outages, 0);
});

test("emergency time-out causes an outage but costs no life", () => {
  const { game, events } = makeEmergencyGame();
  finishCurrentCase(game);
  game.nextCase();
  for (let i = 0; i < 100 && !game.paused; i++) game.update(5, 0, 0);
  assert.ok(events.some(([name]) => name === "outage"));
  assert.equal(game.lives, 3);
  assert.equal(game.results[1].points, 0);
  assert.equal(game.results[1].completed, false);
  game.nextCase();
  const report = events.find(([name]) => name === "finished")[1];
  assert.equal(report.outages, 1);
  assert.equal(report.score, 100); // the completed route station still counts
});

test("the route clock running out ends the run", () => {
  const { game, events } = makeEmergencyGame();
  for (let i = 0; i < 1000 && !game.finished; i++) game.update(5, 0, 0);
  assert.equal(game.timeUp, true);
  const report = events.find(([name]) => name === "finished")[1];
  assert.equal(report.timeUp, true);
  assert.equal(report.completed, 0);
});

// ---- order rule, unsuitable items, route order, station targets ---------------------------------------------

/** C07 with its targets spread out (3 m apart) plus a part no step of C07 uses; PPE step already done. */
function makeSpreadGame() {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C07");
  const targets = { isolator: { x: 0, y: 1, z: 0 }, lock: { x: 0, y: 1, z: 3 }, test_point: { x: 0, y: 1, z: -3 },
    earth_switch: { x: 3, y: 1, z: 0 }, cover: { x: 3, y: 1, z: 3 }, decoy: { x: -3, y: 1, z: 0 } };
  const station = { live: [], targets, approach: { x: 0, z: 0 } };
  const game = new Game({ pool, cases: [kase], stations: [station], seed: 1, start: { x: 0, z: 0 } });
  const said = [];
  game.on("say", (text) => said.push(text));
  game.stepIndex = kase.steps.findIndex((s) => s.id === "c07-disconnect");
  for (const id of kase.steps.find((s) => s.type === "equip").items) game.equipped.add(id);
  return { game, said };
}

test("a near-miss is out of order only next to a later step's part that is in reach and closer", () => {
  const { game, said } = makeSpreadGame();
  game.interact(-2.8, 0); // next to a part C07 never uses
  assert.equal(said.at(-1), "Move closer to the highlighted part.");
  game.interact(0, 1.0); // 1.0 m from the isolator (max 0.6), lock 2.0 m away: just a near-miss
  assert.equal(said.at(-1), "Move closer to the highlighted part.");
  assert.equal(game.results[0].events.length, 0);
  game.interact(0, 2.6); // 0.4 m from the lock (a later step, max 0.6) and closer to it than to the isolator
  assert.match(said.at(-1), /that is a later step/); // first time: a warning only (could be a near-miss)
  assert.equal(game.results[0].events.length, 0);
  game.interact(0, 2.6); // pressed again at the same later part: now it is out of order
  assert.match(said.at(-1), /Out of order/);
  assert.deepEqual(game.results[0].events.map((e) => e.kind), ["order"]);
  game.interact(0, 0.2);
  assert.equal(game.step.id, "c07-lock");
  game.interact(0.2, 0.3); // back at the isolator (an earlier step): not out of order
  assert.equal(said.at(-1), "Move closer to the highlighted part.");
  assert.equal(game.results[0].points, 100 - PENALTY.order);
});

test("unsuitable items cost points once per station and only block interact steps", () => {
  const { game, said } = makeSpreadGame();
  game.toggleItem("metal_tape");
  game.toggleItem("metal_tape");
  game.toggleItem("metal_tape"); // picked again at the same station: no second penalty
  assert.equal(game.results[0].points, 100 - PENALTY.unsafe_item);
  game.interact(0, 0.2); // in reach of the isolator, but holding an unsuitable item
  assert.match(said.at(-1), /Remove unsuitable items first: .*press I/);
  assert.equal(game.step.id, "c07-disconnect");
  game.interact(0, 0.2); // blocked again, but no extra penalty: picking the item was already charged
  assert.equal(game.results[0].points, 100 - PENALTY.unsafe_item);
  assert.match(game.hint(0, 0.2), /Remove unsuitable items/);
  game.toggleItem("metal_tape");
  game.interact(0, 0.2);
  assert.equal(game.step.id, "c07-lock");

  // The same distractor picked again at another station costs points there.
  const pool = game.pool;
  const kases = ["C09", "C07"].map((id) => pool.cases.find((c) => c.id === id));
  const plain = (k) => ({ live: [], targets: Object.fromEntries(k.steps.filter((s) => s.type === "interact").map((s) => [s.target, { x: 0, y: 1, z: 0 }])), approach: { x: 0, z: 0 } });
  const two = new Game({ pool, cases: kases, stations: kases.map(plain), seed: 1, start: { x: 0, z: 0 } });
  two.toggleItem("water_extinguisher");
  two.toggleItem("water_extinguisher");
  two.caseIndex = 1;
  two.toggleItem("water_extinguisher");
  assert.equal(two.results[0].points, 100 - PENALTY.unsafe_item);
  assert.equal(two.results[1].points, 100 - PENALTY.unsafe_item);
});

test("the game exposes where the emergency sits in the route", () => {
  const { game, emergency } = makeEmergencyGame();
  assert.equal(game.emergencyIndex, 1); // one route case: the emergency follows it
  assert.equal(game.cases[game.emergencyIndex].id, emergency.id);
  const { game: none } = makeGame();
  assert.equal(none.emergencyIndex, -1);
});

test("verdictAt reports the worst zone without side effects", () => {
  const { game, events } = makeGame();
  assert.equal(game.verdictAt(0, 8), "ok");
  assert.equal(game.verdictAt(0, 0), "violation_no_ppe");
  assert.equal(events.length, 0);
  assert.equal(game.results[0].points, 100);
});

let webHooked = false;
/** Import a three.js module of web/js in Node: resolve the bare "three" import to the vendored copy, stub canvas. */
async function importWeb(name) {
  if (!webHooked) {
    const { register } = await import("node:module");
    const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
    const hook = `export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`;
    register(`data:text/javascript,${encodeURIComponent(hook)}`);
    const ctx = new Proxy({}, { get: (t, k) => (k === "measureText" ? () => ({ width: 10 }) : () => {}), set: () => true });
    globalThis.document ??= { createElement: () => ({ getContext: () => ctx, width: 0, height: 0, style: {} }), addEventListener: () => {} };
    globalThis.window ??= { addEventListener: () => {} };
    webHooked = true;
  }
  return import(`../../web/js/${name}`);
}

test("every interact target in the pool is registered by its station builder", async () => {
  const { buildStation } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  for (const kase of [...pool.cases, ...pool.emergencies]) {
    const slot = kase.station === "control_room" ? pool.layout.emergency_slot : pool.layout.slots[0];
    const s = buildStation(kase, slot);
    for (const step of kase.steps.filter((st) => st.type === "interact" || st.type === "use")) {
      assert.ok(s.targets[step.target], `${kase.id} ${step.id}: station ${kase.station} has no target ${step.target}`);
    }
    for (const name of Object.keys(s.effects)) assert.ok(s.targets[name], `${kase.station}: effect for unknown target ${name}`);
    if (kase.effect === "smoke") assert.ok(s.smoke, `${kase.id}: smoke effect needs the kiosk smoke`);
  }
});

test("the player can walk out of, or is pushed out of, an obstacle that moved onto them", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { FirstPersonControls } = await importWeb("controls.js");
  const controls = new FirstPersonControls(new THREE.PerspectiveCamera(), {}, 9.7);
  controls.obstacles = [new THREE.Box3(new THREE.Vector3(-0.5, 0, -0.5), new THREE.Vector3(0.5, 1, 0.5))];
  controls.teleport(0.3, 0); // inside the box, 0.2 m from its +x edge
  controls.tryMove(-0.05, 0); // deeper in: blocked
  assert.equal(controls.position.x, 0.3);
  controls.tryMove(0.05, 0); // towards the nearest edge: allowed
  assert.ok(Math.abs(controls.position.x - 0.35) < 1e-9);
  controls.teleport(0.9, 0); // free, 0.4 m from the box
  controls.tryMove(-0.2, 0); // would overlap: blocked
  assert.equal(controls.position.x, 0.9);
  controls.teleport(0.1, 0);
  assert.equal(controls.pushOut((x) => x < 0), true); // pushed to the nearest free spot the predicate accepts
  assert.ok(controls.isFree(controls.position.x, controls.position.z) && controls.position.x < 0);
  assert.equal(controls.pushOut(), false); // already free
});

test("view choice: URL wins, then the stored choice, then third person; V toggles unless VR forces first", async () => {
  const { chooseView, nextView } = await importWeb("controls.js");
  assert.equal(chooseView("first", "third"), "first");
  assert.equal(chooseView(null, "first"), "first");
  assert.equal(chooseView("bogus", "nonsense"), "third");
  assert.equal(chooseView(null, null), "third");
  assert.equal(nextView("third"), "first");
  assert.equal(nextView("first"), "third");
  assert.equal(nextView("first", false), "first"); // VR: third person not allowed
});

test("the third-person camera is pulled in front of an obstacle and never moves the player", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { FirstPersonControls, cameraDistance, THIRD_PERSON } = await importWeb("controls.js");
  const wall = new THREE.Box3(new THREE.Vector3(-2, 0, 1), new THREE.Vector3(2, 3, 1.2)); // 1 m behind the player
  const origin = new THREE.Vector3(0, 1.6, 0);
  const back = new THREE.Vector3(0, 0, 1);
  assert.ok(Math.abs(cameraDistance(origin, back, 3, [wall]) - 0.8) < 1e-9); // 1 m minus the 0.2 m margin
  assert.equal(cameraDistance(origin, back, 3, []), 3);
  const controls = new FirstPersonControls(new THREE.PerspectiveCamera(), {}, 9.7);
  controls.obstacles = [wall];
  controls.setView("third");
  controls.update(0.1);
  assert.ok(controls.camera.position.length() < 1.0); // pulled in
  assert.deepEqual([controls.position.x, controls.position.z], [0, 0]);
  controls.obstacles = [];
  controls.update(0.1);
  const full = Math.hypot(THIRD_PERSON.side, THIRD_PERSON.up, THIRD_PERSON.back);
  assert.ok(Math.abs(controls.camera.position.length() - full) < 1e-6);
  controls.allowThirdPerson = false; // VR
  assert.equal(controls.toggleView(), "first");
  assert.equal(controls.toggleView(), "first");
  controls.frozen = true; // electrocution: no movement
  controls.enabled = true;
  controls.keys.add("KeyW");
  controls.update(0.5);
  assert.deepEqual([controls.position.x, controls.position.z], [0, 0]);
});

test("the worker's appearance follows the equipped items", async () => {
  const { appearance, Player } = await importWeb("player.js");
  assert.deepEqual(appearance(new Set()), { suit: "work", helmet: "hard_hat", visor: false, gloves: "bare", boots: false, tool: null });
  const full = appearance(new Set(["arc_suit", "face_shield", "gloves_class0", "helmet", "boots", "hv_detector", "co2_extinguisher"]));
  assert.deepEqual(full, { suit: "arc", helmet: "insulating", visor: true, gloves: "insulating", boots: true, tool: "co2_extinguisher" });
  assert.equal(appearance(new Set(["arc_suit", "fleece_jacket"])).suit, "fleece"); // the unsuitable layer shows
  assert.equal(appearance(new Set(["leather_gloves"])).gloves, "leather");
  // The model builds and animates without a renderer; the electrocution leaves it lying on the ground.
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const rig = new THREE.Object3D();
  const player = new Player(rig, new THREE.Scene());
  player.setEquipment(new Set(["arc_suit", "hv_detector"]));
  assert.equal(player.tools.hv_detector.visible, true);
  for (const name of ["interact", "success", "thumbsUp", "recoil", "lookAround", "spray"]) {
    player.play(name, { point: { x: 1, y: 1, z: -1 } });
    for (let i = 0; i < 30; i++) player.update(0.05, 2);
  }
  player.play("electrocute", { point: { x: 0, y: 2.3, z: -0.5 } });
  player.play("success"); // nothing interrupts the death
  assert.equal(player.action.name, "electrocute");
  for (let i = 0; i < 60; i++) player.update(0.05, 0);
  assert.ok(player.root.rotation.x > 1.3); // fallen on its back
  assert.equal(rig.position.length(), 0); // only the model moved, not the player position
  player.reset();
  assert.equal(player.root.rotation.x, 0);
  assert.equal(player.action, null);
});

test("ambient HV noise fades with distance and gets louder in the zones; sound is on unless stored off", async () => {
  const { humLevel, chooseSound } = await import("../../web/js/audio.js");
  assert.equal(humLevel(0, "live"), 1);
  assert.equal(humLevel(8, "safe"), 0);
  assert.ok(humLevel(2, "safe") > humLevel(4, "safe"));
  assert.ok(humLevel(1.2, "vicinity") > humLevel(1.2, "safe"));
  assert.ok(humLevel(6, "safe", 5) === 0);
  assert.equal(chooseSound(null), true);
  assert.equal(chooseSound("on"), true);
  assert.equal(chooseSound("off"), false);
});

test("the transformer is unfenced: a raised hand behind the tank is electrocuted, the route stays clear", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildBackground, Lightning } = await importWeb("scene.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const bg = buildBackground(new THREE.Scene(), pool.layout);
  const boxes = bg.live.map((p) => new THREE.Box3().setFromObject(p.mesh));
  const obstacles = bg.obstacles.map((m) => new THREE.Box3().setFromObject(m));
  const hv = pool.voltages.hv24;
  const free = (x, z) => obstacles.every((b) => Math.hypot(x - THREE.MathUtils.clamp(x, b.min.x, b.max.x), z - THREE.MathUtils.clamp(z, b.min.z, b.max.z)) >= 0.25);
  const nearest = (x, z) => Math.min(...boxes.map((b) => distanceToBox(x, z, b)));
  assert.ok(obstacles.some((b) => b.max.y > 1.7 && b.max.y < 1.9), "the transformer tank is an obstacle");
  assert.ok(!obstacles.some((b) => Math.abs(b.max.y - 2.0) < 0.01), "no 2.0 m fence panels any more");
  assert.ok(free(0, -0.36) && classify(nearest(0, -0.36), hv) === "live", "behind the tank the bushings are in reach");
  for (const b of boxes) assert.ok(b.min.y >= 2.25 && b.max.y <= 5, "live parts between reach height and 5 m");
  // The route: start, every slot's approach (2.2 m in front) and back; sample the straight segments.
  const front = (deg) => ({ x: Math.sin((deg * Math.PI) / 180), z: Math.cos((deg * Math.PI) / 180) });
  const points = [pool.layout.start, ...pool.layout.slots.map((s) => ({ x: s.x + front(s.facing_deg).x * 2.2, z: s.z + front(s.facing_deg).z * 2.2 })), pool.layout.start];
  for (let i = 0; i < points.length - 1; i++) {
    for (let t = 0; t <= 1; t += 0.02) {
      const x = points[i].x + (points[i + 1].x - points[i].x) * t;
      const z = points[i].z + (points[i + 1].z - points[i].z) * t;
      assert.ok(nearest(x, z) > hv.dv_m + 0.6, `route at ${x.toFixed(2)}, ${z.toFixed(2)} is within the walkway of a zone`);
    }
  }
  const lightning = new Lightning(new THREE.Scene());
  lightning.strike({ x: 0, y: 2.3, z: 0 }, { x: 0, y: 1.25, z: -0.4 }, 0.6);
  for (let i = 0; i < 10; i++) lightning.update(0.05);
  lightning.update(1);
  assert.equal(lightning.group.visible, false);
});

test("E on an aimed object: current step, later step (order rule), plain equipment (info), away from the station", () => {
  const { game, events } = makeGame();
  const hit = (target, station = 0, label = target) => ({ station, target, label, info: `about ${label}` });
  // First step of C07 is a question: at the station, E opens it whatever is aimed at.
  assert.equal(game.actionFor(hit("isolator"), 0, 0).kind, "decide");
  assert.equal(game.actionFor(null, 0, 8).kind, "none"); // away from the station, nothing aimed at
  assert.equal(game.actionFor(hit("isolator"), 0, 8).kind, "inspect"); // away from the station: info only
  game.interact(0, 0);
  game.answer(game.step.answer);
  game.closeQuestion();
  for (const id of game.step.items) game.toggleItem(id);
  game.checkEquip();
  assert.equal(game.step.id, "c07-disconnect");
  const first = game.station.targets.isolator;
  assert.deepEqual(game.actionFor(hit("isolator"), first.x, first.z), { kind: "step", prompt: `E: ${game.step.text}` });
  const later = game.kase.steps.find((s, i) => i > game.stepIndex && s.type === "interact").target;
  assert.equal(game.actionFor(hit(later), 0, 0).kind, "later");
  assert.equal(game.actionFor(hit(null, 0, "24 kV switchgear bay"), first.x, first.z + 2).kind, "inspect"); // out of the step's reach
  // Within the step's max_m, the housing (or any mesh of this station) means the step: third person cannot always
  // put a target this close under the crosshair.
  assert.deepEqual(game.actionFor(hit(null, 0, "24 kV switchgear bay"), first.x, first.z + 0.4), { kind: "step", prompt: `E: ${game.step.text}` });
  assert.equal(game.actionFor(hit(null, null, "perimeter fence"), first.x, first.z + 0.4).kind, "inspect"); // not this station
  assert.equal(game.actionFor(hit("isolator", null, "transformer"), 0, 0).kind, "inspect"); // background equipment

  // Inspecting costs nothing and shows the info.
  game.interactWith(hit(null, null, "24 kV transformer T1"), 0, 0);
  assert.match(events.findLast(([name]) => name === "say")[1], /^24 kV transformer T1: about/);
  assert.equal(game.results[0].points, 100);
  // A later step's target: warned first, charged on a repeat (the existing order rule).
  game.interactWith(hit(later), 0, 0);
  assert.equal(game.results[0].points, 100);
  game.interactWith(hit(later), 0, 0);
  assert.equal(game.results[0].points, 100 - PENALTY.order);
  // The current target does the step with the usual rules.
  game.interactWith(hit("isolator"), first.x, first.z);
  assert.equal(game.step.id, "c07-lock");
  // Nothing aimed at: the old position-based interact still works.
  const lock = game.station.targets.lock;
  game.interactWith(null, lock.x, lock.z);
  assert.notEqual(game.step.id, "c07-lock");
  game.deathTime = 1; // no actions during the electrocution sequence
  assert.equal(game.actionFor(hit("isolator"), 0, 0).kind, "none");
});

test("the perimeter fence encloses the section with a gate at the entrance and clears every station", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildBackground, FENCE_HEIGHT_M } = await importWeb("scene.js");
  const { buildStation } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const half = pool.layout.area_m / 2;
  const bg = buildBackground(new THREE.Scene(), pool.layout);
  const panels = bg.fence.map((m) => new THREE.Box3().setFromObject(m));
  assert.ok(FENCE_HEIGHT_M >= 1.8); // docs/safety-basis.md: external fence >= 1.8 m
  assert.ok(panels.length > 0 && bg.fence.every((m) => bg.obstacles.includes(m)), "fence panels collide");
  for (const side of ["min.x", "max.x", "min.z", "max.z"]) {
    const [end, axis] = side.split(".");
    const edge = end === "min" ? -half : half;
    assert.ok(panels.some((b) => Math.abs(b[end][axis] - edge) < 1e-6), `fence on the ${side} side`);
  }
  // The gate: no panel on the entrance side within 1.5 m of the start's x; the start itself is inside the bounds.
  const { start } = pool.layout;
  const entrance = panels.filter((b) => Math.abs(b.max.z - half) < 1e-6 && Math.abs(b.min.z - half) < 1e-6);
  assert.ok(entrance.length && entrance.every((b) => b.max.x < start.x - 1.5 || b.min.x > start.x + 1.5), "gate at the entrance");
  assert.ok(Math.abs(start.x) < half - 0.3 && Math.abs(start.z) < half - 0.3);
  // The gate is closed (kept locked): its leaf spans the opening just outside the fence line and collides, clear
  // of the start point and the walkway past it (0.6 m) for the player's body.
  const leaf = panels.find((b) => b.min.x <= start.x - 1.5 && b.max.x >= start.x + 1.5 && b.min.z > half - 1e-6 && b.max.z < half + 0.2);
  assert.ok(leaf, "closed gate leaf in the opening");
  assert.ok(leaf.min.z - (start.z + 0.6) > 0.25, "the leaf leaves the start and its walkway free");
  // Stations stay inside the fence line (the kiosk stands against it at the entrance, its canopy above the fence).
  const fenceZone = (b) => b.max.x > half - 0.05 || b.min.x < -half + 0.05 || b.max.z > half - 0.05 || b.min.z < -half + 0.05;
  for (const kase of [...pool.cases, ...pool.emergencies]) {
    const slots = kase.station === "control_room" ? [pool.layout.emergency_slot] : pool.layout.slots;
    for (const slot of slots) {
      const s = buildStation(kase, slot);
      s.group.traverse((o) => {
        if (o.isMesh) assert.ok(!fenceZone(new THREE.Box3().setFromObject(o)), `${kase.id} at (${slot.x}, ${slot.z}) touches the fence`);
      });
    }
  }
});

test("C09's unfenced bay keeps its live parts at or above the minimum height", async () => {
  const { buildStation } = await importWeb("stations.js");
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C09");
  const s = buildStation(kase, pool.layout.slots[0]);
  assert.ok(s.live.length > 0);
  for (const part of s.live) assert.ok(new THREE.Box3().setFromObject(part.mesh).min.y >= pool.layout.live_part_min_height_m);
});

// ---- climbing (C02 disconnector, C09 auxiliary transformer) ---------------------------------------------------------
function makeClimbGame(caseId = "C02") {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === caseId);
  // Station at the origin, front towards +z: blades/fuses at about 3.1 m, the ladder's foot at z 1.1, its stand
  // (feet 1.5 m up) at z 0.45, 0.16 m from the live parts' surface: inside the 0.22 m live working zone while live.
  const targets = {
    handle: { x: 0.9, y: 1, z: 0.2 }, lock: { x: 0.9, y: 0.8, z: 0.2 }, test_point: { x: -0.3, y: 2.9, z: 0.3 },
    earth_point: { x: -0.8, y: 0.4, z: 0.15 }, ladder: { x: 0.3, y: 0.8, z: 1.1 }, insulator: { x: 0.6, y: 2.9, z: 0 },
    isolator: { x: -1.6, y: 1.1, z: 0.3 }, permit_board: { x: 1.9, y: 1.3, z: 1.0 }, fuses: { x: 0.3, y: 3.1, z: 0 },
  };
  const station = {
    live: [{ label: "24 kV disconnector blades", voltage: "hv24", deenergisable: true, box: { min: { x: -0.6, y: 3.14, z: -0.04 }, max: { x: 0.6, y: 3.2, z: 0.04 } } }],
    targets,
    stands: { ladder: { x: 0.3, z: 0.45 } },
    approach: { x: 0, z: 2.2 },
  };
  const events = [];
  const game = new Game({ pool, cases: [kase], stations: [station], seed: 1, start: { x: 0, z: 8 } });
  for (const name of ["say", "electrocuted", "respawn", "climb", "caseDone", "question"]) game.on(name, (...args) => events.push([name, ...args]));
  const at = (name) => targets[name];
  return { game, kase, events, at, pool };
}

/** Play the current step correctly (answers right, equips what it needs) with the player at its target. */
function playStep(game, at) {
  const step = game.step;
  const before = `${game.caseIndex}:${game.stepIndex}`;
  if (step.type === "choose") {
    game.interact(0, 2);
    game.answer(step.answer);
    game.closeQuestion();
  } else if (step.type === "equip") {
    for (const id of step.items) if (!game.equipped.has(id)) game.toggleItem(id);
    game.checkEquip();
  } else {
    for (const id of step.requires) if (!game.equipped.has(id)) game.toggleItem(id);
    const pos = game.elevation > 0 ? game.station.stands.ladder : at(step.target);
    game.interact(pos.x, pos.z);
  }
  assert.notEqual(`${game.caseIndex}:${game.stepIndex}`, before, `step ${step.id} did not complete`);
}

test("C02: climbing after isolating, locking, testing and earthing replaces the insulator with full marks", () => {
  const { game, events, at } = makeClimbGame("C02");
  game.update(0.1, 0, 2.2);
  let climbed = false;
  while (game.step) {
    if (game.step.id === "c02-replace") {
      assert.equal(game.elevation, 1.5);
      const stand = game.station.stands.ladder;
      const { verdict } = game.update(0.1, stand.x, stand.z); // dead and earthed: no zone at all
      assert.equal(verdict, "ok");
      climbed = true;
      assert.equal(game.actionFor({ station: 0, target: "insulator", label: "insulator" }, stand.x, stand.z).kind, "step");
      // Anything that is not the current step (here: the fence) means climbing down.
      assert.equal(game.actionFor({ station: null, target: null, label: "perimeter fence", info: "" }, stand.x, stand.z).kind, "climbDown");
    }
    playStep(game, at);
  }
  assert.ok(climbed);
  assert.equal(game.elevation, 0);
  assert.ok(game.deenergised.has(0));
  assert.deepEqual(events.filter(([n]) => n === "climb").map(([, c]) => [c.elevation, c.x, c.z]), [[1.5, 0.3, 0.45], [0, 0.3, 1.1]]);
  assert.equal(game.results[0].points, 100);
  assert.ok(game.results[0].completed);
  assert.ok(!events.some(([n]) => n === "electrocuted"));
});

test("C02: climbing while the blades are still live is possible: order rule, then electrocution at the climbed height", () => {
  const { game, events, at } = makeClimbGame("C02");
  playStep(game, at); // PPE
  playStep(game, at); // question
  assert.equal(game.step.id, "c02-operate");
  game.toggleItem("grp_ladder");
  const hit = { station: 0, target: "ladder", label: "ladder" };
  const foot = at("ladder");
  assert.equal(game.actionFor(hit, foot.x, foot.z).kind, "climb");
  // From the ground the stand is only in the vicinity zone (PPE worn): a warning, no violation.
  const stand = game.station.stands.ladder;
  assert.equal(game.verdictAt(stand.x, stand.z), "warning");
  game.interactWith(hit, foot.x, foot.z);
  assert.equal(game.elevation, 1.5);
  assert.ok(events.some(([n, text]) => n === "say" && /Not yet/.test(text)));
  assert.equal(game.step.id, "c02-operate"); // the climb step did not complete
  game.update(0.1, stand.x, stand.z);
  const zap = events.find(([n]) => n === "electrocuted");
  assert.ok(zap, "electrocuted on the ladder");
  assert.ok(zap[1].point.y > 3.1); // the arc strikes at the blades, level with the raised hand
  assert.equal(game.lives, 2);
  assert.equal(game.results[0].points, 100 - PENALTY.live_zone);
  game.update(DEATH_SECONDS + 0.1, stand.x, stand.z);
  assert.ok(events.some(([n]) => n === "respawn"));
  assert.equal(game.elevation, 0); // respawn is on the ground
  assert.equal(game.ladder, null);
});

test("climbing: aluminium ladder blocked by the unsafe-item rule, missing ladder charged, C climbs down", () => {
  const { game, events, at } = makeClimbGame("C02");
  while (game.step.id !== "c02-climb") playStep(game, at);
  const foot = at("ladder");
  game.toggleItem("aluminium_ladder"); // unsafe: penalty once, blocks the step
  game.interact(foot.x, foot.z);
  assert.equal(game.elevation, 0);
  assert.equal(game.results[0].points, 100 - PENALTY.unsafe_item);
  game.toggleItem("aluminium_ladder");
  game.interact(foot.x, foot.z); // no GRP ladder in hand
  assert.equal(game.elevation, 0);
  assert.equal(game.results[0].points, 100 - PENALTY.unsafe_item - PENALTY.missing_items);
  game.toggleItem("grp_ladder");
  game.interact(foot.x, foot.z);
  assert.equal(game.elevation, 1.5);
  assert.match(game.hint(0.3, 0.45), /On the ladder/);
  // Climbing down early (before the part is replaced): back on the ground, the step stays.
  game.climbDown(0.3, 0.45);
  assert.equal(game.elevation, 0);
  assert.equal(game.step.id, "c02-replace");
  assert.deepEqual(events.filter(([n]) => n === "climb").at(-1)[1].elevation, 0);
  game.climbDown(0.3, 1.1); // on the ground: nothing happens
  assert.equal(events.filter(([n]) => n === "climb").length, 2);
});

test("C09: the transformer's fuses are replaced from the ladder after the rules on both sides", () => {
  const { game, at, kase } = makeClimbGame("C09");
  assert.equal(kase.deenergised_by, "c09-earth");
  game.update(0.1, 0, 2.2);
  while (game.step) playStep(game, at);
  assert.equal(game.results[0].points, 100);
  assert.equal(game.elevation, 0);
});

test("C09: climbing early while T2 is still live: order rule, then electrocution at the climbed height", () => {
  const { game, events, at } = makeClimbGame("C09");
  while (game.step.id !== "c09-isolate") playStep(game, at); // signed in and PPE on, nothing isolated yet
  game.toggleItem("grp_ladder");
  const hit = { station: 0, target: "ladder", label: "ladder" };
  const foot = at("ladder");
  assert.equal(game.actionFor(hit, foot.x, foot.z).kind, "climb");
  game.interactWith(hit, foot.x, foot.z);
  assert.equal(game.elevation, 1.5);
  assert.ok(events.some(([n, text]) => n === "say" && /Not yet/.test(text)));
  assert.equal(game.step.id, "c09-isolate"); // the climb step did not complete
  const stand = game.station.stands.ladder;
  game.update(0.1, stand.x, stand.z);
  assert.ok(events.some(([n]) => n === "electrocuted"), "electrocuted on the ladder");
  assert.equal(game.lives, 2);
  game.update(DEATH_SECONDS + 0.1, stand.x, stand.z);
  assert.equal(game.elevation, 0);
});

test("ladder stands at every slot keep other stations' and the background's live parts out of reach at the climbed height", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation } = await importWeb("stations.js");
  const { buildBackground } = await importWeb("scene.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const boxOf = (mesh) => new THREE.Box3().setFromObject(mesh);
  const background = buildBackground(new THREE.Scene(), pool.layout).live.map((p) => ({ ...p, slot: -1 }));
  // Every live part any station can show at every slot (the kiosk at its own slot), tagged with its slot.
  const others = [];
  for (const kase of [...pool.cases, ...pool.emergencies]) {
    if (kase.station === "control_room") {
      for (const p of buildStation(kase, pool.layout.emergency_slot).live) others.push({ ...p, slot: -1 });
      continue;
    }
    pool.layout.slots.forEach((slot, j) => {
      for (const p of buildStation(kase, slot).live) others.push({ ...p, slot: j });
    });
  }
  let checked = 0;
  for (const kase of pool.cases) {
    const climbs = kase.steps.filter((st) => st.type === "interact" && st.climb_to_m > 0);
    if (!climbs.length) continue;
    pool.layout.slots.forEach((slot, i) => {
      const s = buildStation(kase, slot);
      for (const step of climbs) {
        const spot = s.climb[step.target];
        assert.ok(spot, `${kase.id}: station ${kase.station} has no ladder ${step.target}`);
        const v = spot.stand.getWorldPosition(new THREE.Vector3());
        for (const part of [...background, ...others.filter((p) => p.slot !== i)]) {
          const level = pool.voltages[part.voltage];
          const d = distanceToBox(v.x, v.z, boxOf(part.mesh), undefined, undefined, step.climb_to_m);
          assert.ok(d >= level.dv_m, `${kase.id} ladder at slot ${i}: ${part.label} only ${d.toFixed(2)} m away`);
          checked++;
        }
      }
    });
  }
  assert.ok(checked > 0);
});

// ---- tool in hand (T-108) ---------------------------------------------------------------------------------------
/** makeGame() with the question answered and the equip step done (C07 carries hv_detector, padlock_tag, cover). */
function toolGame() {
  const made = makeGame();
  const { game } = made;
  game.on("held", (id) => made.events.push(["held", id]));
  game.interact(0, 0);
  game.answer(0);
  game.closeQuestion();
  for (const id of game.step.items) game.toggleItem(id);
  game.checkEquip();
  return made;
}

test("1-9 and the wheel select carried tools only, in pool order, wrapping; empty slots keep the hand", () => {
  const { game, events } = makeGame();
  const says = () => events.filter(([name]) => name === "say").map(([, text]) => text);
  assert.equal(game.held, null);
  assert.equal(game.selectSlot(1), null); // no tools at all
  assert.match(says().at(-1), /carry no tools/);
  assert.equal(game.cycleTool(1), null);
  game.toggleItem("helmet"); // PPE never takes a slot or the hand
  assert.deepEqual(game.toolSlots, []);
  assert.equal(game.held, null);
  game.toggleItem("insulating_cover");
  assert.equal(game.held, "insulating_cover"); // the first tool taken goes into the empty hand
  game.toggleItem("hv_detector");
  game.toggleItem("padlock_tag");
  assert.equal(game.held, "insulating_cover"); // later tools do not replace it
  assert.deepEqual(game.toolSlots, ["hv_detector", "padlock_tag", "insulating_cover"]); // pool order, not pick order
  assert.equal(game.selectSlot(1), "hv_detector");
  assert.equal(game.selectSlot(3), "insulating_cover");
  assert.equal(game.selectSlot(4), "insulating_cover"); // empty slot: feedback, hand unchanged
  assert.match(says().at(-1), /Slot 4 is empty: you carry 3 tools \(keys 1-3\)/);
  assert.equal(game.cycleTool(1), "hv_detector"); // wraps forward
  assert.equal(game.cycleTool(-1), "insulating_cover"); // and back
  assert.equal(game.cycleTool(-1), "padlock_tag");
  game.toggleItem("padlock_tag"); // put away the tool in hand: the next carried tool takes its place
  assert.equal(game.held, "hv_detector");
  game.toggleItem("hv_detector");
  game.toggleItem("insulating_cover");
  assert.equal(game.held, null);
  assert.equal(game.hold("helmet"), null); // only a carried tool can be held
});

test("X uses the held tool: an interact step that needs it works as with E; no tool, wrong place give feedback", () => {
  const { game, events } = toolGame();
  const says = () => events.filter(([name]) => name === "say").map(([, text]) => text);
  const hitAt = (target) => ({ station: 0, target, label: target, info: "" });
  assert.equal(game.step.id, "c07-disconnect");
  const isolator = game.station.targets.isolator;
  game.hold("hv_detector");
  // No tool step here: the isolator is worked with E; X gives feedback and changes nothing.
  assert.equal(game.useAction(hitAt("isolator"), isolator.x, isolator.z).kind, "idle");
  game.useHeldTool(hitAt("isolator"), isolator.x, isolator.z);
  assert.match(says().at(-1), /Nothing to use the HV voltage detector on here/);
  assert.equal(game.step.id, "c07-disconnect");
  game.interactWith(hitAt("isolator"), isolator.x, isolator.z); // E still does the step
  const lock = game.station.targets.lock;
  game.hold("padlock_tag");
  const action = game.useAction(hitAt("lock"), lock.x, lock.z);
  assert.deepEqual(action, { kind: "use", prompt: `X: ${game.step.text}` });
  game.useHeldTool(hitAt("lock"), lock.x, lock.z); // the padlock on the lock: done with X
  assert.equal(game.step.id, "c07-verify");
  assert.ok(events.some(([name, , target]) => name === "effect" && target === "lock"));
  // The wrong tool on an interact step is simply "nothing to use it on": the step stays (E rules unchanged).
  const test = game.station.targets.test_point;
  assert.equal(game.useAction(hitAt("test_point"), test.x, test.z).kind, "idle");
  game.hold("hv_detector");
  assert.equal(game.useAction(hitAt("test_point"), test.x, test.z).kind, "use");
  assert.equal(game.useAction(hitAt("test_point"), 0, 8).kind, "idle"); // away from the station
  assert.equal(game.useAction(null, test.x, test.z).kind, "idle");
  for (const id of game.toolSlots) game.toggleItem(id); // empty hand
  assert.equal(game.useAction(hitAt("test_point"), test.x, test.z).kind, "noTool");
  game.useHeldTool(hitAt("test_point"), test.x, test.z);
  assert.match(says().at(-1), /Nothing in hand/);
  game.paused = true;
  assert.equal(game.useAction(hitAt("test_point"), test.x, test.z).kind, "none");
  assert.equal(game.results[0].points, 100);
});

/** A game whose only case is a held-tool step, as C11/C12 will use (pool steps of type "use", schema UseStep). */
function useGame({ requires = [] } = {}) {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = {
    id: "CX", title: "Fire in a cabinet", voltage: "lv460", station: "lv_panel_460", briefing: "", recommendation: "", common_mistake: "", sources: ["test"],
    steps: [{ type: "use", id: "cx-spray", text: "Spray the base of the fire", tool: "co2_extinguisher", target: "fire", min_m: 1.25, max_m: 2.25, requires, done_text: "Fire out." }],
  };
  const station = { live: [], targets: { fire: { x: 0, y: 0.5, z: 0 } }, approach: { x: 0, z: 2 } };
  const events = [];
  const game = new Game({ pool, cases: [kase], stations: [station], seed: 1, start: { x: 0, z: 8 } });
  for (const name of ["say", "effect", "caseDone", "sound"]) game.on(name, (...args) => events.push([name, ...args]));
  const fire = { station: 0, target: "fire", label: "fire", info: "" };
  return { game, events, fire, says: () => events.filter(([name]) => name === "say").map(([, text]) => text) };
}

test("a use step: only the named tool, from within [min_m, max_m] of the target; E explains; wrong tool fails", () => {
  const { game, events, fire, says } = useGame({ requires: ["gloves_class0"] });
  game.interactWith(fire, 0, 1.8); // E on a use step only explains
  assert.match(says().at(-1), /Press I and take the CO2 fire extinguisher, then press X: Spray the base/);
  assert.equal(game.actionFor(fire, 0, 1.8).kind, "step");
  game.toggleItem("water_extinguisher"); // a distractor: charged once when picked
  assert.equal(game.results[0].points, 100 - PENALTY.unsafe_item);
  game.toggleItem("co2_extinguisher");
  assert.equal(game.held, "water_extinguisher");
  assert.match(game.hint(0, 1.8), /Remove unsuitable items: Water fire extinguisher/); // the distractor first
  assert.equal(game.toolAdvice(game.step), "Select the CO2 fire extinguisher (1-9 or the mouse wheel) and press X");
  assert.equal(game.useAction(fire, 0, 1.8).kind, "wrongTool");
  game.useHeldTool(fire, 0, 1.8); // water on live equipment: feedback with the reason, charged once per step
  assert.match(says().at(-1), /^Wrong tool: This water extinguisher is not tested/);
  game.useHeldTool(fire, 0, 1.8);
  assert.equal(game.results[0].points, 100 - 2 * PENALTY.unsafe_item);
  assert.equal(game.step.id, "cx-spray");
  game.cycleTool(1);
  assert.equal(game.held, "co2_extinguisher");
  assert.equal(game.useAction(fire, 0, 1.8).prompt, "X: Spray the base of the fire");
  assert.match(game.useAction(fire, 0, 2.5).prompt, /^Move closer \(2.25 m\)/);
  game.useHeldTool(fire, 0, 2.5); // too far: nothing happens
  assert.equal(game.step.id, "cx-spray");
  game.useHeldTool(fire, 0, 1.8); // the water extinguisher is still carried: blocked, no new charge
  assert.match(says().at(-1), /Remove unsuitable items first/);
  game.toggleItem("water_extinguisher");
  game.useHeldTool(fire, 0, 1.0); // closer than min_m
  assert.match(says().at(-1), /^Too close/);
  game.useHeldTool(fire, 0, 1.8); // gloves missing
  assert.match(says().at(-1), /You need: Insulating gloves class 0/);
  game.toggleItem("gloves_class0");
  game.useHeldTool(fire, 0, 1.8);
  assert.ok(events.some(([name, , target]) => name === "effect" && target === "fire"));
  assert.ok(events.some(([name]) => name === "caseDone"));
  assert.equal(game.results[0].completed, true);
  assert.equal(game.results[0].points, 100 - 2 * PENALTY.unsafe_item - PENALTY.too_close - PENALTY.missing_items);
});

test("tool keys and wheel: Digit/Numpad 1-9 map to slots, wheel deltas add up to one step per notch", async () => {
  const { slotForKey, wheelStep } = await importWeb("controls.js");
  assert.equal(slotForKey("Digit1"), 1);
  assert.equal(slotForKey("Numpad9"), 9);
  assert.equal(slotForKey("Digit0"), null);
  assert.equal(slotForKey("KeyX"), null);
  assert.equal(slotForKey(undefined), null);
  assert.deepEqual(wheelStep(0, 100), { accum: 0, step: 1 }); // one mouse notch down: next tool
  assert.deepEqual(wheelStep(0, -3, 1), { accum: 0, step: -1 }); // lines (Firefox): previous tool
  let state = { accum: 0, step: 0 };
  const steps = [];
  for (let i = 0; i < 10; i++) {
    state = wheelStep(state.accum, 10); // touchpad: small deltas
    steps.push(state.step);
  }
  assert.deepEqual(steps.filter(Boolean), [1, 1]);
});

test("the held tool shows in the right hand and the first-person view model; gloves cover the hands", async () => {
  const { appearance, Player, splitHandTriangles, HAND_BONE } = await importWeb("player.js");
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const carried = new Set(["hv_detector", "co2_extinguisher", "helmet"]);
  assert.equal(appearance(carried, "hv_detector").tool, "hv_detector");
  assert.equal(appearance(carried, null).tool, null); // empty hand
  assert.equal(appearance(carried, "lv_tester").tool, null); // not carried
  const camera = new THREE.PerspectiveCamera();
  const player = new Player(new THREE.Object3D(), new THREE.Scene());
  const vm = player.attachViewModel(camera);
  assert.equal(vm.parent, camera);
  player.setEquipment(carried, "hv_detector");
  assert.equal(player.tools.hv_detector.visible, true);
  assert.equal(player.tools.co2_extinguisher.visible, false);
  assert.equal(vm.visible, false); // third person: the worker holds it
  player.setFirstPerson(true);
  assert.equal(vm.visible, true);
  assert.equal(player.viewTools.hv_detector.visible, true);
  player.setEquipment(new Set([...carried, "new_tool"]), "new_tool"); // a tool without a model gets a plain case
  assert.equal(player.tools.new_tool.visible, true);
  assert.equal(player.viewTools.new_tool.visible, true);
  player.play("spray", { point: { x: 0, y: 1, z: -2 } });
  player.update(0.1, 2);
  assert.ok(vm.position.z < player.viewModel.rest.z); // thrust forward while using
  player.setEquipment(carried, null);
  assert.equal(vm.visible, false); // empty hand: no view model
  player.setEquipment(carried, "co2_extinguisher");
  player.play("electrocute", {});
  player.update(0.1, 0);
  assert.equal(vm.visible, false); // hidden during the electrocution

  // Gloves: the hand triangles (any vertex weighted most to a hand bone) get their own material group.
  assert.ok(HAND_BONE.test("Wrist.R") && HAND_BONE.test("Index3L") && HAND_BONE.test("Thumb1.L"));
  assert.ok(!HAND_BONE.test("LowerArm.R") && !HAND_BONE.test("Head"));
  const index = [0, 1, 2, 1, 2, 3, 2, 3, 4];
  const skinIndex = [0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]; // vertex 3 and 4: joint 1 first
  const skinWeight = [1, 0, 0, 0, 0.9, 0.1, 0, 0, 0.6, 0.4, 0, 0, 0.8, 0.2, 0, 0, 1, 0, 0, 0];
  const split = splitHandTriangles(index, skinIndex, skinWeight, (j) => j === 1);
  assert.deepEqual([split.bare, split.hand], [3, 6]);
  assert.deepEqual([...split.index], [0, 1, 2, 1, 2, 3, 2, 3, 4]);

  // The real Quaternius worker: its bare-arm skin mesh gets a glove group, coloured per glove class, skin when bare.
  const { GLTFLoader } = await import("../../web/vendor/three/addons/loaders/GLTFLoader.js");
  const bytes = readFileSync(new URL("../../web/assets/models/Worker.glb", import.meta.url));
  const gltf = await new Promise((resolve, reject) => {
    new GLTFLoader().parse(bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength), "", resolve, reject);
  });
  const worker = new Player(new THREE.Object3D(), new THREE.Scene());
  assert.equal(worker.useModel(gltf), true);
  const [glove] = worker.model.mats.gloves;
  assert.ok(glove, "the worker's hands have a glove material");
  let groups = null;
  worker.model.scene.traverse((o) => { if (Array.isArray(o.material) && o.material.includes(glove)) groups = o.geometry.groups; });
  assert.equal(groups.length, 2);
  assert.ok(groups[1].count > groups[0].count); // the hands (fingers) have more triangles than the bare forearms
  worker.setEquipment(new Set(["gloves_class0"]), null);
  assert.equal(glove.color.getHex(), 0xc62828);
  worker.setEquipment(new Set(["leather_gloves"]), null);
  assert.equal(glove.color.getHex(), 0x8d5a2b);
  worker.setEquipment(new Set(), null);
  assert.equal(glove.color.getHex(), worker.model.mats.skin); // bare hands
});

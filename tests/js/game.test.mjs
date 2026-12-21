// Node tests for the pure game logic (run by tests/test_js.py, or directly: node --test tests/js).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { mulberry32, selectIndices } from "../../web/js/random.js";
import { classify, judge, distanceToBox } from "../../web/js/zones.js";
import { Game, PENALTY } from "../../web/js/game.js";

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
  for (const name of ["say", "alarm", "teleport", "question", "caseDone", "finished", "effect"]) {
    game.on(name, (...args) => events.push([name, ...args]));
  }
  return { game, kase, events };
}

test("vicinity without PPE is a violation and teleports back", () => {
  const { game, events } = makeGame();
  game.update(0.1, 0, 8); // safe at the start
  game.update(0.1, 0, 0); // below the live feeder: 0.65 m < 1.5 m without PPE
  assert.ok(events.some(([name]) => name === "alarm"));
  assert.deepEqual(events.find(([name]) => name === "teleport").slice(1), [0, 8]);
  assert.equal(game.results[0].points, 100 - PENALTY.no_ppe);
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

test("accidents cost lives; the third ends the game; only completed stations score", () => {
  const { game, events } = makeGame();
  const live = { min: { x: -0.5, y: 0, z: -0.2 }, max: { x: 0.5, y: 2, z: 0.2 } }; // a reachable live part
  game.stations[0].live = [{ label: "open cell", voltage: "hv24", deenergisable: false, box: live }];
  for (const id of game.pool.voltages.hv24.required_ppe) game.equipped.add(id);
  assert.equal(game.lives, 3);
  for (let i = 0; i < 3; i++) {
    game.update(0.1, 0, 5); // safe
    game.update(2, 0, 0.3); // inside 0.22 m of the live part (cooldown elapsed)
  }
  assert.equal(game.lives, 0);
  assert.equal(game.gameOver, true);
  const report = events.find(([name]) => name === "finished")[1];
  assert.equal(report.gameOver, true);
  assert.equal(report.completed, 0);
  assert.equal(report.score, 0); // the station was not completed
  game.update(2, 0, 0.3);
  assert.equal(game.lives, 0); // nothing happens after game over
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
  const kase = pool.cases.find((c) => c.id === "C09"); // choose, interact, choose: no PPE needed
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
    for (const step of kase.steps.filter((st) => st.type === "interact")) {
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

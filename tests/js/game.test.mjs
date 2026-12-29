// Node tests for the pure game logic (run by tests/test_js.py, or directly: node --test tests/js).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { mulberry32, selectIndices, selectEmergency, selectRun, releaseSubset, UnknownReleaseError } from "../../web/js/random.js";
import { classify, judge, distanceToBox, BODY_RADIUS_M, REACH_HEIGHT_M } from "../../web/js/zones.js";
import { Game, PENALTY, DEATH_SECONDS, BURN_ADVICE, CONTACT_M, TOUCH_REACH_M, strikePoint } from "../../web/js/game.js";
import { THERMOGRAM, hotSpot, temperatureAt, ironColour, drawThermogram } from "../../web/js/thermal.js";

// Shared parity fixtures (scripts/parity.py; also read by tests/test_generator.py, tests/test_zones.py and the C# tests).
const SEEDS = JSON.parse(readFileSync(new URL("../parity/seeds.json", import.meta.url), "utf8"));
const ZONES = JSON.parse(readFileSync(new URL("../parity/zones.json", import.meta.url), "utf8"));
const POOL = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));

test("parity fixture: mulberry32, selectIndices and selectEmergency match the Python generator", () => {
  for (const { seed, first } of SEEDS.mulberry32) {
    const rand = mulberry32(seed);
    assert.deepEqual(first.map(() => rand()), first, `mulberry32(${seed})`);
  }
  for (const { pool_size, count, seed, indices } of SEEDS.select_indices) {
    assert.deepEqual(selectIndices(pool_size, count, seed), indices, `selectIndices(${pool_size}, ${count}, ${seed})`);
  }
  for (const { pool_size, seed, index } of SEEDS.select_emergency) {
    assert.equal(selectEmergency(pool_size, seed), index, `selectEmergency(${pool_size}, ${seed})`);
  }
  assert.equal(SEEDS.emergency_salt, 0x5bd1e995);
  assert.equal(SEEDS.pool_size, POOL.cases.length);
});

test("parity fixture: runs of the whole pool and of each release match the Python generator", () => {
  assert.deepEqual(POOL.releases, SEEDS.releases);
  for (const { seed, release, cases, emergency } of SEEDS.runs) {
    const run = selectRun(POOL, seed, release, SEEDS.cases_per_run);
    assert.deepEqual([run.cases.map((c) => c.id), run.emergency.id], [cases, emergency], `seed ${seed} release ${release}`);
  }
  for (const name of SEEDS.unknown_releases) assert.throws(() => selectRun(POOL, 42, name), UnknownReleaseError, name);
});

test("parity fixture: zones, verdicts and distances match zones.py", () => {
  assert.equal(ZONES.body_radius_m, BODY_RADIUS_M);
  assert.equal(ZONES.reach_height_m, REACH_HEIGHT_M);
  const levels = POOL.voltages;
  for (const { voltage, distance_m, zone } of ZONES.classify) {
    assert.equal(classify(distance_m, levels[voltage]), zone, `${voltage} ${distance_m}`);
  }
  for (const { voltage, distance_m, kit, equipped, verdict } of ZONES.judge) {
    assert.equal(judge(distance_m, levels[voltage], new Set(equipped)), verdict, `${voltage} ${distance_m} ${kit}`);
  }
  const box = (min, max) => ({ min: { x: min[0], y: min[1], z: min[2] }, max: { x: max[0], y: max[1], z: max[2] } });
  for (const p of ZONES.positions) {
    const d = distanceToBox(p.x, p.z, box(p.min, p.max), undefined, undefined, p.elevation_m);
    assert.ok(Math.abs(d - p.distance_m) < 1e-9, `${p.label}: ${d} != ${p.distance_m}`);
    for (const [key, level] of Object.entries(levels)) {
      assert.equal(classify(d, level), p.zone[key], `${p.label} ${key}`);
      assert.equal(judge(d, level, new Set()), p.verdict_without_ppe[key], `${p.label} ${key} no PPE`);
      assert.equal(judge(d, level, new Set(level.required_ppe)), p.verdict_with_required_ppe[key], `${p.label} ${key} PPE`);
    }
  }
  for (const p of ZONES.negative_elevation_raises) {
    assert.throws(() => distanceToBox(p.x, p.z, box(p.min, p.max), undefined, undefined, p.elevation_m), RangeError);
  }
});

const hv = { label: "24 kV", dl_m: 0.22, dv_m: 1.5, required_ppe: ["arc_suit", "helmet"] };
const lv = { label: "460 V", dl_m: 0, dv_m: 0.5, required_ppe: ["gloves"] };

test("selection matches the Python generator", () => {
  // Expected values printed by `hv_game.cases.generator.select_indices` (see tests/test_generator.py).
  const expected = JSON.parse(process.env.HV_EXPECTED_SELECTIONS ?? "null");
  if (expected) {
    for (const [seed, indices] of Object.entries(expected)) assert.deepEqual(selectIndices(12, 5, Number(seed)), indices);
  }
  // Same table as tests/test_generator.py::KNOWN, for the 12-case pool (C12 added: seeds draw different cases).
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  assert.equal(pool.cases.length, 12);
  assert.deepEqual(selectIndices(pool.cases.length, 5, 42), [7, 5, 10, 9, 1]);
  assert.deepEqual(selectIndices(pool.cases.length, 5, 1), [7, 1, 0, 11, 3]);
});

test("selection gives distinct indices in range", () => {
  for (let seed = 0; seed < 200; seed++) {
    const picked = selectIndices(12, 5, seed);
    assert.equal(new Set(picked).size, 5);
    assert.ok(picked.every((i) => i >= 0 && i < 12));
  }
  assert.throws(() => selectIndices(12, 13, 1));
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

test("the pass mark comes from the pool (pass_percent), not from the UI", () => {
  const { game } = makeGame();
  game.interact(0, 0);
  game.answer(0);
  game.closeQuestion();
  game.toggleItem("fleece_jacket"); // -10: 90 % at the end
  game.toggleItem("fleece_jacket");
  for (const id of game.step.items) game.toggleItem(id);
  game.checkEquip();
  while (game.step) {
    const target = game.station.targets[game.step.target];
    game.interact(target.x, target.z);
  }
  game.nextCase();
  const pool = game.pool;
  assert.equal(typeof pool.pass_percent, "number"); // the export always writes it (schema default 80)
  let report = game.report();
  assert.equal(report.percent, 100 - PENALTY.unsafe_item);
  assert.equal(report.passPercent, pool.pass_percent);
  assert.equal(report.passed, report.percent >= pool.pass_percent);
  game.pool = { ...pool, pass_percent: report.percent }; // exactly at the mark passes
  assert.equal(game.report().passed, true);
  game.pool = { ...pool, pass_percent: report.percent + 1 }; // one point above fails
  report = game.report();
  assert.equal(report.passPercent, report.percent + 1);
  assert.equal(report.passed, false);
  const ui = readFileSync(new URL("../../web/js/ui.js", import.meta.url), "utf8");
  assert.ok(!/PASS_PERCENT|pct >=/.test(ui), "ui.js shows report.passed and report.passPercent, it keeps no pass mark");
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

import { allowedSeconds, partName } from "../../web/js/game.js";

test("emergency selection matches the Python generator", () => {
  // Same table as tests/test_generator.py::EMERGENCY_KNOWN.
  const known = { 1: 1, 2: 2, 3: 3, 4: 2, 42: 3 };
  for (const [seed, index] of Object.entries(known)) assert.equal(selectEmergency(4, Number(seed)), index);
  assert.throws(() => selectEmergency(0, 1));
});

test("release v2.0: the subset keeps its listed order and every fixture run of it draws from it", () => {
  // Expected runs come from tests/parity/seeds.json (scripts/parity.py), like tests/test_generator.py; no typed table.
  const runs = SEEDS.runs.filter((r) => r.release === "v2.0");
  assert.ok(runs.length >= 3);
  const subset = releaseSubset(POOL, "v2.0");
  assert.deepEqual(subset.cases.map((c) => c.id), SEEDS.releases["v2.0"].cases);
  assert.deepEqual(subset.emergencies.map((e) => e.id), SEEDS.releases["v2.0"].emergencies);
  for (const { seed, cases, emergency } of runs) {
    const run = selectRun(POOL, seed, "v2.0");
    assert.deepEqual([run.cases.map((c) => c.id), run.emergency.id], [cases, emergency], `seed ${seed}`);
    assert.ok(cases.every((id) => SEEDS.releases["v2.0"].cases.includes(id)));
  }
});

test("without a release the run is the whole-pool draw", () => {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  for (const release of [null, undefined]) {
    const run = selectRun(pool, 42, release);
    assert.deepEqual(run.cases.map((c) => c.id), [7, 5, 10, 9, 1].map((i) => pool.cases[i].id));
    assert.equal(run.emergency.id, pool.emergencies[selectEmergency(pool.emergencies.length, 42)].id);
  }
  assert.equal(selectRun({ cases: pool.cases }, 42).emergency, null);
});

test("an unknown release throws and names the known releases (no fallback)", () => {
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  for (const name of ["", "v9", "toString", "__proto__"]) {
    assert.throws(
      () => selectRun(pool, 42, name),
      (error) => error instanceof UnknownReleaseError && error.release === name && error.known.includes("v2.0")
        && error.message.includes("v2.0"),
    );
  }
  assert.throws(() => releaseSubset({ cases: [] }, "v2.0"), /known: none/);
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
  assert.equal(game.paused, true); // main.js: nobody walks until the summary's button
  game.nextCase();
  assert.equal(game.paused, false); // the controls come back, also into the emergency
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
  assert.equal(said.at(-1), `Too far: the part for this step is 2.6 m away, come within 0.35 m. ${game.step.text}.`);
  game.interact(0, 1.0); // 1.0 m from the isolator (max 0.6), lock 2.0 m away: just a near-miss
  assert.equal(said.at(-1), `Too far: the part for this step is 0.8 m away, come within 0.35 m. ${game.step.text}.`);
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
  assert.equal(said.at(-1), `Too far: the part for this step is 2.5 m away, come within 0.35 m. ${game.step.text}.`);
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
  controls.bumped = false;
  controls.tryMove(-0.2, 0); // would overlap: stops with the body touching the box, and reports the bump
  assert.ok(Math.abs(controls.position.x - 0.75) < 1e-4 && controls.position.x >= 0.75, `${controls.position.x}`);
  assert.equal(controls.bumped, true);
  controls.tryMove(-0.2, 0); // already touching: stays
  assert.ok(Math.abs(controls.position.x - 0.75) < 1e-4);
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

test("the transformer is unfenced: directly behind the tank coming too close electrocutes, in front it does not, the route stays clear (T-430)", async () => {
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
  const live = bg.live.map((p, k) => ({ label: p.label, voltage: p.voltage, box: { min: { ...boxes[k].min }, max: { ...boxes[k].max } } }));
  /** A run with only the site's live parts near, and what it reports. */
  const around = () => {
    const made = makeGame();
    made.game.background = live;
    made.game.stations[0].approach = { x: 8, z: 8 };
    return made;
  };
  // Every place around the tank (x -1 to 1, z -0.1 to 1.3) where a person can stand.
  const count = { live: 0, vicinity: 0, safe: 0 };
  for (let i = -100; i <= 100; i++) {
    for (let k = -80; k <= 100; k++) {
      const [x, z] = [i / 25, k / 25];
      if (!free(x, z)) continue;
      const zone = classify(nearest(x, z), hv);
      count[zone]++;
      if (zone === "live") assert.ok(z < -0.1 && z > -0.6 && Math.abs(x) <= 1.05, `live working zone at ${x}, ${z}`);
      if (Math.abs(x) <= 0.9 && z <= -0.35 && z >= -0.46) assert.equal(zone, "live", `no electrocution directly behind the tank at ${x}, ${z}`);
      if (Math.abs(x) <= 1 && z < -0.6 && z > -1.6) assert.equal(zone, "vicinity", `no warning at ${x}, ${z}`);
      if (Math.hypot(x, z) > 2.7) assert.equal(zone, "safe", `a warning far away at ${x}, ${z}`);
    }
  }
  assert.ok(count.live > 100 && count.vicinity > 1000 && count.safe > 10000, JSON.stringify(count));
  // Walked: from the portal to the tank's back the warning comes first, then the accident, with nothing touched.
  for (let x = -0.9; x <= 0.9; x += 0.1) {
    const { game, events } = around();
    let z = -2.2;
    for (; z <= -0.35 && !game.dying; z += 0.01) game.update(0.1, x, z);
    assert.ok(game.dying && z < -0.4, `at x ${x.toFixed(1)} the accident comes before the tank: ${z}`);
    const names = events.map(([name]) => name);
    assert.ok(names.indexOf("vicinity") >= 0 && names.indexOf("vicinity") < names.indexOf("electrocuted"), "the warning comes first");
    const { text } = events.find(([name]) => name === "electrocuted")[1];
    assert.match(text, /came within 0\.22 m of the .*\. A flashover needs no contact\./);
    assert.ok(game.results[0].events.some((e) => e.text.includes(text)), "the report says it too");
  }
  // In front, up to the tank itself, there is no accident.
  const before = around();
  for (let x = -1.2; x <= 1.2; x += 0.1) for (let z = 3; z >= 1.55; z -= 0.05) before.game.update(0.1, x, z);
  assert.ok(!before.events.some(([name]) => name === "electrocuted"));
  assert.equal(before.game.lives, 3);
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

test("no part of a station floats: each reaches the ground through parts it touches (T-403)", async () => {
  const { buildStation } = await importWeb("stations.js");
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const touching = 0.013; // the kiosk screen stands 1.2 cm in front of its bezel
  const gap = (a, b) => Math.hypot(...["x", "y", "z"].map((k) => Math.max(0, a.min[k] - b.max[k], b.min[k] - a.max[k])));
  const floating = (s) => {
    const left = [];
    s.group.updateMatrixWorld(true);
    s.group.traverseVisible((o) => {
      if (o.isMesh && !o.material.transparent && o !== s.thermogram) left.push(new THREE.Box3().setFromObject(o)); // transparent: smoke, flames
    });
    const held = [];
    for (let next = left.filter((b) => b.min.y < touching); next.length; next = left.filter((b) => held.some((h) => gap(h, b) < touching))) {
      held.push(...next);
      for (const b of next) left.splice(left.indexOf(b), 1);
    }
    return left.map((b) => `${b.min.toArray().map((v) => v.toFixed(2))} to ${b.max.toArray().map((v) => v.toFixed(2))}`);
  };
  for (const kase of [...pool.cases, ...pool.emergencies]) {
    const s = buildStation(kase, { x: 0, z: 0, facing_deg: 0 });
    assert.deepEqual(floating(s), [], `${kase.id}: before the first step`);
    for (const [name, effect] of Object.entries(s.effects)) {
      if (name === "ir_window") continue; // draws the thermogram on a real canvas
      effect();
      assert.deepEqual(floating(s), [], `${kase.id}: after ${name}`);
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

test("C09: climbing early while T3 is still live: order rule, then electrocution at the climbed height", () => {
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

test("Q (nextTool) steps to the next carried tool in slot order, wrapping; empty hand takes slot 1; none carried: no-op", () => {
  const { game } = makeGame();
  const held = [];
  game.on("held", (id) => held.push(id));
  const said = [];
  game.on("say", (text) => said.push(text));
  assert.equal(game.nextTool(), null); // nothing carried: no-op, no event
  assert.deepEqual([held.length, said.length], [0, 0]);
  game.toggleItem("insulating_cover");
  game.toggleItem("hv_detector");
  game.toggleItem("padlock_tag");
  const [s1, s2, s3] = game.toolSlots; // slot order = pool order (keys 1-3)
  assert.equal(game.toolSlots.length, 3);
  game.hold(null);
  assert.equal(game.nextTool(), s1); // empty hand: slot 1
  assert.equal(game.nextTool(), s2); // each press: the following slot
  assert.equal(game.nextTool(), s3);
  assert.equal(game.nextTool(), s1); // wraps from the last to the first
  assert.equal(held.at(-1), s1); // emits "held" like hold()
  game.selectSlot(3);
  assert.equal(game.nextTool(), s1); // after 1-9, Q continues from that slot
  game.cycleTool(-1); // the wheel is unchanged: s1 -> s3
  assert.equal(game.held, s3);
  game.selectSlot(1);
  game.toggleItem(s2); // a tool put down mid-cycle drops out of the cycle
  assert.equal(game.nextTool(), s3);
  assert.equal(game.nextTool(), s1);
  game.toggleItem(s1); // put the tool in hand down: the next carried tool takes its place
  assert.equal(game.held, s3);
  const count = held.length;
  assert.equal(game.nextTool(), s3); // one tool carried and in hand: no change, no event
  assert.equal(held.length, count);
  assert.equal("switchToLastTool" in game, false);
  assert.equal("previousHeld" in game, false);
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
  assert.equal(says().at(-1), `Not yet. Now: ${game.step.text}.`);
  game.useHeldTool(null, 0, 8); // away from the station
  assert.match(says().at(-1), /^Nothing to use the HV voltage detector on here/);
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
  assert.match(game.useAction(fire, 0, 2.5).prompt, /^Move closer \(2 m\)/);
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

function boxGame(step) {
  // A 2 m wide cabinet at the origin facing +z; its target point is the centre of the front face.
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = {
    id: "CY", title: "Cabinet", voltage: "lv460", station: "lv_panel_460", briefing: "", recommendation: "", common_mistake: "", sources: ["test"],
    steps: [{ id: "cy-1", text: "Open the cabinet", target: "cabinet", min_m: 0.3, max_m: 0.8, requires: [], done_text: "Open.", ...step }],
  };
  const cabinet = { x: 0, y: 1, z: 0.25, box: { min: { x: -1, y: 0, z: -0.25 }, max: { x: 1, y: 2, z: 0.25 } }, facing: { x: 0, z: 1 } };
  const station = { live: [], targets: { cabinet }, approach: { x: 0, z: 2 } };
  const events = [];
  const game = new Game({ pool, cases: [kase], stations: [station], seed: 1, start: { x: 0, z: 2 } });
  game.on("say", (text) => events.push(text));
  return { game, cabinet, events, hit: { station: 0, target: "cabinet", label: "cabinet", info: "" } };
}

test("prompts measure to a target's footprint as interact() does", () => {
  const { game, cabinet, events, hit } = boxGame({ type: "interact" });
  // In front of the cabinet's end: 1.0 m from the target point, 0.5 m from the footprint (within max_m 0.8).
  const [x, z] = [0.9, 0.75];
  assert.ok(Math.hypot(x - cabinet.x, z - cabinet.z) > 0.8);
  assert.ok(Math.abs(game.targetDistance(cabinet, x, z) - 0.5) < 1e-9);
  assert.deepEqual(game.actionFor(hit, x, z), { kind: "step", prompt: "E: Open the cabinet" });
  assert.equal(game.actionFor({ ...hit, target: null }, x, z).kind, "step"); // any mesh of the station within reach
  assert.match(game.actionFor(hit, x, 1.3).prompt, /^Move closer \(0.55 m\)/); // 0.8 m from the footprint, less the body radius
  game.interactWith(hit, x, z); // the prompt said E works here, and it does
  assert.ok(game.finished || game.results[0].completed, events.join(" | "));
});

test("behind a target's front, the E and X prompts say go round to the front", () => {
  const { game, hit } = boxGame({ type: "interact", requires: ["insulated_tools"] });
  game.toggleItem("insulated_tools");
  game.held = "insulated_tools";
  for (const [x, z] of [[0, -0.75], [1.5, -0.1]]) { // behind, and beside the back half
    assert.equal(game.actionFor(hit, x, z).prompt, "Go round to the front — Open the cabinet");
    assert.equal(game.useAction(hit, x, z).prompt, "Go round to the front — Open the cabinet");
  }
  assert.equal(game.actionFor(hit, 0, 0.75).prompt, "E: Open the cabinet");
  assert.equal(game.useAction(hit, 0, 0.75).prompt, "X: Open the cabinet");

  const use = boxGame({ type: "use", tool: "co2_extinguisher", min_m: 0.3, max_m: 2 });
  use.game.toggleItem("co2_extinguisher");
  assert.equal(use.game.useAction(use.hit, 0, -1).prompt, "Go round to the front — Open the cabinet");
  assert.equal(use.game.actionFor(use.hit, 0, -1).prompt, "Go round to the front — Open the cabinet");
  assert.equal(use.game.useAction(use.hit, 0, 1).prompt, "X: Open the cabinet");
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

// ---- C11 cabinet fire (T-109) -----------------------------------------------------------------------------------
test("C11: alarm, isolate upstream, CO2 from 1-2 m at the base (water and too close fail), then watch", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation, gameTarget } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C11");
  assert.equal(kase.voltage, "lv240"); // differs from E04 (460 V, kiosk)
  assert.equal(kase.station, "fire_cabinet");
  assert.ok(!kase.deenergised_by); // switched off upstream, but still treated as live
  const use = kase.steps.find((s) => s.type === "use");
  // docs/safety-basis.md: 1.0-2.0 m from the body surface, + 0.25 m body radius (interact distances are centre-based).
  assert.deepEqual([use.tool, use.target, use.min_m, use.max_m], ["co2_extinguisher", "fire_base", 1.25, 2.25]);
  assert.deepEqual(kase.steps.map((s) => s.type), ["choose", "interact", "interact", "choose", "use", "choose"]);

  const slot = pool.layout.slots[2];
  const s = buildStation(kase, slot);
  assert.equal(s.live.length, 0); // closed cabinet: no bare live parts
  const targets = Object.fromEntries(Object.entries(s.targets).map(([name, o]) => [name, gameTarget(o)])); // as main.js
  // Slot 2 faces +z: the fire's distances go to the cabinet footprint, the spray only from the front.
  assert.ok(targets.fire_base.box && Math.abs(targets.fire_base.facing.z - 1) < 1e-9);
  assert.ok(Math.abs(targets.isolator.facing.x + 1) < 1e-9); // the pillar switch faces away from the fire (-x)
  const approach = { x: slot.x + s.front.x * 2.2, z: slot.z + s.front.z * 2.2 }; // main.js APPROACH_M
  const station = { live: [], targets, approach };
  const events = [];
  const game = new Game({ pool, cases: [kase], stations: [station], seed: 1, start: approach });
  for (const name of ["say", "effect", "caseDone"]) game.on(name, (...args) => events.push([name, ...args]));
  const hitAt = (target) => ({ station: 0, target, label: target, info: "" });
  const near = (t, d) => ({ x: t.x, z: t.z + d }); // stand d metres in front (+z at this slot) of a target
  const says = () => events.filter(([name]) => name === "say").map(([, text]) => text);

  // The approach point on the route is already inside the CO2 window.
  const fromRoute = game.targetDistance(targets.fire_base, approach.x, approach.z);
  assert.ok(fromRoute >= use.min_m && fromRoute <= use.max_m, `approach ${fromRoute.toFixed(2)} m from the fire`);

  game.interact(approach.x, approach.z);
  game.answer(kase.steps[0].answer);
  game.closeQuestion();
  let p = near(targets.alarm_point, 0.6);
  game.interactWith(hitAt("alarm_point"), p.x, p.z);
  // The feeder pillar: not from its fire side (the reviewer's spot, about 0.7 m from the burning cabinet) ...
  game.interactWith(hitAt("isolator"), targets.isolator.x + 1.15, targets.isolator.z - 0.3);
  assert.match(says().at(-1), /^Wrong side/);
  assert.equal(game.step.id, "c11-isolate");
  // ... only from its far side, a safe place at least 2 m (body surface) from the cabinet.
  p = { x: targets.isolator.x - 0.5, z: targets.isolator.z };
  assert.ok(game.targetDistance(targets.fire_base, p.x, p.z) - 0.25 >= 2);
  game.interactWith(hitAt("isolator"), p.x, p.z);
  assert.ok(events.some(([name, , target]) => name === "effect" && target === "isolator"));
  game.interact(approach.x, approach.z);
  game.answer(kase.steps[3].answer);
  game.closeQuestion();
  assert.equal(game.step.id, use.id);

  // T-152: behind or beside the cabinet, which hides the fire's base, any mesh of the station within reach gives the
  // E prompt "go round to the front", whatever is in hand; from the front the tool advice stays.
  const cabinetHit = { station: 0, target: null, label: "240 V auxiliary cabinet", info: "" };
  const sideOf = (lx, lz) => ({ x: slot.x + lx, z: slot.z + lz }); // slot 2 faces +z: local = world offset
  assert.equal(game.held, null);
  for (const held of [null, "water_extinguisher"]) {
    if (held) game.toggleItem(held);
    for (const [lx, lz] of [[0, -2.0], [2.0, -0.1]]) {
      const q = sideOf(lx, lz);
      assert.deepEqual(game.actionFor(cabinetHit, q.x, q.z), { kind: "step", prompt: `Go round to the front — ${use.text}` }, `${held} at (${lx}, ${lz})`);
    }
    if (held) game.toggleItem(held);
  }
  p = near(targets.fire_base, 1.8);
  const front = game.actionFor(cabinetHit, p.x, p.z);
  assert.equal(front.prompt, game.actionFor(hitAt("fire_base"), p.x, p.z).prompt);
  assert.doesNotMatch(front.prompt, /^Go round/);
  p = sideOf(0, -3.5); // out of reach behind: plain equipment again
  assert.equal(game.actionFor(cabinetHit, p.x, p.z).kind, "inspect");

  // Water: unsuitable, charged when taken and again when sprayed; the fire burns on.
  game.toggleItem("water_extinguisher");
  p = near(targets.fire_base, 1.8);
  game.useHeldTool(hitAt("fire_base"), p.x, p.z);
  assert.match(says().at(-1), /^Wrong tool: This water extinguisher is not tested/);
  assert.equal(game.step.id, use.id);
  game.toggleItem("water_extinguisher");
  game.toggleItem("co2_extinguisher");
  assert.equal(game.held, "co2_extinguisher");
  p = near(targets.fire_base, 0.9); // closer than 1 m from the body surface
  game.useHeldTool(hitAt("fire_base"), p.x, p.z);
  assert.match(says().at(-1), /^Too close/);
  // Beside and behind the 1.1 m cabinet (the review's spots): too close to its footprint, so the fire burns on.
  const local = (lx, lz) => ({ x: slot.x + lx, z: slot.z + lz }); // slot 2 faces +z: local = world offset
  for (const [lx, lz] of [[1.25, 0.3], [0, -0.95]]) {
    p = local(lx, lz);
    game.useHeldTool({ station: 0, target: null, label: "auxiliary cabinet", info: "" }, p.x, p.z);
    assert.match(says().at(-1), /^Too close/, `at local (${lx}, ${lz})`);
    assert.equal(game.step.id, use.id);
  }
  p = local(2.0, -0.1); // in the window but beside the cabinet: only from the front (walkway, wind at the back)
  game.useHeldTool({ station: 0, target: null, label: "auxiliary cabinet", info: "" }, p.x, p.z);
  assert.match(says().at(-1), /^Wrong side/);
  assert.equal(game.step.id, use.id);
  p = near(targets.fire_base, 2.6); // out of range: does not put it out
  game.useHeldTool(hitAt("fire_base"), p.x, p.z);
  assert.equal(game.step.id, use.id);
  p = near(targets.fire_base, 1.8);
  game.useHeldTool(hitAt("fire_base"), p.x, p.z);
  assert.ok(events.some(([name, , target]) => name === "effect" && target === "fire_base"));
  game.interact(p.x, p.z);
  game.answer(kase.steps[5].answer);
  game.closeQuestion();
  assert.ok(events.some(([name]) => name === "caseDone"));
  assert.equal(game.results[0].points, 100 - 2 * PENALTY.unsafe_item - PENALTY.too_close);

  // The fire effect: flames out, the station keeps animating its thinner smoke without errors.
  assert.equal(typeof s.animate, "function");
  s.animate(0.1, 1.0);
  s.effects.fire_base();
  s.animate(0.1, 2.0);
  const flames = [];
  s.group.traverse((o) => { if (o.isMesh && o.material.blending === THREE.AdditiveBlending) flames.push(o); });
  assert.ok(flames.length > 0);
  assert.ok(flames.every((o) => { let n = o; while (n && n.visible) n = n.parent; return Boolean(n); }), "flames hidden");
});

test("C11 station stays within the height limits at every slot", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C11");
  for (const slot of pool.layout.slots) {
    const s = buildStation(kase, slot);
    const bounds = new THREE.Box3().setFromObject(s.group);
    assert.ok(bounds.max.y <= pool.layout.max_structure_height_m, `C11 at (${slot.x}, ${slot.z}) is ${bounds.max.y} m high`);
  }
});

// ---- E04 smoke from the 460 V panel (T-127) -------------------------------------------------------------------------
test("E04: the kiosk's 2 kg CO2 on the 460 V panel from 1-1.5 m (body surface); farther moves closer, nearer is too close", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation, gameTarget } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.emergencies.find((e) => e.id === "E04");
  const step = kase.steps.find((s) => s.id === "e04-extinguish");
  // docs/safety-basis.md § CO2 extinguisher reach and LV distance (E04): 1.0-1.5 m from the body surface (2 kg in the
  // small kiosk), + 0.25 m body radius; C11 outdoors keeps 5 kg (1.25-2.25).
  const c11 = pool.cases.find((c) => c.id === "C11").steps.find((s) => s.type === "use");
  assert.deepEqual([step.min_m, step.max_m], [1.25, 1.75]);
  assert.deepEqual([c11.min_m, c11.max_m], [1.25, 2.25]);
  assert.deepEqual(step.requires, ["co2_extinguisher"]);

  const slot = pool.layout.emergency_slot;
  const s = buildStation(kase, slot);
  const targets = Object.fromEntries(Object.entries(s.targets).map(([name, o]) => [name, gameTarget(o)])); // as main.js
  const approach = { x: slot.x + s.front.x * 2.2, z: slot.z + s.front.z * 2.2 }; // main.js APPROACH_M
  const game = new Game({ pool, cases: [kase], stations: [{ live: [], targets, approach }], seed: 1, start: approach });
  const events = [];
  for (const name of ["say", "effect"]) game.on(name, (...args) => events.push([name, ...args]));
  const says = () => events.filter(([name]) => name === "say").map(([, text]) => text);
  const hitAt = (target) => ({ station: 0, target, label: target, info: "" });
  const fire = targets.smoke_panel;
  const inFront = (d) => ({ x: fire.x + s.front.x * d, z: fire.z + s.front.z * d }); // d metres in front of the panel

  // Every spot in the window is open floor: inside the movement limit and clear of the kiosk's obstacles.
  const limit = pool.layout.area_m / 2 - 0.3;
  const blocks = s.obstacles.map((m) => new THREE.Box3().setFromObject(m));
  for (let d = step.min_m; d <= step.max_m + 1e-9; d += 0.05) {
    const p = inFront(d);
    assert.ok(Math.abs(p.x) <= limit && Math.abs(p.z) <= limit, `${d} m in front of the panel is outside the fence`);
    for (const b of blocks) {
      const gap = Math.hypot(Math.max(b.min.x - p.x, 0, p.x - b.max.x), Math.max(b.min.z - p.z, 0, p.z - b.max.z));
      assert.ok(gap >= 0.25, `${d} m in front of the panel is inside an obstacle`);
    }
  }

  game.interact(approach.x, approach.z);
  game.answer(kase.steps[0].answer);
  game.closeQuestion();
  for (const target of ["phone", "breaker_control"]) {
    const t = targets[target];
    game.interactWith(hitAt(target), t.x + s.front.x * 0.6, t.z + s.front.z * 0.6);
  }
  game.toggleItem("co2_extinguisher");
  game.checkEquip();
  assert.equal(game.step.id, step.id);

  let p = inFront(2.0); // 1.75 m from the body surface: beyond the 2 kg extinguisher's effective range
  game.interactWith(hitAt("smoke_panel"), p.x, p.z);
  assert.equal(game.step.id, step.id);
  assert.equal(game.actionFor(hitAt("smoke_panel"), p.x, p.z).prompt, `Move closer (1.5 m) — ${step.text}`);
  // Both distances from the body surface, as the step's own "from 1 to 1.5 m away" (T-400).
  assert.equal(says().at(-1), `Too far: the part for this step is 1.8 m away, come within 1.5 m. ${step.text}.`);
  p = inFront(1.0); // 0.75 m from the body surface: closer than the 1 m minimum on live LV equipment
  game.interactWith(hitAt("smoke_panel"), p.x, p.z);
  assert.match(says().at(-1), /^Too close/);
  assert.equal(game.step.id, step.id);
  p = inFront(1.7);
  game.interactWith(hitAt("smoke_panel"), p.x, p.z);
  assert.equal(game.step, null);
  assert.ok(events.some(([name, , target]) => name === "effect" && target === "smoke_panel"));
});

// ---- C10 casualty in contact with a live part (T-110) ----------------------------------------------------------------
/** C10 on its real station at slot 0, wired as main.js does (effects run on the station). */
async function c10Game() {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation, gameTarget, gameTargets } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C10");
  const slot = pool.layout.slots[0];
  const s = buildStation(kase, slot);
  const targets = Object.fromEntries(Object.entries(s.targets).map(([name, o]) => [name, gameTarget(o)])); // as main.js
  const live = s.live.map((p) => ({ label: p.label, voltage: p.voltage, box: new THREE.Box3().setFromObject(p.mesh), deenergisable: p.deenergisable, victim: p.victim, target: p.target }));
  const approach = { x: slot.x + s.front.x * 2.2, z: slot.z + s.front.z * 2.2 }; // main.js APPROACH_M
  const game = new Game({ pool, cases: [kase], stations: [{ live, targets, approach }], seed: 1, start: approach });
  const events = [];
  for (const name of ["say", "effect", "caseDone", "electrocuted", "respawn"]) game.on(name, (...args) => events.push([name, ...args]));
  game.on("effect", (index, target) => {
    s.effects[target]?.();
    Object.assign(game.stations[index].targets, gameTargets(s)); // as main.js: moved targets carry the marker
  });
  const casualty = live.find((p) => p.victim);
  const c = casualty.box.getCenter(new THREE.Vector3());
  const depth = (casualty.box.max.x - casualty.box.min.x) / 2; // slot 0 faces +x
  // Stand `d` metres in front of the casualty's zone box (its body surface is 0.25 m nearer).
  const nearCasualty = (d) => ({ x: c.x + s.front.x * (depth + d), z: c.z + s.front.z * (depth + d) });
  const near = (t, d) => ({ x: t.x + s.front.x * d, z: t.z + s.front.z * d });
  const hitAt = (target) => ({ station: 0, target, label: target, info: "" });
  return { THREE, pool, kase, s, game, events, targets, approach, nearCasualty, near, hitAt, gameTarget };
}

test("C10: after the collapse the casualty's target is on the body on the floor; the main switch speaks once", async () => {
  const { THREE, s, game, events, targets, approach, near, hitAt, kase } = await c10Game();
  game.update(0.1, approach.x, approach.z);
  game.interact(approach.x, approach.z);
  game.answer(kase.steps[0].answer);
  game.closeQuestion();
  const standing = { ...game.station.targets.victim };
  assert.ok(Math.abs(standing.y - 0.9) < 1e-6);
  const p = near(targets.isolator, 0.6);
  game.interactWith(hitAt("isolator"), p.x, p.z);
  assert.equal(s.casualty.state, "down");
  // T-153: the target (marker and distances) follows the reshaped hit box of the body on the floor.
  const body = new THREE.Box3().setFromObject(s.targets.victim);
  const victim = game.station.targets.victim;
  assert.ok(victim.y < 0.3, `victim target at y ${victim.y}`);
  assert.ok(body.containsPoint(new THREE.Vector3(victim.x, victim.y, victim.z)));
  assert.ok(Math.hypot(victim.x - standing.x, victim.z - standing.z) > 0.3, "moved towards the walkway with the body");
  assert.ok(victim.y + 0.45 < 1.0, "marker (target + 0.45 m, main.js) just above the body");
  // T-154: one message for the isolating step: its done_text with the isolation note appended.
  const isolate = kase.steps.find((st) => st.id === kase.deenergised_by);
  const says = events.filter(([name, text]) => name === "say" && text.includes(isolate.done_text)).map(([, text]) => text);
  assert.equal(says.length, 1);
  assert.match(says[0], /Other exposed parts at this station stay live/);
});

test("C10 content: order from the safety basis, hospital in every case, HV distance, CPR 30:2 with an AED", async () => {
  const { kase } = await c10Game();
  assert.deepEqual(kase.steps.map((s) => s.id), ["c10-first", "c10-isolate", "c10-check", "c10-call", "c10-cpr", "c10-aid"]);
  assert.equal(kase.deenergised_by, "c10-isolate");
  const [first, isolate, check, call, cpr, aid] = kase.steps;
  assert.match(first.options[first.answer], /Do not touch.*main switch/);
  assert.ok(first.options.some((o) => /broom/.test(o)) && !/broom/.test(first.options[first.answer])); // insulating object: wrong here
  assert.equal(isolate.target, "isolator");
  assert.deepEqual([check.target, aid.target], ["victim", "victim"]);
  assert.match(check.text, /consciousness.*AED.*breathing/);
  assert.match(call.options[call.answer], /^112/);
  assert.match(call.explanation, /hospital/);
  assert.match(cpr.options[cpr.answer], /30 chest compressions : 2 breaths.*AED/);
  assert.match(aid.done_text, /hospital/);
  assert.match(kase.recommendation, /≥ 5 m \(outdoors up to 20 m\)/);
  assert.deepEqual(kase.sources.slice(0, 2), ["DGUV-I 203-001 (2015) 1.3-1.5", "IEC/TS 60479-1:2005 curve b"]);
});

test("C10: touching the casualty before isolation electrocutes, pushing free is not rewarded; isolate first", async () => {
  const { s, game, events, targets, approach, nearCasualty, near, hitAt, kase } = await c10Game();
  game.update(0.1, approach.x, approach.z);
  assert.equal(game.arrived, true);
  assert.equal(s.casualty.state, "stuck");
  const victim = hitAt("victim");

  // From the approach point the casualty is out of reach: E opens the question.
  assert.equal(game.actionFor(victim, approach.x, approach.z).kind, "decide");
  // Within arm's reach E means grabbing them, even with the question still open: electrocution and respawn.
  let p = nearCasualty(0.5);
  const touch = game.actionFor(victim, p.x, p.z);
  assert.equal(touch.kind, "touch");
  assert.match(touch.prompt, /pull the casualty free by hand/);
  game.interactWith(victim, p.x, p.z);
  const [, info] = events.find(([name]) => name === "electrocuted");
  assert.equal(info.voltage, "460 V");
  assert.match(info.text, /touched the 460 V casualty \(still in contact\).*or a casualty still in contact/);
  assert.equal(game.lives, 2);
  assert.equal(game.results[0].points, 100 - PENALTY.live_zone);
  game.update(DEATH_SECONDS + 0.1, p.x, p.z);
  assert.deepEqual(events.find(([name]) => name === "respawn").slice(1), [approach.x, approach.z]);
  assert.equal(game.step.id, "c10-first"); // nothing was done

  game.interact(approach.x, approach.z);
  game.answer(kase.steps[0].answer);
  game.closeQuestion();
  assert.equal(game.step.id, "c10-isolate");

  // The insulating rescue object while the main switch is within reach: feedback and an order penalty, never the step.
  assert.equal(game.items.wooden_broom.electrical, "insulating");
  game.toggleItem("wooden_broom");
  p = nearCasualty(1.0);
  const push = game.useAction(victim, p.x, p.z);
  assert.equal(push.kind, "pushFree");
  assert.match(push.prompt, /^X: push the casualty free with the dry wooden broom/);
  game.useHeldTool(victim, p.x, p.z);
  game.useHeldTool(victim, p.x, p.z);
  const lastSay = () => events.findLast(([name]) => name === "say")[1];
  assert.match(lastSay(), /^The dry wooden broom insulates, but .*last resort.*main switch is within reach/);
  assert.equal(game.step.id, "c10-isolate");
  assert.equal(game.results[0].points, 100 - PENALTY.live_zone - PENALTY.order); // charged once
  game.toggleItem("wooden_broom");
  // A tool that is neither insulating nor conductive is no rescue object either.
  game.toggleItem("thermal_camera");
  game.useHeldTool(victim, p.x, p.z);
  assert.match(lastSay(), /^The thermographic camera is not a rescue object/);
  game.toggleItem("thermal_camera");
  assert.equal(game.lives, 2);
  // Still live: touching them now is an electrocution too.
  p = nearCasualty(0.5);
  assert.equal(game.actionFor(victim, p.x, p.z).kind, "touch");

  // Switch off at the main switch: the casualty lets go and collapses; now they may be touched.
  p = near(targets.isolator, 0.6);
  game.interactWith(hitAt("isolator"), p.x, p.z);
  assert.ok(game.deenergised.has(0));
  assert.equal(s.casualty.state, "down");
  assert.ok(events.some(([name, text]) => name === "say" && /Other exposed parts at this station stay live/.test(text))); // busbars stay live
  assert.ok(game.stations[0].live.filter((p) => /busbar/.test(p.label)).every((p) => !p.deenergisable));
  p = nearCasualty(0.5);
  assert.equal(game.verdictAt(p.x, p.z), "ok"); // no longer part of the circuit
  assert.equal(game.actionFor(victim, p.x, p.z).kind, "step");
  game.toggleItem("wooden_broom");
  assert.equal(game.useAction(victim, p.x, p.z).kind, "idle"); // pushing free no longer applies
  game.toggleItem("wooden_broom");
  game.interactWith(victim, p.x, p.z); // check consciousness, AED, breathing
  assert.equal(s.casualty.state, "airway");
  for (const id of ["c10-call", "c10-cpr"]) {
    assert.equal(game.step.id, id);
    game.interact(p.x, p.z);
    game.answer(game.step.answer);
    game.closeQuestion();
  }
  game.interactWith(victim, p.x, p.z); // recovery position
  assert.equal(s.casualty.state, "recovery");
  assert.ok(events.some(([name]) => name === "caseDone"));
  assert.equal(game.results[0].points, 100 - PENALTY.live_zone - PENALTY.order);
  assert.equal(events.filter(([name]) => name === "electrocuted").length, 1);
});

test("C10: pushing the casualty with a conductive object (marked in the pool) is an electrocution", async () => {
  const { game, events, approach, nearCasualty, hitAt, kase } = await c10Game();
  game.update(0.1, approach.x, approach.z);
  game.interact(approach.x, approach.z);
  game.answer(kase.steps[0].answer);
  game.closeQuestion();
  for (const id of ["metal_tape", "aluminium_ladder", "co2_extinguisher", "water_extinguisher"]) assert.equal(game.items[id].electrical, "conductive", id);
  game.toggleItem("metal_tape");
  const p = nearCasualty(1.0);
  game.useHeldTool(hitAt("victim"), p.x, p.z);
  assert.equal(game.lives, 2);
  assert.ok(events.some(([name]) => name === "electrocuted"));
  assert.match(events.findLast(([name]) => name === "say")[1], /^The metal tape measure conducts/);
});

test("C10 panel: open cabinet, nothing of it between the busbars and the front", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { MAT } = await importWeb("scene.js");
  const { s } = await c10Game();
  s.group.updateMatrixWorld(true);
  const toLocal = (b) => b.applyMatrix4(s.group.matrixWorld.clone().invert());
  const bars = s.live.filter((p) => /busbar/.test(p.label)).map((p) => toLocal(new THREE.Box3().setFromObject(p.mesh)));
  assert.equal(bars.length, 3);
  const front = Math.max(...bars.map((b) => b.max.z)); // the busbars' front face, station frame
  const span = bars.reduce((u, b) => u.union(b), new THREE.Box3());
  const between = new THREE.Box3(new THREE.Vector3(span.min.x, span.min.y, front + 1e-3), new THREE.Vector3(span.max.x, span.max.y, 0.6));
  s.group.traverse((o) => {
    if (!o.isMesh || !o.visible || ![MAT.cabinet, MAT.cabinetDark].includes(o.material)) return;
    assert.ok(!toLocal(new THREE.Box3().setFromObject(o)).intersectsBox(between), "a cabinet mesh hides the busbars");
  });
  // Collision is unchanged: the invisible full-size body is still an obstacle, and the aim ray passes through it.
  const body = s.obstacles.find((o) => !o.visible && o !== s.targets.victim);
  const bb = toLocal(new THREE.Box3().setFromObject(body));
  assert.deepEqual([bb.min.z, bb.max.z].map((v) => +v.toFixed(2)), [-0.5, 0]);
  assert.equal(body.raycast.length, 0);
});

test("C10 casualty: rigid with a fine tremor and sparks while live; collapses, sparks stop after isolation", async () => {
  const { THREE, s } = await c10Game();
  const figure = s.group.children.find((o) => o.isGroup && o.children.length >= 10);
  const xs = [];
  let sparked = false;
  for (let i = 0; i < 300; i++) {
    s.animate(1 / 60, i / 60);
    xs.push(figure.position.x);
    if (s.casualty.sparks.visible) {
      sparked = true;
      const n = s.casualty.sparks.geometry.drawRange.count;
      assert.ok(n >= 4 && n <= 6, `${n} sparks per burst`);
    }
  }
  assert.ok(sparked, "spark bursts at the fist while live");
  const tremor = Math.max(...xs) - Math.min(...xs);
  assert.ok(tremor > 0 && tremor <= 0.005, `tremor ${tremor} m`); // fine: millimetres, no convulsions
  const height = () => {
    s.group.updateMatrixWorld(true);
    return new THREE.Box3().setFromObject(figure).max.y;
  };
  assert.ok(height() > 1.7);
  s.effects.isolator();
  for (let i = 0; i < 60; i++) s.animate(1 / 60, 1 + i / 60);
  assert.equal(s.casualty.state, "down");
  assert.ok(height() < 0.5, `collapsed figure ${height()} m high`);
  assert.equal(figure.position.x, 0); // no tremor once the current has stopped
  for (let i = 0; i < 180; i++) {
    s.animate(1 / 60, 2 + i / 60);
    assert.equal(s.casualty.sparks.visible, false, "no sparks after isolation");
  }
  assert.ok(s.hum, "the panel hums while live (main.js ambient)");
});

// ---- C12 loose bolted joint at a buzzing 24 kV disconnector (T-111) --------------------------------------------------
test("C12 thermography: reading vs the warmest other phase, NETA bands with their upper limits, absolute limit", async () => {
  const { jointReading, deltaClass, viewfinderTemperature, drawViewfinder } = await import("../../web/js/thermal.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C12");
  const t = pool.thermography;
  const reading = jointReading(kase.thermal);
  assert.equal(reading.hot.label, "L2");
  assert.equal(reading.reference.label, "L3"); // the warmer healthy phase
  assert.equal(reading.deltaK, 66);
  assert.equal(reading.aboveAmbientK, 75);
  assert.equal(deltaClass(reading.deltaK, t, reading.hot.c).id, "critical");
  const cls = (k, c) => deltaClass(k, t, c).id;
  // docs/safety-basis.md: normal < 1 K, investigate 1-3 K, warning up to 15 K, critical > 15 K; no rounding.
  assert.deepEqual([0, 0.6, 0.99, 1, 3, 3.01, 3.4, 15, 15.01, 15.4, 40].map((k) => cls(k)),
    ["normal", "normal", "normal", "investigate", "investigate", "warning", "warning", "warning", "critical", "critical", "critical"]);
  assert.equal(cls(2, 91), "critical"); // above the 90 °C limit whatever the ΔT
  assert.equal(cls(2, 90), "investigate");
  assert.equal(cls(-3), "normal");
  // The viewfinder: a blob at each spot, labels, ΔT vs the next-hottest visible spot, never a classification.
  const view = { ambientC: 20, minC: 20, maxC: 100, aspect: 1.12, saved: false, hint: "X saves the reading.",
    spots: [{ label: "L1", c: 28, u: 0.3, v: 0.5, r: 0.04 }, { label: "L2", c: 95, u: 0.5, v: 0.5, r: 0.04 }, { label: "L3", c: 29, u: 0.7, v: 0.5, r: 0.04 }] };
  assert.ok(Math.abs(viewfinderTemperature(0.5, 0.5, view) - 95) < 1e-9);
  assert.ok(viewfinderTemperature(0.5, 0.05, view) < 22);
  const texts = [];
  let rects = 0;
  const g = new Proxy({}, { get: (o, k) => (k === "fillText" ? (text) => texts.push(text) : k === "fillRect" ? () => rects++ : k in o ? o[k] : () => {}), set: (o, k, v) => ((o[k] = v), true) });
  drawViewfinder(g, 480, 360, view);
  assert.ok(texts.includes("Max 95.0 °C (L2)") && texts.includes("ΔT 66.0 K vs L3"));
  assert.ok(texts.includes("L1 28.0 °C") && texts.includes("L2 95.0 °C") && texts.includes("L3 29.0 °C"));
  assert.ok(!texts.some((x) => /critical|warning/i.test(x)), "the player classifies the reading");
  assert.ok(rects > 2000);
  texts.length = 0;
  drawViewfinder(g, 480, 360, { ...view, spots: [], saved: true });
  assert.ok(texts.includes("Background 20 °C") && texts.some((x) => /Reading saved/.test(x)));
});

test("C12 viewfinder: phase labels and readings never overlap, even with the phases a few pixels apart (T-151)", async () => {
  const { drawViewfinder } = await import("../../web/js/thermal.js");
  // A fake 2D context that records each text's box (fixed-width estimate per font size, measured as the code does).
  const boxes = [];
  const state = { font: "10px sans-serif", textAlign: "left" };
  const px = () => Number(/(\d+)px/.exec(state.font)[1]);
  const g = new Proxy(state, {
    get: (o, k) => {
      if (k === "measureText") return (text) => ({ width: text.length * px() * 0.62 });
      if (k === "fillText") return (text, x, y) => {
        const w = text.length * px() * 0.62;
        const left = o.textAlign === "center" ? x - w / 2 : x;
        boxes.push({ text, left, right: left + w, top: y - px(), bottom: y + 0.25 * px() });
      };
      return k in o ? o[k] : () => {};
    },
    set: (o, k, v) => ((o[k] = v), true),
  });
  const overlap = (a, b) => a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;
  // main.js: fov 70°, the viewfinder crops 0.6 of the view width. The 0.7 m phase pitch at 6.5 m is about 0.072 in u
  // on a 16:9 screen and 0.055 on 21:9; 0 = all three blobs on one spot (seen along the row).
  for (const du of [0, 0.03, 0.055, 0.072, 0.1, 0.2]) {
    for (const [u0, v] of [[0.5, 0.5], [0.02, 0.15], [0.97, 0.95], [0.4, 0.3]]) {
      boxes.length = 0;
      const spots = [["L1", 28], ["L2", 95], ["L3", 29]].map(([label, c], i) => ({ label, c, u: u0 + (i - 1) * du, v, r: 0.02 }));
      drawViewfinder(g, 480, 360, { ambientC: 20, minC: 20, maxC: 100, aspect: 1.12, saved: false, hint: "Compare the phases.", spots });
      const phase = boxes.filter((b) => /^L[123]( |$)/.test(b.text));
      const visible = spots.filter((sp) => sp.u >= 0 && sp.u <= 1).length;
      assert.equal(phase.length, visible + 3, `du ${du} at u ${u0}: a tag per visible spot and a readout per phase`);
      for (let i = 0; i < phase.length; i++) {
        for (let j = i + 1; j < phase.length; j++) {
          assert.ok(!overlap(phase[i], phase[j]), `du ${du} at (${u0}, ${v}): "${phase[i].text}" overlaps "${phase[j].text}"`);
        }
        assert.ok(phase[i].left >= 0 && phase[i].right <= 480 - Math.round(480 * 0.16), `"${phase[i].text}" stays in the image`);
      }
      // The header (max, ΔT) is unchanged.
      if (visible === 3) assert.ok(boxes.some((b) => b.text === "Max 95.0 °C (L2)") && boxes.some((b) => b.text === "ΔT 66.0 K vs L3"));
    }
  }
});

/** C12 on its real station at a slot, wired as main.js does. */
async function c12Game(slotIndex = 0) {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation, gameTarget } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C12");
  const slot = pool.layout.slots[slotIndex];
  const s = buildStation(kase, slot);
  const targets = Object.fromEntries(Object.entries(s.targets).map(([name, o]) => [name, gameTarget(o)]));
  const live = s.live.map((p) => ({ label: p.label, voltage: p.voltage, box: new THREE.Box3().setFromObject(p.mesh), deenergisable: p.deenergisable }));
  const approach = { x: slot.x + s.front.x * 2.2, z: slot.z + s.front.z * 2.2 }; // main.js APPROACH_M
  const game = new Game({ pool, cases: [kase], stations: [{ live, targets, approach }], seed: 1, start: approach });
  const events = [];
  for (const name of ["say", "effect", "caseDone"]) game.on(name, (...args) => events.push([name, ...args]));
  game.on("effect", (index, target) => s.effects[target]?.());
  const near = (d) => ({ x: targets.hot_joint.x + s.front.x * d, z: targets.hot_joint.z + s.front.z * d }); // d m in front
  return { THREE, pool, kase, s, slot, game, events, targets, live, approach, near };
}

test("C12 station keeps every invariant at every slot: live parts high, structure low, approach and route outside its zones", async () => {
  for (let i = 0; i < 5; i++) {
    const { THREE, pool, s, slot, game, live, approach } = await c12Game(i);
    const where = `C12 at (${slot.x}, ${slot.z})`;
    assert.ok(live.length >= 9, "three phases of blades, pads and lines");
    for (const p of live) assert.ok(p.box.min.y >= pool.layout.live_part_min_height_m, `${where}: ${p.label} at ${p.box.min.y} m`);
    assert.ok(new THREE.Box3().setFromObject(s.group).max.y <= pool.layout.max_structure_height_m, `${where} too high`);
    assert.equal(game.verdictAt(approach.x, approach.z), "ok", `${where}: the approach is inside a zone`);
    // The walkway past the front: 0.6 m either side of the approach along the route keeps out of the 1.5 m zone.
    const side = { x: s.front.z, z: -s.front.x };
    for (const d of [-1.5, -0.6, 0, 0.6, 1.5]) {
      assert.equal(game.verdictAt(approach.x + side.x * d, approach.z + side.z * d), "ok", `${where}: walkway at ${d} m`);
    }
    assert.ok(s.obstacles.length >= 2, "the posts collide");
  }
});

test("C12: the camera reading counts only with the camera in hand, from >= 1.5 m and outside every zone; tightening live fails", async () => {
  const { kase, s, game, events, targets, approach, near } = await c12Game(2);
  assert.deepEqual(kase.steps.map((st) => st.type), ["choose", "equip", "use", "choose", "choose"]);
  const scan = kase.steps[2];
  assert.ok(s.hum && s.humKind === "buzz", "the loose joint buzzes (main.js ambient)");
  assert.equal(s.thermal.spots.length, 3);
  assert.deepEqual(s.thermal.spots.map((sp) => [sp.label, sp.c]), [["L1", 28], ["L2", 95], ["L3", 29]]);
  const hit = { station: 0, target: "hot_joint", label: "L2 front terminal joint", info: "" };
  const says = () => events.filter(([n]) => n === "say").map(([, text]) => text);

  game.interact(approach.x, approach.z);
  game.answer(kase.steps[0].answer);
  game.closeQuestion();
  game.toggleItem("thermal_camera");
  game.checkEquip();
  assert.equal(game.step.id, scan.id);
  assert.equal(game.held, "thermal_camera");

  // Closer than 1.5 m (horizontal, body centre): too close.
  let p = near(1.2);
  game.useHeldTool(hit, p.x, p.z);
  assert.match(says().at(-1), /^Too close/);
  // 1.5 m from the L2 joint but in front of L1 (slot 2 faces +z: local x = world x), inside L1's 3D vicinity zone (the
  // raised hand is 0.9 m below the pads): not counted.
  p = { x: targets.hot_joint.x - 0.7, z: targets.hot_joint.z + 1.35 };
  assert.ok(Math.hypot(p.x - targets.hot_joint.x, p.z - targets.hot_joint.z) >= scan.min_m);
  assert.notEqual(game.verdictAt(p.x, p.z), "ok");
  assert.match(game.useAction(hit, p.x, p.z).prompt, /^Step back out of the zone/);
  game.useHeldTool(hit, p.x, p.z);
  assert.match(says().at(-1), /^Inside the vicinity zone/);
  assert.equal(game.step.id, scan.id);
  // ... also not with the 24 kV PPE on: a non-contact scan is done from outside the zone.
  for (const id of pool24(game)) game.toggleItem(id);
  game.useHeldTool(hit, p.x, p.z);
  assert.equal(game.step.id, scan.id);
  // Beyond max_m (6.5 m) but still within the station's radius: move closer, no reading.
  p = near(scan.max_m + 0.2);
  assert.ok(game.atStation(p.x, p.z));
  game.useHeldTool(hit, p.x, p.z);
  assert.match(says().at(-1), /^Move closer/);
  assert.equal(game.step.id, scan.id);
  // Another tool in hand: wrong tool, no reading.
  game.toggleItem("hv_detector");
  game.selectSlot(game.toolSlots.indexOf("hv_detector") + 1);
  game.useHeldTool(hit, approach.x, approach.z);
  assert.match(says().at(-1), /^Wrong tool/);
  assert.equal(s.thermal.saved, false);
  // From the approach on the route (2.2 m in front, outside the zones) with the camera: the reading is saved.
  game.selectSlot(game.toolSlots.indexOf("thermal_camera") + 1);
  assert.equal(game.verdictAt(approach.x, approach.z), "ok");
  assert.match(game.useAction(hit, approach.x, approach.z).prompt, /^X: /);
  game.useHeldTool(hit, approach.x, approach.z);
  assert.ok(events.some(([n, , target]) => n === "effect" && target === "hot_joint"));
  assert.equal(s.thermal.saved, true);
  assert.equal(game.step.id, "c12-class");

  // Classification, then the follow-up: "tighten live" is wrong (points lost), the planned-outage answer passes.
  game.interact(approach.x, approach.z);
  assert.equal(game.answer(kase.steps[3].answer).correct, true);
  game.closeQuestion();
  game.interact(approach.x, approach.z);
  const action = kase.steps[4];
  const tighten = action.options.findIndex((o) => /^Tighten/.test(o));
  assert.ok(tighten >= 0 && tighten !== action.answer);
  assert.equal(game.answer(tighten).correct, false);
  assert.match(action.options[action.answer], /planned outage.*five safety rules.*torque.*re-scan/);
  game.closeQuestion();
  assert.ok(events.some(([n]) => n === "caseDone"));
  assert.equal(game.results[0].points, 100 - PENALTY.too_close - PENALTY.wrong_answer); // too close: charged once per step
});

function pool24(game) {
  return game.pool.voltages.hv24.required_ppe.filter((id) => !game.equipped.has(id));
}

test("every interact and use step's max_m can be reached from inside the station radius at every slot", async () => {
  const { buildStation, gameTarget } = await importWeb("stations.js");
  const { STATION_RADIUS } = await import("../../web/js/game.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  for (const kase of [...pool.cases, ...pool.emergencies]) {
    const slots = kase.station === "control_room" ? [pool.layout.emergency_slot] : pool.layout.slots;
    for (const slot of slots) {
      const s = buildStation(kase, slot);
      const approach = { x: slot.x + s.front.x * 2.2, z: slot.z + s.front.z * 2.2 }; // main.js APPROACH_M
      const game = new Game({ pool, cases: [kase], stations: [{ live: [], targets: {}, approach }], seed: 1, start: approach });
      for (const step of kase.steps.filter((st) => st.type === "interact" || st.type === "use")) {
        const t = gameTarget(s.targets[step.target]);
        const reach = game.targetDistance(t, approach.x, approach.z) + STATION_RADIUS;
        assert.ok(step.max_m <= reach, `${kase.id} ${step.id} at (${slot.x}, ${slot.z}): max_m ${step.max_m} > ${reach.toFixed(2)} m`);
      }
    }
  }
});

// ---- touching live parts (T-240): a bump into an energised part's collider, or E on it within arm's reach ----------
/** Cases on their real stations at the first slots, wired as main.js does, with the real collision of controls.js. */
async function touchGame(ids) {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation, gameTargets } = await importWeb("stations.js");
  const { FirstPersonControls } = await importWeb("controls.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const cases = ids.map((id) => [...pool.cases, ...pool.emergencies].find((c) => c.id === id));
  const built = cases.map((kase, i) => buildStation(kase, pool.layout.slots[i]));
  const boxOf = (m) => new THREE.Box3().setFromObject(m);
  const stations = built.map((s, i) => ({
    live: s.live.map((p) => ({ label: p.label, voltage: p.voltage, box: boxOf(p.mesh), deenergisable: p.deenergisable, victim: p.victim, target: p.target, coveredBy: p.coveredBy })),
    targets: gameTargets(s),
    approach: { x: pool.layout.slots[i].x + s.front.x * 2.2, z: pool.layout.slots[i].z + s.front.z * 2.2 }, // main.js APPROACH_M
  }));
  const game = new Game({ pool, cases, stations, seed: 1, start: stations[0].approach });
  const events = [];
  for (const name of ["say", "electrocuted", "respawn"]) game.on(name, (...args) => events.push([name, ...args]));
  game.on("effect", (index, target) => {
    built[index].effects[target]?.();
    Object.assign(game.stations[index].targets, gameTargets(built[index]));
  });
  const controls = new FirstPersonControls(new THREE.PerspectiveCamera(), {}, 9.7);
  const obstacles = () => (controls.obstacles = built.flatMap((s) => s.obstacles).map(boxOf));
  obstacles();
  /** Walk from (x, z) along (dx, dz) at walking pace, feeding the game each frame as main.js does, until stopped. */
  const walk = (from, dir, frames = 120) => {
    controls.teleport(from.x, from.z);
    for (let i = 0; i < frames && !game.dying; i++) {
      controls.bumped = false;
      controls.tryMove(dir.x * 0.037, dir.z * 0.037); // 2.2 m/s at 60 fps
      game.update(1 / 60, controls.position.x, controls.position.z, controls.bumped);
    }
    return { x: controls.position.x, z: controls.position.z };
  };
  return { THREE, pool, cases, built, game, events, controls, walk, obstacles, boxOf };
}

/** Play the current case's steps right from its approach (items taken, interact steps from the target). */
function playRight(game) {
  const kase = game.kase;
  while (game.kase === kase && game.step) {
    const step = game.step;
    const a = game.station.approach;
    if (step.type === "choose") {
      game.interact(a.x, a.z);
      game.answer(step.answer);
      game.closeQuestion();
    } else if (step.type === "equip") {
      for (const id of step.items) if (!game.equipped.has(id)) game.toggleItem(id);
      game.checkEquip();
    } else {
      for (const id of step.requires) if (!game.equipped.has(id)) game.toggleItem(id);
      const t = game.station.targets[step.target];
      const k = (step.min_m + step.max_m) / 2 / Math.hypot(a.x - t.x, a.z - t.z);
      game.interact(t.x + (a.x - t.x) * k, t.z + (a.z - t.z) * k);
    }
  }
}

test("contact: walking into the open front of a live LV panel electrocutes; its side does not; covered busbars do not", async () => {
  const { built, game, events, walk } = await touchGame(["C05"]);
  const s = built[0];
  const bars = game.stations[0].live;
  const c = { x: (bars[0].box.min.x + bars[0].box.max.x) / 2, z: (bars[0].box.min.z + bars[0].box.max.z) / 2 };
  const front = { x: c.x + s.front.x * 1.5, z: c.z + s.front.z * 1.5 };
  const stop = walk(front, { x: -s.front.x, z: -s.front.z });
  assert.equal(game.lives, 2, "the bump into the open front is contact");
  const zap = events.find(([name]) => name === "electrocuted")[1];
  assert.match(zap.text, /^you touched the live 460 V busbar\. Never touch live parts\.$/);
  const gap = Math.min(...bars.map((p) => game.distanceTo(stop.x, stop.z, p)));
  assert.ok(gap > 0 && gap <= CONTACT_M, `the collider stops the body ${gap} m from the busbars`);
  game.update(DEATH_SECONDS + 0.1, stop.x, stop.z); // respawn
  // Along the side of the open panel (sheet metal): stopped, but the busbars stay farther than CONTACT_M.
  const side = { x: -s.front.z, z: s.front.x }; // across the panel front
  const sideStart = { x: c.x + side.x * 1.6 - s.front.x * 0.25, z: c.z + side.z * 1.6 - s.front.z * 0.25 };
  const sideStop = walk(sideStart, { x: -side.x, z: -side.z });
  assert.equal(game.lives, 2, "the side wall is not contact");
  assert.ok(Math.min(...bars.map((p) => game.distanceTo(sideStop.x, sideStop.z, p))) > CONTACT_M);
  // With the insulating covers fitted (c05-cover) the busbars cannot be touched: no contact, E inspects.
  playRight(game);
  assert.equal(game.results[0].completed, true);
  walk(front, { x: -s.front.x, z: -s.front.z });
  assert.equal(game.lives, 2, "covered busbars: no contact");
  game.nextCase();
  assert.equal(game.finished, true);
});

test("contact: walking into the energised casualty electrocutes; after the main switch they can be approached", async () => {
  const { built, game, events, walk } = await touchGame(["C10"]);
  const s = built[0];
  const casualty = game.stations[0].live.find((p) => p.victim);
  const c = { x: (casualty.box.min.x + casualty.box.max.x) / 2, z: (casualty.box.min.z + casualty.box.max.z) / 2 };
  const from = { x: c.x + s.front.x * 2, z: c.z + s.front.z * 2 };
  walk(from, { x: -s.front.x, z: -s.front.z });
  assert.equal(game.lives, 2);
  assert.match(events.find(([name]) => name === "electrocuted")[1].text, /^you touched the 460 V casualty \(still in contact\)\. .*or a casualty still in contact/);
  game.update(DEATH_SECONDS + 0.1, from.x, from.z);
  // Switch off at the main switch (c10-first answered, c10-isolate done): the casualty leaves the circuit.
  const a = game.station.approach;
  game.interact(a.x, a.z);
  game.answer(game.step.answer);
  game.closeQuestion();
  const iso = game.station.targets.isolator;
  game.interact(iso.x + s.front.x * 0.6, iso.z + s.front.z * 0.6);
  assert.equal(game.deenergised.has(0), true);
  walk(from, { x: -s.front.x, z: -s.front.z });
  assert.equal(game.lives, 2, "the casualty on the floor is no longer live");
});

test("E on an energised live part within arm's reach is a touch, at any station; not beyond reach, dead or covered", async () => {
  const { built, game, events } = await touchGame(["C10", "C05"]);
  const [c10, c05] = built;
  const victimIndex = game.stations[0].live.findIndex((p) => p.victim);
  const barAt = (i) => {
    const b = game.stations[i].live[0].box;
    return { x: (b.min.x + b.max.x) / 2, z: (b.min.z + b.max.z) / 2 };
  };
  const hit = (station, live) => ({ station, target: null, live, label: "busbar", info: "live" });
  // C05's busbars while C10 is the current station: E within reach touches them (any station).
  const b = barAt(1);
  const near = { x: b.x + c05.front.x * 0.5, z: b.z + c05.front.z * 0.5 }; // in front of the open panel, within reach
  assert.ok(game.distanceTo(near.x, near.z, game.stations[1].live[0]) <= TOUCH_REACH_M);
  const touch = game.actionFor(hit(1, 0), near.x, near.z);
  assert.equal(touch.kind, "touch");
  assert.equal(touch.prompt, "E: touch the 460 V busbar (LIVE)");
  const far = { x: b.x + c05.front.x * 1.4, z: b.z + c05.front.z * 1.4 };
  assert.ok(game.distanceTo(far.x, far.z, game.stations[1].live[0]) > TOUCH_REACH_M);
  assert.equal(game.actionFor(hit(1, 0), far.x, far.z).kind, "inspect");
  game.interactWith(hit(1, 0), near.x, near.z);
  assert.equal(game.lives, 2);
  assert.match(events.find(([name]) => name === "electrocuted")[1].text, /^you touched the live 460 V busbar\./);
  game.update(DEATH_SECONDS + 0.1, near.x, near.z);
  // The casualty's zone box (hit.live) away from the current station's question flow: a touch too.
  const v = game.stations[0].live[victimIndex].box;
  const vc = { x: (v.min.x + v.max.x) / 2 + c10.front.x * 0.9, z: (v.min.z + v.max.z) / 2 + c10.front.z * 0.9 };
  game.update(0.1, game.station.approach.x, game.station.approach.z);
  // Isolate C10: the casualty is dead, its busbars stay live (the station keeps them live, see stations.js).
  playRight(game);
  game.nextCase(); // C05 is current now: C10's parts are at another station
  assert.equal(game.actionFor(hit(0, victimIndex), vc.x, vc.z).kind, "inspect", "a de-energised part is not a touch");
  const c10bar = barAt(0);
  const c10near = { x: c10bar.x + c10.front.x * 0.5, z: c10bar.z + c10.front.z * 0.5 };
  assert.equal(game.actionFor(hit(0, 0), c10near.x, c10near.z).kind, "touch", "C10's busbars stay live after the main switch");
  // C05 current: during the cover step E on a busbar is the step (fitting the covers), after it the busbars are covered.
  const a = game.station.approach;
  game.update(0.1, a.x, a.z);
  game.interact(a.x, a.z);
  game.answer(game.step.answer);
  game.closeQuestion();
  assert.equal(game.actionFor(hit(1, 0), near.x, near.z).kind, "touch", "before the PPE and covers: a touch");
  for (const id of game.step.items) if (!game.equipped.has(id)) game.toggleItem(id);
  game.checkEquip();
  assert.equal(game.step.id, "c05-cover");
  const cover = game.actionFor(hit(1, 0), near.x, near.z);
  assert.equal(cover.kind, "step", "E on a busbar while fitting the covers is the step");
  game.interactWith(hit(1, 0), near.x, near.z);
  assert.equal(game.results[1].completed, true);
  game.nextCase();
  assert.equal(game.covered(game.stations[1].live[0]), true);
  assert.equal(game.touchPart(hit(1, 0), near.x, near.z), null, "covered busbars cannot be touched");
});

test("no station approach is within touching reach of a live part at any slot (E from the route never touches)", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation } = await importWeb("stations.js");
  const { distanceToBox } = await importWeb("zones.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  for (const kase of [...pool.cases, ...pool.emergencies]) {
    const slots = kase.station === "control_room" ? [pool.layout.emergency_slot] : pool.layout.slots;
    for (const slot of slots) {
      const s = buildStation(kase, slot);
      const a = { x: slot.x + s.front.x * 2.2, z: slot.z + s.front.z * 2.2 };
      for (const p of s.live) {
        const d = distanceToBox(a.x, a.z, new THREE.Box3().setFromObject(p.mesh));
        assert.ok(d > TOUCH_REACH_M && d > CONTACT_M, `${kase.id} at (${slot.x}, ${slot.z}): ${p.label} ${d.toFixed(2)} m from the approach`);
      }
    }
  }
});

// ---- open fire (T-378): heat and burning clothes at C11 ------------------------------------------------------------
/** C11 alone at a layout slot with its real station, the fire included, and an event log. */
async function fireGame(slotIndex = 2) {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation, gameFire, gameTarget } = await importWeb("stations.js");
  const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
  const kase = pool.cases.find((c) => c.id === "C11");
  const slot = pool.layout.slots[slotIndex];
  const s = buildStation(kase, slot);
  const targets = Object.fromEntries(Object.entries(s.targets).map(([name, o]) => [name, gameTarget(o)]));
  const approach = { x: slot.x + s.front.x * 2.2, z: slot.z + s.front.z * 2.2 }; // main.js APPROACH_M
  const fire = gameFire(s);
  const game = new Game({ pool, cases: [kase], stations: [{ live: [], targets, approach, fire }], seed: 1, start: approach });
  const events = [];
  for (const name of ["say", "sound", "alarm", "heat", "burned", "electrocuted", "respawn", "lives", "finished"]) game.on(name, (...args) => events.push([name, ...args]));
  /** The point whose body surface is `d` m in front of the flames. */
  const before = (d) => {
    const half = (Math.abs(s.front.x) * (fire.box.max.x - fire.box.min.x) + Math.abs(s.front.z) * (fire.box.max.z - fire.box.min.z)) / 2;
    const r = half + BODY_RADIUS_M + d;
    return [(fire.box.min.x + fire.box.max.x) / 2 + s.front.x * r, (fire.box.min.z + fire.box.max.z) / 2 + s.front.z * r];
  };
  const count = (name) => events.filter(([n]) => n === name).length;
  return { THREE, pool, kase, s, targets, approach, fire, game, events, before, count, heat: pool.fire.heat_m, burn: pool.fire.burn_m };
}

test("fire: the heat warns at each entry; the first is free, a later one costs points once per station", async () => {
  const { game, before, count, events, heat, burn } = await fireGame();
  const hot = before((heat + burn) / 2);
  game.update(0.1, ...before(heat + 0.01));
  assert.equal(count("heat"), 0);
  game.update(0.1, ...hot);
  assert.equal(count("heat"), 1);
  assert.match(events.find(([n]) => n === "say")[1], /^Too close to the burning cabinet: .*Step back\.$/);
  assert.equal(game.results[0].points, 100); // the first entry is free
  for (let i = 0; i < 30; i++) game.update(0.1, ...hot);
  assert.equal(count("heat"), 1); // staying there says nothing new
  game.update(0.1, ...before(heat + 0.2));
  game.update(0.1, ...hot);
  assert.equal(count("heat"), 2);
  assert.equal(game.results[0].points, 100 - PENALTY.heat); // the second one is charged, and says so
  const lastSay = () => events.filter(([n]) => n === "say").at(-1)[1];
  assert.match(lastSay(), new RegExp(`again: .*Step back\\. This costs ${PENALTY.heat} points\\.$`));
  game.update(0.1, ...before(heat + 0.2));
  game.update(0.1, ...hot);
  assert.equal(count("heat"), 3);
  assert.doesNotMatch(lastSay(), /points/);
  assert.equal(game.results[0].points, 100 - PENALTY.heat); // once per station
  assert.equal(game.lives, 3);
});

test("fire: in the flames the clothes catch fire: a life, the advice, the respawn at the approach", async () => {
  const { game, before, count, events, approach, burn } = await fireGame();
  game.update(0.1, approach.x, approach.z);
  events.length = 0;
  const [x, z] = before(burn - 0.01);
  game.update(0.1, x, z);
  assert.deepEqual(events.map(([n]) => n), ["lives", "burned", "alarm", "sound", "say"]);
  const info = events[1][1];
  assert.deepEqual(Object.keys(info), ["name", "text", "advice", "point", "player", "lives", "gameOver"]);
  assert.deepEqual([info.name, info.lives, info.gameOver, info.player], ["burning cabinet", 2, false, { x, z }]);
  for (const word of [/^Do not run/, /stop, drop/, /cover your face/, /roll/, /112 and get the burns treated/]) assert.match(info.advice, word);
  assert.doesNotMatch(info.advice, /blanket|cool/); // unsuitable (DGUV FBFHB-006); sources disagree on cooling
  assert.ok(events[4][1].includes(BURN_ADVICE));
  assert.equal(game.results[0].points, 100 - PENALTY.burned);
  assert.ok(game.dying);
  // During the sequence nothing more happens, even in the flames.
  for (let t = 0; t < DEATH_SECONDS - 0.2; t += 0.1) game.update(0.1, x, z);
  assert.equal(count("burned"), 1);
  game.update(0.3, x, z);
  const respawn = events.find(([n]) => n === "respawn");
  assert.deepEqual(respawn.slice(1), [approach.x, approach.z]);
  assert.ok(events.at(-1)[1].includes(BURN_ADVICE)); // the restart message repeats it
  assert.deepEqual([game.report().burns, game.report().electrocutions], [1, 0]);
});

test("fire: the last life ends the run, and nothing burns after the report", async () => {
  const { game, before, count, burn } = await fireGame();
  const spot = before(burn / 2);
  for (let i = 0; i < 3; i++) {
    game.update(0.1, ...spot);
    if (!game.finished) game.update(DEATH_SECONDS + 0.1, ...spot);
  }
  assert.ok(game.finished && game.gameOver);
  assert.deepEqual([game.lives, count("burned"), count("finished"), game.report().burns], [0, 3, 1, 3]);
  game.update(DEATH_SECONDS + 1, ...spot);
  game.update(0.1, ...spot);
  assert.equal(count("burned"), 3);
});

test("fire: no effect while paused, once it is out, or without the pool's distances", async () => {
  const { game, before, count, kase, burn, heat } = await fireGame();
  const spot = before(burn / 2);
  game.interact(...before(heat + 0.5)); // the first question
  assert.ok(game.paused);
  game.update(0.1, ...spot);
  assert.equal(count("burned") + count("heat"), 0);
  game.answer(kase.steps[0].answer);
  game.closeQuestion();
  game.actedTargets.add("0:fire_base"); // what the extinguish step leaves behind
  assert.equal(game.fireBurns(0), false);
  game.update(0.1, ...spot);
  assert.equal(count("burned") + count("heat"), 0);
  game.actedTargets.clear();
  game.pool = { ...game.pool, fire: undefined };
  game.update(0.1, ...spot);
  assert.equal(count("burned") + count("heat"), 0);
});

test("fire: an electrocution in the same frame wins, one life only", async () => {
  const { game, before, count, burn } = await fireGame();
  const [x, z] = before(burn / 2);
  game.stations[0].live = [{ label: "test bar", voltage: "hv24", stationIndex: 0, box: { min: { x: x - 0.1, y: 0, z: z - 0.1 }, max: { x: x + 0.1, y: 2, z: z + 0.1 } } }];
  game.update(0.1, x, z);
  assert.deepEqual([count("electrocuted"), count("burned"), game.lives], [1, 0, 2]);
});

test("fire: at every slot the work is free of heat, and the flames can be walked into", async () => {
  const { FirstPersonControls } = await importWeb("controls.js");
  const slots = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8")).layout.slots;
  for (let i = 0; i < slots.length; i++) {
    const { THREE, game, s, kase, targets, approach, heat, burn } = await fireGame(i);
    const distance = (x, z) => game.nearestFire(x, z).distance;
    // The whole range of the extinguish step: every spot from its min_m to its max_m on the side it is done from.
    const use = kase.steps.find((step) => step.type === "use");
    const { x: tx, z: tz, facing } = targets[use.target];
    let checked = 0;
    for (let dx = -3; dx <= 3; dx += 0.05) {
      for (let dz = -3; dz <= 3; dz += 0.05) {
        const [x, z] = [tx + dx, tz + dz];
        const d = game.targetDistance(targets[use.target], x, z);
        if (d < use.min_m || d > use.max_m || dx * facing.x + dz * facing.z <= 0) continue;
        checked += 1;
        assert.ok(distance(x, z) > heat, `slot ${i}: heat at ${distance(x, z).toFixed(2)} m inside the extinguish range`);
      }
    }
    assert.ok(checked > 100);
    // The straight ways from the approach to the alarm point and to the isolator's working side.
    for (const name of ["alarm_point", "isolator"]) {
      const t = targets[name];
      const front = t.facing ?? s.front;
      for (let k = 0; k <= 1; k += 0.02) {
        const x = approach.x + (t.x + front.x * 0.6 - approach.x) * k;
        const z = approach.z + (t.z + front.z * 0.6 - approach.z) * k;
        assert.ok(distance(x, z) > heat, `slot ${i}: heat on the way to ${name}`);
      }
    }
    // Walking straight at the cabinet: the plinth stops the body only inside the burn distance.
    const dom = { addEventListener() {}, requestPointerLock() {} };
    const controls = new FirstPersonControls(new THREE.PerspectiveCamera(), dom, 9.7);
    controls.obstacles = s.obstacles.map((mesh) => new THREE.Box3().setFromObject(mesh));
    controls.rig.position.set(approach.x, 0, approach.z);
    for (let n = 0; n < 200 && !controls.bumped; n++) controls.tryMove(-s.front.x * 0.037, -s.front.z * 0.037);
    assert.ok(controls.bumped);
    const p = controls.rig.position;
    assert.ok(distance(p.x, p.z) <= burn, `slot ${i}: stopped ${distance(p.x, p.z).toFixed(2)} m from the flames`);
  }
});

test("fire: the firelight never counts as a flash and stands still with Reduce flashing (T-381)", async () => {
  const { fireLight } = await importWeb("stations.js");
  const { s } = await fireGame();
  const light = s.group.children.find((o) => o.isPointLight);
  const values = [];
  let crossings = 0;
  for (let i = 0; i < 2000; i++) {
    const t = i / 200; // 10 s
    s.animate(1 / 200, t);
    assert.equal(light.intensity, fireLight(t));
    if (i > 0 && (values.at(-1) < fireLight(0)) !== (light.intensity < fireLight(0))) crossings += 1;
    values.push(light.intensity);
  }
  const [low, high] = [Math.min(...values), Math.max(...values)];
  assert.ok(high > low && (high - low) / high < 0.1, "less than a tenth of the light: no flash (WCAG 2.3.1)");
  assert.ok(crossings / 2 / 10 < 3, `${crossings / 20} sways a second`);
  const shape = () => JSON.stringify(s.fire.object.children.map((o) => [o.scale.toArray(), o.rotation.z]));
  s.animate(0.1, 0.3, true);
  const still = [light.intensity, shape()];
  s.animate(0.1, 0.47, true);
  assert.deepEqual([light.intensity, shape()], still);
});

test("X before its step says what to do now, in the same words for every tool, and costs nothing (T-400)", () => {
  const pool = POOL;
  const kase = pool.cases.find((c) => c.id === "C11");
  const targets = Object.fromEntries(kase.steps.filter((s) => s.target).map((s) => [s.target, { x: 0, y: 1, z: 0 }]));
  const box = { min: { x: -0.4, y: 0.2, z: -0.1 }, max: { x: 0.4, y: 1, z: 0.1 } };
  const station = { live: [], targets, approach: { x: 0, z: 0 }, fire: { label: "burning cabinet", box, out: "fire_base" } };
  const game = new Game({ pool, cases: [kase], stations: [station], seed: 1, start: { x: 0, z: 0 } });
  const said = [];
  game.on("say", (text) => said.push(text));
  const tools = ["co2_extinguisher", "hv_detector", "padlock_tag"];
  for (const id of tools) game.toggleItem(id);
  const expected = {
    "c11-first": "First decide: press E to answer the question.",
    "c11-alarm": `Not yet. Now: ${kase.steps[1].text}.`,
    "c11-isolate": `Not yet. Now: ${kase.steps[2].text}.`,
    "c11-how": "First decide: press E to answer the question.",
    "c11-extinguish": `Not here. Now: ${kase.steps[4].text}.`,
  };
  for (const [id, text] of Object.entries(expected)) {
    game.stepIndex = kase.steps.findIndex((s) => s.id === id);
    for (const tool of tools) {
      game.hold(tool);
      game.useHeldTool(id === "c11-extinguish" ? null : { station: 0, target: "fire_base", label: "fire", info: "" }, 0, 1.5);
      assert.equal(said.at(-1), text, `${id} with ${tool}`);
    }
  }
  assert.deepEqual(game.results[0].events, []);
  assert.equal(game.results[0].points, 100);
  // In the heat: the working distance only at the step that puts the fire out.
  game.update(0.1, 0, 0.8);
  assert.equal(said.at(-1), "Too close to the burning cabinet: the heat can burn you. Step back: work from 1 to 2 m.");
  game.update(0.1, 0, 3);
  game.stepIndex = 1;
  game.update(0.1, 0, 0.8);
  assert.match(said.at(-1), /again: the heat can burn you\. Step back\. This costs/);
});

test("a live background part electrocutes like a station's: zone, lost life, respawn; E on it is a touch", () => {
  const { game: plain } = makeGame();
  const box = { min: { x: 3, y: 2.3, z: -0.1 }, max: { x: 3.4, y: 2.5, z: 0.1 } }; // at the height of a raised hand
  const background = [{ label: "invented terminal", voltage: "hv24", box }];
  const game = new Game({ pool: plain.pool, cases: plain.cases, stations: plain.stations, seed: 1, start: { x: 0, z: 8 }, background });
  const events = [];
  for (const name of ["electrocuted", "respawn"]) game.on(name, (...args) => events.push([name, ...args]));
  for (const id of game.pool.voltages.hv24.required_ppe) game.equipped.add(id); // PPE does not help in the live zone
  game.update(0.1, 2.6, 0); // 0.15 m from the body surface, 0.05 m above the hand: inside 0.22 m
  const [, info] = events.find(([name]) => name === "electrocuted");
  assert.equal(info.name, "24 kV invented terminal");
  assert.match(info.text, /^you came within 0.22 m of the 24 kV invented terminal/);
  assert.equal(game.lives, 2);
  assert.equal(game.results[0].points, 100 - PENALTY.live_zone); // charged to the current station
  assert.equal(game.dying, true);
  game.update(DEATH_SECONDS + 0.1, 2.6, 0);
  assert.equal(game.dying, false);
  assert.deepEqual(events.find(([name]) => name === "respawn"), ["respawn", 0, 0]); // the station's approach: 2.6 m is within its radius
  game.stepIndex = 1; // past the question, which E would open wherever the player aims
  // E on it from outside its live zone but within reach: a touch, with the same end.
  const hit = { station: null, target: null, live: 0, label: "terminal", info: "" };
  assert.equal(game.actionFor(hit, 1.9, 0).kind, "inspect"); // 0.85 m away: beyond arm's reach
  assert.deepEqual([game.actionFor(hit, 2.4, 0)].map((a) => [a.kind, a.prompt]), [["touch", "E: touch the 24 kV invented terminal (LIVE)"]]);
  game.interactWith(hit, 2.4, 0);
  assert.match(events.findLast(([name]) => name === "electrocuted")[1].text, /^you touched the live 24 kV invented terminal\./);
  assert.equal(game.lives, 1);
  game.update(DEATH_SECONDS + 0.1, 2.4, 0);
  assert.equal(events.filter(([name]) => name === "respawn").length, 2);
});

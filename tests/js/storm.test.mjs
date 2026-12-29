// The active thunderstorm (T-448): when it comes, what is allowed, the question in the van, the goal for the displays, the schedule
// of lightning and thunder, and the place of the van.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import * as THREE from "../../web/vendor/three/three.module.js";
import { runWeather, selectStormQuestion } from "../../web/js/random.js";
import { Game, PENALTY, SHELTER_TARGET, STATION_RADIUS } from "../../web/js/game.js";
import { BODY_RADIUS_M } from "../../web/js/zones.js";
import { failureContext } from "../../web/js/flameoffer.js";
import { guideLabels, taskPanelModel } from "../../web/js/taskpanel.js";
import { StormLight, pulseLevel, stroke } from "../../web/js/storm.js";
import { setUp } from "../../scripts/traces.mjs"; // also makes "three" known to Node, so stations.js comes after it
const { buildStation } = await import("../../web/js/stations.js");

const read = (path) => JSON.parse(readFileSync(new URL(path, import.meta.url), "utf8"));
const POOL = read("../../web/data/cases.json");
const WEATHER = runWeather(POOL, 1, "thunderstorm");
const { storm: STORM } = WEATHER;
const { shelter: VAN, canopy: CANOPY } = POOL.layout;
const VAN_HIT = { station: null, target: SHELTER_TARGET, label: VAN.label, info: VAN.info };
const APPROACH = { x: 6, z: -6 }; // of every station here: far from the van and the kiosk
const DOOR = [VAN.box.max.x + 0.8, VAN.approach.z];

/** A game of the cases `ids` without live parts, with the emergency E01 unless `emergency` is null. */
function play(ids, { freeOrder = false, emergency = "E01", seed = 1, weather = WEATHER } = {}) {
  const plain = (k) => ({ live: [], approach: { ...APPROACH }, targets: Object.fromEntries(k.steps.filter((s) => s.target).map((s) => [s.target, { x: APPROACH.x, y: 1, z: APPROACH.z }])) });
  const cases = ids.map((id) => POOL.cases.find((c) => c.id === id));
  const alarm = POOL.emergencies.find((e) => e.id === emergency);
  const game = new Game({ pool: POOL, cases, stations: cases.map(plain), seed, start: { x: 0, z: 8.5 }, freeOrder, weather, ...(alarm ? { emergency: alarm, emergencyStation: plain(alarm) } : {}) });
  const events = [];
  const emit = game.emit.bind(game);
  game.emit = (...e) => { events.push(e); emit(...e); };
  return { game, events };
}

/** Finish the current case right and continue. */
function finish(game) {
  const { caseIndex } = game;
  while (game.caseIndex === caseIndex && game.step) {
    if (game.step.type === "choose") {
      game.interact(APPROACH.x, APPROACH.z);
      game.answer(game.step.answer);
      game.closeQuestion();
    } else game.completeStep();
  }
  game.nextCase();
}

const enter = (game) => game.interactWith(VAN_HIT, ...DOOR);
function sitOut(game, right = true) {
  enter(game);
  const { answer, options } = game.step;
  const result = game.answer(right ? answer : (answer + 1) % options.length);
  game.closeQuestion();
  return result;
}

const permutations = (list) => (list.length < 2 ? [list] : list.flatMap((x, i) => permutations([...list.slice(0, i), ...list.slice(i + 1)]).map((rest) => [x, ...rest])));

test("fixed order: over every route the storm comes once, in the first gap that is not before the emergency, C10 or C11", () => {
  // Only the places of C10, C11 and of the others matter: every order of five stations with none, one or both of them.
  const routes = [["C01"], ["C10"], ["C11"], ["C10", "C11"]].flatMap((some) => permutations([...some, "C02", "C03", "C04", "C05"].slice(0, 5)));
  for (const emergency of ["E01", null]) {
    for (const ids of new Set(routes.map(String))) {
      const { game, events } = play(ids.split(","), { emergency });
      const fits = game.cases.findIndex((k, i) => i > 0 && !k.emergency && !["C10", "C11"].includes(k.id));
      assert.equal(game.stormPhase, "distant");
      let at = null;
      while (!game.finished) {
        if (game.stormActive) {
          assert.equal(at, null, `${ids}: only once`);
          at = game.caseIndex;
          sitOut(game);
        }
        finish(game);
      }
      assert.equal(at, fits, ids);
      assert.equal(events.filter(([name]) => name === "storm").length, 1);
      assert.equal(game.report().score, game.report().max, `${ids}: the storm costs nothing if one goes to the van`);
    }
  }
});

test("a route without a fitting gap: the storm has passed from the start, wet ground, no van trip", () => {
  for (const [ids, options] of [[["C01"], {}], [["C01", "C10"], {}], [["C01", "C11"], { emergency: null }], [["C10"], { freeOrder: true }]]) {
    const { game } = play(ids, options);
    assert.deepEqual([game.stormPhase, game.weatherLabel, game.weatherAdvice, game.wet], ["passed", STORM.passed_label, STORM.passed_advice, true], ids.join());
  }
});

test("free order: always after the first station; the player chooses again only after the storm", () => {
  const ids = ["C01", "C02", "C03", "C10", "C11"];
  for (const first of [0, 1, 3, 4, 5]) {
    const { game, events } = play(ids, { freeOrder: true });
    game.startStation(first);
    finish(game);
    assert.deepEqual([game.stormPhase, game.started, game.stormActive], ["near", false, true]);
    const next = game.openStations[0];
    assert.equal(game.startAt({ station: next, target: null, label: "x" }, APPROACH.x, APPROACH.z), null);
    assert.equal(game.startAt(null, APPROACH.x, APPROACH.z), null);
    sitOut(game);
    assert.deepEqual([game.stormPhase, game.started], ["passed", false]);
    assert.equal(game.startAt({ station: next, target: null, label: "x" }, APPROACH.x, APPROACH.z), next);
    assert.equal(events.filter(([name]) => name === "storm").length, 1);
  }
});

test("before the thunder nothing can be seen or heard, and nothing is wet", () => {
  const { game } = play(["C01", "C02"]);
  assert.deepEqual([game.weatherLabel, game.weatherAdvice, game.wet, game.stormActive, game.stormGoal], [WEATHER.label, WEATHER.advice, false, false, null]);
  const light = new StormLight(STORM.light);
  for (let i = 0; i < 6000; i++) assert.deepEqual(light.tick(0.1, "distant"), { light: 0, thunder: null });
});

test("during the storm the clocks stand still and no step can be done", () => {
  const { game, events } = play(["C01", "C02", "C03"]);
  finish(game);
  assert.deepEqual(events.slice(-2), [["storm"], ["say", STORM.warn_text, "danger", 8]]);
  const { routeTime } = game;
  game.update(60, 0, 0);
  assert.equal(game.routeTime, routeTime);
  assert.equal(game.step, null);
  game.interact(APPROACH.x, APPROACH.z);
  game.toggleItem("lv_tester");
  assert.equal(game.useHeldTool({ station: 1, target: "disconnector", label: "x" }, APPROACH.x, APPROACH.z).kind, "idle");
  assert.equal(game.stepIndex, 0);
  assert.equal(game.hint(0, 0), STORM.go_text);
  enter(game);
  game.update(60, 0, 0);
  assert.equal(game.routeTime, routeTime);
});

test("E at an open station first warns, a repeat is charged once per run; a finished station never loses points", () => {
  const { game, events } = play(["C01", "C02", "C03"]);
  finish(game);
  const at = (station) => ({ station, target: null, label: "cabinet", info: "" });
  const e = (hit) => {
    assert.equal(game.interactWith(hit, APPROACH.x, APPROACH.z).kind, "storm");
    return events.at(-1);
  };
  const warning = ["say", STORM.work_text, "danger", 6];
  for (let i = 0; i < 3; i++) assert.deepEqual(e(at(0)), warning, "the station just finished");
  assert.deepEqual(e(at(1)), warning, "the first E at an open station");
  assert.deepEqual(e(at(0)), warning);
  assert.ok(game.results.every((r) => r.points === 100));
  assert.deepEqual(e(at(1)), ["sound", "violation"]);
  assert.deepEqual(events.at(-2), ["say", `${STORM.work_text} This costs ${PENALTY.order} points.`, "danger", 6]);
  assert.deepEqual(e(at(3)), warning, "charged once per run");
  assert.deepEqual(game.results.map((r) => r.points), [100, 100 - PENALTY.order, 100, 100]);
  assert.equal(game.lives, 3);
  // from far away it is only an inspection, which shows the way
  assert.equal(game.interactWith(at(1), APPROACH.x, APPROACH.z + STATION_RADIUS + 0.1).kind, "inspect");
  assert.ok(events.at(-1)[1].endsWith(STORM.go_text));
});

test("touching a live part electrocutes in the storm as always, at every station with one in reach", () => {
  const live = new Set();
  for (const seed of [1, 3, 28, 30]) {
    for (const freeOrder of [false, true]) {
      const { game } = setUp(POOL, seed, null, WEATHER, freeOrder);
      game.stormPhase = "near";
      game.started = false;
      for (const [station, { live: parts, approach }] of game.stations.entries()) {
        for (const [i, part] of parts.entries()) {
          const hit = { station, target: part.target ?? null, live: i, label: part.label, info: "" };
          for (let k = 0; k < 720; k++) {
            const [x, z] = [approach.x + (k % 9) * 0.5 * Math.cos(k), approach.z + (k % 9) * 0.5 * Math.sin(k)];
            if (!game.touchPart(hit, x, z)) continue;
            live.add(game.cases[station].id);
            assert.equal(game.actionFor(hit, x, z).kind, "touch", `${game.cases[station].id} ${part.label}`);
          }
        }
      }
    }
  }
  assert.ok(live.has("C05") && live.has("C10"), [...live].join());
});

test("after the last life in the storm nothing points to the van any more", () => {
  const { game } = play(["C01", "C02", "C03"]);
  finish(game);
  assert.ok(game.stormGoal);
  const part = { label: "bar", voltage: "hv24", box: { min: { x: 6, y: 1, z: -6 }, max: { x: 6.1, y: 2, z: -5.9 } } };
  game.stations[1].live.push(part);
  while (!game.finished) game.update(5, APPROACH.x, APPROACH.z);
  assert.equal(game.lives, 0);
  assert.equal(taskPanelModel(game).storm.goal, null);
  assert.equal(game.hint(0, 0), "Route complete.");
});

test("the kiosk's canopy is no shelter: E there or staying under it explains why, for free, once per visit", () => {
  const { game, events } = play(["C01", "C02", "C03"]);
  const said = () => events.filter(([name, text]) => name === "say" && text === STORM.canopy_text).length;
  game.update(5, 5, 8.5);
  assert.equal(said(), 0, "before the storm anyone may stand there");
  finish(game);
  game.update(1.5, 5, 8.5);
  assert.equal(said(), 0, "only passing through");
  game.update(1, 5, 8.5);
  game.update(30, 5, 8.5);
  assert.equal(said(), 1);
  game.update(1, 0, 8.5);
  game.update(3, 5, 8.5);
  assert.equal(said(), 2, "back again");
  const kiosk = { station: game.emergencyIndex, target: "scada", label: "screen", info: "" };
  game.interactWith(kiosk, APPROACH.x, APPROACH.z);
  assert.equal(said(), 3);
  assert.ok(game.results.every((r) => r.events.length === 0));
});

test("C10 and C11 still open in free order: told that they come after the storm, not charged", () => {
  const { game, events } = play(["C01", "C10", "C11"], { freeOrder: true, emergency: null });
  game.startStation(0);
  finish(game);
  for (const station of [1, 2]) {
    game.interactWith({ station, target: null, label: "x", info: "" }, APPROACH.x, APPROACH.z);
    assert.deepEqual(events.at(-1), ["say", STORM.later_text, "warning", 5]);
  }
  assert.ok(game.results.every((r) => r.events.length === 0));
});

test("the van: only near it, then the question; a wrong answer costs points; afterwards the work goes on", () => {
  const { game, events } = play(["C01", "C08", "C03"]);
  finish(game);
  const { max } = VAN.box;
  assert.equal(game.actionFor(VAN_HIT, max.x + VAN.reach_m + 0.01, 8.65).prompt, `Move closer — get into the ${VAN.label}`);
  game.interactWith(VAN_HIT, max.x + VAN.reach_m + 0.01, 8.65);
  assert.equal(game.stormPhase, "near");
  assert.equal(game.actionFor(null, ...DOOR).kind, "shelter", "next to the van E gets in, whatever one looks at");
  enter(game);
  assert.deepEqual(events.slice(-2), [["sheltered"], ["question", game.stormQuestion]]);
  assert.equal(game.step, game.stormQuestion);
  assert.equal(game.actionFor(VAN_HIT, ...DOOR).kind, "none");
  const { answer, options } = game.step;
  assert.equal(game.answer((answer + 1) % options.length).correct, false);
  game.closeQuestion();
  const [event] = game.results[1].events;
  assert.deepEqual([game.results[1].points, event.kind], [100 - PENALTY.wrong_answer, "wrong_answer"]);
  assert.equal(failureContext(game, 1, event).explanation, game.stormQuestion.explanation);
  assert.ok(events.some(([name]) => name === "stormPassed"));
  assert.ok(events.some(([name, text]) => name === "say" && text === STORM.over_text));
  assert.deepEqual([game.started, game.stepIndex, game.caseIndex, game.wet], [true, 0, 1, true]);
  assert.equal(game.actionFor(VAN_HIT, ...DOOR).kind, "inspect", "after the storm the van is just a van");
});

test("the question comes from the seed's own stream, the same as in Python", () => {
  for (const { count, seed, index } of read("../parity/seeds.json").select_storm_question) assert.equal(selectStormQuestion(count, seed), index, `${count} ${seed}`);
  for (const seed of [1, 2, 3, 42]) assert.equal(play(["C01", "C02"], { seed }).game.stormQuestion, STORM.questions[selectStormQuestion(3, seed)].step);
  assert.throws(() => selectStormQuestion(0, 1), /no questions/);
});

test("without the storm nothing knows about it", () => {
  for (const weather of [null, ...POOL.weather.filter((w) => !w.storm)]) {
    const { game } = play(["C01", "C02"], { weather });
    assert.deepEqual([game.shelter, game.stormPhase, game.stormQuestion, game.stormActive, game.stormGoal], [null, null, null, false, null]);
    assert.ok(!("storm" in taskPanelModel(game)));
    finish(game);
    assert.equal(game.started, true);
  }
});

test("task panel and Guide me point at the van and at nothing else", () => {
  const { game } = play(["C01", "C02", "C03"]);
  assert.deepEqual(taskPanelModel(game).storm, { phase: "distant", goal: null });
  finish(game);
  const model = taskPanelModel(game, { x: 0, z: 0 });
  assert.equal(model.current, null);
  assert.deepEqual(model.route.map((r) => r.status), ["done", "todo", "todo", "todo"]);
  assert.ok(guideLabels(game).every((l) => l.state !== "current"));
  assert.deepEqual({ ...model.storm.goal, path: null }, { x: VAN.approach.x, z: VAN.approach.z, label: VAN.label, text: STORM.go_text, path: null, guide: { state: "current", text: "!" } });
  enter(game);
  assert.deepEqual(taskPanelModel(game).storm, { phase: "sheltered", goal: null });
  game.answer(0);
  game.closeQuestion();
  const { weather, storm } = taskPanelModel(game);
  assert.deepEqual([weather.label, weather.advice, storm], [STORM.passed_label, STORM.passed_advice, { phase: "passed", goal: null }]);
  assert.ok(weather.advice.startsWith(weather.short) && weather.short.length < 70);
});

// ---- places -------------------------------------------------------------------------------------------------------
const rect = (object) => new THREE.Box3().setFromObject(object);
const gap = (a, b) => Math.hypot(Math.max(a.min.x - b.max.x, 0, b.min.x - a.max.x), Math.max(a.min.z - b.max.z, 0, b.min.z - a.max.z));
const toPoint = (box, { x, z }) => gap(box, { min: { x, z }, max: { x, z } });

test("the van stands beside the gate, outside every zone of every case, clear of approaches, equipment and the way", () => {
  const { min, max } = VAN.box;
  assert.ok(Math.max(-min.x, max.x, -min.z, max.z) < POOL.layout.area_m / 2, "inside the fence");
  assert.ok(max.x < -2, "beside the gate, not in it");
  assert.ok(max.y <= POOL.layout.max_structure_height_m);
  for (const kase of POOL.cases) {
    for (const slot of POOL.layout.slots) {
      const station = buildStation(kase, slot);
      station.group.updateMatrixWorld(true);
      for (const part of station.live) {
        const { dv_m } = POOL.voltages[part.voltage];
        // someone at the van's wall stays outside the vicinity zone
        assert.ok(gap(rect(part.mesh), VAN.box) > dv_m + 2 * BODY_RADIUS_M - 0.2, `${kase.id} ${part.label}`);
      }
      for (const solid of station.obstacles) assert.ok(gap(rect(solid), VAN.box) > 1, `${kase.id} leaves a way past the van`);
    }
  }
});

/** Distance from the point to the segment a-b. */
function toSegment(p, a, b) {
  const [dx, dz] = [b.x - a.x, b.z - a.z];
  const t = Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.z - a.z) * dz) / (dx * dx + dz * dz || 1)));
  return Math.hypot(p.x - a.x - t * dx, p.z - a.z - t * dz);
}

test("the way to the van from every station ends at its door, within reach, and keeps out of every zone and obstacle", () => {
  for (const seed of [1, 3, 28, 30]) {
    for (const freeOrder of [false, true]) {
      const { game, routeStations } = setUp(POOL, seed, null, WEATHER, freeOrder);
      game.stormPhase = "near";
      for (let last = 0; last < game.cases.length; last++) {
        game.caseIndex = last + 1;
        game.played = [last];
        const { path } = game.stormGoal;
        assert.deepEqual([path[0], path.at(-1)], [{ x: game.stations[last].approach.x, z: game.stations[last].approach.z }, { ...VAN.approach }]);
        for (let i = 1; i < path.length; i++) {
          for (let t = 0; t <= 1; t += 0.05) {
            const p = { x: path[i - 1].x + t * (path[i].x - path[i - 1].x), z: path[i - 1].z + t * (path[i].z - path[i - 1].z) };
            assert.equal(game.verdictAt(p.x, p.z), "ok", `seed ${seed}, from station ${last}: ${JSON.stringify(p)}`);
            for (const s of routeStations) for (const o of s.obstacles) assert.ok(toPoint(rect(o), p) > BODY_RADIUS_M, `seed ${seed}: ${JSON.stringify(p)}`);
            if (p.x !== VAN.approach.x) assert.ok(toPoint(VAN.box, p) > BODY_RADIUS_M);
          }
        }
        assert.ok(path.length <= 5, "the shorter way round");
      }
    }
  }
  assert.ok(toPoint(VAN.box, VAN.approach) < VAN.reach_m - 0.3, "E works from the end of the line");
  assert.ok(toPoint(VAN.box, VAN.approach) > BODY_RADIUS_M);
  const { game } = setUp(POOL, 1, null);
  const ring = [game.start, ...game.stations.filter((_, i) => i !== game.emergencyIndex).map((s) => s.approach), game.start];
  for (const p of [VAN.box.min, VAN.box.max, { x: VAN.box.min.x, z: VAN.box.max.z }, { x: VAN.box.max.x, z: VAN.box.min.z }]) {
    for (let i = 1; i < ring.length; i++) assert.ok(toSegment(p, ring[i - 1], ring[i]) > 1, "the walkway stays free");
  }
  for (const s of game.stations) assert.ok(toPoint(VAN.box, s.approach) > 2);
});

test("the canopy in the pool is the kiosk's canopy in the scene", () => {
  for (const emergency of POOL.emergencies) {
    const station = buildStation(emergency, POOL.layout.emergency_slot);
    station.group.updateMatrixWorld(true);
    const roofs = [];
    station.group.traverse((o) => { if (o.isMesh && rect(o).min.y > 2.3 && rect(o).max.x - rect(o).min.x > 1) roofs.push(rect(o)); });
    assert.equal(roofs.length, 1, emergency.id);
    for (const side of ["min", "max"]) for (const axis of ["x", "z"]) assert.ok(Math.abs(roofs[0][side][axis] - CANOPY[side][axis]) < 1e-6, `${emergency.id} ${side}.${axis}`);
  }
});

// ---- lightning and thunder ---------------------------------------------------------------------------------------
/** Run the schedule in frames of `dt`: the starts of the flashes, the thunders and the light per frame. */
function run(phases, { dt = 1 / 60, reduced = false, busy = () => false } = {}) {
  const schedule = new StormLight(STORM.light);
  const [flashes, thunders, levels] = [[], [], []];
  let time = 0;
  let before = 0;
  for (const [phase, seconds] of phases) {
    for (let i = 0; i < seconds / dt; i++) {
      time += dt;
      const { light, thunder } = schedule.tick(dt, phase, { reduced, busy: busy(time) });
      if (light > 0 && before === 0) flashes.push(time);
      if (thunder !== null) thunders.push([time, thunder]);
      levels.push(light);
      before = light;
    }
  }
  return { flashes, thunders, levels };
}

test("the storm comes nearer, then moves away: first thunder at once, long pauses, never overhead", () => {
  const { flashes, thunders } = run([["near", 120], ["sheltered", 80], ["passed", 60]]);
  assert.ok(thunders[0][0] < 0.1, "the thunder that starts it all");
  assert.ok(flashes.every((t, i) => i === 0 || t - flashes[i - 1] >= 10), "flashes at least 10 s apart");
  assert.ok(flashes.at(-1) < 200 && thunders.at(-1)[0] < 200, "silence after the storm");
  assert.equal(thunders.length, flashes.length + 1);
  const delays = [STORM.light.first_delay_s, ...Array.from({ length: 6 }, (_, n) => stroke(STORM.light, "near", n)).map((s) => s.thunder_s - s.flash_s)];
  assert.ok(delays[1] > 10 && delays.every((d, i) => i === 0 || d <= delays[i - 1]) && Math.min(...delays) >= 6, "danger is very high below 10 s, but nothing strikes here");
  assert.ok(thunders.every(([, loud]) => loud > 0 && loud <= 1));
  assert.ok(thunders[1][1] < thunders[3][1]);
});

test("getting into the van at any moment: flashes stay 10 s apart and no thunder is lost; half an hour later all is quiet", () => {
  for (let at = 0.5; at < 70; at += 0.7) {
    const { flashes, thunders } = run([["near", at], ["sheltered", 80]], { dt: 0.05 });
    assert.ok(flashes.every((t, i) => i === 0 || t - flashes[i - 1] >= 9.9), `van after ${at} s: ${flashes}`);
    assert.equal(thunders.length, flashes.length + 1, `van after ${at} s`);
    assert.deepEqual(run([["near", at], ["passed", 80]], { dt: 0.05 }).flashes.filter((t) => t > at + 0.1), []);
  }
});

test("one soft pulse per flash; with Reduce flashing one slow fade in the whole storm, the thunder stays", () => {
  const steps = Array.from({ length: 200 }, (_, i) => pulseLevel(i / 100));
  assert.ok(Math.max(...steps) > 0.99 && Math.max(...steps) <= 1);
  assert.equal(steps.filter((v, i) => i > 0 && i < 199 && v > steps[i - 1] && v >= steps[i + 1]).length, 1, "one peak");
  assert.ok(steps.every((v, i) => i === 0 || Math.abs(v - steps[i - 1]) < 0.05), "no jump");
  const phases = [["near", 120], ["sheltered", 80]];
  const reduced = run(phases, { reduced: true });
  assert.equal(reduced.flashes.length, 1);
  assert.equal(reduced.thunders.length, run(phases).thunders.length);
  assert.ok(reduced.levels.every((v, i) => i === 0 || Math.abs(v - reduced.levels[i - 1]) < 0.02));
});

test("another flash of the game holds the lightning, until a second after it", () => {
  for (const from of [4, 5.05, 5.3, 6, 6.7]) {
    const busy = (t) => t >= from && t < from + 3.2;
    const { levels, flashes } = run([["near", 30]], { busy });
    const held = levels.slice(Math.ceil((from + 0.02) * 60), Math.floor((from + 4.15) * 60));
    assert.ok(held.every((v) => v === held[0]), `from ${from} s: no change while busy`);
    assert.equal(flashes.length, 2 - (flashes[1] === undefined), "nothing is lost or doubled");
  }
});

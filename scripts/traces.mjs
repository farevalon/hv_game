// Trace parity fixtures: tests/parity/traces/<scenario>.json, recorded from the JS twin (web/js/game.js).
//
// Each trace is one scripted run for a seed, of release v2.0 or (full-pool-*, casualty: T-298) of the full pool, so
// every case and emergency is replayed in C#: the run is drawn with random.js, the stations are built by
// stations.js at the layout slots main.js uses (assets.js gives plain materials in Node, so no canvas or network), and
// a scripted player feeds the Game the calls main.js makes (a frame = update(dt, x, z) + checkEquip(), E =
// interactWith (a live part aimed at carries `live`, its index in the station's list), X = useHeldTool, I = toggleItem, 1-9 = selectSlot, Q = nextTool, hold(null) = an empty hand (not a key: main.js never empties the hand while tools are carried; the trace sets it to cover Q's slot-1 branch), the wheel = cycleTool, the
// question and summary dialogs = answer/closeQuestion/nextCase, C = climbDown). The trace holds the station data as
// the Game sees it (approach, live boxes, targets with box/facing, ladder stands), the inputs, and per input the
// outputs: the event stream with its arguments, the return value and the state (points, lives, clocks, hand, ...).
// The C# rules replay every trace (rules/HvGame.Rules.Tests/TraceParityTests.cs) and must give the same outputs.
//
// Positions are chosen at least EPS m inside every boundary the rules compare against (zones, reach windows, the
// station radius, a target's front plane), as Math.hypot and C#'s Math.Sqrt can differ by one ulp.
//
// Usage:
//   node scripts/traces.mjs            # (re)write the traces (exports the pool with uv if web/data/cases.json is missing)
//   node scripts/traces.mjs --check    # fail if a trace is missing, stale or extra (also a pytest test)
//   node scripts/traces.mjs --pool <cases.json> [--dir <parity folder>] [--check]
//
// It also writes tests/parity/viewmodels.json (T-191): thermal.js's C06 grid, palette, joint readings and deltaClass
// at the pool's band edges, the C12 viewfinder (T-352: temperatures, label layout and texts), runLabel, and SCADA/task-panel snapshots of plain runs over every emergency of the pool.
// And tests/parity/stations.json (T-297): the obstacle boxes and the humming mesh of every station at every slot.
// And tests/parity/signs.json (T-374): the warning signs of scene.js's site (tank, fence, gate) as they stand in the world.
// Every trace carries snapshots of taskPanelModel, guideLabels/guideProgress and scadaModel at its checkpoints.
//
// The generator is deterministic: no clock, no Math.random; the same pool and code give byte-identical files.
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import { register } from "node:module";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
export const PARITY_DIR = path.join(ROOT, "tests", "parity");
const RELEASE = "v2.0";
const EPS = 1e-6; // minimum distance of a scripted position from any boundary (one-ulp differences stay harmless)
const FRAME_DT = 0.25; // seconds per scripted frame (binary fraction: clocks stay exact on both sides)
const WAIT_DT = 20; // seconds per frame while waiting for a clock to run out

// ---- loading the web modules in Node (as tests/js/game.test.mjs does) -------------------------------------------------
const THREE_URL = pathToFileURL(path.join(ROOT, "web", "vendor", "three", "three.module.js")).href;
register(`data:text/javascript,${encodeURIComponent(
  `export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(THREE_URL)}, shortCircuit: true } : n(s, c); }`,
)}`);
const ctx = new Proxy({}, { get: (t, k) => (k === "measureText" ? () => ({ width: 10 }) : () => {}), set: () => true });
globalThis.document ??= { createElement: () => ({ getContext: () => ctx, width: 0, height: 0, style: {} }), addEventListener: () => {} };
globalThis.window ??= { addEventListener: () => {} };
const web = (name) => import(pathToFileURL(path.join(ROOT, "web", "js", name)).href);
const THREE = await import(THREE_URL);
const { buildStation, gameFire, gameTargets } = await web("stations.js");
const { buildBackground } = await web("scene.js");
const { Game, DEATH_SECONDS, STATION_RADIUS, TOUCH_REACH_M, PUSH_REACH_M, CONTACT_M, SHELTER_TARGET } = await web("game.js");
const { BODY_RADIUS_M, REACH_HEIGHT_M } = await web("zones.js");
const { selectRun, runWeather, selectStormQuestion } = await web("random.js");
const { StormLight } = await web("storm.js");
const { taskPanelModel, guideLabels, guideProgress, runLabel } = await web("taskpanel.js");
const { scadaModel } = await web("scada.js");
const { THERMOGRAM, hotSpot, temperatureAt, ironColour, jointReading, deltaClass, viewfinderTemperature, viewfinderLabels, drawViewfinder, viewfinderViewFor, viewfinderSpotRadius, VIEWFINDER_ASPECT, VIEWFINDER_CROP } =
  await web("thermal.js");

/** main.js's APPROACH_M (not exported: main.js runs the game on import), read from its source so both stay in step. */
function approachM() {
  const match = fs.readFileSync(path.join(ROOT, "web", "js", "main.js"), "utf8").match(/const APPROACH_M = ([\d.]+);/);
  if (!match) throw new Error("APPROACH_M not found in web/js/main.js");
  return Number(match[1]);
}
const APPROACH_M = approachM();

function boxOf(object) {
  const b = new THREE.Box3().setFromObject(object);
  return { min: { x: b.min.x, y: b.min.y, z: b.min.z }, max: { x: b.max.x, y: b.max.y, z: b.max.z } };
}

// ---- the run, set up as main.js does ----------------------------------------------------------------------------------
/** Build the Game of `seed` (release v2.0 by default, null = the full pool) with main.js's stations, background and
 * approaches, and with a `weather` of the pool (T-433) or in free order (T-438); main.js plays without both. */
export function setUp(pool, seed, release = RELEASE, weather = null, freeOrder = false) {
  const { cases, emergency } = selectRun(pool, seed, release);
  const layout = pool.layout;
  const background = buildBackground(new THREE.Scene(), layout);
  const stations = cases.map((kase, i) => buildStation(kase, layout.slots[i]));
  const approachOf = (s, slot) => ({ x: slot.x + s.front.x * APPROACH_M, z: slot.z + s.front.z * APPROACH_M });
  const approaches = stations.map((s, i) => approachOf(s, layout.slots[i]));
  const kiosk = emergency ? buildStation(emergency, layout.emergency_slot) : null;
  const toGameStation = (s, approach) => ({
    live: s.live.map((p) => ({ label: p.label, voltage: p.voltage, box: boxOf(p.mesh), deenergisable: p.deenergisable, victim: p.victim, target: p.target, coveredBy: p.coveredBy })),
    targets: gameTargets(s),
    approach,
    stands: Object.fromEntries(Object.entries(s.climb ?? {}).map(([name, c]) => {
      const v = c.stand.getWorldPosition(new THREE.Vector3());
      return [name, { x: v.x, z: v.z }];
    })),
    fire: gameFire(s),
  });
  const game = new Game({
    pool,
    cases,
    seed,
    start: layout.start,
    background: background.live.map((p) => ({ label: p.label, voltage: p.voltage, box: boxOf(p.mesh) })),
    stations: stations.map((s, i) => toGameStation(s, approaches[i])),
    emergency,
    emergencyStation: kiosk && toGameStation(kiosk, approachOf(kiosk, layout.emergency_slot)),
    weather,
    freeOrder,
  });
  const routeStations = [...stations];
  const slots = cases.map((_, i) => i);
  if (kiosk) {
    routeStations.splice(game.emergencyIndex, 0, kiosk);
    slots.splice(game.emergencyIndex, 0, "emergency");
  }
  return { game, cases, emergency, routeStations, slots };
}

// ---- serialising outputs (the C# trace serializer gives the same shapes) -------------------------------------------
const isCase = (v) => v && typeof v === "object" && Array.isArray(v.steps) && typeof v.id === "string";
const isStep = (v) => v && typeof v === "object" && typeof v.type === "string" && typeof v.id === "string" && !Array.isArray(v.steps);

/** An event argument or return value as plain JSON: a case is {case: id} (game.js passes a copy of the emergency with
 * `emergency: true`, so only the id is compared), a step {step: id}, an action {kind, prompt}. */
function ser(v) {
  if (v === undefined) return null;
  if (v === null || typeof v !== "object") return v;
  if (isCase(v)) return { case: v.id };
  if (isStep(v)) return { step: v.id };
  if (Array.isArray(v)) return v.map(ser);
  if (typeof v.kind === "string" && typeof v.prompt === "string") return { kind: v.kind, prompt: v.prompt };
  return Object.fromEntries(Object.entries(v).filter(([, x]) => x !== undefined).map(([k, x]) => [k, ser(x)]));
}

function updateResult({ nearest, verdict }) {
  return {
    nearest: nearest && { label: nearest.label, distance: nearest.distance, zone: nearest.zone, victim: Boolean(nearest.victim) },
    verdict,
  };
}

function state(game) {
  return {
    caseIndex: game.caseIndex,
    stepIndex: game.stepIndex,
    lives: game.lives,
    score: game.score,
    points: game.results.map((r) => r.points),
    completed: game.results.map((r) => r.completed),
    penalties: game.results.map((r) => r.events.length),
    held: game.held,
    equipped: [...game.equipped],
    elevation: game.elevation,
    routeTime: game.routeTime,
    emergencyTime: game.emergencyTime,
    deathTime: game.deathTime,
    arrived: game.arrived,
    paused: game.paused,
    finished: game.finished,
    gameOver: game.gameOver,
    timeUp: game.timeUp,
    outages: game.outages,
    ...(game.weather ? { weatherStopped: game.weatherStopped } : {}),
    ...(game.freeOrder ? { started: game.started } : {}),
    ...(game.stormPhase ? { storm: game.stormPhase } : {}),
  };
}

/** The view models of taskpanel.js (with Guide me) and scada.js for the player at `at`, as plain JSON. */
function views(game, at) {
  const labels = guideLabels(game);
  return JSON.parse(JSON.stringify({
    at,
    taskPanel: taskPanelModel(game, at, { guide: true }),
    guide: labels,
    guideProgress: guideProgress(labels),
    scada: scadaModel(game),
  }));
}

// ---- the recorder -----------------------------------------------------------------------------------------------
class Recorder {
  constructor(pool, seed, scenario, about, withViews, release = RELEASE, weather = null, freeOrder = false) {
    Object.assign(this, setUp(pool, seed, release, weather, freeOrder));
    this.release = release;
    this.pool = pool;
    this.seed = seed;
    this.scenario = scenario;
    this.about = about;
    this.views = withViews; // state keys whose change records view-model snapshots, or null for none
    this.ops = [];
    this.pos = { ...this.game.start };
    this.current = null; // the op being recorded
    const game = this.game;
    const emit = game.emit.bind(game);
    game.emit = (event, ...args) => {
      this.current?.events.push([event, ...args.map(ser)]);
      emit(event, ...args);
    };
    // main.js's scene handlers that change what the Game sees: a raised ladder and step effects can move targets,
    // which main.js re-reads after each effect. A change is recorded with the effect, for the C# replay.
    game.on("climb", ({ x, z, station, target }) => {
      this.routeStations[station]?.climb?.[target]?.raise();
      this.pos = { x, z };
    });
    game.on("effect", (index, targetName) => {
      this.routeStations[index].effects[targetName]?.();
      const targets = gameTargets(this.routeStations[index]);
      if (JSON.stringify(targets) !== JSON.stringify(game.stations[index].targets)) {
        Object.assign(game.stations[index].targets, targets);
        this.current.retarget.push({ event: this.current.events.length - 1, station: index, targets });
      }
    });
    game.on("respawn", (x, z) => (this.pos = { x, z }));
  }

  /** Run one input, recording its events, return value and the state after it. */
  op(input, run) {
    this.current = { ...input, events: [], retarget: [] };
    const result = run();
    const op = this.current;
    this.current = null;
    if (!op.retarget.length) delete op.retarget;
    op.result = result === undefined ? null : result;
    op.state = state(this.game);
    // View-model snapshots (T-191) at checkpoints: the first input, and every input that changes one of the
    // scenario's checkpoint keys (see VIEW_SCENARIOS).
    const before = this.ops.at(-1)?.state;
    if (this.views && (!before || this.views.some((k) => before[k] !== op.state[k]))) {
      const at = "x" in input ? { x: input.x, z: input.z } : { ...this.pos };
      op.views = views(this.game, at);
    }
    this.ops.push(op);
    return result;
  }

  hit(target, station = this.game.caseIndex) {
    return { station, target, label: target ?? "equipment", info: "" };
  }

  /** A live part of a station (route index) as main.js resolves it: `live` is its index in the station's list. */
  liveHit(station, live) {
    const part = this.game.stations[station].live[live];
    return { station, target: part.target ?? null, live, label: part.label, info: "" };
  }

  // Inputs, as main.js calls them. `bumped`: an obstacle stopped the movement this frame (controls.bumped).
  frame(x = this.pos.x, z = this.pos.z, dt = FRAME_DT, aim = undefined, bumped = false) {
    this.checkMargins(x, z);
    this.pos = { x, z };
    const input = { op: "frame", dt, x, z };
    if (aim !== undefined) input.aim = aim;
    if (bumped) input.bumped = true;
    return this.op(input, () => {
      const out = { update: updateResult(this.game.update(dt, x, z, bumped)) };
      this.game.checkEquip();
      out.hint = this.game.hint(x, z);
      if (aim !== undefined) {
        out.e = ser(this.game.actionFor(aim, x, z));
        out.x = ser(this.game.useAction(aim, x, z));
      }
      return out;
    });
  }

  e(hit, x = this.pos.x, z = this.pos.z) {
    return this.op({ op: "e", hit, x, z }, () => ser(this.game.interactWith(hit, x, z)));
  }

  x(hit, x = this.pos.x, z = this.pos.z) {
    return this.op({ op: "x", hit, x, z }, () => ser(this.game.useHeldTool(hit, x, z)));
  }

  c() {
    return this.op({ op: "c", x: this.pos.x, z: this.pos.z }, () => this.game.climbDown(this.pos.x, this.pos.z));
  }

  toggle(id) {
    return this.op({ op: "toggle", id }, () => this.game.toggleItem(id));
  }

  slot(n) {
    return this.op({ op: "slot", n }, () => this.game.selectSlot(n));
  }

  q() {
    return this.op({ op: "q" }, () => this.game.nextTool());
  }

  emptyHand() {
    return this.op({ op: "hold", id: null }, () => this.game.hold(null));
  }

  wheel(direction) {
    return this.op({ op: "wheel", direction }, () => this.game.cycleTool(direction));
  }

  answer(index) {
    return this.op({ op: "answer", index }, () => ser(this.game.answer(index)));
  }

  close() {
    return this.op({ op: "close" }, () => this.game.closeQuestion());
  }

  next() {
    return this.op({ op: "next" }, () => this.game.nextCase());
  }

  // ---- positions -------------------------------------------------------------------------------------------------
  /** Throw unless (x, z) is at least EPS from every boundary the rules compare a distance with. */
  checkMargins(x, z) {
    const problem = this.marginProblem(x, z);
    if (problem) throw new Error(`${this.scenario}: (${x}, ${z}) is within ${EPS} m of ${problem}`);
  }

  marginProblem(x, z) {
    const game = this.game;
    const near = (a, b) => Math.abs(a - b) <= EPS;
    const fire = game.nearestFire(x, z);
    if (fire && (near(fire.distance, this.pool.fire.heat_m) || near(fire.distance, this.pool.fire.burn_m))) return `a fire distance of station ${fire.index}`;
    const parts = [...game.background, ...game.stations.flatMap((s) => s.live)];
    for (const part of parts) {
      const level = this.pool.voltages[part.voltage];
      const { box } = part;
      const dx = Math.max(box.min.x - x, 0, x - box.max.x);
      const dz = Math.max(box.min.z - z, 0, z - box.max.z);
      const h = Math.hypot(dx, dz);
      if (h !== 0 && near(h, BODY_RADIUS_M)) return `the body radius of ${part.label}`;
      const d = game.distanceTo(x, z, part);
      const dy = Math.max(box.min.y - (game.elevation + REACH_HEIGHT_M), 0, game.elevation - box.max.y);
      for (const [name, b] of [["dl_m", level.dl_m], ["dv_m", level.dv_m], ["the nearest range", 6], ["the touch reach", TOUCH_REACH_M], ["the push reach", PUSH_REACH_M], ["the contact distance", CONTACT_M]]) {
        if (near(d, b) && !(d === 0 && b === 0 && h < BODY_RADIUS_M && dy === 0)) return `${name} of ${part.label}`;
      }
    }
    if (game.shelter) {
      if (near(game.targetDistance(game.shelter, x, z), game.shelter.reach_m)) return "the shelter's reach";
      const { min, max } = this.pool.layout.canopy;
      if (near(x, min.x) || near(x, max.x) || near(z, min.z) || near(z, max.z)) return "the canopy's edge";
    }
    const reach = game.freeOrder || game.stormPhase === "near" ? game.stations : [game.station, game.stations[game.caseIndex + 1]]; // free order: E starts any of them
    for (const station of reach.filter(Boolean)) {
      if (near(Math.hypot(x - station.approach.x, z - station.approach.z), STATION_RADIUS)) return "the station radius";
    }
    const station = game.station;
    if (station) {
      const bounds = new Set((game.kase?.steps ?? []).flatMap((s) => [s.min_m, s.max_m]).filter((b) => b !== undefined));
      for (const [name, goal] of Object.entries(station.targets)) {
        const d = game.targetDistance(goal, x, z);
        for (const b of bounds) if (near(d, b)) return `a reach bound (${b} m) of target ${name}`;
        if (goal.facing && near((x - goal.x) * goal.facing.x + (z - goal.z) * goal.facing.z, 0)) return `the front plane of ${name}`;
      }
    }
    return null;
  }

  /**
   * A position for working on `name` at distance `want` (in (lo, hi), default the middle of the step's window) from
   * the target: on the ground, at the station, on the target's front side, outside every live working zone (and in a
   * vicinity zone only if `vicinity`), and clear of every boundary. Candidates go round the target starting from the
   * side facing the approach; the first that fits wins.
   */
  spot(name, { lo, hi, want = (lo + hi) / 2, vicinity = true, front = true } = {}) {
    const game = this.game;
    const goal = game.station.targets[name];
    const a = game.station.approach;
    const base = Math.atan2(a.z - goal.z, a.x - goal.x);
    const wants = [want, ...[0.25, 0.5, 0.75].flatMap((f) => [lo + (want - lo) * f, want + (hi - want) * f])];
    let fallback = null;
    for (const w of wants) {
      for (let k = 0; k <= 180; k += 2) {
        for (const sign of k === 0 || k === 180 ? [1] : [1, -1]) {
          const angle = base + (sign * k * Math.PI) / 180;
          const p = this.along(goal, angle, w);
          if (!p) continue;
          const d = game.targetDistance(goal, p.x, p.z);
          if (!(d > lo + EPS && d < hi - EPS)) continue;
          if (front && !game.facesTarget(goal, p.x, p.z)) continue;
          if (!game.atStation(p.x, p.z) || this.marginProblem(p.x, p.z)) continue;
          const verdict = game.verdictAt(p.x, p.z);
          if (verdict === "ok") return p;
          if (verdict === "warning" && vicinity) fallback ??= p;
        }
      }
      if (fallback) return fallback;
    }
    throw new Error(`${this.scenario}: no position at ${lo}..${hi} m from ${name}`);
  }

  /** The point at target distance `d` from `goal` along `angle` (bisection: the distance grows along the ray). */
  along(goal, angle, d) {
    const at = (r) => ({ x: goal.x + r * Math.cos(angle), z: goal.z + r * Math.sin(angle) });
    let lo = 0;
    let hi = d + 5;
    if (this.game.targetDistance(goal, at(hi).x, at(hi).z) < d) return null;
    for (let i = 0; i < 60; i++) {
      const mid = (lo + hi) / 2;
      const p = at(mid);
      if (this.game.targetDistance(goal, p.x, p.z) < d) lo = mid;
      else hi = mid;
    }
    const p = at(hi);
    return { x: Math.round(p.x * 1e4) / 1e4, z: Math.round(p.z * 1e4) / 1e4 };
  }

  /** The approach of the current station, checked against the margins. */
  approach() {
    const a = this.game.station.approach;
    return { x: a.x, z: a.z };
  }

  /** A position in a live working zone (of the current station if possible, else the background), the nearest to
   * the player first. */
  deadlySpot() {
    const game = this.game;
    const parts = [...game.liveParts()].sort((p, q) => (q.stationIndex === game.caseIndex) - (p.stationIndex === game.caseIndex));
    for (const part of parts) {
      const { min, max } = part.box;
      const cx = (min.x + max.x) / 2;
      const cz = (min.z + max.z) / 2;
      for (let r = 0; r <= 1.5; r += 0.05) {
        for (let k = 0; k < 360; k += 15) {
          const x = Math.round((cx + r * Math.cos((k * Math.PI) / 180)) * 1e4) / 1e4;
          const z = Math.round((cz + r * Math.sin((k * Math.PI) / 180)) * 1e4) / 1e4;
          if (game.verdictAt(x, z) === "violation_live_zone" && !this.marginProblem(x, z)) return { x, z };
        }
      }
    }
    throw new Error(`${this.scenario}: no live working zone within reach`);
  }

  // ---- playing a case --------------------------------------------------------------------------------------------
  /** Take the items a step needs (I), as a player does before the step. */
  take(ids) {
    for (const id of ids) if (!this.game.equipped.has(id)) this.toggle(id);
  }

  /** Hold `tool` (1-9). */
  holdTool(tool) {
    if (this.game.held !== tool) this.slot(this.game.toolSlots.indexOf(tool) + 1);
  }

  /** Play the current step right (with the typical mistakes first if `mistakes`). */
  playStep(mistakes = false) {
    const game = this.game;
    const step = game.step;
    if (step.type === "choose") {
      if (game.elevation === 0) this.frame(...xz(this.approachOrHere()));
      this.e(null);
      const wrong = (step.answer + 1) % step.options.length;
      this.answer(mistakes ? wrong : step.answer);
      this.close();
    } else if (step.type === "equip") {
      if (mistakes) {
        const distractor = this.pool.items.find((i) => i.unsafe && i.kind === "ppe" && !game.equipped.has(i.id));
        if (distractor) {
          this.toggle(distractor.id);
          this.take(step.items);
          this.frame(); // blocked: the distractor is worn
          this.toggle(distractor.id);
        }
      }
      this.take(step.items);
      this.frame();
    } else if (step.type === "interact" || step.type === "use") {
      this.actStep(step, mistakes);
    }
  }

  approachOrHere() {
    return this.game.atStation(this.pos.x, this.pos.z) ? this.pos : this.approach();
  }

  actStep(step, mistakes) {
    const game = this.game;
    const act = step.type === "use" ? (h, x, z) => this.x(h, x, z) : (h, x, z) => this.e(h, x, z);
    const hit = this.hit(step.target);
    const onLadder = game.elevation > 0;
    if (onLadder) {
      // On a ladder the player stays at the stand: the climb-down step (or the step up there) acts from here.
      this.take([...(step.requires ?? [])]);
      this.frame(this.pos.x, this.pos.z, FRAME_DT, hit);
      // With mistakes the climb-down step is done with C (climbDown) instead of E.
      if (mistakes && step.type === "interact" && step.climb_to_m === 0) this.c();
      else act(hit, this.pos.x, this.pos.z);
      return;
    }
    if (mistakes) this.mistakesFor(step, hit, act);
    this.take([...(step.requires ?? []), ...(step.tool ? [step.tool] : [])]);
    if (step.tool) this.holdTool(step.tool);
    // With mistakes, a step with a distance window (C06, C11, E04) is done from its far end: the pool's max_m holds.
    const window = mistakes && step.min_m > 0
      ? { lo: step.max_m - 0.02, hi: step.max_m, want: step.max_m - 0.01 }
      : { lo: step.min_m, hi: step.max_m };
    const p = this.spot(step.target, window);
    this.frame(p.x, p.z, FRAME_DT, hit);
    act(hit, p.x, p.z);
  }

  /** Typical mistakes before doing a step right: a later step first (twice), too far, too close, an item missing,
   * the wrong tool. Each is skipped where the case gives no chance for it. */
  mistakesFor(step, hit, act) {
    const game = this.game;
    const later = game.kase.steps.slice(game.stepIndex + 1).find((s) => s.type === "interact" && s.target !== step.target && !(s.climb_to_m > 0));
    if (later && step.type === "interact") {
      const p = this.spot(later.target, { lo: later.min_m, hi: later.max_m });
      const laterHit = this.hit(later.target);
      this.frame(p.x, p.z, FRAME_DT, laterHit);
      this.e(laterHit, p.x, p.z); // near-miss: a warning only
      this.e(laterHit, p.x, p.z); // the repeat is charged
    }
    this.take([...(step.requires ?? []), ...(step.tool ? [step.tool] : [])]);
    if (step.tool) this.holdTool(step.tool);
    const far = this.trySpot(step.target, { lo: step.max_m, hi: step.max_m + 0.6, want: step.max_m + 0.05 });
    if (far) {
      this.frame(far.x, far.z, FRAME_DT, hit);
      act(hit, far.x, far.z);
    }
    if (step.min_m > 0.05) {
      const close = this.trySpot(step.target, { lo: 0, hi: step.min_m });
      if (close) {
        this.frame(close.x, close.z, FRAME_DT, hit);
        act(hit, close.x, close.z);
      }
    }
    const p = this.spot(step.target, { lo: step.min_m, hi: step.max_m });
    const needed = step.requires?.find((id) => id !== step.tool);
    if (needed) {
      this.toggle(needed); // put down: the step is tried without it
      this.frame(p.x, p.z, FRAME_DT, hit);
      act(hit, p.x, p.z);
      this.toggle(needed);
    }
    if (step.type === "use") {
      const wrong = this.pool.items.find((i) => i.kind === "tool" && i.unsafe && i.id !== step.tool);
      this.toggle(wrong.id);
      this.holdTool(wrong.id);
      this.frame(p.x, p.z, FRAME_DT, hit);
      this.x(hit, p.x, p.z); // the wrong (unsuitable) tool on the target
      this.toggle(wrong.id);
      this.holdTool(step.tool);
    }
  }

  trySpot(name, window) {
    try {
      return this.spot(name, window);
    } catch {
      return null;
    }
  }

  /** Free order: go to station `i` (route index) and press E at it; false if it does not become the current one. */
  startStation(i, hit = this.hit(null, i)) {
    const game = this.game;
    const { x, z } = game.stations[i].approach;
    this.frame(x, z, FRAME_DT, hit);
    this.e(hit, x, z);
    return game.started && game.caseIndex === i;
  }

  /** Free order: play the stations in the given order (route indices) and the emergency when it comes. */
  playInOrder(order, mistakes = false) {
    const game = this.game;
    for (const i of order) {
      if (!this.startStation(i)) throw new Error(`${this.scenario}: station ${i} did not start`);
      this.playCase(mistakes);
      if (!game.finished && game.kase.emergency) this.playCase(mistakes);
    }
  }

  /** Play the current case to its end and continue (nextCase); with `mistakes`, each step's mistakes first. */
  playCase(mistakes = false) {
    const game = this.game;
    const index = game.caseIndex;
    if (game.elevation === 0) this.frame(...xz(this.approach()));
    while (!game.finished && game.caseIndex === index && game.step) {
      const before = `${game.caseIndex}:${game.stepIndex}`;
      this.playStep(mistakes);
      if (`${game.caseIndex}:${game.stepIndex}` === before && !game.finished && !game.dying) {
        throw new Error(`${this.scenario}: step ${game.step.id} did not complete`);
      }
    }
    if (!game.finished) this.next();
    if (game.stormPhase === "near" && !this.ownStorm) this.waitOutStorm(mistakes);
  }

  /** E on the van's side from `d` m in front of its door (body centre). */
  shelterE(d) {
    const { box, approach } = this.game.shelter;
    const hit = { station: null, target: SHELTER_TARGET, label: this.game.shelter.label, info: this.game.shelter.info };
    this.frame(box.max.x + d, approach.z, FRAME_DT, hit);
    this.e(hit);
  }

  /** The thunderstorm: along the goal's path to the van and in, the question, out again. With `mistakes` first E at the next
   * station (three times), at the kiosk and under its canopy, at the van from too far, and a wrong answer. */
  waitOutStorm(mistakes = false) {
    const { game } = this;
    if (mistakes) {
      const { x, z } = game.stations[game.caseIndex].approach;
      const hit = this.hit(null);
      this.frame(x, z, FRAME_DT, hit);
      for (let i = 0; i < 3; i++) this.e(hit); // a warning, the charge, no second charge
      this.x(hit);
      const kiosk = game.stations[game.emergencyIndex].approach;
      this.frame(kiosk.x, kiosk.z, FRAME_DT, this.hit("scada", game.emergencyIndex));
      this.e(this.hit("scada", game.emergencyIndex));
      for (let i = 0; i < 4; i++) this.frame(4.7, 8.5, 0.75); // under the canopy for 3 s
      this.shelterE(2);
    }
    for (const p of game.stormGoal.path) this.frame(p.x, p.z, 0.5);
    this.shelterE(0.8);
    const { answer, options } = game.step;
    this.frame(); // in the van: nothing moves on
    this.answer(mistakes ? (answer + 1) % options.length : answer);
    this.close();
    this.frame(game.shelter.approach.x, game.shelter.approach.z);
  }

  /** Where the body stops when walking straight into the front of live part `live` of the current station: the
   * collider keeps it `gap` m (body surface) in front of the part, as controls.js does at the open LV panel. `index`:
   * the station's route index (default the current one). */
  frontOf(live, gap, index = this.game.caseIndex) {
    const { box } = this.game.stations[index].live[live];
    const front = this.routeStations[index].front;
    const c = { x: (box.min.x + box.max.x) / 2, z: (box.min.z + box.max.z) / 2 };
    const half = Math.abs(front.x) * (box.max.x - box.min.x) / 2 + Math.abs(front.z) * (box.max.z - box.min.z) / 2;
    const r = half + BODY_RADIUS_M + gap;
    return { x: Math.round((c.x + front.x * r) * 1e4) / 1e4, z: Math.round((c.z + front.z * r) * 1e4) / 1e4 };
  }

  /** A position at the current station whose distance (zone rule, body surface) to live part `live` of the current
   * station lies in (lo, hi), outside every live working zone and clear of every boundary; "ok" positions first. */
  nearLive(live, lo, hi) {
    const game = this.game;
    const part = game.station.live[live];
    const { min, max } = part.box;
    const cx = (min.x + max.x) / 2;
    const cz = (min.z + max.z) / 2;
    let fallback = null;
    for (let r = 0; r <= 3; r += 0.05) {
      for (let k = 0; k < 360; k += 15) {
        const x = Math.round((cx + r * Math.cos((k * Math.PI) / 180)) * 1e4) / 1e4;
        const z = Math.round((cz + r * Math.sin((k * Math.PI) / 180)) * 1e4) / 1e4;
        const d = game.distanceTo(x, z, part);
        if (!(d > lo + EPS && d < hi - EPS) || !game.atStation(x, z) || this.marginProblem(x, z)) continue;
        const verdict = game.verdictAt(x, z);
        if (verdict === "ok") return { x, z };
        if (verdict !== "violation_live_zone") fallback ??= { x, z };
      }
    }
    if (fallback) return fallback;
    throw new Error(`${this.scenario}: no position at ${lo}..${hi} m from live part ${live}`);
  }

  /** The point `d` m (body surface) in front of the middle of the current station's flames. */
  beforeFire(d) {
    const { box } = this.game.station.fire;
    const { front } = this.routeStations[this.game.caseIndex];
    const half = (Math.abs(front.x) * (box.max.x - box.min.x) + Math.abs(front.z) * (box.max.z - box.min.z)) / 2;
    const r = half + BODY_RADIUS_M + d;
    return { x: Math.round(((box.min.x + box.max.x) / 2 + front.x * r) * 1e4) / 1e4, z: Math.round(((box.min.z + box.max.z) / 2 + front.z * r) * 1e4) / 1e4 };
  }

  /** Walk into a live working zone, then wait out the electrocution sequence (frames until the respawn). */
  die() {
    const p = this.deadlySpot();
    this.frame(p.x, p.z);
    while (this.game.dying) this.frame(p.x, p.z, 0.5);
  }

  /** Frames of WAIT_DT at the current position until `done()`. */
  waitUntil(done) {
    for (let i = 0; i < 1000 && !done(); i++) this.frame(this.pos.x, this.pos.z, WAIT_DT);
    if (!done()) throw new Error(`${this.scenario}: waited too long`);
  }

  trace() {
    const game = this.game;
    return {
      about: `${this.about} Generated by scripts/traces.mjs from web/js/game.js and the pool; do not edit.`,
      scenario: this.scenario,
      seed: this.seed,
      release: this.release,
      ...(game.weather ? { weather: game.weather.id } : {}),
      ...(game.freeOrder ? { freeOrder: true } : {}),
      cases: this.cases.map((c) => c.id),
      emergency: this.emergency?.id ?? null,
      emergencyIndex: game.emergencyIndex,
      start: game.start,
      background: game.background.map(({ label, voltage, box }) => ({ label, voltage, box })),
      stations: this.initialStations,
      ops: this.ops,
      report: game.finished ? ser(game.report()) : null,
    };
  }
}

const xz = (p) => [p.x, p.z];

// ---- scenarios -------------------------------------------------------------------------------------------------------
/** Scenarios with view-model snapshots and the state keys whose change records one (the other scenarios repeat
 * these states; this keeps the fixtures small): every step of both emergencies at full marks, the tool in hand and
 * the clocks running out; each case, life and outage of the mistakes, deaths and emergency time-outs. */
const EVERY_STEP = ["caseIndex", "stepIndex", "lives", "paused", "finished", "outages"];
const EVERY_CASE = ["caseIndex", "lives", "finished", "outages"];
const VIEW_SCENARIOS = [
  [/^full-marks-seed-[12]$/, EVERY_STEP], [/^tool-switch$/, EVERY_STEP], [/^route-time-out$/, EVERY_STEP], [/^game-over$/, EVERY_STEP],
  [/^mistakes-seed-1$/, EVERY_CASE], [/^full-pool-full-marks-/, EVERY_STEP], [/^full-pool-mistakes-/, EVERY_CASE], [/^death-and-respawn$/, EVERY_CASE], [/^casualty$/, EVERY_STEP], [/^emergency-time-out-/, EVERY_CASE],
  [/^(weather|storm)-/, [...EVERY_CASE, "weatherStopped", "storm"]],
  [/^free-order-/, [...EVERY_CASE, "started"]],
];

/** Seeds whose v2.0 runs between them play every case and both emergencies: the first seed found for each. */
function coveringSeeds(pool) {
  const release = pool.releases[RELEASE];
  const runs = [];
  for (let seed = 1; seed < 1000 && runs.length < 2; seed++) {
    const { cases, emergency } = selectRun(pool, seed, RELEASE);
    const ids = new Set(cases.map((c) => c.id));
    if (!runs.length) runs.push({ seed, ids, emergency: emergency.id });
    else if (emergency.id !== runs[0].emergency && release.cases.every((id) => ids.has(id) || runs[0].ids.has(id))) runs.push({ seed, ids, emergency: emergency.id });
  }
  return runs.map((r) => r.seed);
}

/** Seeds whose full-pool runs (no release) between them play every case and emergency of the pool: greedily the
 * seed (1-999) that adds the most cases and emergencies not played yet, the smallest on a tie. */
function fullPoolSeeds(pool) {
  const want = new Set([...pool.cases, ...pool.emergencies].map((c) => c.id));
  const runs = Array.from({ length: 999 }, (_, i) => {
    const { cases, emergency } = selectRun(pool, i + 1, null);
    return { seed: i + 1, ids: [...cases.map((c) => c.id), emergency.id] };
  });
  const seeds = [];
  while (want.size) {
    let best = null;
    for (const run of runs) {
      const gain = run.ids.filter((id) => want.has(id)).length;
      if (gain && (!best || gain > best.gain)) best = { run, gain };
    }
    if (!best) throw new Error(`no full-pool seed plays ${[...want].join(", ")}`);
    seeds.push(best.run.seed);
    for (const id of best.run.ids) want.delete(id);
  }
  return seeds.sort((x, y) => x - y);
}

/** Full-pool seeds that between them play every case with a question, an advice line or a changed text of `weather`
 * (greedily, as fullPoolSeeds); one seed for a weather without any. */
function weatherSeeds(pool, weather) {
  const want = new Set([...weather.questions.flatMap((q) => q.cases), ...Object.keys(weather.cases)]);
  const seeds = [];
  while (want.size) {
    const gain = (seed) => selectRun(pool, seed, null).cases.filter((c) => want.has(c.id)).length;
    const best = Array.from({ length: 999 }, (_, i) => i + 1).reduce((a, b) => (gain(b) > gain(a) ? b : a));
    if (!gain(best)) throw new Error(`no full-pool seed plays ${[...want].join(", ")}`);
    seeds.push(best);
    for (const c of selectRun(pool, best, null).cases) want.delete(c.id);
  }
  return seeds.length ? seeds : [1];
}

function record(pool, seed, name, about, play, release = RELEASE, weather = null, freeOrder = false) {
  const rec = new Recorder(pool, seed, name, about, VIEW_SCENARIOS.find(([re]) => re.test(name))?.[1] ?? null, release, weather, freeOrder);
  rec.initialStations = rec.game.stations.map((s, i) => ({ case: rec.game.cases[i].id, slot: rec.slots[i], ...JSON.parse(JSON.stringify(s)) }));
  for (const s of rec.initialStations) for (const part of s.live) delete part.stationIndex;
  play(rec);
  return rec.trace();
}

/** A run in free order of `seed` in release v2.0, the stations played right in the given order of route indices (for the
 * Node test that plays every order): the finished Game. */
export function freeRun(pool, seed, order) {
  const rec = new Recorder(pool, seed, `free run ${order}`, "", null, RELEASE, null, true);
  rec.playInOrder(order);
  return rec.game;
}

/** Every scenario: name -> trace. */
export function scenarios(pool) {
  const [a, b] = coveringSeeds(pool);
  const out = {};
  const add = (name, seed, about, play, release = RELEASE, weather = null, freeOrder = false) => (out[name] = record(pool, seed, name, about, play, release, weather, freeOrder));
  const full = (mistakes) => (rec) => {
    while (!rec.game.finished) rec.playCase(mistakes);
  };
  for (const seed of [a, b, 42].filter((s, i, all) => all.indexOf(s) === i)) {
    add(`full-marks-seed-${seed}`, seed, "The whole route played right: every station at full marks.", full(false));
    add(`mistakes-seed-${seed}`, seed, "The whole route with typical mistakes at every step: a later step first (twice), too far, too close, an item put down, the wrong tool, a distractor worn, wrong answers; use steps done at the far end of their window.", full(true));
  }
  add("death-and-respawn", a, "Electrocuted before reaching the first station (respawn at the start) and again at it (respawn at its approach); then the route is finished.", (rec) => {
    rec.frame(rec.pos.x, rec.pos.z);
    rec.die();
    rec.frame(...xz(rec.approach()));
    rec.die();
    while (!rec.game.finished) rec.playCase(false);
  });
  const c05Seed = [a, b].find((seed) => selectRun(pool, seed, RELEASE).cases.some((c) => c.id === "C05"));
  add("touch-live", c05Seed, "Touching live parts at the C05 460 V panel: a bump into its open front (contact), E on a live busbar within arm's reach (and from beyond it: inspect), then the case played right; the covered busbars cannot be touched.", (rec) => {
    const game = rec.game;
    while (game.kase.id !== "C05") rec.playCase(false);
    rec.frame(...xz(rec.approach()));
    rec.playStep(false); // the question first: at the station E opens it whatever is aimed at
    const bar = rec.liveHit(game.caseIndex, 0);
    const stop = rec.frontOf(0, 0.08); // the open panel's collider stops the body 0.08 m in front of the busbars
    rec.frame(stop.x, stop.z, FRAME_DT, bar); // standing there without a bump: the vicinity zone only
    rec.frame(stop.x, stop.z, FRAME_DT, bar, true); // pushing against the panel: contact
    while (game.dying) rec.frame(rec.pos.x, rec.pos.z, 0.5);
    const far = rec.frontOf(0, 1.0);
    rec.frame(far.x, far.z, FRAME_DT, bar);
    rec.e(bar, far.x, far.z); // beyond arm's reach: inspect
    const near = rec.frontOf(0, 0.4);
    rec.frame(near.x, near.z, FRAME_DT, bar);
    rec.e(bar, near.x, near.z); // within arm's reach: touching it
    while (game.dying) rec.frame(rec.pos.x, rec.pos.z, 0.5);
    while (game.caseIndex < game.cases.length && game.kase.id === "C05" && game.step) rec.playStep(false);
    rec.next();
    rec.frame(stop.x, stop.z, FRAME_DT, bar, true); // the covers are on: a bump into the panel is not contact
    rec.e(bar, near.x, near.z); // nor is E on a covered busbar: inspect
    while (!game.finished) rec.playCase(false);
  });
  add("behind-the-transformer", a, "Without the 24 kV PPE behind the unfenced central transformer: the vicinity warning, then its live working zone without touching anything; after the respawn in front of the tank, where nothing happens.", (rec) => {
    const step = (z) => rec.frame(0, z);
    for (const z of [2.5, 1.9, 1.56]) step(z); // up to the front of the tank
    for (let z = -2.2; !rec.game.dying; z += 0.1) step(z); // and from the portal to its back
    while (rec.game.dying) rec.frame(rec.pos.x, rec.pos.z, 0.5);
  });
  add("game-over", a, "Three electrocutions: the third ends the run (game over) with its report.", (rec) => {
    rec.frame(...xz(rec.approach()));
    while (!rec.game.finished) rec.die();
  });
  add("route-time-out", a, "The first station is done, then the route clock runs out: time up.", (rec) => {
    rec.playCase(false);
    rec.frame(...xz(rec.approach()));
    rec.waitUntil(() => rec.game.finished);
  });
  for (const seed of [a, b]) {
    add(`emergency-time-out-seed-${seed}`, seed, "The emergency countdown runs out at the kiosk (outage, no life lost); the route is then finished.", (rec) => {
      while (!rec.game.kase.emergency) rec.playCase(false);
      rec.frame(...xz(rec.approach()));
      rec.waitUntil(() => rec.game.paused);
      rec.next();
      while (!rec.game.finished) rec.playCase(false);
    });
  }
  add("tool-switch", a, "Tools in hand: 1-9 (an empty slot too), Q through all carried tools with wrap, the wheel both ways, the held tool put down, Q after that, Q from an empty hand (slot 1).", (rec) => {
    rec.frame(...xz(rec.approach()));
    const tools = pool.items.filter((i) => i.kind === "tool" && !i.unsafe).slice(0, 3).map((i) => i.id);
    rec.q(); // no tools carried: no-op
    rec.slot(1); // no tools: feedback
    rec.wheel(1);
    for (const id of tools) rec.toggle(id);
    rec.slot(2);
    rec.slot(3);
    rec.q(); // slot 3 -> wraps to slot 1
    rec.q();
    rec.q();
    rec.slot(9);
    rec.wheel(1);
    rec.wheel(1);
    rec.wheel(-1);
    rec.q();
    rec.toggle(rec.game.held); // put the held tool down: the next carried tool goes into the hand
    rec.q();
    rec.slot(1);
    rec.q();
    rec.emptyHand(); // tools carried, hand empty
    rec.q(); // empty hand: slot 1
    rec.playCase(false);
  });
  add("out-of-order", a, "A later step's target first: the first press is a near-miss warning, the repeat is charged; then the case is done in order.", (rec) => {
    const game = rec.game;
    const hasLater = () => game.kase.steps.some((s, i) => s.type === "interact" && game.kase.steps.slice(i + 1).some((t) => t.type === "interact" && t.target !== s.target && !(t.climb_to_m > 0)));
    while (!hasLater()) rec.playCase(false);
    rec.frame(...xz(rec.approach()));
    while (game.step.type !== "interact") rec.playStep(false);
    const step = game.step;
    const later = game.kase.steps.slice(game.stepIndex + 1).find((s) => s.type === "interact" && s.target !== step.target && !(s.climb_to_m > 0));
    rec.take(step.requires);
    const p = rec.spot(later.target, { lo: later.min_m, hi: later.max_m });
    const hit = rec.hit(later.target);
    rec.frame(p.x, p.z, FRAME_DT, hit);
    rec.e(hit, p.x, p.z);
    rec.e(hit, p.x, p.z);
    rec.playCase(false);
  });
  // T-378: the open fire of C11, drawn first so the run starts there.
  const fireSeed = Array.from({ length: 999 }, (_, i) => i + 1).find((seed) => selectRun(pool, seed, RELEASE).cases[0].station === "fire_cabinet");
  add("fire-burn", fireSeed, "C11's flames: the heat warns at each entry and is charged once, from the second entry, nothing happens behind the question, in the flames the clothes catch fire (a life, respawn at the approach); once the fire is out the player walks through safely.", (rec) => {
    const game = rec.game;
    const { heat_m: heat, burn_m: burn } = pool.fire;
    rec.frame(...xz(rec.approach()));
    const hot = rec.beforeFire((heat + burn) / 2);
    const flames = rec.beforeFire(burn / 2);
    const clear = rec.beforeFire(heat + 0.05);
    rec.frame(hot.x, hot.z); // the first entry: a warning only
    rec.frame(hot.x, hot.z); // still there: nothing new
    rec.frame(clear.x, clear.z);
    rec.frame(hot.x, hot.z); // again: a warning and the penalty
    rec.frame(clear.x, clear.z);
    rec.frame(hot.x, hot.z); // once more: a warning, no second penalty
    rec.e(null); // the question pauses the run
    rec.frame(flames.x, flames.z); // no effect while paused
    rec.answer(game.step.answer);
    rec.close();
    rec.frame(flames.x, flames.z); // the clothes catch fire
    while (game.dying) rec.frame(flames.x, flames.z, 0.5);
    while (game.step.type !== "use") rec.playStep(false);
    rec.playStep(false); // the fire is out
    rec.frame(flames.x, flames.z); // no heat any more
    rec.playCase(false);
  });
  add("fire-game-over", fireSeed, "The clothes catch fire three times at C11: the third ends the run with its report, which counts burns apart from electrocutions.", (rec) => {
    const flames = rec.beforeFire(pool.fire.burn_m / 2);
    rec.frame(...xz(rec.approach()));
    while (!rec.game.finished) {
      rec.frame(flames.x, flames.z);
      while (rec.game.dying && !rec.game.finished) rec.frame(flames.x, flames.z, 0.5);
    }
    rec.frame(flames.x, flames.z, 0.5); // finished: no effect
  });
  // Version 3 (T-298): the full pool (no release), so every case and emergency is replayed in C#.
  for (const seed of fullPoolSeeds(pool)) {
    add(`full-pool-full-marks-seed-${seed}`, seed, "The whole route of the full pool (no release) played right: every station at full marks.", full(false), null);
    add(`full-pool-mistakes-seed-${seed}`, seed, "The whole route of the full pool (no release) with typical mistakes at every step (as mistakes-seed-*).", full(true), null);
  }
  const c10Seed = fullPoolSeeds(pool).find((seed) => selectRun(pool, seed, null).cases.some((c) => c.id === "C10"));
  add("casualty", c10Seed, "C10, a casualty still in contact (full pool): E on them within arm's reach before the question (touch), X with an insulating broom (a last resort while the supply can be switched off: charged once), with a tool that is not a rescue object, with a conductive extinguisher (electrocution); after the isolation the casualty is dead and the case is played right.", (rec) => {
    const game = rec.game;
    while (game.kase.id !== "C10") rec.playCase(false);
    rec.frame(...xz(rec.approach()));
    const victim = game.station.live.findIndex((p) => p.victim);
    const hit = rec.hit(game.station.live[victim].target);
    const push = rec.nearLive(victim, TOUCH_REACH_M, PUSH_REACH_M); // beyond arm's reach, within a broom's length
    rec.frame(push.x, push.z, FRAME_DT, hit); // E decides (the question), X has no tool
    rec.x(hit, push.x, push.z); // nothing in hand
    for (const [tool, tries] of [["wooden_broom", 2], ["lv_tester", 1], ["co2_extinguisher", 1]]) {
      rec.toggle(tool);
      rec.holdTool(tool);
      rec.frame(push.x, push.z, FRAME_DT, hit);
      for (let i = 0; i < tries; i++) rec.x(hit, push.x, push.z);
      while (game.dying) rec.frame(rec.pos.x, rec.pos.z, 0.5);
    }
    const grab = rec.nearLive(victim, 0, TOUCH_REACH_M);
    rec.frame(grab.x, grab.z, FRAME_DT, hit); // E: pull the casualty free by hand
    rec.e(hit, grab.x, grab.z);
    while (game.dying) rec.frame(rec.pos.x, rec.pos.z, 0.5);
    while (game.kase.id === "C10" && game.deenergised.has(game.caseIndex) === false) rec.playStep(false);
    rec.frame(grab.x, grab.z, FRAME_DT, hit); // isolated: the casualty can be touched and is no push target
    rec.x(hit, grab.x, grab.z);
    while (!game.finished) {
      if (game.kase.id === "C10" && game.step) rec.playStep(false);
      else rec.playCase(false);
    }
  }, null);
  // The weather (T-433): each kind as release v2.0 draws it, played right, and in the full pool chosen (not drawn), with
  // mistakes, for as many seeds as its questions and changed texts need.
  for (const weather of pool.weather) {
    const drawn = Array.from({ length: 999 }, (_, i) => i + 1).find((seed) => runWeather(pool, seed) === weather);
    add(`weather-${weather.id}-seed-${drawn}`, drawn, `The whole route of release v2.0 played right in the weather that the seed draws: ${weather.label}.`, full(false), RELEASE, weather);
    for (const seed of weatherSeeds(pool, weather)) {
      add(`weather-${weather.id}-full-pool-seed-${seed}`, seed, `The whole route of the full pool with typical mistakes and wrong weather answers, in a chosen weather: ${weather.label}.`, full(true), null, weather);
    }
  }
  const rain = pool.weather.find((w) => w.wet && w.stop_text);
  add(`weather-${rain.id}-casualty`, c10Seed, `C10 (full pool) in a chosen weather: ${rain.label}. X on the casualty with the broom, which is wet now; then the route is played right.`, (rec) => {
    const { game } = rec;
    while (game.kase.id !== "C10") rec.playCase(false);
    rec.frame(...xz(rec.approach()));
    const victim = game.station.live.findIndex((p) => p.victim);
    const hit = rec.hit(game.station.live[victim].target);
    const push = rec.nearLive(victim, TOUCH_REACH_M, PUSH_REACH_M);
    rec.toggle("wooden_broom");
    rec.holdTool("wooden_broom");
    rec.frame(push.x, push.z, FRAME_DT, hit);
    rec.x(hit, push.x, push.z);
    while (!game.finished) rec.playCase(false);
  }, null, rain);
  // The player chooses the order (T-438). Route indices: 0, 1, 3, 4, 5 are the stations 1 to 5, 2 is the kiosk.
  add(`free-order-seed-${a}`, a, "Free order, release v2.0: the stations 5, 2, 4, 1, 3 played right; the emergency comes after two.", (rec) => rec.playInOrder([5, 1, 4, 0, 3]), RELEASE, null, true);
  for (const seed of fullPoolSeeds(pool)) {
    add(`free-order-full-pool-seed-${seed}`, seed, "Free order, the full pool, the stations 4, 1, 5, 3, 2 with typical mistakes.", (rec) => rec.playInOrder([4, 0, 5, 3, 1], true), null, null, true);
  }
  add("free-order-choice", b, "Free order: E and X with nothing started, gear for the first step put on before the choice, E away from every station, another station chosen before the first step, a station that is locked once a step is done, an electrocution between two stations, then stations tried during the emergency; the last lives are lost there.", (rec) => {
    const { game } = rec;
    rec.frame();
    rec.e(null); // at the gate, nothing near: how to choose
    for (const step of game.cases[0].steps) if (step.type === "equip") rec.take(step.items);
    rec.frame();
    rec.die(); // back to the gate: no station started yet
    const near = game.stations[3].approach;
    rec.frame(near.x, near.z, FRAME_DT, null);
    rec.x(null);
    rec.e(null); // nothing aimed at: the nearest station starts
    rec.startStation(5); // no step done yet: the player may still change
    rec.startStation(0);
    while (game.stepIndex === 0) rec.playStep(false);
    if (game.elevation === 0) rec.startStation(4); // locked now
    rec.playCase(false);
    rec.die(); // no station started: back to the one just finished
    rec.startStation(4);
    rec.playCase(false);
    rec.startStation(1); // first the emergency
    while (!game.finished) rec.die();
  }, RELEASE, null, true);
  const heat = pool.weather.find((w) => w.questions_per_run);
  const hotSeed = Array.from({ length: 999 }, (_, i) => i + 1).find((seed) => runWeather(pool, seed) === heat);
  add(`free-order-heat-seed-${hotSeed}`, hotSeed, "Free order on a very hot day: the one weather question moves with the player from station to station until one is really started.", (rec) => {
    for (const i of [0, 1, 3, 4]) rec.startStation(i);
    rec.playInOrder([5, 0, 1, 4, 3]);
  }, RELEASE, heat, true);
  // The active thunderstorm (T-448) where the drawn runs above do not show it: moved to a later gap, and in free order.
  const storm = pool.weather.find((w) => w.storm);
  const seeds = Array.from({ length: 999 }, (_, i) => i + 1);
  const question = (seed) => selectStormQuestion(storm.storm.questions.length, seed);
  const asked = new Set(Object.values(out).filter((t) => t.weather === storm.id).map((t) => question(t.seed)));
  const danger = (seed, i) => storm.storm.not_before.includes(selectRun(pool, seed, null).cases[i].id);
  const newQuestion = (fits) => {
    const seed = seeds.find((s) => fits(s) && !asked.has(question(s))) ?? seeds.find(fits);
    asked.add(question(seed));
    return seed;
  };
  const moved = newQuestion((s) => danger(s, 1));
  add(`storm-moved-seed-${moved}`, moved, "A thunderstorm (full pool) that cannot come after the first station, because C10 or C11 is next, nor before the emergency after the second: it comes after the emergency or later.", full(false), null, storm);
  const free = newQuestion((s) => danger(s, 3) && !danger(s, 0) && !danger(s, 1));
  add(`storm-free-order-seed-${free}`, free, "A thunderstorm in free order (full pool), after the first station: E at an open station with C10 or C11 (comes later, no charge), at a finished one (no charge either), an electrocution during the storm, then the van; the player chooses again and plays the rest.", (rec) => {
    const { game } = rec;
    const [first, ...others] = [0, 1, 3, 4, 5];
    rec.startStation(first);
    rec.ownStorm = true;
    rec.playCase(false);
    const dangerous = game.cases.findIndex((k) => storm.storm.not_before.includes(k.id));
    rec.startStation(dangerous);
    rec.startStation(first);
    rec.die();
    rec.waitOutStorm(false);
    rec.playInOrder(others);
  }, null, storm, true);
  const touchSeed = seeds.find((s) => runWeather(pool, s) === storm && selectRun(pool, s, RELEASE).cases.slice(1).some((c) => c.id === "C05"));
  add(`storm-touch-live-seed-${touchSeed}`, touchSeed, "E on a live busbar of the C05 460 V panel during the storm (release v2.0): touching it electrocutes, as always; from beyond arm's reach it is work at a station, which only warns the first time. Then the van and the rest.", (rec) => {
    const { game } = rec;
    rec.ownStorm = true;
    while (game.stormPhase !== "near") rec.playCase(false);
    const c05 = game.cases.findIndex((k) => k.id === "C05");
    const bar = rec.liveHit(c05, 0);
    const near = rec.frontOf(0, 0.4, c05);
    rec.frame(near.x, near.z, FRAME_DT, bar);
    rec.e(bar, near.x, near.z);
    while (game.dying) rec.frame(rec.pos.x, rec.pos.z, 0.5);
    const far = rec.frontOf(0, 1.0, c05);
    rec.frame(far.x, far.z, FRAME_DT, bar);
    rec.e(bar, far.x, far.z);
    rec.waitOutStorm(false);
    while (!game.finished) rec.playCase(false);
  }, RELEASE, storm);
  if (asked.size < storm.storm.questions.length) throw new Error("no storm trace for some question");
  return out;
}

// ---- tests/parity/viewmodels.json: thermal.js, runLabel and SCADA runs over every emergency of the pool -------------
const GRID = 16; // thermogram grid: (GRID + 1)^2 points of u, v in [0, 1]

/** A Game of `cases` and `emergency` with every target at the origin and no live parts (as the Node tests' plain()). */
function plainGame(pool, cases, emergency) {
  const plain = (k) => ({
    live: [],
    targets: Object.fromEntries(k.steps.filter((s) => s.target).map((s) => [s.target, { x: 0, y: 1, z: 0 }])),
    approach: { x: 0, z: 0 },
  });
  return new Game({ pool, cases, stations: cases.map(plain), seed: 1, start: { x: 0, z: 0 }, emergency, emergencyStation: plain(emergency) });
}

/**
 * Play the current step of a plain game right (the C# test plays the same): a question answered right, the items of
 * an equip step taken, an interact or use step done with its items from the middle of its window, (0, z).
 */
export function plainStep(game) {
  const step = game.step;
  if (step.type === "choose") {
    game.interact(0, 0);
    game.answer(step.answer);
    game.closeQuestion();
    return;
  }
  const wanted = step.type === "equip" ? step.items : [...(step.tool ? [step.tool] : []), ...step.requires];
  for (const id of wanted) if (!game.equipped.has(id)) game.toggleItem(id);
  if (step.type === "equip") {
    game.checkEquip();
    return;
  }
  const z = (step.min_m + step.max_m) / 2;
  if (step.type === "use") {
    game.hold(step.tool);
    game.useHeldTool({ station: game.caseIndex, target: step.target, label: step.target, info: "" }, 0, z);
  } else {
    game.interact(0, z);
  }
}

/** SCADA snapshots of plain runs: for each emergency of the pool, the first case of each voltage
 * level, played right (and once with the emergency timed out). Covers the relay and gas-gauge branches v2.0 lacks. */
function scadaRuns(pool) {
  const cases = Object.keys(pool.voltages).map((key) => pool.cases.find((c) => c.voltage === key)).filter(Boolean);
  const runs = [];
  for (const emergency of pool.emergencies) {
    for (const outage of [false, true]) {
      const game = plainGame(pool, cases, emergency);
      const snaps = [scadaModel(game)];
      while (!game.finished) {
        if (outage && game.kase.emergency && game.stepIndex === 0 && !game.paused) game.update(game.emergencyTime + 1, 0, 0);
        else if (game.paused || !game.step) game.nextCase();
        else plainStep(game);
        if (!outage || game.caseIndex >= game.emergencyIndex) snaps.push(scadaModel(game)); // a time-out changes only the rest
      }
      runs.push({ emergency: emergency.id, cases: cases.map((c) => c.id), outage, snapshots: JSON.parse(JSON.stringify(snaps)) });
    }
  }
  runs.push(overflowRun(pool, cases));
  return runs;
}

/**
 * A SCADA run whose alarm list overflows (more > 0): the stations of a plain game get a row of small live parts of a
 * level with dl_m = 0 (no electrocution), and the player walks into the vicinity zone of each without PPE, so each
 * part logs a no-PPE warning. The parts (`live` per route station) and the positions (`walk`) are recorded.
 */
function overflowRun(pool, cases) {
  const emergency = pool.emergencies[0];
  const voltage = Object.keys(pool.voltages).find((k) => pool.voltages[k].dl_m === 0);
  const level = pool.voltages[voltage];
  const PARTS = 3;
  const game = plainGame(pool, cases, emergency);
  const live = game.stations.map((station, i) => {
    station.live = Array.from({ length: PARTS }, (_, k) => ({
      label: `test part ${i}.${k}`,
      voltage,
      box: { min: { x: 2 + 2 * k, y: 1, z: 3 * i - 0.1 }, max: { x: 2.2 + 2 * k, y: 1.2, z: 3 * i + 0.1 } },
      deenergisable: false,
      stationIndex: i,
    }));
    return station.live.map(({ stationIndex, ...part }) => part);
  });
  const walk = live.flatMap((parts) => parts.map((p) => [p.box.min.x - BODY_RADIUS_M - level.dv_m / 2, (p.box.min.z + p.box.max.z) / 2]));
  const snaps = [scadaModel(game)];
  for (const [x, z] of walk) {
    game.update(FRAME_DT, x, z);
    snaps.push(scadaModel(game));
  }
  if (!(snaps.at(-1).more > 0)) throw new Error("the overflow run does not overflow the alarm list");
  return { emergency: emergency.id, cases: cases.map((c) => c.id), outage: false, live, walk, snapshots: JSON.parse(JSON.stringify(snaps)) };
}

/**
 * C12's live viewfinder (T-352): views drawn with thermal.js on the 480 × 360 canvas of hud.js, each with the
 * temperatures over a grid (colours from the recorded temperature), viewfinderLabels with the fixed-width text estimate
 * (0.6 × font size per character, as thermal.js measures where a context cannot) and every text drawViewfinder writes
 * with its anchor, recorded from a context without measureText.
 */
function viewfinderViews(pool) {
  const W = 480;
  const H = 360;
  const imgW = W - Math.round(W * 0.16);
  const aspect = VIEWFINDER_ASPECT;
  const row = (pairs, u0, v, du, r) => pairs.map(([label, c], i) => ({ label, c, u: u0 + (i - 1) * du, v, r }));
  const phases = [["L1", 28], ["L2", 95], ["L3", 29]];
  const c12 = pool.cases.find((c) => c.thermal && c.station === "ir_disconnector") ?? pool.cases.find((c) => c.thermal);
  const views = [
    { ambientC: 20, minC: 20, maxC: 100, aspect: 1.12, saved: false, hint: "X saves the reading.", spots: row(phases, 0.5, 0.5, 0.2, 0.04) },
    { ambientC: 20, minC: 20, maxC: 100, aspect: 1.12, saved: true, hint: "Reading stored with ambient and load.", spots: [] },
    { ambientC: 20, minC: 20, maxC: 100, aspect, saved: true, hint: "Reading stored with ambient and load.", spots: row(phases, 0.5, 0.5, 0.2, 0.04) },
    { ambientC: 20, minC: 20, maxC: 100, aspect, saved: false, hint: "Compare the phases.", spots: row(phases, 0.97, 0.95, 0.03, 0.02) },
    { ambientC: 20, minC: 20, maxC: 100, aspect, saved: false, hint: "Compare the phases.", spots: row(phases, 0.02, 0.15, 0, 0.02) },
    { ambientC: 20, minC: 20, maxC: 100, aspect, saved: false, hint: "Compare the phases.", spots: row(phases, 0.4, 0.3, 0.055, 0.015) },
    { ambientC: 20, minC: 20, maxC: 100, aspect, saved: false, hint: "Point the camera at the equipment.", spots: [{ label: "L1", c: 30, u: 0.5, v: 0.5, r: 0.1 }] },
    { ambientC: 20, minC: 20, maxC: 60, aspect, saved: false, hint: null, spots: row(phases.map(([l]) => [l, 40]), 0.5, -0.05, 0.1, 0.05) },
  ];
  if (c12) {
    const t = c12.thermal;
    const spots = row(t.phases.map((p) => [p.label, p.c]), 0.5, 0.45, 0.12, 0.05);
    const hottest = Math.max(t.ambient_c + 20, ...spots.map((sp) => sp.c));
    views.push({ ambientC: t.ambient_c, minC: Math.floor(t.ambient_c / 10) * 10, maxC: Math.ceil((hottest + 5) / 10) * 10, aspect, saved: false, hint: "Compare the phases. X saves the reading.", spots });
  }
  const measure = (text, px) => text.length * px * 0.6;
  return views.map((view) => {
    const norm = (c) => (c - view.minC) / (view.maxC - view.minC);
    const grid = [];
    for (let i = 0; i <= 8; i++) {
      for (let j = 0; j <= 8; j++) {
        const [u, v] = [i / 8, j / 8];
        const c = viewfinderTemperature(u, v, view);
        grid.push({ u, v, c, rgb: ironColour(norm(c)) });
      }
    }
    for (const sp of view.spots) {
      const c = viewfinderTemperature(sp.u, sp.v, view);
      grid.push({ u: sp.u, v: sp.v, c, rgb: ironColour(norm(c)) });
    }
    const texts = [];
    const g = new Proxy({}, {
      get: (o, k) => (k === "fillText" ? (text, x, y) => texts.push({ text, x, y }) : k === "measureText" ? undefined : k in o ? o[k] : () => {}),
      set: (o, k, v) => ((o[k] = v), true),
    });
    drawViewfinder(g, W, H, view);
    return { w: W, h: H, view, grid, labels: viewfinderLabels(view.spots, imgW, H, measure), texts };
  });
}

/**
 * main.js's viewfinder composition (T-357): thermal.js viewfinderViewFor (colour scale and hint from the visible spots,
 * the station's ambient and its saved flag), viewfinderSpotRadius over distances around its clamp edges, and
 * VIEWFINDER_CROP, by which main.js scales the projected spots (T-368).
 */
function viewfinderComposition(pool) {
  const spot = (label, c, u = 0.5) => ({ label, c, u, v: 0.5, r: 0.05 });
  const c12 = pool.cases.find((c) => c.thermal && c.station === "ir_disconnector") ?? pool.cases.find((c) => c.thermal);
  const inputs = [
    [[], 20, false],
    [[], 24.5, false],
    [[], 30, true],
    [[], -5, false],
    [[spot("L1", 29, 0.4), spot("L2", 95)], 20, false],
    [[spot("L1", 29, 0.4), spot("L2", 95)], 20, true],
    [[spot("L1", 35)], 20, false],
    [[spot("L1", 45), spot("L2", 41)], 20, false],
    [[spot("L1", 45.5)], 19.9, false],
    [[spot("L3", 12)], 25, false],
  ];
  if (c12) inputs.push([c12.thermal.phases.map((p, i) => spot(p.label, p.c, 0.4 + 0.1 * i)), c12.thermal.ambient_c, false]);
  return {
    crop: VIEWFINDER_CROP,
    views: inputs.map(([spots, ambientC, saved]) => ({ spots, ambientC, saved, view: viewfinderViewFor(spots, ambientC, saved) })),
    spotRadius: [0.1, 1, 1.79, 1.8, 1.81, 2, 6, 11.99, 12, 12.01, 100].map((distance) => ({ distance, r: viewfinderSpotRadius(distance) })),
  };
}

/** storm.js through a whole storm in frames of 0.1 s (5 s before it, 80 s to the van, 60 s in it), normal, with
 * Reduce flashing, and with another flash of the game in between: [seconds, light, thunder] of every frame that is not dark. */
function stormLightRuns(pool) {
  const { light } = pool.weather.find((w) => w.storm).storm;
  const run = (options, busyFrom = Infinity) => {
    const schedule = new StormLight(light);
    const shown = [];
    for (let i = 0; i < 1500; i++) {
      const phase = i < 50 ? "distant" : i < 850 ? "near" : i < 1450 ? "sheltered" : "passed";
      const frame = schedule.tick(0.1, phase, { ...options, busy: i >= busyFrom && i < busyFrom + 30 });
      if (frame.light > 0 || frame.thunder !== null) shown.push([i, frame.light, frame.thunder]);
    }
    return shown;
  };
  return { dt: 0.1, phases: { near: 50, sheltered: 850, passed: 1450, end: 1500 }, normal: run({}), reduced: run({ reduced: true }), busy: run({}, 103), busyFor: [103, 133] };
}

/** The thermal.js grid, palette, readings and bands, runLabel, and the SCADA runs. */
export function viewModels(pool) {
  const t = THERMOGRAM;
  const norm = (c) => (c - t.minC) / (t.maxC - t.minC);
  const points = [];
  for (let i = 0; i <= GRID; i++) for (let j = 0; j <= GRID; j++) points.push([i / GRID, j / GRID]);
  for (const k of t.terminals) points.push([k.u, k.v], [k.u + 0.035, k.v + 0.025]);
  const thermography = pool.thermography;
  const edges = thermography.bands.flatMap((b) => [b.below_k, b.up_to_k]).filter((e) => e != null);
  const deltas = [...new Set([0, ...edges.flatMap((e) => [e - 0.01, e, e + 0.01]), edges.at(-1) * 10])].sort((a, b) => a - b);
  const critical = thermography.critical_above_c;
  return {
    about: "Generated by scripts/traces.mjs from web/js/thermal.js, taskpanel.js, scada.js and the pool; do not edit. Compare numbers within 1e-9; colours exactly (from the recorded temperature).",
    thermogram: t,
    hotSpot: hotSpot(),
    grid: points.map(([u, v]) => {
      const c = temperatureAt(u, v);
      return { u, v, c, rgb: ironColour(norm(c)) };
    }),
    iron: [-0.1, ...Array.from({ length: 51 }, (_, i) => i / 50), 0.875, 0.885, 1.1].map((x) => ({ x, rgb: ironColour(x) })),
    jointReadings: pool.cases.filter((c) => c.thermal).map((c) => ({ case: c.id, reading: jointReading(c.thermal) })),
    deltaClass: [
      ...deltas.map((deltaK) => ({ deltaK, hotC: null, band: deltaClass(deltaK, thermography).id })),
      ...[critical - 0.01, critical, critical + 0.01].flatMap((hotC) => [0, edges[0]].map((deltaK) => ({ deltaK, hotC, band: deltaClass(deltaK, thermography, hotC).id }))),
    ],
    viewfinder: viewfinderViews(pool),
    viewfinderComposition: viewfinderComposition(pool),
    runLabels: [[42, null], [42, "v2.0"], [7, ""]].map(([seed, release]) => ({ seed, release, text: runLabel(seed, release) })),
    scadaRuns: scadaRuns(pool),
    stormLight: stormLightRuns(pool),
  };
}

// ---- station footprints (T-297) ------------------------------------------------------------------------------------
/** The box as [min x, y, z, max x, y, z], rounded to a nanometre. */
const flatBox = (object) => {
  const { min, max } = boxOf(object);
  return [min.x, min.y, min.z, max.x, max.y, max.z].map((v) => Math.round(v * 1e9) / 1e9 + 0);
};

/**
 * What blocks the player at a station, and what hums there: every case at every slot and every emergency at the kiosk's.
 * `obstacles` are the boxes main.js `updateObstacles` reads at the start; `effects` runs the effect of each step with a
 * target, in the case's order (a target may come twice), with the boxes after it if they changed. `hum` is main.js's
 * extra ambient source.
 */
export function stationFootprints(pool) {
  const { slots, emergency_slot } = pool.layout;
  const places = [
    ...pool.cases.flatMap((kase) => slots.map((slot, i) => [kase, slot, i])),
    ...pool.emergencies.map((kase) => [kase, emergency_slot, "emergency"]),
  ];
  return places.map(([kase, at, slot]) => {
    const s = buildStation(kase, at);
    const boxes = () => {
      s.group.updateMatrixWorld(true);
      return s.obstacles.map(flatBox);
    };
    let last = boxes();
    const out = { case: kase.id, slot, hum: s.hum ? { kind: s.humKind ?? "transformer", box: flatBox(s.hum) } : null, obstacles: last, effects: [] };
    for (const { target } of kase.steps) {
      if (!target) continue;
      s.effects[target]?.();
      const now = boxes();
      const changed = JSON.stringify(now) !== JSON.stringify(last);
      out.effects.push(changed ? { target, obstacles: now } : { target });
      last = now;
    }
    return out;
  });
}

/**
 * The signs scene.js puts on the site itself (transformer tank, perimeter fence, gate), read from the built scene:
 * text, board size, warning sign or information board, the world position of its centre and the turn about the vertical.
 */
export function siteSigns(pool) {
  const before = globalThis.document;
  // A canvas that remembers what `sign` draws: the board's colour (its first fillRect) and the lines of text.
  const createElement = () => {
    const canvas = { board: null, lines: [], style: {} };
    const own = {
      fillRect: () => { canvas.board ??= own.fillStyle; },
      fillText: (line) => canvas.lines.push(line),
      measureText: () => ({ width: 10 }),
    };
    canvas.getContext = () => new Proxy(own, { get: (t, k) => t[k] ?? (() => {}) });
    return canvas;
  };
  const scene = new THREE.Scene();
  try {
    globalThis.document = { createElement, addEventListener: () => {} };
    buildBackground(scene, pool.layout);
  } finally {
    globalThis.document = before;
  }
  scene.updateMatrixWorld(true);
  const round = (v) => Math.round(v * 1e9) / 1e9 + 0;
  const signs = [];
  scene.traverse((o) => {
    const canvas = o.material?.map?.image;
    if (!canvas?.lines?.length) return;
    const at = o.getWorldPosition(new THREE.Vector3());
    const front = o.getWorldDirection(new THREE.Vector3()); // the face of a plane: its +z
    const { width: w, height: h } = o.geometry.parameters;
    signs.push({
      text: canvas.lines.join("\n"), w, h, warning: canvas.board === "#ffffff",
      x: round(at.x), y: round(at.y), z: round(at.z), front: [round(front.x), round(front.y), round(front.z)],
    });
  });
  return signs;
}

// ---- files -------------------------------------------------------------------------------------------------------
/** The trace file text: one input per line, so a diff shows which input changed. */
export function render(trace) {
  const { ops, ...head } = trace;
  const lines = Object.entries(head).map(([k, v]) => `${JSON.stringify(k)}: ${JSON.stringify(v)}`);
  lines.push(`"ops": [\n${ops.map((op) => `  ${JSON.stringify(op)}`).join(",\n")}\n]`);
  return `{\n${lines.join(",\n")}\n}\n`;
}

function loadPool(given) {
  let file = given ?? path.join(ROOT, "web", "data", "cases.json");
  if (!given && !fs.existsSync(file)) {
    const result = spawnSync("uv", ["run", "hv-game", "export"], { cwd: ROOT, stdio: "inherit", shell: process.platform === "win32" });
    if (result.status !== 0) throw new Error("web/data/cases.json is missing and `uv run hv-game export` failed");
  }
  if (!fs.existsSync(file)) throw new Error(`pool not found: ${file}`);
  file = path.resolve(file);
  return JSON.parse(fs.readFileSync(file, "utf8"));
}

/** The view-model fixture text: one top-level key per line, one SCADA snapshot per line. */
function renderViewModels(data) {
  const { scadaRuns: runs, ...head } = data;
  const lines = Object.entries(head).map(([k, v]) => `${JSON.stringify(k)}: ${JSON.stringify(v)}`);
  const run = ({ snapshots, ...rest }) => `  {${Object.entries(rest).map(([k, v]) => `${JSON.stringify(k)}: ${JSON.stringify(v)}`).join(", ")}, "snapshots": [\n${snapshots.map((s) => `    ${JSON.stringify(s)}`).join(",\n")}\n  ]}`;
  lines.push(`"scadaRuns": [\n${runs.map(run).join(",\n")}\n]`);
  return `{\n${lines.join(",\n")}\n}\n`;
}

/** Expected files under the parity folder `dir`: path -> text (traces/<scenario>.json, viewmodels.json, stations.json, signs.json). */
export function expected(pool, dir = PARITY_DIR) {
  const files = Object.fromEntries(Object.entries(scenarios(pool)).map(([name, trace]) => [path.join(dir, "traces", `${name}.json`), render(trace)]));
  files[path.join(dir, "viewmodels.json")] = renderViewModels(viewModels(pool));
  files[path.join(dir, "stations.json")] = `[\n${stationFootprints(pool).map((s) => JSON.stringify(s)).join(",\n")}\n]\n`;
  files[path.join(dir, "signs.json")] = `[\n${siteSigns(pool).map((s) => JSON.stringify(s)).join(",\n")}\n]\n`;
  return files;
}

/** Files that are missing, differ, or are not generated any more (a trace no scenario writes). */
export function stale(pool, dir = PARITY_DIR) {
  const want = expected(pool, dir);
  const bad = Object.entries(want)
    .filter(([p, text]) => !fs.existsSync(p) || fs.readFileSync(p, "utf8").replace(/\r\n/g, "\n") !== text)
    .map(([p]) => p);
  const traces = path.join(dir, "traces");
  const extra = fs.existsSync(traces) ? fs.readdirSync(traces).filter((f) => f.endsWith(".json")).map((f) => path.join(traces, f)).filter((p) => !(p in want)) : [];
  return [...bad, ...extra];
}

function main(argv) {
  const check = argv.includes("--check");
  const at = argv.indexOf("--pool");
  const dirAt = argv.indexOf("--dir");
  const dir = dirAt >= 0 ? path.resolve(argv[dirAt + 1]) : PARITY_DIR; // holds traces/, viewmodels.json, stations.json and signs.json
  const pool = loadPool(at >= 0 ? argv[at + 1] : undefined);
  if (check) {
    const outdated = stale(pool, dir);
    for (const p of outdated) console.error(`${path.relative(ROOT, p)} is out of date: run \`node scripts/traces.mjs\``);
    if (!outdated.length) console.log("traces are up to date");
    return outdated.length ? 1 : 0;
  }
  const traces = path.join(dir, "traces");
  fs.mkdirSync(traces, { recursive: true });
  const files = expected(pool, dir);
  for (const f of fs.readdirSync(traces).filter((f) => f.endsWith(".json") && !(path.join(traces, f) in files))) fs.rmSync(path.join(traces, f));
  for (const [out, text] of Object.entries(files)) {
    fs.writeFileSync(out, text);
    console.log(`wrote ${path.relative(ROOT, out)} (${Math.round(text.length / 1024)} KiB)`);
  }
  return 0;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  process.exitCode = main(process.argv.slice(2));
}

// Game rules: route through the selected cases, steps, safety zones, PPE/tools, penalties and the final report.
// Pure logic (no three.js, no DOM): stations are plain data, results are reported through events.
import { selectStormQuestion } from "./random.js";
import { BODY_RADIUS_M, distanceToBox, judge, classify, REACH_HEIGHT_M } from "./zones.js";

export const PENALTY = { live_zone: 40, no_ppe: 20, wrong_answer: 15, missing_items: 10, unsafe_item: 10, order: 5, too_close: 5, heat: 5, burned: 40, outage: 100 };
export const EMERGENCY_AFTER = 2; // the emergency interrupts the route after this many completed stations
export const MAX_LIVES = 3; // electrocution (entering a live working zone) or burning clothes cost one life; none left = game over
export const STATION_RADIUS = 5.0; // metres from the station's approach point where its steps can be done
export const DEATH_SECONDS = 3.2; // electrocution or burn sequence: input frozen, clocks paused, then respawn
export const TOUCH_REACH_M = 0.7; // E on a casualty still in contact within arm's reach (from the body surface) = touch
export const PUSH_REACH_M = 1.5; // X on them with a held object (a broom handle's length)
/** Bumping into an obstacle (main.js passes controls.bumped to update) with an energised, uncovered live part within
 * this distance of the body surface counts as touching it: the collider of an open cabinet or a casualty is a few
 * centimetres bigger than the conductors it holds (busbars 0.08 m behind an open LV panel's front, the casualty
 * 0.05 m inside its box), so the body stops just short of them. Not a safety distance (those live in the pool): a
 * game tolerance for the collision geometry. Sides and backs of a cabinet stay farther away (0.15 m and more). */
export const CONTACT_M = 0.1;
export const SHELTER_TARGET = "shelter"; // hit.target of the van in a run with a thunderstorm (hit.station is null)
export const CANOPY_SECONDS = 2; // under the kiosk's canopy this long during the storm: the player means to wait there
/** What to do when clothes burn (docs/safety-basis.md, Burning clothes and burns; no fire blanket): shown when it happens and at the restart. */
export const BURN_ADVICE = "Do not run: stop, drop, cover your face and roll until the flames are out. Then call 112 and get the burns treated.";
const WARNING_INTERVAL = 1.2;
const VERDICT_RANK = { ok: 0, warning: 1, violation_no_ppe: 2, violation_live_zone: 3 };

/** A step's min_m or max_m (from the body centre) as the texts give it: from the body surface, metres. */
function fromBody(m) {
  return Math.max(0, Math.round((m - BODY_RADIUS_M) * 100) / 100);
}

/** Name of a live part with its voltage, without repeating the voltage if the label already has it. */
export function partName(part, level) {
  return part.label.includes(level.label) ? part.label : `${level.label} ${part.label}`;
}

/** Seconds allowed for a list of cases: a base plus a fixed time per step (more steps, more time). */
export function allowedSeconds(cases, base, perStep) {
  return base + perStep * cases.reduce((n, kase) => n + kase.steps.length, 0);
}

/** `kase` with the wording of single steps that fits `weather` (a kind of pool.weather); the same object without changes. */
export function caseInWeather(kase, weather) {
  const texts = weather?.cases[kase.id]?.steps ?? {};
  if (!Object.keys(texts).length) return kase;
  const changed = (step) => Object.fromEntries(Object.entries(texts[step.id] ?? {}).filter(([, text]) => text !== null));
  return { ...kase, steps: kase.steps.map((step) => ({ ...step, ...changed(step) })) };
}

/** The question `weather` asks first at the station of `kase` (a choose step), or null. */
export function weatherQuestion(kase, weather) {
  return weather?.questions.find((q) => q.cases.includes(kase.id))?.step ?? null;
}

/** The point of a box closest to the raised hand of a person at (x, z) with the feet `elevation` m above the ground:
 * where the arc strikes from. */
export function strikePoint(x, z, box, elevation = 0) {
  const clamp = (v, lo, hi) => Math.min(Math.max(v, lo), hi);
  return { x: clamp(x, box.min.x, box.max.x), y: clamp(elevation + REACH_HEIGHT_M, box.min.y, box.max.y), z: clamp(z, box.min.z, box.max.z) };
}

/**
 * stations: [{live: [{label, voltage, box: {min, max}, deenergisable, victim?, target?, coveredBy?}] (victim: a
 * casualty in contact; target: the step target it covers, see liveVictim; coveredBy: the step target whose step
 * fits insulating covers over the part, after which it cannot be touched, C05), targets: {name: {x, y, z}}, approach: {x, z},
 * stands (optional): {ladderTarget: {x, z}} where the player stands while on that ladder,
 * fire (optional): {label, box: {min, max} of the visible flames, out: the step target whose step puts it out},
 * see checkFires}]
 * background: [{label, voltage, box}] (always live).
 * emergency / emergencyStation (optional): an emergency case and its station, inserted into the route after
 * EMERGENCY_AFTER stations with its own countdown. timing: pool.timing (route and emergency clocks).
 * weather (optional): the run's kind of pool.weather (random.js runWeather). Only a version that can show it passes one;
 * without it nothing in this file changes. See askAboutWeather.
 * freeOrder (optional): the player chooses the station to start with and where to go next, see startAt; without it the
 * stations come in the order of `cases`.
 */
export class Game {
  constructor({ pool, cases, stations, background = [], seed, start, emergency = null, emergencyStation = null, weather = null, freeOrder = false }) {
    this.pool = pool;
    this.items = Object.fromEntries(pool.items.map((item) => [item.id, item]));
    const timing = pool.timing ?? { route_base_s: 0, route_per_step_s: 0, emergency_base_s: 0, emergency_per_step_s: 0 };
    this.weather = weather;
    /** Weather questions of the whole run: each adds a step's time to the route clock. */
    this.weatherQuestions = Math.min(cases.filter((kase) => weatherQuestion(kase, weather)).length, weather?.questions_per_run ?? Infinity);
    this.routeTime = pool.timing ? allowedSeconds(cases, timing.route_base_s, timing.route_per_step_s) + timing.route_per_step_s * this.weatherQuestions : Infinity;
    this.routeTimeTotal = this.routeTime;
    this.emergencyTime = emergency ? allowedSeconds([emergency], timing.emergency_base_s, timing.emergency_per_step_s) : 0;
    this.emergencyTimeTotal = this.emergencyTime;
    cases = cases.map((kase) => caseInWeather(kase, weather));
    stations = [...stations];
    /** Index of the emergency in the route (`cases`/`stations`), or -1 without one. main.js orders its scene
     * stations by it, so effect indices match. */
    this.emergencyIndex = emergency ? Math.min(EMERGENCY_AFTER, cases.length) : -1;
    if (emergency) {
      cases.splice(this.emergencyIndex, 0, { ...emergency, emergency: true });
      stations.splice(this.emergencyIndex, 0, emergencyStation);
    }
    stations.forEach((station, i) => station.live.forEach((part) => (part.stationIndex = i)));
    this.cases = cases;
    this.stations = stations;
    this.regularTotal = cases.filter((kase) => !kase.emergency).length;
    this.timeUp = false;
    this.outages = 0;
    this.background = background;
    this.seed = seed;
    this.caseIndex = 0;
    this.stepIndex = 0;
    this.equipped = new Set();
    this.held = null; // id of the carried tool in hand (1-9 / mouse wheel select it, X uses it), or null
    this.deenergised = new Set(); // station indices
    this.actedTargets = new Set(); // "<caseIndex>:<target>" of completed interact/use steps (insulating covers fitted)
    this.results = cases.map((kase) => ({
      id: kase.id,
      title: kase.emergency ? `Emergency: ${kase.title}` : kase.title,
      emergency: Boolean(kase.emergency),
      points: 100,
      completed: false,
      events: [],
    }));
    this.lives = MAX_LIVES;
    this.gameOver = false;
    this.unsafeWarned = new Set(); // "<caseIndex>:<item id>": a distractor costs points once per station
    this.stepFlags = new Set(); // one penalty per step and kind (order, missing items), or per case (unsafe in hand)
    this.warningTimer = 0;
    this.lastZoneLabel = null;
    this.noPpeCharged = new Set(); // "<charged station>:<part station or bg>:<part label>": vicinity without PPE costs points once
    this.heatAt = null; // station index of the fire whose heat the player is in (its warning shows once per entry)
    this.heatWarned = new Set(); // station indices: the first entry into a fire's heat there only warns
    this.heatCharged = new Set(); // station indices: a later entry costs points once per station
    this.burning = false; // the running death sequence is a burn: respawn repeats BURN_ADVICE
    this.start = { ...start };
    this.arrived = false; // reached the current station's approach area (respawn point after electrocution)
    this.deathTime = 0; // seconds left of the electrocution sequence
    this.elevation = 0; // feet above the ground (m): > 0 while on a ladder; the zone rule measures from here
    this.ladder = null; // {station, target} of the ladder the player is on
    this.orderWarned = new Set(); // "case:step:target" keys already warned about once
    this.finished = false;
    this.paused = false;
    this.weatherAsked = new Set(); // indices of the stations that got a weather question
    this.weatherStoppedAt = new Set(); // indices of the stations where the rain, snow or ash stopped after it
    this.freeOrder = freeOrder;
    this.started = !freeOrder; // free order: false while the player chooses; caseIndex is then only the suggested station
    this.played = []; // free order: indices of the finished stations (and the emergency), in the order played
    const storm = weather?.storm ?? null;
    /** The safe place of a run with a thunderstorm (pool layout.shelter), else null. Displays draw it and give it a collider. */
    this.shelter = storm ? pool.layout.shelter : null;
    /** null without a storm; "distant" (nothing to see or hear yet), "near" (thunder: go to the shelter), "sheltered" (in it,
     * the question is open) or "passed". */
    this.stormPhase = !storm ? null : this.cases.some((_, i) => this.stormFits(i)) ? "distant" : "passed";
    this.stormQuestion = storm ? storm.questions[selectStormQuestion(storm.questions.length, seed)].step : null;
    this.canopyTime = 0; // seconds under the canopy without a break
    this.stormWarned = false; // E at an open station during the storm: the first one only warns
    this.listeners = {};
    if (this.started) this.askAboutWeather();
  }

  on(event, fn) {
    (this.listeners[event] ??= []).push(fn);
    return this;
  }

  emit(event, ...args) {
    for (const fn of this.listeners[event] ?? []) fn(...args);
  }

  get kase() {
    return this.finished ? null : this.cases[this.caseIndex];
  }

  get station() {
    return this.finished ? null : this.stations[this.caseIndex];
  }

  /** True during the electrocution or burn sequence (input frozen, clocks paused, no zone checks). */
  get dying() {
    return this.deathTime > 0;
  }

  /** Where the player restarts after electrocution: the current station's approach once reached, otherwise the
   * previous station's approach (or the route start before the first station). */
  respawnPoint() {
    if (this.arrived && this.station) return { ...this.station.approach };
    const previous = this.stations[this.freeOrder ? this.played.at(-1) : this.caseIndex - 1];
    return previous ? { ...previous.approach } : { ...this.start };
  }

  // ---- order of the stations ------------------------------------------------------------------------------------
  /** True if route entry `i` is behind the player: finished, or the emergency timed out. */
  passed(i) {
    return this.freeOrder ? this.played.includes(i) : i < this.caseIndex;
  }

  /** True from the moment route entry `i` is the current one (the emergency: from its alarm). */
  reached(i) {
    return this.passed(i) || i === this.caseIndex;
  }

  /** Station number of route entry `i` as on the task panel: its place among the stations (emergencies don't count). */
  stationNumber(i) {
    return this.cases.slice(0, i + 1).filter((kase) => !kase.emergency).length;
  }

  /** Free order: indices of the stations that are not finished yet, in route order. */
  get openStations() {
    return this.cases.flatMap((kase, i) => (kase.emergency || this.passed(i) ? [] : [i]));
  }

  /** Free order: true while the player cannot go on elsewhere: a step of the current station is done, or an emergency
   * runs. An installation is never left half isolated. */
  get stationLocked() {
    return this.started && (this.stepIndex > 0 || Boolean(this.kase?.emergency));
  }

  /** True if the current station (or emergency) is the last one of the run. */
  get lastStation() {
    return this.freeOrder ? this.played.length === this.cases.length - 1 : this.caseIndex === this.cases.length - 1;
  }

  /** Free order: the station that E would start with the player at (x, z), or null: the station of the aimed object
   * `hit`; without one the nearest open station, if none is started. The player must be at the station. */
  startAt(hit, x, z) {
    if (!this.freeOrder || this.stationLocked || this.stormActive) return null;
    const away = (i) => Math.hypot(x - this.stations[i].approach.x, z - this.stations[i].approach.z);
    let open = this.openStations.filter((i) => !(this.started && i === this.caseIndex) && away(i) <= STATION_RADIUS);
    if (hit) open = open.filter((i) => i === hit.station);
    else if (this.started) return null;
    return open.length ? open.reduce((a, b) => (away(b) < away(a) ? b : a)) : null;
  }

  /** Free order: station `i` becomes the current one (see startAt); emits "stationStarted" with its index. */
  startStation(i) {
    this.withdrawWeatherQuestion();
    this.caseIndex = i;
    this.stepIndex = 0;
    this.started = true;
    this.arrived = true;
    this.askAboutWeather();
    this.emit("stationStarted", i);
    this.emit("say", `Station ${this.stationNumber(i)} started: ${this.kase.title}. Now: ${this.step.text}.`, "info", 5);
  }

  /** What E on the equipment of a station that is not the current one adds to its description: how to start it, or
   * (fixed order, or a station that must be finished first) which one is current. */
  otherStationNote(hit) {
    const i = hit.station;
    if (i === null || i === undefined || !this.kase || this.passed(i) || (this.started && i === this.caseIndex) || this.cases[i].emergency) return "";
    if (this.stormActive) return ` ${this.weather.storm.go_text}`;
    if (this.freeOrder && !this.stationLocked) return ` This is station ${this.stationNumber(i)}. Go closer and press E to start it.`;
    if (this.kase.emergency) return " First the emergency: go to the control kiosk.";
    const first = this.freeOrder ? "Finish it first." : "Go there first.";
    return ` This is station ${this.stationNumber(i)}. Station ${this.stationNumber(this.caseIndex)} is the current one: ${this.kase.title}. ${first}`;
  }

  // ---- weather -----------------------------------------------------------------------------------------------
  /** Called when a station becomes the current one: if its work may not be done in this weather, the weather question
   * becomes its first step (at most `questions_per_run` times in a run, at the first stations played). */
  askAboutWeather() {
    const kase = this.kase;
    const question = kase && !kase.emergency ? weatherQuestion(kase, this.weather) : null;
    if (!question || this.weatherAsked.size >= this.weatherQuestions) return;
    this.weatherAsked.add(this.caseIndex);
    this.cases[this.caseIndex] = { ...kase, steps: [question, ...kase.steps] };
  }

  /** Free order: the player leaves the current station before its first step: a question it got goes away again, so that
   * the one question of a hot day is asked at the station that is really played. */
  withdrawWeatherQuestion() {
    if (!this.started || !this.weatherAsked.delete(this.caseIndex)) return;
    this.cases[this.caseIndex] = { ...this.kase, steps: this.kase.steps.slice(1) };
  }

  /** True at a station where the rain, snow or ash fall has stopped; at the next station it is back. */
  get weatherStopped() {
    return this.weatherStoppedAt.has(this.caseIndex);
  }

  /** The weather's line of advice here ("" without a weather): the message that it stopped, the current case's own
   * line, or the one for the whole run. */
  get weatherAdvice() {
    if (!this.weather) return "";
    if (this.weatherStopped) return this.weather.stop_text;
    if (this.stormActive) return this.weather.storm.go_text;
    if (this.stormPhase === "passed") return this.weather.storm.passed_advice;
    return (this.started ? this.weather.cases[this.kase?.id]?.advice : null) ?? this.weather.advice;
  }

  /** The weather question is answered: the player waited, so the rain, snow or ash stops here (emits "weatherStopped" with
   * the station's index). Heat and haze do not stop. */
  stopWeather() {
    if (!this.weather.stop_text) return;
    this.weatherStoppedAt.add(this.caseIndex);
    this.emit("weatherStopped", this.caseIndex);
    this.emit("say", this.weather.stop_text, "success", 6);
  }

  /** The weather's label here and now ("" without a weather): after a thunderstorm its own. */
  get weatherLabel() {
    return (this.stormPhase === "passed" ? this.weather.storm.passed_label : this.weather?.label) ?? "";
  }

  /** Loose objects may be wet now (C10's broom): not before the storm, nor where the rain has stopped. */
  get wet() {
    return Boolean(this.weather?.wet) && !this.weatherStopped && this.stormPhase !== "distant";
  }

  // ---- thunderstorm ------------------------------------------------------------------------------------------
  /** True from the first thunder until the player leaves the shelter: no station can be started or worked at, no clock runs. */
  get stormActive() {
    return this.stormPhase === "near" || this.stormPhase === "sheltered";
  }

  /** True if the storm may come before route entry `i`: after a finished station, not before the emergency and (fixed order,
   * where the next station is known) not before a case of `not_before`. The first such gap gets the storm. */
  stormFits(i) {
    const kase = this.cases[i];
    return i > 0 && Boolean(kase) && !kase.emergency && (this.freeOrder || !this.weather.storm.not_before.includes(kase.id));
  }

  /** Continuing after a finished station: does the storm come now? In free order at the first chance. */
  stormComes() {
    return this.stormPhase === "distant" && this.elevation === 0 && (this.freeOrder || this.stormFits(this.caseIndex));
  }

  /** Thunder is heard (emits "storm"): the next station is not started, the clocks stand still. */
  startStorm() {
    this.stormPhase = "near";
    this.started = false;
    this.canopyTime = 0;
    this.emit("storm");
    this.emit("say", this.weather.storm.warn_text, "danger", 8);
  }

  /** Where to go in the storm, for the yellow line, the beacon, the task panel and "Guide me", or null: {x, z (in front of the
   * shelter's door), label, text, path: [{x, z}] from the last finished station along the route's own line, by the shorter way}. */
  get stormGoal() {
    if (this.stormPhase !== "near" || this.finished) return null;
    const { approach, label } = this.shelter;
    const last = this.freeOrder ? this.played.at(-1) : this.caseIndex - 1;
    const point = ({ x, z }) => ({ x, z });
    const to = [point(this.start), point(approach)];
    const at = (i) => point(this.stations[i].approach);
    let path = [at(last), ...to];
    if (!this.cases[last].emergency) {
      const regular = this.cases.flatMap((kase, i) => (kase.emergency ? [] : [i]));
      const n = regular.indexOf(last);
      const length = (points) => points.slice(1).reduce((sum, p, i) => sum + Math.hypot(p.x - points[i].x, p.z - points[i].z), 0);
      const back = [...regular.slice(0, n + 1).reverse().map(at), ...to];
      const on = [...regular.slice(n).map(at), ...to];
      path = length(on) < length(back) ? on : back;
    }
    return { x: approach.x, z: approach.z, label, text: this.weather.storm.go_text, path };
  }

  /** True if the player at (x, z) can get into the shelter from here. */
  atShelter(x, z) {
    return this.targetDistance(this.shelter, x, z) <= this.shelter.reach_m;
  }

  /** What E does during the storm: "shelter" (get in), "storm" (work at a station, see stormWork), or as always a touch
   * or an inspection. A live part within reach is a touch at every station, also now. */
  stormAction(hit, x, z) {
    const part = this.livePartOf(hit);
    if (part?.victim && this.touchPart(hit, x, z)) return { kind: "touch", prompt: "E: pull the casualty free by hand", part };
    const station = hit?.station ?? null;
    const near = this.atShelter(x, z);
    if (hit?.target === SHELTER_TARGET || (near && station === null)) {
      return { kind: "shelter", prompt: `${near ? "E: get" : "Move closer — get"} into the ${this.shelter.label}` };
    }
    if (!hit) return { kind: "none", prompt: "" };
    if (part && this.touchPart(hit, x, z)) return { kind: "touch", prompt: `E: touch the ${partName(part, this.pool.voltages[part.voltage])} (LIVE)`, part };
    if (station !== null) {
      const { approach } = this.stations[station];
      if (Math.hypot(x - approach.x, z - approach.z) <= STATION_RADIUS) return { kind: "storm", prompt: `E: work at the ${hit.label}`, station };
    }
    return { kind: "inspect", prompt: `E: inspect the ${hit.label}` };
  }

  /** E at station `i` during the storm: why not now. The first E at an open station only warns, a repeat costs points once per run;
   * no life is lost. At a finished station it costs nothing. The kiosk only explains that its canopy is no shelter. */
  stormWork(i) {
    const { canopy_text, later_text, work_text, not_before } = this.weather.storm;
    const kase = this.cases[i];
    if (kase.emergency) {
      this.emit("say", canopy_text, "warning", 6);
      return;
    }
    if (not_before.includes(kase.id) && !this.passed(i)) {
      this.emit("say", later_text, "warning", 5);
      return;
    }
    const open = !this.passed(i);
    const charged = open && this.stormWarned && !this.stepFlags.has("storm");
    this.stormWarned ||= open;
    this.emit("say", charged ? `${work_text} This costs ${PENALTY.order} points.` : work_text, "danger", 6);
    if (!charged) return;
    this.stepFlags.add("storm");
    this.penalise("order", `Tried to work in the thunderstorm: ${kase.title}`, i);
    this.emit("sound", "violation");
  }

  /** Waiting under the canopy during the storm: once per visit, after CANOPY_SECONDS, why it is no safe place. */
  checkCanopy(dt, x, z) {
    const { min, max } = this.pool.layout.canopy;
    if (x < min.x || x > max.x || z < min.z || z > max.z) {
      this.canopyTime = 0;
      return;
    }
    const before = this.canopyTime;
    this.canopyTime += Math.max(dt, 0);
    if (before < CANOPY_SECONDS && this.canopyTime >= CANOPY_SECONDS) this.emit("say", this.weather.storm.canopy_text, "warning", 6);
  }

  /** The player gets into the shelter (emits "sheltered"): the question of this run opens. */
  enterShelter() {
    this.stormPhase = "sheltered";
    this.paused = true;
    this.emit("sheltered");
    this.emit("question", this.stormQuestion);
  }

  /** The question is answered: 30 minutes after the last thunder (emits "stormPassed") the work goes on. */
  leaveShelter() {
    this.stormPhase = "passed";
    this.started = !this.freeOrder;
    this.emit("stormPassed");
    this.emit("say", this.weather.storm.over_text, "success", 8);
    this.emit("sound", "success");
    if (this.started) this.askAboutWeather();
  }

  get step() {
    if (this.stormPhase === "sheltered") return this.stormQuestion;
    return this.started ? this.kase?.steps[this.stepIndex] ?? null : null;
  }

  /** Only completed stations score. */
  get score() {
    return this.results.reduce((sum, r) => sum + (r.completed ? r.points : 0), 0);
  }

  /** Station number along the route (emergencies don't count) and whether an emergency is running. In free order it is the
   * current (or suggested) station's own number; at the emergency and the end, how many are finished + 1. */
  get progress() {
    const emergency = Boolean(this.kase?.emergency);
    const done = this.cases.filter((kase, i) => !kase.emergency && this.passed(i)).length;
    const number = this.freeOrder && this.kase && !emergency ? this.stationNumber(this.caseIndex) : Math.min(done + 1, this.regularTotal);
    return { number, total: this.regularTotal, emergency };
  }

  /** Charge a penalty to a station's result (default: the current one). */
  penalise(kind, text, index = this.caseIndex) {
    const result = this.results[Math.min(index, this.results.length - 1)];
    result.points = Math.max(0, result.points - PENALTY[kind]);
    result.events.push({ kind, text, penalty: PENALTY[kind] });
  }

  atStation(x, z) {
    const a = this.station?.approach;
    return Boolean(a) && Math.hypot(x - a.x, z - a.z) <= STATION_RADIUS;
  }

  /** Live parts currently energised, with their voltage level. */
  *liveParts() {
    for (const part of this.background) yield part;
    for (let i = 0; i < this.stations.length; i++) {
      for (const part of this.stations[i].live) {
        if (part.deenergisable && this.deenergised.has(i)) continue;
        yield part;
      }
    }
  }

  // ---- inventory -------------------------------------------------------------------------------------------
  toggleItem(id) {
    if (this.equipped.has(id)) {
      this.equipped.delete(id);
      if (this.held === id) this.hold(this.toolSlots[0] ?? null); // put down: the next carried tool, or an empty hand
      return false;
    }
    this.equipped.add(id);
    const item = this.items[id];
    if (item?.kind === "tool" && !this.held) this.hold(id); // the first tool taken goes into the empty hand
    if (item?.unsafe) {
      this.emit("say", `Unsuitable: ${item.unsafe}`, "danger", 6);
      this.emit("sound", "violation");
      const key = `${this.caseIndex}:${id}`;
      if (!this.unsafeWarned.has(key)) {
        this.unsafeWarned.add(key);
        this.penalise("unsafe_item", `Picked ${item.label}: ${item.unsafe}`);
      }
    }
    return true;
  }

  unsafeEquipped() {
    return [...this.equipped].filter((id) => this.items[id]?.unsafe);
  }

  missing(ids) {
    return ids.filter((id) => !this.equipped.has(id));
  }

  labels(ids) {
    return ids.map((id) => this.items[id]?.label ?? id);
  }

  // ---- tool in hand -----------------------------------------------------------------------------------------
  /** Carried tools in slot order: the equipped items of kind "tool", in the pool's item order (slot n = key n).
   * PPE never takes a slot. */
  get toolSlots() {
    return this.pool.items.filter((item) => item.kind === "tool" && this.equipped.has(item.id)).map((item) => item.id);
  }

  /** Put tool `id` (a carried tool, or null = empty hand) in the hand; emits "held" with the id when it changes. */
  hold(id) {
    const next = id && this.equipped.has(id) && this.items[id]?.kind === "tool" ? id : null;
    if (next === this.held) return this.held;
    this.held = next;
    this.emit("held", next);
    return next;
  }

  /** Key Q (Quake's next weapon): hold the next carried tool in slot order (the 1-9 order of toolSlots, as the wheel),
   * wrapping from the last to the first; an empty hand takes slot 1. No tools carried: no-op (no event). */
  nextTool() {
    const slots = this.toolSlots;
    if (!slots.length) return this.held;
    return this.hold(slots[(slots.indexOf(this.held) + 1) % slots.length]);
  }

  /** Key 1-9: hold the tool in slot `n` (1-based). An empty slot or no tools gives feedback and keeps the hand. */
  selectSlot(n) {
    const slots = this.toolSlots;
    if (!slots.length) {
      this.emit("say", "You carry no tools: press I and take one.", "info", 3);
    } else if (!slots[n - 1]) {
      this.emit("say", `Slot ${n} is empty: you carry ${slots.length} tool${slots.length === 1 ? "" : "s"} (keys 1-${slots.length}).`, "info", 3);
    } else {
      this.hold(slots[n - 1]);
    }
    return this.held;
  }

  /** Mouse wheel: the next (`direction` > 0) or previous carried tool, wrapping round. */
  cycleTool(direction) {
    const slots = this.toolSlots;
    if (!slots.length) {
      this.emit("say", "You carry no tools: press I and take one.", "info", 3);
      return this.held;
    }
    const at = slots.indexOf(this.held);
    const step = direction < 0 ? -1 : 1;
    const next = at < 0 ? (step > 0 ? 0 : slots.length - 1) : (at + step + slots.length) % slots.length;
    return this.hold(slots[next]);
  }

  /** Worst zone verdict at (x, z) with the current equipment ("ok", "warning", "violation_…"). No side effects. */
  verdictAt(x, z) {
    let worst = "ok";
    for (const part of this.liveParts()) {
      const verdict = judge(this.distanceTo(x, z, part), this.pool.voltages[part.voltage], this.equipped);
      if (VERDICT_RANK[verdict] > VERDICT_RANK[worst]) worst = verdict;
    }
    return worst;
  }

  /** Distance from the player at (x, z), at the current elevation, to a live part (zones.js rule). */
  distanceTo(x, z, part) {
    return distanceToBox(x, z, part.box, undefined, undefined, this.elevation);
  }

  /** True while `part` is energised (the rule of liveParts: a deenergisable part dies with its station). */
  isLive(part) {
    return !(part.deenergisable && part.stationIndex !== undefined && this.deenergised.has(part.stationIndex));
  }

  /** True once insulating covers are on `part`: the step on its `coveredBy` target at its station is done (C05). */
  covered(part) {
    return Boolean(part.coveredBy) && this.actedTargets.has(`${part.stationIndex}:${part.coveredBy}`);
  }

  /** True if touching `part` now is contact with a live conductor: energised and not behind insulating covers. */
  touchable(part) {
    return this.isLive(part) && !this.covered(part);
  }

  /** The live part `hit` aims at: `hit.live` indexes its station's live parts (the background's for station null);
   * a casualty's hit box (target `victim`) means the casualty. Null for anything else. */
  livePartOf(hit) {
    if (!hit) return null;
    const parts = hit.station === null || hit.station === undefined ? this.background : this.stations[hit.station]?.live;
    if (!parts) return null;
    if (Number.isInteger(hit.live)) return parts[hit.live] ?? null;
    return hit.target ? parts.find((p) => p.victim && p.target === hit.target) ?? null : null;
  }

  /** The energised, uncovered live part `hit` aims at within TOUCH_REACH_M of the body surface at (x, z), or null:
   * E on it is touching it (at any station, see groundAction). */
  touchPart(hit, x, z) {
    const part = this.livePartOf(hit);
    return part && this.touchable(part) && this.distanceTo(x, z, part) <= TOUCH_REACH_M ? part : null;
  }

  // ---- per-frame update --------------------------------------------------------------------------------------
  /** Check the player's position at (x, z); `bumped`: the movement was stopped by an obstacle this frame (contact
   * rule, see CONTACT_M). Returns {nearest, verdict} for the HUD. */
  update(dt, x, z, bumped = false) {
    this.tick(dt);
    this.warningTimer = Math.max(0, this.warningTimer - dt);
    let nearest = null;
    let worst = { verdict: "ok" };
    let contact = null; // the nearest touchable part within CONTACT_M, if the player bumped into something
    for (const part of this.liveParts()) {
      const level = this.pool.voltages[part.voltage];
      const distance = this.distanceTo(x, z, part);
      const verdict = judge(distance, level, this.equipped);
      if (bumped && distance <= CONTACT_M && (!contact || distance < contact.distance) && !this.covered(part)) {
        contact = { part, level, distance, touched: true };
      }
      if (!nearest || distance < nearest.distance) {
        nearest = { label: partName(part, level), distance, zone: classify(distance, level), victim: part.victim };
      }
      if (VERDICT_RANK[verdict] > VERDICT_RANK[worst.verdict]) worst = { verdict, part, level, distance };
    }
    if (nearest && nearest.distance > 6) nearest = null;

    if (this.dying) {
      this.deathTime = Math.max(0, this.deathTime - Math.max(dt, 0));
      if (this.deathTime === 0 && !this.finished) this.respawn();
      return { nearest, verdict: worst.verdict };
    }
    if (this.paused || this.finished) return { nearest, verdict: worst.verdict };
    if (this.started && this.atStation(x, z)) this.arrived = true;
    if (this.stormPhase === "near") this.checkCanopy(dt, x, z);

    if (worst.verdict === "ok") {
      this.lastZoneLabel = null;
    } else if (worst.verdict === "violation_live_zone") {
      this.electrocute(worst, x, z);
    } else if (contact) {
      this.electrocute(contact, x, z); // bumped into the collider of an energised part: contact
    } else {
      if (this.lastZoneLabel !== worst.part.label) {
        this.lastZoneLabel = worst.part.label;
        this.emit("vicinity", partName(worst.part, worst.level), worst.verdict === "violation_no_ppe");
        const advice = worst.verdict === "warning"
          ? `keep at least ${worst.level.dv_m} m unless your task needs you here.`
          : `without ${this.labels(this.missing(worst.level.required_ppe)).join(", ")}: step back.`;
        this.emit("say", `Vicinity zone of ${partName(worst.part, worst.level)}: ${advice}`, "warning", 3);
      }
      if (worst.verdict === "violation_no_ppe") this.noPpe(worst);
      if (this.warningTimer === 0) {
        this.emit("sound", "warning");
        this.warningTimer = WARNING_INTERVAL;
      }
    }
    if (!this.dying) this.checkFires(x, z); // an electrocution in this frame wins: one life only
    return { nearest, verdict: worst.verdict };
  }

  // ---- fire ------------------------------------------------------------------------------------------------------
  /** True while the fire of station `index` burns: it has one and the step on its `out` target is not done. */
  fireBurns(index) {
    const fire = this.stations[index]?.fire;
    return Boolean(fire) && !this.actedTargets.has(`${index}:${fire.out}`);
  }

  /** The nearest burning fire to the player at (x, z): {index, fire, distance} (body surface to the flames' box, as
   * the zone rule), or null. No side effects. */
  nearestFire(x, z) {
    let nearest = null;
    this.stations.forEach((station, index) => {
      if (!this.fireBurns(index)) return;
      const distance = distanceToBox(x, z, station.fire.box, undefined, undefined, this.elevation);
      if (!nearest || distance < nearest.distance) nearest = { index, fire: station.fire, distance };
    });
    return nearest;
  }

  /** The heat of a fire (pool.fire): within `burn_m` of the flames the clothes catch fire; within `heat_m` a warning
   * per entry; the first entry at a station is free, a later one costs points once per station. */
  checkFires(x, z) {
    const limits = this.pool.fire;
    const near = limits ? this.nearestFire(x, z) : null;
    if (!near || near.distance > limits.heat_m) {
      this.heatAt = null;
      return;
    }
    if (near.distance <= limits.burn_m) {
      this.burn(near, x, z);
      return;
    }
    if (this.heatAt !== near.index) {
      this.heatAt = near.index;
      this.emit("heat", near.fire.label);
      const charged = this.heatWarned.has(near.index) && !this.heatCharged.has(near.index);
      this.heatWarned.add(near.index);
      const back = this.stepBackFrom(near);
      this.emit("say", charged
        ? `Too close to the ${near.fire.label} again: the heat can burn you. ${back} This costs ${PENALTY.heat} points.`
        : `Too close to the ${near.fire.label}: the heat can burn you. ${back}`, "warning", 4);
      if (charged) {
        this.heatCharged.add(near.index);
        this.penalise("heat", `Went closer than ${limits.heat_m} m to the ${near.fire.label} again: its heat can burn you.`, near.index);
      }
    }
    if (this.warningTimer === 0) {
      this.emit("sound", "warning");
      this.warningTimer = WARNING_INTERVAL;
    }
  }

  /** "Step back." from a fire; while the current step puts it out, with that step's working distance from the body
   * surface (min_m and max_m are from the body centre). */
  stepBackFrom({ index, fire }) {
    const step = this.step;
    if (index !== this.caseIndex || step?.type !== "use" || step.target !== fire.out) return "Step back.";
    return `Step back: work from ${fromBody(step.min_m)} to ${fromBody(step.max_m)} m.`;
  }

  /**
   * The player got into the flames: the clothes catch fire. One life is lost and the same sequence as an electrocution
   * runs (DEATH_SECONDS, then the respawn); the last life ends the game.
   * Emits "burned" with {name, text, advice, point (on the flames), player {x, z}, lives, gameOver}.
   */
  burn({ index, fire }, x, z) {
    const text = `you got into the flames of the ${fire.label} and your clothes caught fire. Keep away from flames.`;
    this.penalise("burned", `CLOTHES ON FIRE: ${text}`, index);
    this.lives -= 1;
    this.heatAt = null;
    this.lastZoneLabel = null;
    this.deathTime = DEATH_SECONDS;
    this.burning = true;
    const gameOver = this.lives <= 0;
    this.emit("lives", this.lives);
    this.emit("burned", {
      name: fire.label, text, advice: BURN_ADVICE, point: strikePoint(x, z, fire.box, this.elevation), player: { x, z }, lives: this.lives, gameOver,
    });
    this.emit("alarm");
    this.emit("sound", "violation");
    if (gameOver) {
      this.emit("say", `CLOTHES ON FIRE: ${BURN_ADVICE} No lives left: game over.`, "danger", 8);
      this.finished = true;
      this.gameOver = true;
      this.emit("finished", this.report());
      return;
    }
    this.emit("say", `CLOTHES ON FIRE: ${BURN_ADVICE} ${this.lives} ${this.lives === 1 ? "life" : "lives"} left.`, "danger", 7);
  }

  /** Vicinity zone without the level's PPE: a warning, and a penalty once per station and part. No push-back. */
  noPpe({ part, level }) {
    const where = part.stationIndex ?? this.caseIndex; // charged to the station where it happened
    const key = `${where}:${part.stationIndex ?? "bg"}:${part.label}`; // once per charged station and part, whatever the case
    if (this.noPpeCharged.has(key)) return;
    this.noPpeCharged.add(key);
    const missing = this.labels(this.missing(level.required_ppe));
    const text = `Entered the ${level.label} vicinity zone (${level.dv_m} m) of the ${partName(part, level)} without: ${missing.join(", ")}.`;
    this.penalise("no_ppe", text, where);
    this.emit("alarm");
    this.emit("sound", "violation");
    this.emit("say", `${text} Step back and put the PPE on.`, "danger", 6);
  }

  /**
   * The player entered a live working zone: electrocution. One life is lost and the electrocution sequence runs
   * (DEATH_SECONDS, input frozen, clocks paused), then the player respawns; the last life ends the game.
   * `touched`: by contact (a bump into its collider, or E on it), not by entering the zone at a distance.
   * Emits "electrocuted" with {name, voltage, text, point (on the part), player {x, z}, lives, gameOver}.
   */
  electrocute({ part, level, touched = false }, x, z) {
    const where = part.stationIndex ?? this.caseIndex;
    const name = partName(part, level);
    const text = level.dl_m > 0 && !touched
      ? `you came within ${level.dl_m} m of the ${name} (live working zone). A flashover needs no contact.`
      : `you touched the ${part.victim ? "" : "live "}${name}. Never touch live parts${part.victim ? " or a casualty still in contact" : ""}.`;
    this.penalise("live_zone", `ELECTROCUTED: ${text}`, where);
    this.lives -= 1;
    this.lastZoneLabel = null;
    this.deathTime = DEATH_SECONDS;
    const gameOver = this.lives <= 0;
    this.emit("lives", this.lives);
    this.emit("electrocuted", {
      name, voltage: level.label, text, point: strikePoint(x, z, part.box, this.elevation), player: { x, z }, lives: this.lives, gameOver,
    });
    this.emit("alarm");
    this.emit("sound", "zap");
    if (gameOver) {
      this.emit("say", `ELECTROCUTED (${level.label}): ${text} No lives left: game over.`, "danger", 8);
      this.finished = true;
      this.gameOver = true;
      this.emit("finished", this.report());
      return;
    }
    this.emit("say", `ELECTROCUTED (${level.label}): ${text} ${this.lives} ${this.lives === 1 ? "life" : "lives"} left.`, "danger", 7);
  }

  /** End of the electrocution or burn sequence: restart at the respawn point (the station's steps done so far stay done). */
  respawn() {
    this.deathTime = 0;
    this.elevation = 0; // back on the ground, off any ladder
    this.ladder = null;
    const advice = this.burning ? `${BURN_ADVICE} ` : ""; // again, as this message replaces the burn's
    this.burning = false;
    const p = this.respawnPoint();
    this.emit("respawn", p.x, p.z);
    this.emit("say", `You restart at ${this.arrived ? "this station" : "the last safe point of the route"}. ${advice}${this.hint(p.x, p.z)}`, "info", advice ? 9 : 5);
  }

  // ---- clocks ----------------------------------------------------------------------------------------------
  /** Run the route clock, or the emergency countdown while an emergency is active. Overlays pass dt = 0. */
  tick(dt) {
    if (this.paused || this.finished || this.dying || this.stormActive || dt <= 0) return;
    if (this.kase?.emergency) {
      this.emergencyTime = Math.max(0, this.emergencyTime - dt);
      if (this.emergencyTime === 0) this.outage();
    } else {
      this.routeTime = Math.max(0, this.routeTime - dt);
      if (this.routeTime === 0) {
        this.timeUp = true;
        this.finished = true;
        this.emit("sound", "violation");
        this.emit("say", "Time is up: the shift is over before the route was finished.", "danger", 8);
        this.emit("finished", this.report());
      }
    }
  }

  /** The emergency countdown ran out: the substation trips. No life is lost; safety is never worth skipping. */
  outage() {
    const result = this.results[this.caseIndex];
    this.outages += 1;
    result.points = 0;
    result.events.push({ kind: "outage", text: "Time out: the substation tripped (outage). Work fast, but never skip a safety step.", penalty: PENALTY.outage });
    this.emit("outage", this.kase);
    this.emit("sound", "violation");
    this.emit("say", "TIME OUT: the substation tripped. Outage!", "danger", 6);
    this.paused = true;
    this.emit("caseDone", this.kase, result);
  }

  /** Seconds left on the clock that is running now. */
  get clock() {
    return this.kase?.emergency
      ? { seconds: this.emergencyTime, total: this.emergencyTimeTotal, emergency: true }
      : { seconds: this.routeTime, total: this.routeTimeTotal, emergency: false };
  }

  // ---- step logic --------------------------------------------------------------------------------------------
  /** Equip steps complete as soon as the items are worn and nothing unsuitable is. Call every frame. */
  checkEquip() {
    const step = this.step;
    if (step?.type !== "equip" || this.paused || this.dying) return;
    if (this.missing(step.items).length === 0 && this.unsafeEquipped().length === 0) this.completeStep();
  }

  /** The player pressed E at (x, z). */
  interact(x, z) {
    const step = this.step;
    if (!this.started && !this.paused && !this.dying && !this.finished) this.emit("say", this.hint(x, z), "info", 4);
    if (!step || this.paused || this.dying) return;
    if (!this.atStation(x, z)) {
      this.emit("say", this.hint(x, z), "info", 3);
      return;
    }
    if (step.type === "choose") {
      this.paused = true;
      this.emit("question", step);
      return;
    }
    if (step.type === "equip") {
      this.emit("say", `Press I and equip: ${this.labels(this.missing(step.items)).join(", ") || "remove unsuitable items"}.`, "info", 4);
      return;
    }
    if (step.type === "use") {
      this.emit("say", `${this.toolAdvice(step)}: ${step.text}.`, "info", 4);
      return;
    }
    // interact step: the current target if it is within reach
    const goal = this.station.targets[step.target];
    const d = this.targetDistance(goal, x, z);
    if (d > step.max_m) {
      const other = this.laterStepInReach(x, z, d);
      if (other) {
        this.outOfOrder(other);
      } else {
        const away = Math.ceil((d - BODY_RADIUS_M) * 10 - 1e-6) / 10; // rounded up: never "1 m away" for more than 1 m
        this.emit("say", goal ? `Too far: the part for this step is ${away} m away, come within ${fromBody(step.max_m)} m. ${step.text}.`
          : "Move closer to the highlighted part.", "info", goal ? 4 : 2);
      }
      return;
    }
    if (this.wrongSide(step, goal, x, z, d)) {
      this.emit("say", `Wrong side: go round to the front. ${step.text}.`, "info", 3);
      return;
    }
    if (this.stepBlocked(step, d)) return;
    this.completeStep();
  }

  /** Distance from the player at (x, z) to a step target: to the footprint of its `box` if the station gives one
   * (an extended object such as a cabinet, so min_m/max_m hold on every side), else to its point. Body centre, as
   * min_m/max_m are. */
  targetDistance(goal, x, z) {
    if (!goal) return Infinity;
    if (!goal.box) return Math.hypot(x - goal.x, z - goal.z);
    const dx = Math.max(goal.box.min.x - x, 0, x - goal.box.max.x);
    const dz = Math.max(goal.box.min.z - z, 0, z - goal.box.max.z);
    return Math.hypot(dx, dz);
  }

  /** True unless the target has a `facing` (unit {x, z}) and the player at (x, z) is behind its front plane. */
  facesTarget(goal, x, z) {
    if (!goal?.facing) return true;
    return (x - goal.x) * goal.facing.x + (z - goal.z) * goal.facing.z > 0;
  }

  /** True if the player at distance `d` (within reach, not too close) stands behind the front of a target with a
   * `facing`: interact() and the X/E prompts then say "go round to the front". */
  wrongSide(step, goal, x, z, d) {
    return d >= step.min_m && !this.facesTarget(goal, x, z);
  }

  /** The prompt for an interact step on `key` (E or X): move closer, go round to the front, or the step. */
  interactPrompt(step, x, z, key) {
    const goal = this.station.targets[step.target];
    const d = this.targetDistance(goal, x, z);
    if (d > step.max_m) return `Move closer (${fromBody(step.max_m)} m) — ${step.text}`;
    if (this.wrongSide(step, goal, x, z, d)) return `Go round to the front — ${step.text}`;
    return `${key}: ${step.text}`;
  }

  /** The E prompt for a use step: go round to the front (within reach, behind a target with a `facing`), or which
   * tool to take. */
  usePrompt(step, x, z) {
    const goal = this.station.targets[step.target];
    const d = this.targetDistance(goal, x, z);
    const back = d <= step.max_m && this.wrongSide(step, goal, x, z, d);
    return back ? `Go round to the front — ${step.text}` : `${this.toolAdvice(step)} — ${step.text}`;
  }

  /** An item's label for use mid-sentence ("the dry wooden broom"): a leading capital is lowered unless the word
   * is an acronym ("CO2" stays). */
  itemName(id) {
    const label = this.items[id]?.label ?? id;
    return /^[A-Z][a-z]/.test(label) ? label[0].toLowerCase() + label.slice(1) : label;
  }

  /** The rules every interact or use step checks once the player is within its reach (distance `d` to the
   * target): not too close, nothing unsuitable equipped, nothing required missing. Emits the feedback and returns
   * true if the step is blocked. */
  stepBlocked(step, d) {
    if (d < step.min_m) {
      this.emit("say", `Too close: step back. ${step.text}.`, "warning", 3); // min_m is from the body centre; the text gives the rule
      this.flagPenalty("too_close", `Too close for: ${step.text}`);
      return true;
    }
    const unsafe = this.unsafeEquipped();
    if (unsafe.length) {
      const names = this.labels(unsafe).join(", ");
      // Already charged when the item was picked: here the step is only blocked, with a hint.
      this.emit("say", `Remove unsuitable items first: ${names} (press I).`, "warning", 4);
      return true;
    }
    const missing = this.missing(step.requires ?? []);
    if (missing.length) {
      const text = `You need: ${this.labels(missing).join(", ")}.`;
      this.emit("say", `${text} Press I to equip.`, "warning", 4);
      this.flagPenalty("missing_items", `Tried "${step.text}" without ${this.labels(missing).join(", ")}`);
      return true;
    }
    return false;
  }

  /**
   * What X does with the held tool on an aimed object `hit` (as for actionFor) with the player at (x, z) (pure, no
   * side effects). Returns {kind, prompt}: "use" (the current step wants this tool on this target: a use step, or an
   * interact step that requires the held tool), "wrongTool" (the current use step's target, with another tool),
   * "pushFree" (a casualty still in contact, within PUSH_REACH_M: never rewarded while the supply can be switched
   * off; a conductive item electrocutes), "idle" (a tool in hand, nothing to use it on), "noTool" (empty hand) or "none" (no input now).
   */
  useAction(hit, x, z) {
    if (this.finished || this.paused || this.dying) return { kind: "none", prompt: "" };
    if (!this.held) return { kind: "noTool", prompt: "" };
    const step = this.step;
    const label = this.itemName(this.held);
    if (this.liveVictim(hit, x, z, PUSH_REACH_M)) return { kind: "pushFree", prompt: `X: push the casualty free with the ${label}` };
    const onTarget = this.aimsAtStep(hit, x, z);
    if (onTarget && step.type === "use") {
      if (this.held !== step.tool) return { kind: "wrongTool", prompt: `X: use the ${label}` };
      const goal = this.station.targets[step.target];
      const d = this.targetDistance(goal, x, z);
      if (d > step.max_m) return { kind: "use", prompt: `Move closer (${fromBody(step.max_m)} m) — ${step.text}` };
      if (this.wrongSide(step, goal, x, z, d)) return { kind: "use", prompt: `Go round to the front — ${step.text}` };
      if (this.zoneBlocks(step, x, z)) return { kind: "use", prompt: `Step back out of the zone — ${step.text}` };
      return { kind: "use", prompt: `X: ${step.text}` };
    }
    if (onTarget && step.type === "interact" && step.requires.includes(this.held)) {
      return { kind: "use", prompt: this.interactPrompt(step, x, z, "X") };
    }
    return { kind: "idle", prompt: "" };
  }

  /** True if a use step with `outside_zones` is tried from inside a zone of any live part at (x, z). */
  zoneBlocks(step, x, z) {
    return Boolean(step.outside_zones) && this.verdictAt(x, z) !== "ok";
  }

  /** The energised casualty (a live part with `victim` and the `target` it covers) of the current station that
   * `hit` aims at, within `reach` metres of the player's body surface at (x, z), or null. While the supply is on,
   * the casualty is part of the circuit. */
  liveVictim(hit, x, z, reach = TOUCH_REACH_M) {
    if (!this.started || !hit?.target || hit.station !== this.caseIndex || this.deenergised.has(this.caseIndex)) return null;
    const part = this.station?.live.find((p) => p.victim && p.target === hit.target);
    return part && this.distanceTo(x, z, part) <= reach ? part : null;
  }

  /** True if `hit` means the current interact/use step's target at this station (the target itself, or, within
   * the step's reach, any mesh of the station: see groundAction). */
  aimsAtStep(hit, x, z) {
    const step = this.step;
    if (!hit || hit.station !== this.caseIndex || !this.atStation(x, z)) return false;
    if (step?.type !== "interact" && step?.type !== "use") return false;
    if (hit.target === step.target) return true;
    return this.targetDistance(this.station.targets[step.target], x, z) <= step.max_m;
  }

  /**
   * The player pressed X while aiming at `hit` (see useAction). A use step completes with its tool from within
   * [min_m, max_m] of its target and the step's other rules (stepBlocked); an interact step that requires the held
   * tool works as with E. The wrong tool, an empty hand or nothing to use it on gives feedback; using an unsuitable
   * (distractor) tool on the target is charged once per step. Returns the action.
   */
  useHeldTool(hit, x, z) {
    const action = this.useAction(hit, x, z);
    const step = this.step;
    const label = this.itemName(this.held);
    if (action.kind === "use" && step.type === "interact") {
      this.interact(x, z);
    } else if (action.kind === "use") {
      const goal = this.station.targets[step.target];
      const d = this.targetDistance(goal, x, z); // to the target's footprint if it has one
      if (d > step.max_m) this.emit("say", `Move closer (${fromBody(step.max_m)} m): ${step.text}.`, "info", 3);
      else if (this.wrongSide(step, goal, x, z, d)) this.emit("say", `Wrong side: go round to the front. ${step.text}.`, "info", 3);
      else if (this.stepBlocked(step, d)) return action;
      else if (this.zoneBlocks(step, x, z)) {
        // C12: a non-contact inspection counts only from outside every zone (docs/safety-basis.md § Thermography).
        this.emit("say", `Inside the vicinity zone: step back until the distance meter is green, then press X. ${step.text}.`, "warning", 4);
        this.flagPenalty("too_close", `Took the reading from inside a vicinity zone: ${step.text}`);
      } else this.completeStep();
    } else if (action.kind === "wrongTool") {
      const item = this.items[this.held];
      this.emit("say", `Wrong tool: ${item?.unsafe ?? `the ${label} is not for this step.`} Select the ${this.labels([step.tool])[0]} (1-9 or the mouse wheel).`, "warning", 5);
      this.emit("sound", "violation");
      if (item?.unsafe) this.flagPenalty("unsafe_item", `Used the ${label}: ${item.unsafe}`, `${this.kase.id}:${this.stepIndex}:use:${this.held}`);
    } else if (action.kind === "pushFree") {
      // docs/safety-basis.md § 8: an insulating object is the last resort, only if the supply cannot be switched off;
      // the pool marks each item's `electrical` behaviour.
      const item = this.items[this.held];
      if (item?.electrical === "conductive") {
        const part = this.liveVictim(hit, x, z, PUSH_REACH_M);
        this.electrocute({ part, level: this.pool.voltages[part.voltage] }, x, z);
        if (!this.finished) this.emit("say", `The ${label} conducts: it put you in the casualty's circuit. Switch off at the main switch first.`, "danger", 7);
      } else {
        const wet = this.wet;
        const text = item?.electrical === "insulating"
          ? wet ? `In this weather the broom may be wet and then does not insulate reliably. The main switch is within reach: switch it off first.` : `The ${label} insulates, but pushing a casualty free with it is a last resort, only if the supply cannot be switched off. The main switch is within reach: switch it off first.`
          : `The ${label} is not a rescue object: never push a casualty with it. Switch off at the main switch first.`;
        this.emit("say", text, "warning", 6);
        this.flagPenalty("order", `Tried to push the casualty free with the ${label} while the supply could be switched off`, `${this.kase.id}:pushFree`);
      }
    } else if (action.kind === "noTool") {
      this.emit("say", "Nothing in hand: select a tool with 1-9 or the mouse wheel (press I to take tools).", "info", 3);
    } else if (action.kind === "idle") {
      const now = this.idleAdvice(x, z);
      this.emit("say", now || `Nothing to use the ${label} on here.`, "info", now ? 4 : 2);
    }
    return action;
  }

  /** What to do instead of X with the tool in hand at the current station, or "" elsewhere. The same words for every
   * tool, so that they never tell whether it is the right one for a later step. */
  idleAdvice(x, z) {
    if (this.stormActive) return this.weather.storm.go_text;
    const step = this.step;
    if (!step || !this.atStation(x, z)) return "";
    if (step.type === "choose") return "First decide: press E to answer the question.";
    return `${step.type === "use" ? "Not here" : "Not yet"}. Now: ${step.text}.`;
  }

  /** The player tried a later step's target. Parts can sit 0.4 m apart, so a first press may be a near-miss:
   * warn, and charge only a repeat. */
  outOfOrder(other) {
    const key = `${this.caseIndex}:${this.stepIndex}:${other.target}`;
    if (this.orderWarned.has(key)) {
      this.emit("say", `Out of order. Now: ${this.step.text}.`, "warning", 4);
      this.flagPenalty("order", `Out of order: tried "${other.text}" first`);
    } else {
      this.orderWarned.add(key);
      this.emit("say", `Not yet: that is a later step. Now: ${this.step.text}.`, "warning", 4);
    }
  }

  /**
   * What E does on an aimed object `hit` = {station: route index or null, target: step target name or null,
   * label, info} with the player at (x, z) (pure, no side effects). Returns {kind, prompt}:
   * "decide" (a question step at this station: E opens it whatever is aimed at), "step" (the current step's
   * target), "later" (a later step's target at this station: the order rule applies), "climb" (the ladder of a
   * later climb step: the order rule applies, but the player does climb, and the zone rule judges the height),
   * "climbDown" (on a ladder, anything but the current step), "inspect" (plain equipment, or anything away from the
   * current station: info only), "touch" (with `part`: a casualty still in contact within arm's reach, see
   * liveVictim, or any energised, uncovered live part within TOUCH_REACH_M, see touchPart, unless E there means the
   * current step: touching it is an electrocution), "start" (free order, with `station`: E starts that station, see
   * startAt), "shelter" and "storm" (with `station`; only during a thunderstorm, see stormAction), or "none".
   */
  actionFor(hit, x, z) {
    const action = this.groundAction(hit, x, z);
    // On a ladder, E acts on the current step (or opens its question); anything else means climbing down.
    // Touching a live part from the ladder is still touching it.
    if (this.elevation > 0 && !this.finished && !this.paused && !this.dying && action.kind !== "step" && action.kind !== "decide" && action.kind !== "touch") {
      return { kind: "climbDown", prompt: "E or C: climb down the ladder" };
    }
    return action;
  }

  groundAction(hit, x, z) {
    if (this.finished || this.paused || this.dying) return { kind: "none", prompt: "" };
    if (this.stormActive) return this.stormAction(hit, x, z);
    const step = this.step;
    const here = this.atStation(x, z);
    // A casualty still in contact within arm's reach: E means grabbing them (before any question at the station).
    const victim = here ? this.liveVictim(hit, x, z) : null;
    if (victim) return { kind: "touch", prompt: "E: pull the casualty free by hand", part: victim };
    const start = this.startAt(hit, x, z);
    if (start !== null) {
      const part = this.livePartOf(hit);
      if (part?.victim && this.touchPart(hit, x, z)) return { kind: "touch", prompt: "E: pull the casualty free by hand", part };
      return { kind: "start", prompt: `E: start station ${this.stationNumber(start)} — ${this.cases[start].title}`, station: start };
    }
    if (here && step?.type === "choose") return { kind: "decide", prompt: `E: decide — ${step.text}` };
    if (!hit) return { kind: "none", prompt: "" };
    if (here && hit.station === this.caseIndex && hit.target) {
      if (step?.type === "use" && step.target === hit.target) return { kind: "step", prompt: this.usePrompt(step, x, z) };
      if (step?.type === "interact" && step.target === hit.target) return { kind: "step", prompt: this.interactPrompt(step, x, z, "E") };
      const later = this.kase.steps.slice(this.stepIndex + 1).find((s) => s.type === "interact" && s.target === hit.target);
      if (later && later.climb_to_m > 0 && this.elevation === 0) return { kind: "climb", prompt: `E: ${later.text}`, step: later };
      if (later && this.elevation === 0) return { kind: "later", prompt: `E: use the ${hit.label}`, step: later };
    }
    // Close to the current target, any mesh of this station (housing, a part) means the step: a target nearer
    // than the camera offset may be impossible to put under the crosshair.
    // The same for use steps on a target with a footprint or a front, so from behind a housing that hides the target
    // (C11) the prompt still says to go round to the front, whatever is in hand. Other use steps (a long reach such
    // as the C12 camera) keep "inspect" on the station's other meshes.
    if (here && hit.station === this.caseIndex && (step?.type === "interact" || step?.type === "use")) {
      const goal = this.station.targets[step.target];
      const shaped = step.type === "interact" || Boolean(goal?.box || goal?.facing);
      if (goal && shaped && this.targetDistance(goal, x, z) <= step.max_m) {
        return { kind: "step", prompt: step.type === "use" ? this.usePrompt(step, x, z) : this.interactPrompt(step, x, z, "E") };
      }
    }
    // An energised live part (or casualty) within arm's reach, at any station: E means touching it.
    const live = this.touchPart(hit, x, z);
    if (live) return { kind: "touch", prompt: `E: touch the ${partName(live, this.pool.voltages[live.voltage])} (LIVE)`, part: live };
    return { kind: "inspect", prompt: `E: inspect the ${hit.label}` };
  }

  /** The player pressed E while aiming at `hit` (see actionFor); without a hit, the old position-based interact. */
  interactWith(hit, x, z) {
    const action = this.actionFor(hit, x, z);
    if (action.kind === "decide" || action.kind === "step" || (action.kind === "none" && !hit)) {
      this.interact(x, z);
    } else if (action.kind === "start") {
      this.startStation(action.station);
    } else if (action.kind === "shelter") {
      if (this.atShelter(x, z)) this.enterShelter();
      else this.emit("say", `Move closer to the ${this.shelter.label}.`, "info", 3);
    } else if (action.kind === "storm") {
      this.stormWork(action.station);
    } else if (action.kind === "touch") {
      this.electrocute({ part: action.part, level: this.pool.voltages[action.part.voltage], touched: true }, x, z);
    } else if (action.kind === "later") {
      this.outOfOrder(action.step);
    } else if (action.kind === "climb") {
      this.climbEarly(action.step, x, z);
    } else if (action.kind === "climbDown") {
      this.climbDown(x, z);
    } else if (action.kind === "inspect") {
      this.emit("say", `${hit.label[0].toUpperCase()}${hit.label.slice(1)}: ${hit.info}${this.otherStationNote(hit)}`, "info", 6);
    }
    return action;
  }

  // ---- ladders ----------------------------------------------------------------------------------------------
  /** Put the player on (climb_to_m > 0) or off (0) the ladder of `step` at the current station; emits "climb" with
   * {elevation, x, z, station, target}: where the player now stands (the ladder's stand, or its foot). */
  climb(step) {
    const station = this.station;
    const foot = station.targets[step.target];
    const up = step.climb_to_m > 0;
    const spot = up ? station.stands?.[step.target] ?? foot : foot;
    this.elevation = step.climb_to_m;
    this.ladder = up ? { station: this.caseIndex, target: step.target } : null;
    this.emit("climb", { elevation: this.elevation, x: spot.x, z: spot.z, station: this.caseIndex, target: step.target });
  }

  /**
   * E on the ladder of a later climb step. Climbing is never blocked by the order: the order rule warns (and charges
   * a repeat), and the player climbs; if the station is still live, the zone rule at the new height decides. The
   * ladder itself must be at hand: the items rule (unsafe items, missing ladder) applies as for any step.
   */
  climbEarly(step, x, z) {
    if (this.paused || this.dying || this.elevation > 0) return;
    const goal = this.station.targets[step.target];
    if (this.targetDistance(goal, x, z) > step.max_m) {
      this.emit("say", `Move closer (${fromBody(step.max_m)} m) to the ladder.`, "info", 2);
      return;
    }
    const unsafe = this.unsafeEquipped();
    if (unsafe.length) {
      this.emit("say", `Remove unsuitable items first: ${this.labels(unsafe).join(", ")} (press I).`, "warning", 4);
      return;
    }
    const missing = this.missing(step.requires);
    if (missing.length) {
      this.emit("say", `You need: ${this.labels(missing).join(", ")}. Press I to equip.`, "warning", 4);
      this.flagPenalty("missing_items", `Tried "${step.text}" without ${this.labels(missing).join(", ")}`);
      return;
    }
    this.outOfOrder(step);
    this.climb(step);
  }

  /** Leave the ladder (C, or E on anything but the current step): completes the current climb-down step, otherwise
   * just returns to the ladder's foot. */
  climbDown(x, z) {
    if (this.elevation === 0 || this.paused || this.dying || this.finished) return;
    const step = this.step;
    if (step?.type === "interact" && step.climb_to_m === 0) {
      this.interact(x, z);
      if (this.elevation === 0) return;
    }
    const kase = this.cases[this.ladder.station];
    const down = kase.steps.find((s) => s.target === this.ladder.target && s.climb_to_m === 0) ?? { target: this.ladder.target, climb_to_m: 0 };
    this.climb(down);
    this.emit("say", "Back on the ground.", "info", 2);
  }

  /**
   * A later interact step of the current case whose target is within that step's reach and closer than the
   * current target (distance `d`): pressing E there means the player is doing the steps out of order.
   */
  laterStepInReach(x, z, d) {
    const current = this.step;
    return this.kase.steps.slice(this.stepIndex + 1).find((s) => {
      if (s.type !== "interact" || s.target === current.target) return false;
      const pos = this.station.targets[s.target];
      if (!pos) return false;
      const ds = this.targetDistance(pos, x, z);
      return ds <= s.max_m && ds < d;
    }) ?? null;
  }

  /** Charge a penalty once per key (default: once per step and kind). */
  flagPenalty(kind, text, key = `${this.kase.id}:${this.stepIndex}:${kind}`) {
    if (this.stepFlags.has(key)) return;
    this.stepFlags.add(key);
    this.penalise(kind, text);
    this.emit("sound", "violation");
  }

  /** Answer the open question; returns {correct, explanation, answer}. The step completes either way. */
  answer(index) {
    const step = this.step;
    if (step?.type !== "choose") throw new Error("no question is open");
    const correct = index === step.answer;
    if (!correct) this.penalise("wrong_answer", `${step.question} You chose: ${step.options[index]}`);
    this.emit("sound", correct ? "success" : "violation");
    return { correct, explanation: step.explanation, answer: step.options[step.answer] };
  }

  /** Close the question dialog and move on. */
  closeQuestion() {
    this.paused = false;
    this.completeStep();
  }

  completeStep() {
    if (this.stormPhase === "sheltered") {
      this.leaveShelter();
      return;
    }
    const step = this.step;
    const kase = this.kase;
    const acted = step.type === "interact" || step.type === "use";
    let isolated = "";
    if (kase.deenergised_by === step.id) {
      this.deenergised.add(this.caseIndex);
      // A station may keep exposed parts live after its isolation step (C10: the main switch frees the casualty, but
      // without the five safety rules the busbars are still treated as live).
      const stillLive = this.station.live.some((p) => !p.deenergisable);
      isolated = stillLive ? "Other exposed parts at this station stay live: keep your distance from them." : "The station's live parts are now isolated.";
    }
    if (acted) {
      this.actedTargets.add(`${this.caseIndex}:${step.target}`);
      if (step.climb_to_m !== undefined && step.climb_to_m !== null) this.climb(step);
      this.emit("effect", this.caseIndex, step.target);
      // One message: the step's done_text, with the isolation note appended when this step isolates the station.
      this.emit("say", isolated ? `${step.done_text} ${isolated}` : step.done_text, "success", 4);
    } else {
      if (step.type === "equip") this.emit("say", "Equipment complete.", "success", 2);
      if (isolated) this.emit("say", isolated, "success", 4);
      if (this.stepIndex === 0 && this.weatherAsked.has(this.caseIndex)) this.stopWeather();
    }
    this.emit("sound", "success");
    this.stepIndex += 1;
    if (this.stepIndex >= kase.steps.length) {
      this.results[this.caseIndex].completed = true;
      this.paused = true;
      this.emit("caseDone", kase, this.results[this.caseIndex]);
    }
  }

  /** Free order: the entry after the one just finished: the emergency once EMERGENCY_AFTER stations are finished, else the
   * first open station as a suggestion (the player starts any), or the end of the route. */
  chooseNext() {
    this.played.push(this.caseIndex);
    const open = this.openStations;
    const alarm = this.emergencyIndex >= 0 && !this.passed(this.emergencyIndex)
      && this.regularTotal - open.length >= Math.min(EMERGENCY_AFTER, this.regularTotal);
    this.started = alarm || !open.length;
    return alarm ? this.emergencyIndex : open[0] ?? this.cases.length;
  }

  /** Continue after the case summary. */
  nextCase() {
    this.paused = false;
    this.caseIndex = this.freeOrder ? this.chooseNext() : this.caseIndex + 1;
    this.stepIndex = 0;
    this.arrived = false;
    if (this.caseIndex >= this.cases.length) {
      this.finished = true;
      this.emit("finished", this.report());
    } else if (this.kase.emergency) {
      this.emit("emergency", this.kase, this.emergencyTime);
    } else if (this.stormComes()) {
      this.startStorm();
    } else if (this.started) {
      this.askAboutWeather();
    }
  }

  /**
   * The final report. percent = rounded share of the maximum; passed = no game over, no time-out, every station and
   * the emergency completed and percent >= passPercent (pool.pass_percent, the one source of the pass mark).
   * `cases` is in the order played (free order: then the entries that were not finished, in route order).
   */
  report() {
    const max = this.cases.length * 100;
    const percent = Math.round((100 * this.score) / max);
    const completed = this.results.filter((r) => r.completed).length;
    const passPercent = this.pool.pass_percent;
    const order = this.cases.map((_, i) => i);
    if (this.freeOrder) order.sort((a, b) => (this.passed(b) ? 1 : 0) - (this.passed(a) ? 1 : 0) || (this.passed(a) ? this.played.indexOf(a) - this.played.indexOf(b) : a - b));
    const count = (kind) => this.results.reduce((n, r) => n + r.events.filter((e) => e.kind === kind).length, 0);
    return {
      seed: this.seed,
      ...(this.weather ? { weather: this.weather.id } : {}),
      score: this.score,
      max,
      percent,
      passPercent,
      passed: !this.gameOver && !this.timeUp && completed === this.cases.length && percent >= passPercent,
      lives: this.lives,
      maxLives: MAX_LIVES,
      gameOver: this.gameOver,
      timeUp: this.timeUp,
      outages: this.outages,
      electrocutions: count("live_zone"),
      burns: count("burned"),
      routeTimeLeft: Math.round(this.routeTime),
      completed,
      cases: order.map((i) => ({
        ...this.results[i],
        recommendation: this.cases[i].recommendation,
        common_mistake: this.cases[i].common_mistake,
      })),
    };
  }

  /** Text for the HUD legend's bottom line. */
  hint(x, z) {
    if (this.finished) return "Route complete.";
    if (this.stormActive) return this.weather.storm.go_text;
    if (!this.started) return `Choose a station: go there, aim at it and press E. Still open: ${this.openStations.map((i) => this.stationNumber(i)).join(", ")}.`;
    const step = this.step;
    if (!step) return "";
    const ladder = this.elevation > 0
      ? `On the ladder (${this.elevation} m): movement is locked; C or E climbs down. ` : "";
    if (this.elevation > 0 && step.type === "interact" && step.climb_to_m === 0) return "On the ladder: press C or E to climb down.";
    if (ladder) return ladder + this.groundHint(x, z, step);
    return this.groundHint(x, z, step);
  }

  groundHint(x, z, step) {
    if (!this.atStation(x, z)) {
      return this.kase.emergency
        ? "EMERGENCY: go to the control kiosk (blue beacon)."
        : this.freeOrder ? `Go back to station ${this.progress.number}: ${this.kase.title}.`
          : `Follow the yellow line to station ${this.progress.number}.`;
    }
    if (step.type === "equip") {
      const unsafe = this.unsafeEquipped();
      if (unsafe.length) return `Remove unsuitable items: ${this.labels(unsafe).join(", ")} (press I).`;
      return `Press I and equip: ${this.labels(this.missing(step.items)).join(", ")}.`;
    }
    if (step.type === "choose") return "Press E to answer the question.";
    const unsafe = this.unsafeEquipped();
    if (unsafe.length) return `Remove unsuitable items: ${this.labels(unsafe).join(", ")} (press I).`;
    if (step.type === "use") return `${this.toolAdvice(step)} at the highlighted part.`;
    return "Go to the highlighted part and press E.";
  }

  /** How to get a use step's tool working: take it (I), select it (1-9 / wheel), or press X. */
  toolAdvice(step) {
    const label = this.labels([step.tool])[0];
    if (!this.equipped.has(step.tool)) return `Press I and take the ${label}, then press X`;
    if (this.held !== step.tool) return `Select the ${label} (1-9 or the mouse wheel) and press X`;
    return `Press X with the ${label}`;
  }
}

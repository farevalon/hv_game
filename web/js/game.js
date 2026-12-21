// Game rules: route through the selected cases, steps, safety zones, PPE/tools, penalties and the final report.
// Pure logic (no three.js, no DOM): stations are plain data, results are reported through events.
import { distanceToBox, judge, classify, REACH_HEIGHT_M } from "./zones.js";

export const PENALTY = { live_zone: 40, no_ppe: 20, wrong_answer: 15, missing_items: 10, unsafe_item: 10, order: 5, too_close: 5, outage: 100 };
export const EMERGENCY_AFTER = 2; // the emergency interrupts the route after this many completed stations
export const MAX_LIVES = 3; // electrocution (entering a live working zone) costs one life; none left = game over
export const STATION_RADIUS = 5.0; // metres from the station's approach point where its steps can be done
export const DEATH_SECONDS = 3.2; // electrocution sequence: input frozen, clocks paused, then respawn
const WARNING_INTERVAL = 1.2;
const VERDICT_RANK = { ok: 0, warning: 1, violation_no_ppe: 2, violation_live_zone: 3 };

/** Name of a live part with its voltage, without repeating the voltage if the label already has it. */
export function partName(part, level) {
  return part.label.includes(level.label) ? part.label : `${level.label} ${part.label}`;
}

/** Seconds allowed for a list of cases: a base plus a fixed time per step (more steps, more time). */
export function allowedSeconds(cases, base, perStep) {
  return base + perStep * cases.reduce((n, kase) => n + kase.steps.length, 0);
}

/** The point of a box closest to the raised hand of a person at (x, z) with the feet `elevation` m above the ground:
 * where the arc strikes from. */
export function strikePoint(x, z, box, elevation = 0) {
  const clamp = (v, lo, hi) => Math.min(Math.max(v, lo), hi);
  return { x: clamp(x, box.min.x, box.max.x), y: clamp(elevation + REACH_HEIGHT_M, box.min.y, box.max.y), z: clamp(z, box.min.z, box.max.z) };
}

/**
 * stations: [{live: [{label, voltage, box: {min, max}, deenergisable}], targets: {name: {x, y, z}}, approach: {x, z},
 * stands (optional): {ladderTarget: {x, z}} where the player stands while on that ladder}]
 * background: [{label, voltage, box}] (always live).
 * emergency / emergencyStation (optional): an emergency case and its station, inserted into the route after
 * EMERGENCY_AFTER stations with its own countdown. timing: pool.timing (route and emergency clocks).
 */
export class Game {
  constructor({ pool, cases, stations, background = [], seed, start, emergency = null, emergencyStation = null }) {
    this.pool = pool;
    this.items = Object.fromEntries(pool.items.map((item) => [item.id, item]));
    const timing = pool.timing ?? { route_base_s: 0, route_per_step_s: 0, emergency_base_s: 0, emergency_per_step_s: 0 };
    this.routeTime = pool.timing ? allowedSeconds(cases, timing.route_base_s, timing.route_per_step_s) : Infinity;
    this.routeTimeTotal = this.routeTime;
    this.emergencyTime = emergency ? allowedSeconds([emergency], timing.emergency_base_s, timing.emergency_per_step_s) : 0;
    this.emergencyTimeTotal = this.emergencyTime;
    cases = [...cases];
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
    this.start = { ...start };
    this.arrived = false; // reached the current station's approach area (respawn point after electrocution)
    this.deathTime = 0; // seconds left of the electrocution sequence
    this.elevation = 0; // feet above the ground (m): > 0 while on a ladder; the zone rule measures from here
    this.ladder = null; // {station, target} of the ladder the player is on
    this.orderWarned = new Set(); // "case:step:target" keys already warned about once
    this.finished = false;
    this.paused = false;
    this.listeners = {};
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

  /** True during the electrocution sequence (input frozen, clocks paused, no zone checks). */
  get dying() {
    return this.deathTime > 0;
  }

  /** Where the player restarts after electrocution: the current station's approach once reached, otherwise the
   * previous station's approach (or the route start before the first station). */
  respawnPoint() {
    if (this.arrived && this.station) return { ...this.station.approach };
    const previous = this.stations[this.caseIndex - 1];
    return previous ? { ...previous.approach } : { ...this.start };
  }

  get step() {
    return this.kase?.steps[this.stepIndex] ?? null;
  }

  /** Only completed stations score. */
  get score() {
    return this.results.reduce((sum, r) => sum + (r.completed ? r.points : 0), 0);
  }

  /** Station number along the route (emergencies don't count) and whether an emergency is running. */
  get progress() {
    const done = this.cases.slice(0, this.caseIndex).filter((kase) => !kase.emergency).length;
    return { number: Math.min(done + 1, this.regularTotal), total: this.regularTotal, emergency: Boolean(this.kase?.emergency) };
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

  // ---- per-frame update --------------------------------------------------------------------------------------
  /** Check the player's position at (x, z). Returns {nearest, verdict} for the HUD. */
  update(dt, x, z) {
    this.tick(dt);
    this.warningTimer = Math.max(0, this.warningTimer - dt);
    let nearest = null;
    let worst = { verdict: "ok" };
    for (const part of this.liveParts()) {
      const level = this.pool.voltages[part.voltage];
      const distance = this.distanceTo(x, z, part);
      const verdict = judge(distance, level, this.equipped);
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
    if (this.atStation(x, z)) this.arrived = true;

    if (worst.verdict === "ok") {
      this.lastZoneLabel = null;
    } else if (worst.verdict === "violation_live_zone") {
      this.electrocute(worst, x, z);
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
    return { nearest, verdict: worst.verdict };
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
   * Emits "electrocuted" with {name, voltage, text, point (on the part), player {x, z}, lives, gameOver}.
   */
  electrocute({ part, level }, x, z) {
    const where = part.stationIndex ?? this.caseIndex;
    const name = partName(part, level);
    const text = level.dl_m > 0
      ? `you came within ${level.dl_m} m of the ${name} (live working zone). A flashover needs no contact.`
      : `you touched the ${name}. Never touch live parts${part.victim ? " or a casualty still in contact" : ""}.`;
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

  /** End of the electrocution sequence: restart at the respawn point (the station's steps done so far stay done). */
  respawn() {
    this.deathTime = 0;
    this.elevation = 0; // back on the ground, off any ladder
    this.ladder = null;
    const p = this.respawnPoint();
    this.emit("respawn", p.x, p.z);
    this.emit("say", `You restart at ${this.arrived ? "this station" : "the last safe point of the route"}. ${this.hint(p.x, p.z)}`, "info", 5);
  }

  // ---- clocks ----------------------------------------------------------------------------------------------
  /** Run the route clock, or the emergency countdown while an emergency is active. Overlays pass dt = 0. */
  tick(dt) {
    if (this.paused || this.finished || this.dying || dt <= 0) return;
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
    const d = Math.hypot(x - goal.x, z - goal.z);
    if (d > step.max_m) {
      const other = this.laterStepInReach(x, z, d);
      if (other) {
        this.outOfOrder(other);
      } else {
        this.emit("say", "Move closer to the highlighted part.", "info", 2);
      }
      return;
    }
    if (this.stepBlocked(step, d)) return;
    this.completeStep();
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
   * "idle" (a tool in hand, nothing to use it on), "noTool" (empty hand) or "none" (no input now).
   */
  useAction(hit, x, z) {
    if (this.finished || this.paused || this.dying) return { kind: "none", prompt: "" };
    if (!this.held) return { kind: "noTool", prompt: "" };
    const step = this.step;
    const label = this.items[this.held]?.label ?? this.held;
    const onTarget = this.aimsAtStep(hit, x, z);
    if (onTarget && step.type === "use") {
      if (this.held !== step.tool) return { kind: "wrongTool", prompt: `X: use the ${label}` };
      const goal = this.station.targets[step.target];
      const far = goal && Math.hypot(x - goal.x, z - goal.z) > step.max_m;
      return { kind: "use", prompt: far ? `Move closer (${step.max_m} m) — ${step.text}` : `X: ${step.text}` };
    }
    if (onTarget && step.type === "interact" && step.requires.includes(this.held)) {
      return { kind: "use", prompt: `X: ${step.text}` };
    }
    return { kind: "idle", prompt: "" };
  }

  /** True if `hit` means the current interact/use step's target at this station (the target itself, or, within
   * the step's reach, any mesh of the station: see groundAction). */
  aimsAtStep(hit, x, z) {
    const step = this.step;
    if (!hit || hit.station !== this.caseIndex || !this.atStation(x, z)) return false;
    if (step?.type !== "interact" && step?.type !== "use") return false;
    if (hit.target === step.target) return true;
    const goal = this.station.targets[step.target];
    return Boolean(goal) && Math.hypot(x - goal.x, z - goal.z) <= step.max_m;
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
    const label = this.items[this.held]?.label ?? this.held;
    if (action.kind === "use" && step.type === "interact") {
      this.interact(x, z);
    } else if (action.kind === "use") {
      const goal = this.station.targets[step.target];
      const d = Math.hypot(x - goal.x, z - goal.z);
      if (d > step.max_m) this.emit("say", `Move closer (${step.max_m} m): ${step.text}.`, "info", 3);
      else if (!this.stepBlocked(step, d)) this.completeStep();
    } else if (action.kind === "wrongTool") {
      const item = this.items[this.held];
      this.emit("say", `Wrong tool: ${item?.unsafe ?? `the ${label} is not for this step.`} Select the ${this.labels([step.tool])[0]} (1-9 or the mouse wheel).`, "warning", 5);
      this.emit("sound", "violation");
      if (item?.unsafe) this.flagPenalty("unsafe_item", `Used the ${label}: ${item.unsafe}`, `${this.kase.id}:${this.stepIndex}:use:${this.held}`);
    } else if (action.kind === "noTool") {
      this.emit("say", "Nothing in hand: select a tool with 1-9 or the mouse wheel (press I to take tools).", "info", 3);
    } else if (action.kind === "idle") {
      this.emit("say", `Nothing to use the ${label} on here.`, "info", 2);
    }
    return action;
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
   * current station: info only), or "none".
   */
  actionFor(hit, x, z) {
    const action = this.groundAction(hit, x, z);
    // On a ladder, E acts on the current step (or opens its question); anything else means climbing down.
    if (this.elevation > 0 && !this.finished && !this.paused && !this.dying && action.kind !== "step" && action.kind !== "decide") {
      return { kind: "climbDown", prompt: "E or C: climb down the ladder" };
    }
    return action;
  }

  groundAction(hit, x, z) {
    if (this.finished || this.paused || this.dying) return { kind: "none", prompt: "" };
    const step = this.step;
    const here = this.atStation(x, z);
    if (here && step?.type === "choose") return { kind: "decide", prompt: `E: decide — ${step.text}` };
    if (!hit) return { kind: "none", prompt: "" };
    if (here && hit.station === this.caseIndex && hit.target) {
      if (step?.type === "use" && step.target === hit.target) return { kind: "step", prompt: `${this.toolAdvice(step)} — ${step.text}` };
      if (step?.type === "interact" && step.target === hit.target) {
        const goal = this.station.targets[step.target];
        const far = goal && Math.hypot(x - goal.x, z - goal.z) > step.max_m;
        return { kind: "step", prompt: far ? `Move closer (${step.max_m} m) — ${step.text}` : `E: ${step.text}` };
      }
      const later = this.kase.steps.slice(this.stepIndex + 1).find((s) => s.type === "interact" && s.target === hit.target);
      if (later && later.climb_to_m > 0 && this.elevation === 0) return { kind: "climb", prompt: `E: ${later.text}`, step: later };
      if (later && this.elevation === 0) return { kind: "later", prompt: `E: use the ${hit.label}`, step: later };
    }
    // Close to the current target, any mesh of this station (housing, a part) means the step: a target nearer
    // than the camera offset may be impossible to put under the crosshair.
    if (here && hit.station === this.caseIndex && step?.type === "interact") {
      const goal = this.station.targets[step.target];
      if (goal && Math.hypot(x - goal.x, z - goal.z) <= step.max_m) return { kind: "step", prompt: `E: ${step.text}` };
    }
    return { kind: "inspect", prompt: `E: inspect the ${hit.label}` };
  }

  /** The player pressed E while aiming at `hit` (see actionFor); without a hit, the old position-based interact. */
  interactWith(hit, x, z) {
    const action = this.actionFor(hit, x, z);
    if (action.kind === "decide" || action.kind === "step" || (action.kind === "none" && !hit)) {
      this.interact(x, z);
    } else if (action.kind === "later") {
      this.outOfOrder(action.step);
    } else if (action.kind === "climb") {
      this.climbEarly(action.step, x, z);
    } else if (action.kind === "climbDown") {
      this.climbDown(x, z);
    } else if (action.kind === "inspect") {
      this.emit("say", `${hit.label[0].toUpperCase()}${hit.label.slice(1)}: ${hit.info}`, "info", 6);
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
    if (Math.hypot(x - goal.x, z - goal.z) > step.max_m) {
      this.emit("say", `Move closer (${step.max_m} m) to the ladder.`, "info", 2);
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
      const ds = Math.hypot(x - pos.x, z - pos.z);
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
    const step = this.step;
    const kase = this.kase;
    if (step.type === "interact" || step.type === "use") {
      if (step.climb_to_m !== undefined && step.climb_to_m !== null) this.climb(step);
      this.emit("effect", this.caseIndex, step.target);
      this.emit("say", step.done_text, "success", 4);
    } else if (step.type === "equip") {
      this.emit("say", "Equipment complete.", "success", 2);
    }
    if (kase.deenergised_by === step.id) {
      this.deenergised.add(this.caseIndex);
      this.emit("say", `${step.type === "interact" ? step.done_text + " " : ""}The station's live parts are now isolated.`, "success", 4);
    }
    this.emit("sound", "success");
    this.stepIndex += 1;
    if (this.stepIndex >= kase.steps.length) {
      this.results[this.caseIndex].completed = true;
      this.paused = true;
      this.emit("caseDone", kase, this.results[this.caseIndex]);
    }
  }

  /** Continue after the case summary. */
  nextCase() {
    this.paused = false;
    this.caseIndex += 1;
    this.stepIndex = 0;
    this.arrived = false;
    if (this.caseIndex >= this.cases.length) {
      this.finished = true;
      this.emit("finished", this.report());
    } else if (this.kase.emergency) {
      this.emit("emergency", this.kase, this.emergencyTime);
    }
  }

  report() {
    return {
      seed: this.seed,
      score: this.score,
      max: this.cases.length * 100,
      lives: this.lives,
      maxLives: MAX_LIVES,
      gameOver: this.gameOver,
      timeUp: this.timeUp,
      outages: this.outages,
      routeTimeLeft: Math.round(this.routeTime),
      completed: this.results.filter((r) => r.completed).length,
      cases: this.cases.map((kase, i) => ({
        ...this.results[i],
        recommendation: kase.recommendation,
        common_mistake: kase.common_mistake,
      })),
    };
  }

  /** Text for the HUD legend's bottom line. */
  hint(x, z) {
    if (this.finished) return "Route complete.";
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

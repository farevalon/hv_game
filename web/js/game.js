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

/** The point of a box closest to a standing person's raised hand at (x, z): where the arc strikes from. */
export function strikePoint(x, z, box) {
  const clamp = (v, lo, hi) => Math.min(Math.max(v, lo), hi);
  return { x: clamp(x, box.min.x, box.max.x), y: clamp(REACH_HEIGHT_M, box.min.y, box.max.y), z: clamp(z, box.min.z, box.max.z) };
}

/**
 * stations: [{live: [{label, voltage, box: {min, max}, deenergisable}], targets: {name: {x, y, z}}, approach: {x, z}}]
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
      return false;
    }
    this.equipped.add(id);
    const item = this.items[id];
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

  /** Worst zone verdict at (x, z) with the current equipment ("ok", "warning", "violation_…"). No side effects. */
  verdictAt(x, z) {
    let worst = "ok";
    for (const part of this.liveParts()) {
      const verdict = judge(distanceToBox(x, z, part.box), this.pool.voltages[part.voltage], this.equipped);
      if (VERDICT_RANK[verdict] > VERDICT_RANK[worst]) worst = verdict;
    }
    return worst;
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
      const distance = distanceToBox(x, z, part.box);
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
      name, voltage: level.label, text, point: strikePoint(x, z, part.box), player: { x, z }, lives: this.lives, gameOver,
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
    if (d < step.min_m) {
      this.emit("say", `Too close: step back. ${step.text}.`, "warning", 3); // min_m is from the body centre; the text gives the rule
      this.flagPenalty("too_close", `Too close for: ${step.text}`);
      return;
    }
    const unsafe = this.unsafeEquipped();
    if (unsafe.length) {
      const names = this.labels(unsafe).join(", ");
      // Already charged when the item was picked: here the step is only blocked, with a hint.
      this.emit("say", `Remove unsuitable items first: ${names} (press I).`, "warning", 4);
      return;
    }
    const missing = this.missing(step.requires);
    if (missing.length) {
      const text = `You need: ${this.labels(missing).join(", ")}.`;
      this.emit("say", `${text} Press I to equip.`, "warning", 4);
      this.flagPenalty("missing_items", `Tried "${step.text}" without ${this.labels(missing).join(", ")}`);
      return;
    }
    this.completeStep();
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
   * target), "later" (a later step's target at this station: the order rule applies), "inspect" (plain
   * equipment, or anything away from the current station: info only), or "none".
   */
  actionFor(hit, x, z) {
    if (this.finished || this.paused || this.dying) return { kind: "none", prompt: "" };
    const step = this.step;
    const here = this.atStation(x, z);
    if (here && step?.type === "choose") return { kind: "decide", prompt: `E: decide — ${step.text}` };
    if (!hit) return { kind: "none", prompt: "" };
    if (here && hit.station === this.caseIndex && hit.target) {
      if (step?.type === "interact" && step.target === hit.target) {
        const goal = this.station.targets[step.target];
        const far = goal && Math.hypot(x - goal.x, z - goal.z) > step.max_m;
        return { kind: "step", prompt: far ? `Move closer (${step.max_m} m) — ${step.text}` : `E: ${step.text}` };
      }
      const later = this.kase.steps.slice(this.stepIndex + 1).find((s) => s.type === "interact" && s.target === hit.target);
      if (later) return { kind: "later", prompt: `E: use the ${hit.label}`, step: later };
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
    } else if (action.kind === "inspect") {
      this.emit("say", `${hit.label[0].toUpperCase()}${hit.label.slice(1)}: ${hit.info}`, "info", 6);
    }
    return action;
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
    if (step.type === "interact") {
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
    return "Go to the highlighted part and press E.";
  }
}

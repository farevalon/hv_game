// View model for the control kiosk's SCADA screen: the live alarm/warning list and the switch states of the
// section's single-line diagram, derived from the game state. Pure (no DOM, no three.js), so tests/js run it in
// Node; scadadraw.js draws it on a canvas (the screen in the kiosk and the full-screen view in ui.js).
//
// Topology (fixed; labels and voltages come from pool.voltages):
//   24 kV feeder ─ Q1 disconnector ─ Q2 circuit breaker (SF6) ─ 24 kV busbar ─┬─ F3 feeder (24 kV)
//                                                                              ├─ T1 24 kV / 460 V ─ 460 V busbar ─┬─ F5 feeder
//                                                                              │                                   ├─ LV panel feeder (kiosk)
//                                                                              │                                   └─ T2 460 V / 240 V ─ 240 V busbar
//                                                                              └─ (work bay of the current case, on the busbar of its voltage)
// Device states follow the steps: no id is special-cased, only step targets and the emergency's `effect`.

/** Step targets that open the work bay's switching device, earth it, or lock it (the five safety rules). */
const OPEN_TARGETS = new Set(["handle", "isolator"]);
const EARTH_TARGETS = new Set(["earth_point", "earth_switch"]);
const LOCK_TARGETS = new Set(["lock"]);
/** Kiosk targets that tell the screen what the emergency does to the diagram. */
const REMOTE_SWITCH = "breaker_control"; // opens the LV feeder named in the emergency (F5, or the smoking panel's)
const RELAY = "relay"; // a protection relay to read: the 24 kV feeder F3 has tripped
const GAS_GAUGE = "gas_gauge"; // SF6 density monitor: the gas-insulated breaker Q2 is blocked
const EXTINGUISH = "smoke_panel"; // the fire at the kiosk's 460 V panel is out
export const MAX_ALARMS = 8; // rows on the screen; older logged entries are counted in `more`

/** Bus a work bay hangs from, by its voltage key. */
const BAY_BUS = { hv24: "bus24", lv460: "bus460", lv240: "bus240" };

/** Number of steps of route entry `i` already completed. */
function stepsDone(game, i) {
  const kase = game.cases[i];
  if (game.results[i].completed) return kase.steps.length;
  return i === game.caseIndex ? Math.min(game.stepIndex, kase.steps.length) : 0;
}

/** Targets of the completed steps of route entry `i`. */
function doneTargets(game, i) {
  return new Set(game.cases[i].steps.slice(0, stepsDone(game, i)).map((s) => s.target).filter(Boolean));
}

/** State of the emergency in the route: null without one, else {index, kase, started, running, outage, completed, done}. */
function emergencyState(game) {
  const index = game.emergencyIndex;
  if (index === undefined || index < 0) return null;
  const kase = game.cases[index];
  const result = game.results[index];
  const started = game.reached(index);
  const outage = result.events.some((e) => e.kind === "outage");
  const completed = result.completed;
  return {
    index, kase, started, outage, completed,
    running: started && !completed && !outage && !game.finished, // a game over or route time-out ends it too
    done: started ? doneTargets(game, index) : new Set(),
    acted: started && stepsDone(game, index) > 0,
    targets: new Set(kase.steps.map((s) => s.target).filter(Boolean)),
  };
}

/**
 * Everything the SCADA screen shows, from `game` (a Game):
 * {title, status: {station, total, emergency, clockSeconds, finished},
 *  devices: {id: {id, kind, label, voltage, state ("closed" | "open" | "tripped" | null), energised, unproven,
 *            unprovenBelow, flags: [text], parent}}, bay: null | the work bay device,
 *  alarms: [{severity ("trip" | "alarm" | "warning" | "info"), state ("active" | "acknowledged" | "cleared" |
 *            "logged"), text}], activeAlarms, more, blinking}.
 * Device kinds: source, disconnector, breaker, busbar, feeder, transformer, bay.
 * `unproven`: the device lost its supply because a switch above it opened or tripped, but nobody proved it dead (a
 * tripped or opened breaker is not an isolation), so it is drawn dashed in its live colour, never as dead.
 * `unprovenBelow`: the same for the part beyond the device's own switch (an open or tripped feeder, an open bay).
 * Only a work bay isolated by its steps (`game.deenergised`) counts as dead. `blinking`: something on the screen
 * flashes (the emergency tag or an active alarm row), so callers need to redraw on the blink clock.
 */
export function scadaModel(game) {
  const voltages = game.pool.voltages;
  const label = (key) => voltages[key]?.label ?? key;
  const em = emergencyState(game);
  const effect = em?.started ? em.kase.effect : undefined;
  const opened = em?.done.has(REMOTE_SWITCH) ? (em.kase.effect === "smoke" ? "panel" : "f5") : null;
  const outage = Boolean(em?.outage);

  const devices = {};
  const add = (id, kind, name, voltage, parent, { state = null, flags = [] } = {}) => {
    const up = parent ? devices[parent] : null;
    const fed = up ? up.energised && up.state !== "open" && up.state !== "tripped" : true;
    const unproven = Boolean(up) && !fed && (up.energised || up.unproven);
    const unprovenBelow = state !== null && (unproven || (fed && state !== "closed"));
    devices[id] = {
      id, kind, label: name, voltage, voltageLabel: label(voltage), state, energised: fed, unproven, unprovenBelow, flags, parent,
    };
    return devices[id];
  };
  add("feeder24", "source", `${label("hv24")} feeder`, "hv24", null);
  add("q1", "disconnector", "Q1 disconnector", "hv24", "feeder24", { state: "closed" });
  add("q2", "breaker", "Q2 breaker (SF6)", "hv24", "q1", {
    state: outage ? "tripped" : "closed",
    flags: [em?.started && em.targets.has(GAS_GAUGE) ? "SF6 LOW: blocked" : "", outage ? "TRIP: outage" : ""].filter(Boolean),
  });
  add("bus24", "busbar", `${label("hv24")} busbar`, "hv24", "q2");
  add("f3", "feeder", "F3 feeder", "hv24", "bus24", {
    state: em?.started && em.targets.has(RELAY) ? "tripped" : "closed",
    flags: em?.started && em.targets.has(RELAY) ? ["TRIP: earth fault"] : [],
  });
  add("t1", "transformer", `T1 ${label("hv24")} / ${label("lv460")}`, "hv24", "bus24", {
    flags: effect === "overheat" && em.running ? ["OVERTEMPERATURE"] : [],
  });
  add("bus460", "busbar", `${label("lv460")} busbar`, "lv460", "t1");
  add("f5", "feeder", "F5 feeder", "lv460", "bus460", { state: opened === "f5" ? "open" : "closed" });
  add("panel", "feeder", "LV panel (kiosk)", "lv460", "bus460", {
    state: opened === "panel" ? "open" : "closed",
    // Burning until put out: an outage or the end of the route does not extinguish it, and the alarm row stays
    // uncleared too (it clears only when the emergency is completed).
    flags: effect === "smoke" && !em.completed && !em.done.has(EXTINGUISH) ? ["FIRE"] : [],
  });
  add("t2", "transformer", `T2 ${label("lv460")} / ${label("lv240")}`, "lv460", "bus460");
  add("bus240", "busbar", `${label("lv240")} busbar`, "lv240", "t2");

  // Work bay: the current regular case, on the busbar of its voltage.
  let bay = null;
  const current = game.finished || !game.started ? null : game.cases[game.caseIndex]; // free order: no bay while choosing
  if (current && !current.emergency && BAY_BUS[current.voltage]) {
    const done = doneTargets(game, game.caseIndex);
    const isOpen = [...done].some((t) => OPEN_TARGETS.has(t));
    const earthed = [...done].some((t) => EARTH_TARGETS.has(t));
    const locked = [...done].some((t) => LOCK_TARGETS.has(t));
    const isolated = game.deenergised.has(game.caseIndex);
    bay = add("bay", "bay", `${current.id} ${current.title}`, current.voltage, BAY_BUS[current.voltage], {
      state: isOpen ? "open" : "closed",
      // At most two flags fit beside the bay: isolated + earthed, or locked + not proven dead.
      flags: (isolated ? ["ISOLATED", earthed ? "EARTHED" : ""] : [locked ? "LOCKED" : "", earthed ? "EARTHED" : "", isOpen ? "not proven dead" : ""])
        .filter(Boolean).slice(0, 2),
    });
    bay.caseId = current.id;
    bay.earthed = earthed;
    bay.isolated = isolated;
    if (isolated) Object.assign(bay, { energised: false, unproven: false, unprovenBelow: false }); // dead only once the game says so
  }

  // Alarm and warning list: what is going on now first, then the log (newest first).
  const live = [];
  const log = [];
  if (em?.started) {
    live.push({
      severity: em.targets.has(RELAY) ? "trip" : "alarm",
      state: em.completed ? "cleared" : em.acted ? "acknowledged" : "active",
      text: em.kase.alarm,
    });
  }
  if (outage) live.push({ severity: "trip", state: "active", text: "TRIP: emergency time-out, the section supply is lost (outage)." });
  if (game.timeUp) live.push({ severity: "warning", state: "active", text: "Route time is up: the shift ended before the route was finished." });
  game.results.forEach((result, i) => {
    if (game.deenergised.has(i)) log.push({ severity: "info", state: "logged", text: `${result.id}: ${label(game.cases[i].voltage)} station isolated.` });
    for (const e of result.events) {
      if (e.kind === "live_zone") log.push({ severity: "alarm", state: "logged", text: `${result.id}: ${e.text}` });
      else if (e.kind === "no_ppe") log.push({ severity: "warning", state: "logged", text: `${result.id}: ${e.text}` });
    }
  });
  live.sort((a, b) => (a.state === "cleared") - (b.state === "cleared"));
  const all = [...live, ...log.reverse()];
  const progress = game.progress;
  const alarms = all.slice(0, MAX_ALARMS);
  return {
    title: `SCADA · ${label("hv24")} / ${label("lv460")} / ${label("lv240")} section`,
    status: {
      station: progress.number,
      total: progress.total,
      emergency: Boolean(em?.running),
      // Whole seconds, as the screen shows them, so the model (and the redraw key in main.js) changes once a second.
      clockSeconds: Number.isFinite(game.clock.seconds) ? Math.ceil(game.clock.seconds) : game.clock.seconds,
      finished: game.finished,
    },
    devices,
    bay,
    alarms,
    activeAlarms: live.filter((a) => a.state === "active" || a.state === "acknowledged").length,
    more: Math.max(0, all.length - MAX_ALARMS),
    blinking: Boolean(em?.running) || alarms.some((a) => a.state === "active"),
  };
}

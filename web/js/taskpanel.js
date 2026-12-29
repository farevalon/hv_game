// View model for the 2D task panel (left sidebar, flat screen): what to show, derived from the game state.
// Pure (no DOM, no three.js), so tests/js run it in Node; ui.js renders it as HTML.
import { MAX_LIVES } from "./game.js";

export const TASK_PANEL_STORAGE_KEY = "hv-task-panel";
export const GUIDE_STORAGE_KEY = "hv-guide";

/** "seed 42" or, with a release, "seed 42, release v2.0": what a player needs to replay the same run (the report
 * and the in-scene HUD show it; a seed alone plays a different route without its ?release=). */
export function runLabel(seed, release = null) {
  return release ? `seed ${seed}, release ${release}` : `seed ${seed}`;
}

/** Task panel on or off from a stored "on"/"off" value (default on; the in-scene legend shows when it is off). */
export function choosePanel(stored) {
  return stored !== "off";
}

/** "Guide me" on or off from a stored "on"/"off" value (default off). */
export function chooseGuide(stored) {
  return stored === "on";
}

/**
 * Status of route entry `i`: "done" (completed), "outage" (emergency time-out), "missed" (ended without being
 * completed: game over or time-up), "current", "next" (free order: only suggested, the player has not started a station),
 * or "todo".
 */
function entryStatus(game, i) {
  const result = game.results[i];
  if (result.completed) return "done";
  if (result.events.some((e) => e.kind === "outage")) return "outage";
  if (game.finished) return "missed";
  if (game.passed(i)) return "missed";
  if (i !== game.caseIndex || game.stormActive) return "todo"; // in a thunderstorm the way leads to the shelter
  return game.started ? "current" : "next";
}

const GUIDE_STATE = { done: "done", current: "current", next: "current", todo: "todo", outage: "missed", missed: "missed" };
const GUIDE_TEXT = { done: "✓", missed: "✗" };

/**
 * "Guide me" labels, one per route entry of `game` (a Game) in route order:
 * [{index, number, state, text}]. state: "current" (highlighted), "done" (a tick), "missed" (not completed or
 * outage: a cross), "todo" (dimmed) or "hidden". The numbers are game.stationNumber's, as in the task panel and the messages.
 * The emergency kiosk never has one: it is "hidden" (text "") until its alarm, then it shows "!". In free order the suggested
 * station is "current". Display only: it never touches zones, collisions or scores.
 */
export function guideLabels(game) {
  return game.cases.map((kase, i) => {
    if (kase.emergency && !game.reached(i)) return { index: i, number: null, state: "hidden", text: "" };
    const state = GUIDE_STATE[entryStatus(game, i)];
    const number = kase.emergency ? null : game.stationNumber(i);
    return { index: i, number, state, text: GUIDE_TEXT[state] ?? (number === null ? "!" : String(number)) };
  });
}

/**
 * The legend header's "Station n of total" as the markers count (the emergency kiosk has no number and is not counted), from
 * guideLabels(): {number, total}; number is null when no station is current (emergency, finished run).
 */
export function guideProgress(labels) {
  const current = labels.find((l) => l.state === "current");
  return { number: current ? current.number : null, total: labels.filter((l) => l.number !== null).length };
}

/** The first sentence of an advice: it stands alone and is short enough for the panel during play. */
export function firstSentence(text) {
  return text.match(/^.*?[.!?](?= |$)/)?.[0] ?? text;
}

/** The storm for the displays: its phase and, while the player must go to the shelter, the goal (Game.stormGoal) with its "Guide me"
 * marker. */
function stormModel(game) {
  const goal = game.stormGoal;
  return { phase: game.stormPhase, goal: goal && { ...goal, guide: { state: "current", text: "!" } } };
}

/** The choice of the station in free order (see taskPanelModel). */
function freeModel(game) {
  const at = game.kase && game.started && !game.kase.emergency ? game.stationNumber(game.caseIndex) : null;
  const locked = Boolean(game.kase) && game.stationLocked;
  const text = !game.kase ? "" : game.stormActive ? game.weather.storm.go_text : !game.started ? "Choose a station: go there, aim at it and press E."
    : game.kase.emergency ? "First the emergency, then choose the next station."
      : locked ? `Station ${at} is the current one: finish it first.` : `Station ${at} is the current one. You can still start another one.`;
  return { started: game.started, locked, number: at, open: game.openStations.map((i) => game.stationNumber(i)), text };
}

/**
 * Everything the task panel shows, from `game` (a Game) and optionally the player's position {x, z} for the hint:
 * {lives, maxLives, score, routeSeconds, routeTotal, emergencySeconds and emergencyTotal (null unless an emergency
 *  runs), finished,
 *  route: [{index, number (station number, null for the emergency), guide (the "Guide me" number, or null when
 *  `options.guide` is off or the entry is hidden), title, voltage, emergency, status, points}],
 *  current: null | {title, voltage, emergency, briefing, stepIndex, steps: [{text, status}], needs: [{id, label}], hint}}.
 * The emergency's title stays hidden until it starts. Needs lists only the items the current step requires (for a use
 * step: its tool, then its other items) and the player has not equipped (never distractors). A run with a weather also
 * has `weather`: {id, label, advice (for here and now), short (its first sentence, for play), stopped}, and with a thunderstorm `storm`:
 * {phase, goal: null | {x, z, label, text, path, guide}}. A run in free order also has `free`: {started,
 * locked (the current station must be finished first), number (the current station, null while choosing or at the
 * emergency), open: [station numbers], text}; `current` is null while the player chooses.
 */
export function taskPanelModel(game, position = null, { guide = false } = {}) {
  const voltages = game.pool.voltages;
  const guides = guide ? guideLabels(game) : null;
  let number = 0;
  const route = game.cases.map((kase, i) => {
    const status = entryStatus(game, i);
    const revealed = !kase.emergency || game.reached(i);
    if (!kase.emergency) number += 1;
    return {
      index: i,
      number: kase.emergency ? null : number,
      guide: guides?.[i].number ?? null,
      title: revealed ? kase.title : "Emergency (the alarm comes during the route)",
      voltage: revealed ? voltages[kase.voltage]?.label ?? "" : "",
      emergency: Boolean(kase.emergency),
      status,
      points: status === "done" ? game.results[i].points : 0,
    };
  });

  const kase = game.kase;
  let current = null;
  if (kase && game.started) {
    const step = game.step;
    const wanted = step?.type === "interact" ? step.requires
      : step?.type === "use" ? [step.tool, ...(step.requires ?? [])]
        : step?.type === "equip" ? step.items : [];
    const needs = game.missing(wanted)
      .filter((id) => !game.items[id]?.unsafe)
      .map((id) => ({ id, label: game.items[id]?.label ?? id }));
    current = {
      title: kase.title,
      voltage: voltages[kase.voltage]?.label ?? "",
      emergency: Boolean(kase.emergency),
      briefing: kase.emergency ? `${kase.alarm} ${kase.briefing}` : kase.briefing,
      stepIndex: Math.min(game.stepIndex, kase.steps.length),
      steps: kase.steps.map((s, i) => ({
        text: s.text,
        status: i < game.stepIndex ? "done" : i === game.stepIndex ? "current" : "todo",
      })),
      needs,
      hint: position ? game.hint(position.x, position.z) : "",
    };
  }

  return {
    lives: game.lives,
    maxLives: MAX_LIVES,
    score: game.score,
    routeSeconds: game.routeTime,
    routeTotal: game.routeTimeTotal,
    emergencySeconds: kase?.emergency ? game.emergencyTime : null,
    emergencyTotal: kase?.emergency ? game.emergencyTimeTotal : null,
    finished: game.finished,
    ...(game.weather ? { weather: { id: game.weather.id, label: game.weatherLabel, advice: game.weatherAdvice, short: firstSentence(game.weatherAdvice), stopped: game.weatherStopped } } : {}),
    ...(game.stormPhase ? { storm: stormModel(game) } : {}),
    ...(game.freeOrder ? { free: freeModel(game) } : {}),
    route,
    current,
  };
}

/**
 * What the pause screen shows of the run (T-241), derived only from a taskPanelModel() result `m` (no rules of its
 * own): {station: "Station n of N" | "Emergency" | null (no entry current), title, voltage, emergency, goal (the
 * briefing), step: null | {number, total, text}, needs, hint, done (route entries completed), outage (emergency
 * timed out), missed (passed or ended without being completed; T-245), total (route entries,
 * the emergency included), stations (route entries without the emergency), score, lives, maxLives, routeSeconds,
 * routeTotal, emergencySeconds, emergencyTotal}.
 */
export function pauseSummary(m) {
  const entry = m.route.find((r) => r.status === "current") ?? null;
  const stations = m.route.filter((r) => !r.emergency).length;
  const c = m.current;
  const stepIndex = c ? c.steps.findIndex((s) => s.status === "current") : -1;
  return {
    station: !entry ? null : entry.emergency ? "Emergency" : `Station ${entry.number} of ${stations}`,
    title: c?.title ?? null,
    voltage: c?.voltage ?? "",
    emergency: Boolean(c?.emergency),
    goal: c?.briefing ?? "",
    step: stepIndex < 0 ? null : { number: stepIndex + 1, total: c.steps.length, text: c.steps[stepIndex].text },
    needs: c?.needs ?? [],
    hint: c?.hint ?? "",
    done: m.route.filter((r) => r.status === "done").length,
    outage: m.route.filter((r) => r.status === "outage").length,
    missed: m.route.filter((r) => r.status === "missed").length,
    total: m.route.length,
    stations,
    score: m.score,
    lives: m.lives,
    maxLives: m.maxLives,
    routeSeconds: m.routeSeconds,
    routeTotal: m.routeTotal,
    emergencySeconds: m.emergencySeconds,
    emergencyTotal: m.emergencyTotal,
  };
}

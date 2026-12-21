// View model for the 2D task panel (left sidebar, flat screen): what to show, derived from the game state.
// Pure (no DOM, no three.js), so tests/js run it in Node; ui.js renders it as HTML.
import { MAX_LIVES } from "./game.js";

export const TASK_PANEL_STORAGE_KEY = "hv-task-panel";

/** Task panel on or off from a stored "on"/"off" value (default on; the in-scene legend shows when it is off). */
export function choosePanel(stored) {
  return stored !== "off";
}

/**
 * Status of route entry `i`: "done" (completed), "outage" (emergency time-out), "missed" (ended without being
 * completed: game over or time-up), "current", or "todo".
 */
function entryStatus(game, i) {
  const result = game.results[i];
  if (result.completed) return "done";
  if (result.events.some((e) => e.kind === "outage")) return "outage";
  if (game.finished) return "missed";
  if (i < game.caseIndex) return "missed";
  return i === game.caseIndex ? "current" : "todo";
}

/**
 * Everything the task panel shows, from `game` (a Game) and optionally the player's position {x, z} for the hint:
 * {lives, maxLives, score, routeSeconds, emergencySeconds (null unless an emergency runs), finished,
 *  route: [{index, number (station number, null for the emergency), title, voltage, emergency, status, points}],
 *  current: null | {title, voltage, emergency, briefing, stepIndex, steps: [{text, status}], needs: [{id, label}], hint}}.
 * The emergency's title stays hidden until it starts. Needs lists only the items the current step requires and the
 * player has not equipped (never distractors).
 */
export function taskPanelModel(game, position = null) {
  const voltages = game.pool.voltages;
  let number = 0;
  const route = game.cases.map((kase, i) => {
    const status = entryStatus(game, i);
    const revealed = !kase.emergency || i <= game.caseIndex;
    if (!kase.emergency) number += 1;
    return {
      index: i,
      number: kase.emergency ? null : number,
      title: revealed ? kase.title : "Emergency (the alarm comes during the route)",
      voltage: revealed ? voltages[kase.voltage]?.label ?? "" : "",
      emergency: Boolean(kase.emergency),
      status,
      points: status === "done" ? game.results[i].points : 0,
    };
  });

  const kase = game.kase;
  let current = null;
  if (kase) {
    const step = game.step;
    const wanted = step?.type === "interact" ? step.requires : step?.type === "equip" ? step.items : [];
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
    emergencySeconds: kase?.emergency ? game.emergencyTime : null,
    finished: game.finished,
    route,
    current,
  };
}

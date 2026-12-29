// The blue flame's logic (v1.1 safety assistant, T-316): which game failures get a "Want to know why?" offer, the
// failure context and run report sent to the assistant, and where the flame may float. Pure: no DOM, no three.js.
// Safety rule: what is sent during play holds what already happened (finished stations, the current station's
// mistakes so far, the failure) and never the steps, answers or recommendation of the station still being played.
import { distanceToBox } from "./zones.js";
import { BURN_ADVICE } from "./game.js";

/** Penalty kinds (game.js PENALTY / result events) that get an offer, with the flame's short line. */
export const OFFER_LINES = Object.freeze({
  wrong_answer: "That answer was not safe.",
  live_zone: "You were electrocuted.",
  burned: "Your clothes caught fire.",
  heat: "That was too close to the fire.",
  no_ppe: "You entered a vicinity zone without the PPE.",
  order: "That was out of order.",
  unsafe_item: "That equipment is not suitable.",
  missing_items: "Something was missing for that step.",
  too_close: "That was too close.",
  outage: "The substation tripped (time out).",
});
export const OFFER_SECONDS = 30; // an offer stays open this long (or until the next station)
const SAY_AFTER_S = 3.5; // the flame's line comes after the game's own message
const SAY_AFTER_BURN_S = 9.5; // after the restart message, which repeats what to do when clothes burn (9 s, game.js respawn)
export const FLAME_RADIUS_M = 1.2; // the flame floats this far from the player when it offers
export const FLAME_HEIGHT_M = 1.5; // height of the flame's centre above the ground
const MARGIN_M = 0.3; // the flame keeps this much more than the vicinity distance from every live part

/**
 * New result events since `seen` (counts per station, as returned last time): {events: [{caseIndex, event}], seen}.
 * Polling the results keeps game.js unchanged (its events and traces are shared with the C# twin).
 */
export function newPenalties(results, seen = []) {
  const events = [];
  results.forEach((result, caseIndex) => {
    for (const event of result.events.slice(seen[caseIndex] ?? 0)) events.push({ caseIndex, event });
  });
  return { events, seen: results.map((r) => r.events.length) };
}

/** The offer for a result event, or null if its kind gets none. */
export function offerFor(event) {
  const line = OFFER_LINES[event?.kind];
  return line ? { kind: event.kind, line, question: "Want to know why?" } : null;
}

/** Seconds between showing an offer and the flame's line in the message panel, so that it never replaces first aid. */
export function offerSayDelay(kind) {
  return kind === "burned" ? SAY_AFTER_BURN_S : SAY_AFTER_S;
}

/** The pool's voltage level named in `text` ("24 kV", "460 V"), else the case's level. */
export function voltageFor(text, pool, kase) {
  const levels = Object.values(pool.voltages);
  return levels.find((v) => String(text).includes(v.label)) ?? pool.voltages[kase?.voltage] ?? null;
}

/** The pool's rule for a voltage level, in words (distances and the PPE needed inside the vicinity zone). */
export function ruleText(level, pool) {
  if (!level) return "";
  const labels = Object.fromEntries(pool.items.map((i) => [i.id, i.label]));
  const dl = level.dl_m > 0 ? `${level.dl_m} m` : "contact with bare live parts";
  return `${level.label}: live working zone ${dl} (never enter it); vicinity zone ${level.dv_m} m, only with: ${level.required_ppe.map((id) => labels[id] ?? id).join(", ")}.`;
}

/** The pool's rule for open flames, in words; after a burn with what to do when clothes burn. */
export function fireRuleText(pool, kind) {
  const advice = kind === "burned" ? ` If your clothes burn: ${BURN_ADVICE}` : "";
  return pool.fire ? `Open flames: closer than ${pool.fire.heat_m} m is too hot; within ${pool.fire.burn_m} m of the flames clothes catch fire (game values, not safe distances).${advice}` : advice.trim();
}

/**
 * The failure sent with a "Want to know why?" question: {kind, text, case, voltage, rule, explanation}. For a wrong
 * answer the explanation is the one the game showed after the (finished) question; nothing else of the case is sent.
 */
export function failureContext(game, caseIndex, event) {
  const kase = game.cases[Math.min(caseIndex, game.cases.length - 1)];
  const level = voltageFor(event.text, game.pool, kase);
  let explanation = "";
  if (event.kind === "wrong_answer") {
    const asked = [...kase.steps, ...(game.stormQuestion ? [game.stormQuestion] : [])];
    const step = asked.find((s) => s.type === "choose" && event.text.startsWith(s.question));
    explanation = step?.explanation ?? "";
  }
  return {
    kind: event.kind,
    text: clip(event.text, 800),
    case: clip(game.results[caseIndex]?.title ?? kase.title, 160),
    voltage: level?.label ?? "",
    rule: clip(event.kind === "burned" || event.kind === "heat" ? fireRuleText(game.pool, event.kind) : ruleText(level, game.pool), 800),
    explanation: clip(explanation, 800),
  };
}

function clip(text, n) {
  const s = String(text ?? "");
  return s.length <= n ? s : `${s.slice(0, n - 1)}…`;
}

/**
 * The run context for the assistant (POST /api/assistant `context`). phase: "play" (via the flame),
 * "between_stations" (case summary) or "report". Finished stations come in the order played. In play the current station is named and only its mistakes so far
 * are sent (no steps, recommendation or common mistake); between stations the just-finished one is complete.
 * current_case is the station's pool id (C12, E04): an emergency's title reads "Emergency: ..." in the game, so the
 * server withholds by id, not by title.
 */
export function runContext(game, phase, failure = null) {
  const all = game.cases.map((_, i) => i);
  const passed = game.freeOrder ? [...game.played] : all.filter((i) => game.passed(i));
  const more = phase === "report" || game.finished ? all : phase === "between_stations" ? [game.caseIndex] : [];
  const run = [];
  for (const i of [...passed, ...more.filter((i) => !passed.includes(i))]) {
    const r = game.results[i];
    const kase = game.cases[i];
    run.push({
      title: clip(r.title, 160),
      points: r.points,
      completed: r.completed,
      mistakes: r.events.slice(-12).map((e) => clip(e.text, 800)),
      recommendation: clip(kase.recommendation, 800),
      common_mistake: clip(kase.common_mistake, 800),
    });
  }
  const playing = phase === "play" && !game.finished && game.caseIndex < game.cases.length;
  if (playing && game.results[game.caseIndex].events.length) {
    const r = game.results[game.caseIndex];
    run.push({ title: clip(r.title, 160), points: r.points, completed: false, mistakes: r.events.slice(-12).map((e) => clip(e.text, 800)) });
  }
  return {
    phase,
    current_station: playing ? clip(game.results[game.caseIndex].title, 160) : "",
    current_case: playing ? game.results[game.caseIndex].id : "", // the server withholds this case's excerpts by id
    failure,
    run: run.slice(-8),
  };
}

/** True when (x, z) keeps more than every live part's vicinity distance plus a margin (at the ground). */
export function clearOfZones(x, z, parts, pool, margin = MARGIN_M) {
  return parts.every((p) => distanceToBox(x, z, p.box) > pool.voltages[p.voltage].dv_m + margin);
}

export const PATH_STEP_M = 0.25; // the glide path is checked at this spacing...
const PATH_MARGIN_M = 0.1; // ...with this margin, so the straight line between two samples cannot clip a zone
// Obstacle footprints grow by half the sample spacing (every point of the line is within step/2 of a sample, in x and
// in z) plus the margin, so a post thinner than the spacing cannot fall between two samples.
const obstacleMargin = (step) => step / 2 + PATH_MARGIN_M;

/**
 * True when the flame can glide in a straight line from `from` to `to`: every point sampled along it (every
 * PATH_STEP_M, both ends included) is outside every zone (plus a small margin) and outside every obstacle footprint (boxes with min/max x
 * and z, e.g. main.js's THREE.Box3 obstacles) grown by half the spacing plus that margin. Otherwise main.js moves it with a fade (Flame.moveTo jump), so it is
 * never seen floating through a zone or a cabinet.
 */
export function glidePathClear(from, to, parts, pool, obstacles = [], step = PATH_STEP_M) {
  const n = Math.max(1, Math.ceil(Math.hypot(to.x - from.x, to.z - from.z) / step));
  const pad = obstacleMargin(step);
  for (let i = 0; i <= n; i++) {
    const x = from.x + ((to.x - from.x) * i) / n;
    const z = from.z + ((to.z - from.z) * i) / n;
    if (!clearOfZones(x, z, parts, pool, PATH_MARGIN_M)) return false;
    if (obstacles.some((b) => x >= b.min.x - pad && x <= b.max.x + pad && z >= b.min.z - pad && z <= b.max.z + pad)) return false;
  }
  return true;
}

/** The flame's home: beside the gate inside the fence, off the route (the route starts at layout.start). */
export function flameHome(layout) {
  const limit = layout.area_m / 2 - 0.6;
  return { x: Math.max(-limit, Math.min(limit, layout.start.x - 2.2)), z: Math.max(-limit, Math.min(limit, layout.start.z + 0.4)) };
}

/**
 * Where the flame floats to offer help: FLAME_RADIUS_M from the player at (x, z), to the left of the view (yaw in
 * radians, three.js: 0 looks along -z), else right, behind-left, behind-right, behind; null when no spot is outside
 * every zone and inside the area, so the flame stays where it is.
 */
export function flameSpot(x, z, yaw, parts, pool, layout) {
  const limit = layout.area_m / 2 - 0.6;
  for (const turn of [Math.PI / 2, -Math.PI / 2, (3 * Math.PI) / 4, (-3 * Math.PI) / 4, Math.PI]) {
    const a = yaw + turn;
    const spot = { x: x - Math.sin(a) * FLAME_RADIUS_M, z: z - Math.cos(a) * FLAME_RADIUS_M };
    if (Math.abs(spot.x) <= limit && Math.abs(spot.z) <= limit && clearOfZones(spot.x, spot.z, parts, pool)) return spot;
  }
  return null;
}

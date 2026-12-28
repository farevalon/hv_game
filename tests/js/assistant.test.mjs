// Version 1.1 safety assistant, browser side (T-316): flame offers and failure context (flameoffer.js), the transport
// (assistantclient.js) with a fake fetch, the panel's answer HTML (ui.js) and the inert mode without a server.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { BURN_ADVICE, Game } from "../../web/js/game.js";
import { fireRuleText, offerSayDelay,
  newPenalties, offerFor, failureContext, runContext, flameHome, flameSpot, clearOfZones, glidePathClear, ruleText, voltageFor, OFFER_LINES, PATH_STEP_M,
} from "../../web/js/flameoffer.js";
import {
  AssistantClient, fetchStatus, validateQuestion, addUsage, emptyTotals, totalsText, ACCESS_CODE_STORAGE_KEY, ASK_URL, STATUS_URL,
} from "../../web/js/assistantclient.js";
import { assistantAnswerHtml, DOCS_BASE, explainQuestion } from "../../web/js/ui.js";

const POOL = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
const read = (path) => readFileSync(new URL(path, import.meta.url), "utf8");

/** A two-station run (C07 then C01) with simple stations, as game.test.mjs builds them. */
function makeGame() {
  const cases = ["C07", "C01"].map((id) => POOL.cases.find((c) => c.id === id));
  const stations = cases.map((kase, i) => ({
    live: [{ label: "feeder", voltage: kase.voltage, deenergisable: true, box: { min: { x: -0.5 + i * 5, y: 3.05, z: -0.2 }, max: { x: 0.5 + i * 5, y: 3.15, z: 0.2 } } }],
    targets: Object.fromEntries(kase.steps.filter((s) => s.target).map((s) => [s.target, { x: i * 5, y: 1, z: 0 }])),
    approach: { x: i * 5, z: 0 },
  }));
  return new Game({ pool: POOL, cases, stations, seed: 1, start: { x: 0, z: 8 } });
}

let webHooked = false;
/** Import a three.js module of web/js in Node (as game.test.mjs): bare "three" to the vendored copy, canvas stubbed. */
async function importWeb(name) {
  if (!webHooked) {
    const { register } = await import("node:module");
    const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
    const hook = `export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`;
    register(`data:text/javascript,${encodeURIComponent(hook)}`);
    const ctx = new Proxy({}, { get: (t, k) => (k === "measureText" ? () => ({ width: 10 }) : String(k).startsWith("create") ? () => ({ addColorStop: () => {} }) : () => {}), set: () => true });
    globalThis.document ??= { createElement: () => ({ getContext: () => ctx, width: 0, height: 0, style: {} }), addEventListener: () => {} };
    globalThis.window ??= { addEventListener: () => {} };
    webHooked = true;
  }
  return import(`../../web/js/${name}`);
}

/** Every text of a case the player must not be told while playing it: questions, options, explanations, steps. */
function secretsOf(kase) {
  return kase.steps.flatMap((s) => [s.text, s.question, s.explanation, ...(s.options ?? []), s.done_text]).filter(Boolean)
    .concat([kase.recommendation, kase.common_mistake]);
}

test("new penalties are found once, per station", () => {
  const results = [{ events: [{ kind: "order", text: "a" }] }, { events: [] }];
  let { events, seen } = newPenalties(results);
  assert.deepEqual(events, [{ caseIndex: 0, event: { kind: "order", text: "a" } }]);
  results[1].events.push({ kind: "no_ppe", text: "b" });
  ({ events, seen } = newPenalties(results, seen));
  assert.deepEqual(events.map((e) => e.caseIndex), [1]);
  assert.deepEqual(newPenalties(results, seen).events, []);
});

test("which failures get an offer", () => {
  for (const kind of ["wrong_answer", "live_zone", "no_ppe", "order", "unsafe_item", "missing_items", "too_close", "outage", "burned", "heat"]) {
    assert.equal(offerFor({ kind, text: "x" }).question, "Want to know why?", kind);
  }
  assert.equal(offerFor({ kind: "something_else" }), null);
  assert.equal(offerFor(null), null);
  assert.equal(Object.keys(OFFER_LINES).length, 10);
});

test("the failure context of a wrong answer carries the shown explanation and the pool's rule", () => {
  const game = makeGame();
  game.interact(0, 0); // C07 opens its question
  const step = game.step;
  game.answer((step.answer + 1) % step.options.length);
  game.closeQuestion();
  const { events } = newPenalties(game.results);
  const failure = failureContext(game, events[0].caseIndex, events[0].event);
  assert.equal(failure.kind, "wrong_answer");
  assert.equal(failure.explanation, step.explanation);
  assert.match(failure.rule, /^24 kV: live working zone 0\.22 m \(never enter it\); vicinity zone 1\.5 m, only with: /);
  assert.equal(failure.case, game.results[0].title);
});

test("the failure context of a burn carries the fire distances, not a voltage zone", () => {
  const game = makeGame();
  game.penalise("burned", "CLOTHES ON FIRE: x", 0);
  const { events } = newPenalties(game.results);
  const failure = failureContext(game, 0, events[0].event);
  assert.equal(failure.kind, "burned");
  assert.match(failure.rule, new RegExp(`^Open flames: closer than ${POOL.fire.heat_m} m .* within ${POOL.fire.burn_m} m`));
  assert.ok(failure.rule.includes(BURN_ADVICE)); // the assistant gets the first aid too
  assert.ok(!fireRuleText(POOL, "heat").includes(BURN_ADVICE));
  // The flame speaks only after the restart message, which repeats the advice.
  const says = [];
  game.on("say", (text, kind, seconds) => says.push([text, seconds]));
  game.burning = true;
  game.respawn();
  const [text, seconds] = says.at(-1);
  assert.ok(text.includes(BURN_ADVICE) && offerSayDelay("burned") > seconds);
  assert.ok(offerSayDelay("live_zone") < offerSayDelay("burned"));
});

test("rules and voltage levels come from the pool", () => {
  assert.match(ruleText(POOL.voltages.lv460, POOL), /^460 V: live working zone contact with bare live parts/);
  assert.equal(voltageFor("ELECTROCUTED: the 24 kV bushing", POOL, { voltage: "lv240" }).label, "24 kV");
  assert.equal(voltageFor("Out of order", POOL, { voltage: "lv240" }).label, "240 V");
  assert.equal(ruleText(null, POOL), "");
});

test("in play the context never holds the current station's steps, answers or recommendation", () => {
  const game = makeGame();
  game.interact(0, 0);
  game.answer((game.step.answer + 1) % game.step.options.length); // a mistake at the current station
  game.closeQuestion();
  const ctx = runContext(game, "play");
  assert.equal(ctx.current_station, game.results[0].title);
  assert.equal(ctx.run.length, 1);
  assert.equal(ctx.run[0].completed, false);
  assert.equal(ctx.run[0].recommendation, undefined);
  const text = JSON.stringify(ctx);
  const kase = game.cases[0];
  const shown = game.results[0].events.map((e) => e.text).join(" "); // the finished question and the player's own choice
  for (const secret of secretsOf(kase)) {
    if (secret.length > 12 && !shown.includes(secret)) assert.ok(!text.includes(secret), `leaks: ${secret}`);
  }
  for (const secret of secretsOf(game.cases[1])) if (secret.length > 12) assert.ok(!text.includes(secret), `next station leaks: ${secret}`);
});

test("in play the context names the current case by id, also during an emergency", () => {
  const game = makeGame();
  assert.equal(runContext(game, "play").current_case, "C07");
  assert.equal(runContext(game, "between_stations").current_case, "");
  // An emergency run: E04 is inserted after EMERGENCY_AFTER stations; its title reads "Emergency: ...".
  const cases = ["C07", "C01", "C03"].map((id) => POOL.cases.find((c) => c.id === id));
  const stations = cases.map((kase, i) => ({ live: [], targets: {}, approach: { x: i * 5, z: 0 } }));
  const emergency = POOL.emergencies.find((e) => e.id === "E04");
  const run = new Game({ pool: POOL, cases, stations, seed: 1, start: { x: 0, z: 8 }, emergency, emergencyStation: { live: [], targets: {}, approach: { x: 0, z: -5 } } });
  run.caseIndex = run.emergencyIndex;
  const ctx = runContext(run, "play");
  assert.equal(ctx.current_station, `Emergency: ${emergency.title}`);
  assert.equal(ctx.current_case, "E04");
  assert.match(ctx.current_case, /^[CE]\d{2}$/, "matches the server's Context pattern");
});

test("between stations the finished station is complete, the next one absent; the report has all", () => {
  const game = makeGame();
  game.results[0].completed = true;
  game.results[0].events.push({ kind: "order", text: "Out of order", penalty: 10 });
  const between = runContext(game, "between_stations");
  assert.equal(between.current_station, "");
  assert.equal(between.run.length, 1);
  assert.equal(between.run[0].recommendation, game.cases[0].recommendation);
  assert.ok(!JSON.stringify(between).includes(game.cases[1].recommendation));
  assert.equal(runContext(game, "report").run.length, 2);
  assert.equal(runContext(game, "play").run.length, 1, "a finished-looking current station in play only shows its mistakes");
});

test("the flame's home and offer spots stay outside every zone at every slot", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { buildStation } = await importWeb("stations.js");
  const { buildBackground } = await importWeb("scene.js");
  const boxOf = (mesh) => {
    const b = new THREE.Box3().setFromObject(mesh);
    return { min: { x: b.min.x, y: b.min.y, z: b.min.z }, max: { x: b.max.x, y: b.max.y, z: b.max.z } };
  };
  const parts = buildBackground(new THREE.Scene(), POOL.layout).live.map((p) => ({ voltage: p.voltage, box: boxOf(p.mesh) }));
  for (const kase of [...POOL.cases, ...POOL.emergencies]) {
    const slots = kase.station === "control_room" ? [POOL.layout.emergency_slot] : POOL.layout.slots;
    for (const slot of slots) for (const p of buildStation(kase, slot).live) parts.push({ voltage: p.voltage ?? kase.voltage, box: boxOf(p.mesh) });
  }
  const home = flameHome(POOL.layout);
  assert.ok(clearOfZones(home.x, home.z, parts, POOL), "home outside every zone");
  // Off the walkway: the route from the start through every approach and back (as the route clearance test).
  const front = (deg) => ({ x: Math.sin((deg * Math.PI) / 180), z: Math.cos((deg * Math.PI) / 180) });
  const points = [POOL.layout.start, ...POOL.layout.slots.map((s) => ({ x: s.x + front(s.facing_deg).x * 2.2, z: s.z + front(s.facing_deg).z * 2.2 })), POOL.layout.start];
  for (let i = 0; i < points.length - 1; i++) {
    for (let t = 0; t <= 1; t += 0.02) {
      const x = points[i].x + (points[i + 1].x - points[i].x) * t;
      const z = points[i].z + (points[i + 1].z - points[i].z) * t;
      assert.ok(Math.hypot(home.x - x, home.z - z) >= 0.8, `home on the walkway near ${x.toFixed(1)}, ${z.toFixed(1)}`);
    }
  }
  // Offer spots from the player's positions along the route, every heading: outside every zone, or none.
  let found = 0;
  for (let i = 0; i < points.length - 1; i++) {
    for (let t = 0; t <= 1; t += 0.1) {
      const x = points[i].x + (points[i + 1].x - points[i].x) * t;
      const z = points[i].z + (points[i + 1].z - points[i].z) * t;
      for (let yaw = 0; yaw < 6.28; yaw += 0.8) {
        const spot = flameSpot(x, z, yaw, parts, POOL, POOL.layout);
        if (!spot) continue;
        found++;
        assert.ok(clearOfZones(spot.x, spot.z, parts, POOL), `spot ${spot.x.toFixed(2)}, ${spot.z.toFixed(2)} in a zone`);
        assert.ok(Math.abs(spot.x) <= 9.4 && Math.abs(spot.z) <= 9.4, "inside the fence");
      }
    }
  }
  assert.ok(found > 50);
  // The glide from home to each offer spot and back (T-329): when glidePathClear allows a glide, every point of the
  // path, sampled every 2 cm, is outside every zone; when it refuses, main.js jumps with a fade instead.
  let glides = 0;
  let jumps = 0;
  for (let i = 0; i < points.length - 1; i++) {
    for (let t = 0; t <= 1; t += 0.1) {
      const x = points[i].x + (points[i + 1].x - points[i].x) * t;
      const z = points[i].z + (points[i + 1].z - points[i].z) * t;
      for (let yaw = 0; yaw < 6.28; yaw += 0.8) {
        const spot = flameSpot(x, z, yaw, parts, POOL, POOL.layout);
        if (!spot) continue;
        if (!glidePathClear(home, spot, parts, POOL)) {
          jumps++;
          continue;
        }
        glides++;
        const n = Math.ceil(Math.hypot(spot.x - home.x, spot.z - home.z) / 0.02);
        for (let k = 0; k <= n; k++) {
          const px = home.x + ((spot.x - home.x) * k) / n;
          const pz = home.z + ((spot.z - home.z) * k) / n;
          assert.ok(clearOfZones(px, pz, parts, POOL, 0), `glide through a zone at ${px.toFixed(2)}, ${pz.toFixed(2)}`);
        }
      }
    }
  }
  assert.ok(glides > 0 && jumps > 0, `both cases occur (glides ${glides}, jumps ${jumps})`);
  const level = POOL.voltages.hv24;
  const near = [{ voltage: "hv24", box: { min: { x: -0.1, y: 0, z: -0.1 }, max: { x: 0.1, y: 3, z: 0.1 } } }];
  assert.equal(flameSpot(0, 0, 0, near, POOL, POOL.layout), null, `no spot within ${level.dv_m} m of a live part`);
});

/** A fake fetch: records requests, answers from a list of [status, body] (or throws for "offline"). */
function fakeFetch(replies) {
  const calls = [];
  const fn = async (url, options = {}) => {
    calls.push({ url, options });
    const reply = replies.shift();
    if (reply === "offline") throw new TypeError("Failed to fetch");
    const [status, body] = reply;
    return { ok: status >= 200 && status < 300, status, json: async () => (typeof body === "string" ? JSON.parse(body) : body) };
  };
  fn.calls = calls;
  return fn;
}

function memoryStorage() {
  const data = new Map();
  return { getItem: (k) => (data.has(k) ? data.get(k) : null), setItem: (k, v) => data.set(k, String(v)), removeItem: (k) => data.delete(k) };
}

test("status: anything but an enabled JSON answer keeps the game v1 (GitHub Pages, static server)", async () => {
  assert.equal((await fetchStatus(fakeFetch([[404, "{}"]]))).enabled, false);
  assert.equal((await fetchStatus(fakeFetch(["offline"]))).enabled, false);
  assert.equal((await fetchStatus(fakeFetch([[200, { enabled: false, reason: "no key" }]]))).enabled, false);
  const fetchFn = fakeFetch([[200, { enabled: true, access_code_required: true, model: "m", max_question_chars: 1000 }]]);
  const status = await fetchStatus(fetchFn);
  assert.deepEqual(status, { enabled: true, accessCodeRequired: true, model: "m", maxChars: 1000, reason: "" });
  assert.equal(fetchFn.calls[0].url, STATUS_URL);
});

test("glide path: a zone or an obstacle on the straight line means a jump", () => {
  const zone = [{ voltage: "hv24", box: { min: { x: -0.1, y: 0, z: -0.1 }, max: { x: 0.1, y: 3, z: 0.1 } } }];
  assert.equal(glidePathClear({ x: -5, z: 0 }, { x: 5, z: 0 }, zone, POOL), false, "straight through the zone");
  assert.equal(glidePathClear({ x: -5, z: 4 }, { x: 5, z: 4 }, zone, POOL), true, "well past it");
  const cabinet = { min: { x: -0.3, y: 0, z: 1.7 }, max: { x: 0.3, y: 2, z: 2.3 } };
  assert.equal(glidePathClear({ x: -5, z: 2 }, { x: 5, z: 2 }, [], POOL, [cabinet]), false, "through a cabinet");
  assert.equal(glidePathClear({ x: -5, z: 3 }, { x: 5, z: 3 }, [], POOL, [cabinet]), true);
  // A 4 cm post between two samples (T-332): samples at x = -5 + 0.25 k miss x = 0.1 to 0.14 without a margin.
  const post = { min: { x: 0.1, y: 0, z: 1.98 }, max: { x: 0.14, y: 2, z: 2.02 } };
  const n = Math.ceil(10 / PATH_STEP_M);
  const samples = Array.from({ length: n + 1 }, (_, k) => -5 + (10 * k) / n);
  assert.ok(samples.every((x) => x < post.min.x || x > post.max.x), "the post lies between two samples");
  assert.equal(glidePathClear({ x: -5, z: 2 }, { x: 5, z: 2 }, [], POOL, [post]), false, "a thin post blocks the glide");
  assert.equal(glidePathClear({ x: -5, z: 2.6 }, { x: 5, z: 2.6 }, [], POOL, [post]), true, "passing well beside it");
  // Any thin post crossing the line is caught, wherever it falls between samples, also on a diagonal path.
  for (let x0 = -1; x0 < 1; x0 += 0.013) {
    const thin = { min: { x: x0, y: 0, z: -3 }, max: { x: x0 + 0.01, y: 2, z: 3 } };
    assert.equal(glidePathClear({ x: -5, z: -2.3 }, { x: 5, z: 2.1 }, [], POOL, [thin]), false, `post at x ${x0.toFixed(3)}`);
  }
});

test("a jump fades the flame out, moves it and fades it in; a glide moves it gradually", async () => {
  const THREE = await import(new URL("../../web/vendor/three/three.module.js", import.meta.url).href);
  const { Flame, FADE_S } = await importWeb("flame.js");
  const flame = new Flame(new THREE.Scene(), { x: 0, z: 0 });
  flame.moveTo(4, 0, { jump: true });
  flame.update(FADE_S / 2, 0);
  assert.deepEqual(flame.position, { x: 0, z: 0 });
  assert.ok(flame.opacity < 1 && flame.body.material.opacity < 1, "fading out where it was");
  flame.update(FADE_S / 2 + 0.01, 0.2);
  assert.deepEqual(flame.position, { x: 4, z: 0 });
  assert.ok(flame.opacity < 0.1, "appears at the target invisible");
  flame.update(FADE_S, 0.6);
  assert.equal(flame.opacity, 1);
  assert.equal(flame.body.material.opacity, 1);
  flame.moveTo(0, 0);
  flame.update(0.5, 1);
  assert.ok(flame.position.x > 2 && flame.position.x < 4 && flame.opacity === 1, "glides, always visible");
});

test("question validation", () => {
  assert.equal(validateQuestion(""), "Please type a question.");
  assert.equal(validateQuestion("   "), "Please type a question.");
  assert.match(validateQuestion("x".repeat(1001)), /too long \(1001 characters, at most 1000\)/);
  assert.equal(validateQuestion("x".repeat(1000)), null);
});

test("ask: posts question and context with the access code, adds usage", async () => {
  const storage = memoryStorage();
  const answer = { answer: "Keep 1.5 m [1].", sources: [{ n: 1, id: "S2", title: "Zones", url: "safety-basis/#zones", cited: true }],
    tool_calls: [{ name: "search_safety_basis", args: { query: "zone" }, summary: "[1] Zones" }],
    usage: { calls: 2, input_tokens: 3000, output_tokens: 100, cost: 0.0004, cost_reported: true } };
  const fetchFn = fakeFetch([[200, answer], [200, { ...answer, usage: { calls: 1, input_tokens: 10, output_tokens: 5, cost: 0, cost_reported: false } }]]);
  const client = new AssistantClient({ fetchFn, storage });
  client.accessCode = "code-1";
  assert.equal(storage.getItem(ACCESS_CODE_STORAGE_KEY), "code-1");
  const result = await client.ask("  How far?  ", { phase: "report", run: [] });
  assert.ok(result.ok);
  assert.equal(result.answer, "Keep 1.5 m [1].");
  const { url, options } = fetchFn.calls[0];
  assert.equal(url, ASK_URL);
  assert.equal(options.method, "POST");
  assert.equal(options.headers["X-Access-Code"], "code-1");
  assert.deepEqual(JSON.parse(options.body), { question: "How far?", context: { phase: "report", run: [] } });
  await client.ask("Again?", {});
  assert.deepEqual(client.totals, { questions: 2, calls: 3, inputTokens: 3010, outputTokens: 105, cost: 0.0004, costReported: false });
  assert.equal(totalsText(client.totals), "2 questions · 3 calls · 3,115 tokens · $0.0004 (estimate: some costs not reported)");
});

test("ask: errors become messages; a 401 clears the code; nothing is sent for an invalid question", async () => {
  const storage = memoryStorage();
  const fetchFn = fakeFetch([[401, { error: "Wrong or missing access code." }], [429, { error: "Too many questions. Wait 30 s." }], [502, "not json"], "offline", [200, { nope: 1 }]]);
  const client = new AssistantClient({ fetchFn, storage });
  client.accessCode = "bad";
  assert.deepEqual(await client.ask("q", {}), { ok: false, needCode: true, error: "Wrong or missing access code." });
  assert.equal(client.accessCode, "");
  assert.match((await client.ask("q", {})).error, /Too many questions/);
  assert.match((await client.ask("q", {})).error, /failed \(502\)/);
  assert.match((await client.ask("q", {})).error, /cannot be reached/);
  assert.match((await client.ask("q", {})).error, /cannot read/);
  assert.equal((await client.ask("", {})).error, "Please type a question.");
  assert.equal(fetchFn.calls.length, 5);
  assert.deepEqual(client.totals, emptyTotals());
});

test("usage totals and blocked storage", () => {
  const t = addUsage(emptyTotals(), { calls: 1, input_tokens: 5, output_tokens: 5, cost: 0.001 });
  assert.equal(totalsText(t), "1 question · 1 call · 10 tokens · $0.0010");
  const blocked = { getItem() { throw new Error("blocked"); }, setItem() { throw new Error("blocked"); }, removeItem() {} };
  const client = new AssistantClient({ fetchFn: fakeFetch([]), storage: blocked });
  client.accessCode = "x";
  assert.equal(client.accessCode, "");
});

test("answer HTML: escaped text, linked citations, cited sources and compact tool calls", () => {
  const html = assistantAnswerHtml({
    answer: "Keep <b>1.5 m</b> [1, 2].\nNever touch [3].",
    sources: [
      { n: 1, id: "S2", title: "Zones & PPE", url: "safety-basis/#zones", cited: true },
      { n: 2, id: "S9", title: "Values", url: "safety-basis/#values", cited: true },
      { n: 3, id: "S5", title: "Not cited", url: "safety-basis/#x", cited: false },
    ],
    toolCalls: [{ name: "search_safety_basis", args: { query: "zone <x>" }, summary: "[1] Zones" }],
  });
  assert.ok(html.includes("Keep &lt;b&gt;1.5 m&lt;/b&gt;"));
  assert.ok(html.includes(`<a href="${DOCS_BASE}safety-basis/#zones"`));
  assert.ok(html.includes("<br>Never touch"));
  assert.match(html, /<ol class="as-sources"><li value="1">.*Zones &amp; PPE.*<li value="2">/s);
  assert.ok(!html.includes(">Not cited</a></li>"), "only cited sources are listed");
  assert.ok(html.includes("search_safety_basis(&quot;zone &lt;x&gt;&quot;)"));
  const none = assistantAnswerHtml({ answer: "No citation.", sources: [{ n: 1, id: "S1", title: "T", url: "u", cited: false }] });
  assert.ok(none.includes('<li value="1">'), "all sources when none is cited");
});

test("'Explain this failure' asks only why during play, and for the safe way between stations and in the report", () => {
  const play = explainQuestion("play");
  assert.match(play, /Why was that wrong\?/);
  assert.doesNotMatch(play, /safe way/i);
  for (const phase of ["between_stations", "report"]) assert.match(explainQuestion(phase), /what is the safe way/);
  assert.match(read("../../web/js/ui.js"), /send\(explainQuestion\(phase\)\)/);
});

test("inert without a server: the panel and buttons start hidden and open only after an enabled status", () => {
  const html = read("../../web/index.html");
  assert.match(html, /<section id="assistant" class="overlay" hidden>/);
  assert.match(html, /<button id="sum-ask" class="assistant-ask" hidden>/);
  assert.match(html, /<button id="rep-ask" class="assistant-ask" hidden>/);
  assert.match(html, /<textarea id="as-question" maxlength="1000"/);
  const main = read("../../web/js/main.js");
  const created = main.indexOf("assistant.flame = new Flame(");
  assert.ok(created > main.indexOf("if (!status.enabled) return;"), "the flame is created only for an enabled status");
  assert.ok(main.indexOf("ui.assistantAvailable(") > main.indexOf("if (!status.enabled) return;"));
});

test("the panel opens during play only through the flame (E), and from the summary and the report", () => {
  const main = read("../../web/js/main.js");
  const opens = [...main.matchAll(/openAssistant\("(\w+)"/g)].map((m) => m[1]);
  assert.deepEqual(opens, ["play"], "the only direct opening in play is the flame");
  const flameBranch = main.slice(main.indexOf('e.code === "KeyE" && !ui.open && onFlame()'), main.indexOf('openAssistant("play", offer)'));
  assert.ok(flameBranch.length > 0 && flameBranch.length < 200);
  assert.match(flameBranch, /e\.preventDefault\(\)/, "the E must not type into the question box the panel focuses (T-336)");
  assert.match(read("../../web/js/ui.js"), /onAsk\(id === "rep-ask" \? "report" : "between_stations"\)/);
  assert.match(main, /if \(ui\.open === "assistant"\) \{/, "typing in the panel never reaches the game keys");
});

test("the panel and flame use palette tokens, never raw colours, in the CSS", () => {
  const css = read("../../web/css/style.css");
  const block = css.slice(css.indexOf("/* Version 1.1 safety assistant"));
  assert.ok(block.length > 100);
  assert.doesNotMatch(block, /#[0-9a-fA-F]{3,6}\b/);
});

test("the access-code row obeys its hidden attribute (T-335)", () => {
  // `.as-code { display: block }` would otherwise override [hidden], so the field always showed.
  const css = readFileSync(new URL("../../web/css/style.css", import.meta.url), "utf8");
  assert.match(css, /\.as-code\[hidden\]\s*\{\s*display:\s*none;?\s*\}/);
  const html = readFileSync(new URL("../../web/index.html", import.meta.url), "utf8");
  assert.match(html, /id="as-code-row"[^>]*class="[^"]*as-code|class="[^"]*as-code[^"]*"[^>]*id="as-code-row"/);
});

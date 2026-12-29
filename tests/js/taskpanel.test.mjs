// Node tests for the task panel view model (web/js/taskpanel.js) and its HTML (web/js/ui.js taskPanelHtml).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { Game, MAX_LIVES } from "../../web/js/game.js";
import { taskPanelModel, choosePanel, guideLabels, chooseGuide, guideProgress } from "../../web/js/taskpanel.js";

const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
const byId = (id) => pool.cases.find((c) => c.id === id);
const plain = (k) => ({
  live: [],
  targets: Object.fromEntries(k.steps.filter((s) => s.type === "interact" || s.type === "use").map((s) => [s.target, { x: 0, y: 1, z: 0 }])),
  approach: { x: 0, z: 0 },
});

function makeGame(ids = ["C01", "C07", "C04"], emergencyId = "E02") {
  const cases = ids.map(byId);
  const emergency = emergencyId ? pool.emergencies.find((e) => e.id === emergencyId) : null;
  return new Game({
    pool, cases, stations: cases.map(plain), seed: 1, start: { x: 0, z: 0 },
    emergency, emergencyStation: emergency && plain(emergency),
  });
}

function finishCase(game) {
  while (game.step) {
    if (game.step.type === "choose") {
      game.interact(0, 0);
      game.answer(game.step.answer);
      game.closeQuestion();
    } else if (game.step.type === "equip") {
      for (const id of game.step.items) game.toggleItem(id);
      game.checkEquip();
    } else {
      for (const id of game.step.requires) if (!game.equipped.has(id)) game.toggleItem(id);
      game.interact(0, 0);
    }
  }
  game.nextCase();
}

test("task panel defaults to on and remembers off", () => {
  assert.equal(choosePanel(null), true);
  assert.equal(choosePanel("on"), true);
  assert.equal(choosePanel("off"), false);
});

test("route lists the stations and the emergency in order, the emergency hidden until it starts", () => {
  const game = makeGame();
  const m = taskPanelModel(game, { x: 0, z: 0 });
  assert.equal(m.route.length, 4);
  assert.deepEqual(m.route.map((r) => r.status), ["current", "todo", "todo", "todo"]);
  assert.deepEqual(m.route.map((r) => r.number), [1, 2, null, 3]);
  assert.equal(m.route[2].emergency, true);
  assert.doesNotMatch(m.route[2].title, new RegExp(game.cases[2].title));
  assert.equal(m.route[2].voltage, "");
  assert.equal(m.route[0].voltage, "24 kV");
  assert.equal(m.lives, MAX_LIVES);
  assert.equal(m.maxLives, MAX_LIVES);
  assert.equal(m.emergencySeconds, null);
  assert.equal(m.routeSeconds, game.routeTime);
});

test("current task: steps with done/current/todo and the current step index", () => {
  const game = makeGame();
  let m = taskPanelModel(game, { x: 0, z: 0 });
  assert.equal(m.current.title, byId("C01").title);
  assert.equal(m.current.stepIndex, 0);
  assert.equal(m.current.steps[0].status, "current");
  assert.ok(m.current.steps.slice(1).every((s) => s.status === "todo"));
  assert.match(m.current.hint, /question/);
  game.interact(0, 0);
  game.answer(game.step.answer);
  game.closeQuestion();
  m = taskPanelModel(game);
  assert.equal(m.current.stepIndex, 1);
  assert.deepEqual(m.current.steps.slice(0, 2).map((s) => s.status), ["done", "current"]);
  assert.equal(m.current.hint, ""); // no position given
});

test("done stations carry their points; the emergency shows its countdown and title once it starts", () => {
  const game = makeGame();
  finishCase(game);
  finishCase(game);
  const m = taskPanelModel(game);
  assert.deepEqual(m.route.map((r) => r.status), ["done", "done", "current", "todo"]);
  assert.equal(m.route[0].points, 100);
  assert.equal(m.score, 200);
  assert.equal(m.route[2].title, game.cases[2].title);
  assert.equal(m.current.emergency, true);
  assert.match(m.current.briefing, new RegExp(game.cases[2].alarm.slice(0, 20).replace(/[.*+?^${}()|[\]\\]/g, "\\$&")));
  assert.equal(m.emergencySeconds, game.emergencyTime);
});

test("an emergency time-out shows as outage, a game over leaves the rest not completed", () => {
  const game = makeGame();
  finishCase(game);
  finishCase(game);
  game.update(game.emergencyTime + 1, 50, 50); // the countdown runs out: outage
  let m = taskPanelModel(game);
  assert.equal(m.route[2].status, "outage");
  assert.equal(m.route[2].points, 0);
  game.nextCase();
  m = taskPanelModel(game);
  assert.deepEqual(m.route.map((r) => r.status), ["done", "done", "outage", "current"]);
  game.finished = true; // e.g. game over or time-up
  m = taskPanelModel(game);
  assert.equal(m.route[3].status, "missed");
  assert.equal(m.current, null);
});

test("needs lists missing required items only, never distractors", () => {
  const kase = pool.cases.find((c) => c.steps.some((s) => s.type === "equip" && s.items.length > 1));
  const game = makeGame([kase.id], null);
  while (game.step.type !== "equip") { // answer and do the steps before the equip step
    if (game.step.type === "choose") {
      game.interact(0, 0);
      game.answer(game.step.answer);
      game.closeQuestion();
    } else {
      for (const id of game.step.requires) game.toggleItem(id);
      game.interact(0, 0);
    }
  }
  game.equipped.clear();
  let m = taskPanelModel(game);
  const step = game.step;
  assert.deepEqual(m.current.needs.map((n) => n.id), step.items);
  assert.ok(m.current.needs.every((n) => n.label && !game.items[n.id].unsafe));
  game.toggleItem(step.items[0]);
  game.toggleItem("water_extinguisher"); // a distractor in hand is not listed
  m = taskPanelModel(game);
  assert.deepEqual(m.current.needs.map((n) => n.id), step.items.slice(1));
  assert.ok(!m.current.needs.some((n) => n.id === "water_extinguisher"));
});

test("needs lists a use step's tool and its other required items (T-108 use steps)", () => {
  // A synthetic use step with extra requirements, so the order "tool first, then requires" is pinned down.
  const kase = {
    ...byId("C11"),
    steps: [{ type: "use", id: "u", text: "Use it", tool: "co2_extinguisher", target: "fire_base", min_m: 1.25, max_m: 2.25, requires: ["helmet", "boots"], done_text: "Done." }],
  };
  const game = new Game({ pool, cases: [kase], stations: [plain(kase)], seed: 1, start: { x: 0, z: 0 } });
  let m = taskPanelModel(game);
  assert.deepEqual(m.current.needs.map((n) => n.id), ["co2_extinguisher", "helmet", "boots"]);
  assert.equal(m.current.needs[0].label, game.items.co2_extinguisher.label);
  game.toggleItem("co2_extinguisher");
  game.toggleItem("water_extinguisher"); // the unsuitable tool is never listed
  m = taskPanelModel(game);
  assert.deepEqual(m.current.needs.map((n) => n.id), ["helmet", "boots"]);
  // The real C11 use step: the CO2 extinguisher is needed until it is carried.
  const c11 = byId("C11");
  const use = c11.steps.find((s) => s.type === "use");
  const real = new Game({ pool, cases: [c11], stations: [plain(c11)], seed: 1, start: { x: 0, z: 0 } });
  real.stepIndex = c11.steps.indexOf(use);
  assert.deepEqual(taskPanelModel(real).current.needs.map((n) => n.id), [use.tool, ...use.requires]);
});

test("task panel HTML escapes pool text", async () => {
  const { taskPanelHtml } = await import("../../web/js/ui.js");
  const game = makeGame();
  const m = taskPanelModel(game);
  m.current.title = "<script>x</script>";
  m.route[0].title = "a & b";
  const html = taskPanelHtml(m);
  assert.ok(!html.includes("<script>"));
  assert.match(html, /&lt;script&gt;/);
  assert.match(html, /a &amp; b/);
});

test("Guide me defaults to off and remembers on", () => {
  assert.equal(chooseGuide(null), false);
  assert.equal(chooseGuide("off"), false);
  assert.equal(chooseGuide("on"), true);
});

test("guide labels: route order, current highlighted, upcoming dimmed, the emergency hidden until inserted", () => {
  const game = makeGame(); // C01, C07, [E02 at index 2], C04
  assert.equal(game.emergencyIndex, 2);
  const labels = guideLabels(game);
  assert.deepEqual(labels.map((l) => l.number), [1, 2, null, 3]);
  assert.deepEqual(labels.map((l) => l.state), ["current", "todo", "hidden", "todo"]);
  assert.deepEqual(labels.map((l) => l.text), ["1", "2", "", "3"]);
  assert.deepEqual(labels.map((l) => l.index), [0, 1, 2, 3]);
  finishCase(game);
  assert.deepEqual(guideLabels(game).map((l) => l.text), ["✓", "2", "", "3"]);
  assert.deepEqual(guideLabels(game).map((l) => l.state), ["done", "current", "hidden", "todo"]);
});

test("guide labels: the kiosk shows '!' from its alarm, the stations keep the numbers of the panel and the messages", () => {
  const game = makeGame();
  finishCase(game);
  finishCase(game); // the emergency starts now
  assert.equal(game.caseIndex, game.emergencyIndex);
  const labels = guideLabels(game);
  assert.deepEqual(labels.map((l) => l.number), [1, 2, null, 3]);
  assert.deepEqual(labels.map((l) => l.number), taskPanelModel(game).route.map((r) => r.number));
  assert.deepEqual(taskPanelModel(game, null, { guide: true }).route.map((r) => r.guide), labels.map((l) => l.number));
  assert.deepEqual(labels.map((l) => l.state), ["done", "done", "current", "todo"]);
  assert.deepEqual(labels.map((l) => l.text), ["✓", "✓", "!", "3"]);
  game.update(game.emergencyTime + 1, 50, 50); // outage: the kiosk is not completed
  game.nextCase();
  assert.deepEqual(guideLabels(game).map((l) => l.text), ["✓", "✓", "✗", "3"]);
  assert.deepEqual(guideLabels(game).map((l) => l.state), ["done", "done", "missed", "current"]);
});

test("guide progress: the legend header counts like the markers, without the kiosk", () => {
  const game = makeGame(); // C01, C07, [E02 at index 2], C04
  assert.deepEqual(guideProgress(guideLabels(game)), { number: 1, total: 3 });
  finishCase(game);
  finishCase(game); // the emergency has no number (the header says EMERGENCY)
  assert.deepEqual(guideProgress(guideLabels(game)), { number: null, total: 3 });
  game.update(game.emergencyTime + 1, 50, 50);
  game.nextCase(); // C04 is 3 of 3, as its marker shows and as game.progress counts
  assert.deepEqual(guideProgress(guideLabels(game)), { number: 3, total: 3 });
  assert.deepEqual([game.progress.number, game.progress.total], [3, 3]);
});

test("guide labels without an emergency and after the end; display only (no effect on score or lives)", () => {
  const game = makeGame(["C01", "C07"], null);
  assert.deepEqual(guideLabels(game).map((l) => l.text), ["1", "2"]);
  const before = { score: game.score, lives: game.lives, caseIndex: game.caseIndex, results: JSON.stringify(game.results) };
  guideLabels(game);
  taskPanelModel(game, { x: 0, z: 0 }, { guide: true });
  assert.deepEqual({ score: game.score, lives: game.lives, caseIndex: game.caseIndex, results: JSON.stringify(game.results) }, before);
  finishCase(game);
  finishCase(game);
  assert.equal(game.finished, true);
  assert.deepEqual(guideLabels(game).map((l) => l.state), ["done", "done"]);
  const over = makeGame(); // a game over before the emergency leaves the kiosk hidden
  over.finished = true;
  assert.deepEqual(guideLabels(over).map((l) => l.state), ["missed", "missed", "hidden", "missed"]);
});

test("task panel shows the guide numbers only with Guide me on", async () => {
  const { taskPanelHtml } = await import("../../web/js/ui.js");
  const game = makeGame();
  assert.deepEqual(taskPanelModel(game).route.map((r) => r.guide), [null, null, null, null]);
  assert.doesNotMatch(taskPanelHtml(taskPanelModel(game)), /tp-guide/);
  let m = taskPanelModel(game, null, { guide: true });
  assert.deepEqual(m.route.map((r) => r.guide), [1, 2, null, 3]);
  assert.equal((taskPanelHtml(m).match(/class="tp-guide"/g) ?? []).length, 3);
  finishCase(game);
  finishCase(game);
  m = taskPanelModel(game, null, { guide: true });
  assert.deepEqual(m.route.map((r) => r.guide), [1, 2, null, 3]);
  assert.match(taskPanelHtml(m), /<b class="tp-guide">3<\/b>/);
});

test("runLabel: the seed, with the release when one is active (report and in-scene HUD, T-207)", async () => {
  const { runLabel } = await import("../../web/js/taskpanel.js");
  assert.equal(runLabel(42), "seed 42");
  assert.equal(runLabel(42, null), "seed 42");
  assert.equal(runLabel(42, "v2.0"), "seed 42, release v2.0");
  assert.equal(runLabel(0, "v2.0"), "seed 0, release v2.0");
});

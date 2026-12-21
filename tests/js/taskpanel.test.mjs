// Node tests for the task panel view model (web/js/taskpanel.js) and its HTML (web/js/ui.js taskPanelHtml).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { Game, MAX_LIVES } from "../../web/js/game.js";
import { taskPanelModel, choosePanel } from "../../web/js/taskpanel.js";

const pool = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
const byId = (id) => pool.cases.find((c) => c.id === id);
const plain = (k) => ({
  live: [],
  targets: Object.fromEntries(k.steps.filter((s) => s.type === "interact").map((s) => [s.target, { x: 0, y: 1, z: 0 }])),
  approach: { x: 0, z: 0 },
});

function makeGame(ids = ["C09", "C07", "C04"], emergencyId = "E02") {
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
  assert.equal(m.current.title, byId("C09").title);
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

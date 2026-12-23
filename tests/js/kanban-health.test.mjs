// Node tests for the laptop-health badge of the dashboard (web/kanban/live.js).
import { test } from "node:test";
import assert from "node:assert/strict";
import { healthBadge } from "../../web/kanban/live.js";

test("health badge shows state with symbol and word, not colour only", () => {
  const b = healthBadge({ available: true, stale: false, age_seconds: 5, limits: { red: "pause" },
    latest: { time: "12:00:00", cpu: 99, cpu_avg: 91, ram: 90, state: "RED" } });
  assert.equal(b.cls, "RED");
  assert.match(b.text, /⛔ laptop RED · CPU 91 % · RAM 90 %/);
  assert.match(b.title, /overloaded/);
  assert.match(b.title, /RED: pause/);
});

test("health badge: no log or a stale log shows the monitor as off", () => {
  assert.equal(healthBadge(null).cls, "off");
  assert.equal(healthBadge({ available: false, reason: "no log" }).title, "no log");
  const stale = healthBadge({ available: true, stale: true, age_seconds: 600, latest: { state: "GREEN" } });
  assert.equal(stale.cls, "off");
  assert.match(stale.text, /stopped \(10 min ago\)/);
});

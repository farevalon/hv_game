// Pointer-lock guard of web/js/controls.js (T-157): one request at a time, so a second click while the first request
// is pending cannot be refused by the browser and pause a game whose lock then lands behind the pause overlay.
import { test } from "node:test";
import assert from "node:assert/strict";
import { register } from "node:module";

const three = new URL("../../web/vendor/three/three.module.js", import.meta.url).href;
register(`data:text/javascript,${encodeURIComponent(`export async function resolve(s, c, n) { return s === "three" ? { url: ${JSON.stringify(three)}, shortCircuit: true } : n(s, c); }`)}`);
const handlers = {};
globalThis.document ??= { addEventListener: (type, fn) => (handlers[type] ??= []).push(fn) };
const fire = (type) => (handlers[type] ?? []).forEach((fn) => fn({}));
globalThis.window ??= { addEventListener: () => {} };
const THREE = await import(three);
const { FirstPersonControls: Controls, NEXT_TOOL_KEY, slotForKey } = await import("../../web/js/controls.js");
const { readFileSync, readdirSync } = await import("node:fs");

/** A canvas stand-in whose requestPointerLock returns a promise the test settles by hand. */
function fakeCanvas() {
  const dom = { requests: [] };
  dom.requestPointerLock = () =>
    new Promise((resolve, reject) => {
      dom.requests.push({
        grant: () => {
          document.pointerLockElement = dom;
          resolve();
        },
        refuse: () => reject(new Error("refused")),
      });
    });
  return dom;
}

function setup() {
  document.pointerLockElement = null;
  const dom = fakeCanvas();
  const controls = new Controls(new THREE.PerspectiveCamera(), dom, 9.7);
  let errors = 0;
  controls.onLockError = () => errors++;
  return { dom, controls, errors: () => errors };
}

const tick = () => new Promise((r) => setTimeout(r, 0));

test("a second lock() while the first request is pending makes no second request", async () => {
  const { dom, controls, errors } = setup();
  controls.lock();
  controls.lock(); // double-click on Start, or a click on the scene, before the first lock lands
  assert.equal(dom.requests.length, 1);
  dom.requests[0].grant();
  await tick();
  assert.equal(errors(), 0);
  controls.lock(); // already locked: nothing to do
  assert.equal(dom.requests.length, 1);
});

test("a refused request reports an error and allows a new request", async () => {
  const { dom, controls, errors } = setup();
  controls.lock();
  dom.requests[0].refuse();
  await tick();
  assert.equal(errors(), 1);
  controls.lock(); // Resume after the refusal
  assert.equal(dom.requests.length, 2);
});

test("a refusal while the canvas holds the lock is not reported", async () => {
  const { dom, controls, errors } = setup();
  controls.lock();
  document.pointerLockElement = dom; // the lock landed through another path
  dom.requests[0].refuse();
  await tick();
  assert.equal(errors(), 0);
});

test("a browser that throws synchronously reports the error and can retry", () => {
  const { controls, errors } = setup();
  controls.dom.requestPointerLock = () => {
    throw new Error("old browser");
  };
  controls.lock();
  assert.equal(errors(), 1);
  assert.equal(controls.lockPending, false);
});

test("a request whose promise never settles is ended by the pointerlockerror event", () => {
  const { dom, controls } = setup();
  controls.lock(); // the promise of this request is never settled by the test
  assert.equal(controls.lockPending, true);
  fire("pointerlockerror");
  controls.lock(); // not blocked: a new request is made
  assert.equal(dom.requests.length, 2);
});

test("a browser without a promise ends the request through pointerlockchange", () => {
  const { controls } = setup();
  let requests = 0;
  controls.dom.requestPointerLock = () => {
    requests++; // returns undefined, like older browsers
  };
  controls.lock();
  assert.equal(controls.lockPending, false);
  fire("pointerlockchange");
  controls.lock();
  assert.equal(requests, 2);
});

test("Q is the next-tool key and no other binding uses it (T-203, T-248)", () => {
  assert.equal(NEXT_TOOL_KEY, "KeyQ");
  assert.equal(slotForKey("KeyQ"), null);
  const dir = new URL("../../web/js/", import.meta.url);
  const sources = Object.fromEntries(
    readdirSync(dir).filter((f) => f.endsWith(".js")).map((f) => [f, readFileSync(new URL(f, dir), "utf8")]),
  );
  // Every key code the game binds, across all modules: Q appears only as NEXT_TOOL_KEY in controls.js.
  const bound = new Set(Object.values(sources).flatMap((src) => [...src.matchAll(/"Key([A-Z])"/g)].map((m) => m[1])));
  assert.deepEqual([...bound].sort(), ["A", "C", "D", "E", "I", "M", "Q", "S", "T", "V", "W", "X"]);
  const withQ = Object.entries(sources).filter(([, src]) => /"KeyQ"|'KeyQ'|e\.key === "q"/i.test(src)).map(([f]) => f);
  assert.deepEqual(withQ, ["controls.js"]);
  assert.equal(sources["controls.js"].match(/"KeyQ"/g).length, 1);
  assert.match(sources["main.js"], /e\.code === NEXT_TOOL_KEY && !ui\.open\) \{\s*game\.nextTool\(\)/);
});

// ---- dialogs stop the worker (T-388) -------------------------------------------------------------------------------
/** A page whose elements accept everything ui.js does with them. */
function fakePage() {
  const make = () => {
    const el = { hidden: false, onclick: null, disabled: false, dataset: {}, classList: { add() {} }, focus() {}, querySelectorAll: () => [], querySelector: () => null };
    return el;
  };
  const elements = new Map();
  document.documentElement = { style: { setProperty() {} } };
  document.querySelectorAll = () => [];
  document.getElementById = (id) => elements.get(id) ?? elements.set(id, make()).get(id);
  return (id) => document.getElementById(id);
}

test("no dialog lets the worker walk on, and a held key does not act when it closes", async () => {
  const $ = fakePage();
  const { Ui } = await import("../../web/js/ui.js");
  const { controls } = setup();
  const ui = new Ui();
  ui.onShow = () => controls.stop(); // as main.js, checked below
  const resume = () => {
    ui.hide();
    controls.enabled = true;
  };
  const key = (type, code, repeat = false) => (handlers[type] ?? []).forEach((fn) => fn({ code, key: code, repeat }));
  const walked = () => {
    const { x, z } = controls.position;
    for (let i = 0; i < 30; i++) controls.update(1 / 60);
    return Math.hypot(controls.position.x - x, controls.position.z - z);
  };
  const step = { question: "?", options: ["a", "b"], answer: 0 };
  const result = { points: 100, events: [] };
  const kase = { title: "t", recommendation: "r", common_mistake: "m", sources: [] };
  const dialogs = {
    question: { open: () => ui.question(step, () => ({ correct: true, explanation: "" }), resume), close: () => $("q-continue").onclick() },
    summary: { open: () => ui.caseSummary(kase, result, false, resume), close: () => $("sum-continue").onclick() },
    inventory: { open: () => ui.inventory([], new Set(), () => {}, resume), close: () => $("inv-close").onclick() },
    pause: { open: () => ui.pause({ summary: { lives: 3, maxLives: 3, steps: [], needs: [] }, run: "", onResume: resume }), close: () => $("pause-button").onclick() },
  };
  resume();
  for (const [name, dialog] of Object.entries(dialogs)) {
    controls.teleport(0, 0);
    key("keydown", "KeyW");
    assert.ok(walked() > 0.5, `${name}: W walks before it opens`);
    dialog.open();
    assert.equal(ui.open, name);
    assert.equal(walked(), 0, `${name}: W held behind it`);
    key("keydown", "KeyW", true); // the keyboard's auto-repeat
    key("keydown", "KeyD"); // a key pressed in the dialog
    assert.equal(walked(), 0, `${name}: keys pressed in it`);
    dialog.close();
    key("keydown", "KeyW", true);
    assert.equal(walked(), 0, `${name}: still held after it closed`);
    key("keyup", "KeyW");
    key("keyup", "KeyD");
    key("keydown", "KeyW");
    assert.ok(walked() > 0.5, `${name}: a new press walks again`);
    key("keyup", "KeyW");
  }
  const main = readFileSync(new URL("../../web/js/main.js", import.meta.url), "utf8");
  assert.match(main, /ui\.onShow = \(\) => controls\.stop\(\);/);
  assert.match(main, /if \(e\.repeat\) return;/);
});

test("a key held through an electrocution or burn does not walk after the respawn (T-388)", () => {
  const { controls } = setup();
  const key = (type, repeat = false) => (handlers[type] ?? []).forEach((fn) => fn({ code: "KeyW", key: "w", repeat }));
  const walked = () => {
    const { x, z } = controls.position;
    for (let i = 0; i < 30; i++) controls.update(1 / 60);
    return Math.hypot(controls.position.x - x, controls.position.z - z);
  };
  controls.enabled = true;
  for (const during of [false, true]) {
    controls.teleport(0, 0);
    if (!during) key("keydown");
    controls.frozen = true;
    if (during) key("keydown"); // pressed while the worker lies on the ground
    assert.equal(walked(), 0);
    controls.unfreeze();
    key("keydown", true);
    assert.equal(walked(), 0, "still held");
    key("keyup");
    key("keydown");
    assert.ok(walked() > 0.5, "pressed again");
    key("keyup");
  }
  // Between a station's last step and its summary.
  controls.teleport(0, 0);
  key("keydown");
  controls.halted = true;
  assert.equal(walked(), 0);
  controls.halted = false;
  assert.ok(walked() > 0.5, "the controls come back");
});

test("main.js: the respawn forgets the keys, and nobody walks while the rules are paused (T-388)", () => {
  const main = readFileSync(new URL("../../web/js/main.js", import.meta.url), "utf8");
  const respawn = main.slice(main.indexOf('.on("respawn"'), main.indexOf('.on("climb"'));
  assert.match(respawn, /controls\.unfreeze\(\);/);
  assert.match(main, /controls\.halted = game\.paused;[^\n]*\n\s*controls\.update\(dt\);/);
});

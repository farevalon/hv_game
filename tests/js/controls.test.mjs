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
const { FirstPersonControls: Controls, LAST_TOOL_KEY, slotForKey } = await import("../../web/js/controls.js");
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

test("Q is the last-tool key and no other binding uses it (T-203)", () => {
  assert.equal(LAST_TOOL_KEY, "KeyQ");
  assert.equal(slotForKey("KeyQ"), null);
  const dir = new URL("../../web/js/", import.meta.url);
  const sources = Object.fromEntries(
    readdirSync(dir).filter((f) => f.endsWith(".js")).map((f) => [f, readFileSync(new URL(f, dir), "utf8")]),
  );
  // Every key code the game binds, across all modules: Q appears only as LAST_TOOL_KEY in controls.js.
  const bound = new Set(Object.values(sources).flatMap((src) => [...src.matchAll(/"Key([A-Z])"/g)].map((m) => m[1])));
  assert.deepEqual([...bound].sort(), ["A", "C", "D", "E", "I", "M", "Q", "S", "T", "V", "W", "X"]);
  const withQ = Object.entries(sources).filter(([, src]) => /"KeyQ"|'KeyQ'|e\.key === "q"/i.test(src)).map(([f]) => f);
  assert.deepEqual(withQ, ["controls.js"]);
  assert.equal(sources["controls.js"].match(/"KeyQ"/g).length, 1);
  assert.match(sources["main.js"], /e\.code === LAST_TOOL_KEY && !ui\.open\) \{\s*game\.switchToLastTool\(\)/);
});

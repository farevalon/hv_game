// The Unity WebGL pointer-lock plugin (unity/Assets/Plugins/WebGL/PointerLock.jslib, T-263/T-269), run in a vm with a
// fake canvas, document and clock: a click in play locks in its mousedown; a click that closes a panel (Resume) locks
// when C# turns Want on shortly after; a key press, a stale click or a click on a panel that stays open does not.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import vm from "node:vm";

const SOURCE = readFileSync(new URL("../../unity/Assets/Plugins/WebGL/PointerLock.jslib", import.meta.url), "utf-8");

function plugin({ activation = true } = {}) {
  const listeners = {};
  const documentListeners = {};
  const clock = { now: 1000 };
  const requests = [];
  const document = {
    pointerLockElement: null,
    addEventListener: (type, fn) => ((documentListeners[type] ??= []).push(fn)),
    querySelector: () => canvas,
    exitPointerLock() {
      this.pointerLockElement = null;
    },
  };
  const canvas = {
    addEventListener: (type, fn) => ((listeners[type] ??= []).push(fn)),
    requestPointerLock() {
      requests.push(clock.now);
      document.pointerLockElement = canvas;
      return Promise.resolve();
    },
  };
  const library = {};
  const context = {
    LibraryManager: { library },
    mergeInto: (target, entries) => Object.assign(target, entries),
    Module: { canvas },
    document,
    performance: { now: () => clock.now },
    navigator: activation === null ? {} : { userActivation: { isActive: activation } },
  };
  vm.runInNewContext(SOURCE, context);
  const fire = (type) => (listeners[type] ?? []).forEach((fn) => fn());
  return {
    lib: library,
    want: (on) => library.HvGamePointerLockWant(on ? 1 : 0),
    click: () => {
      fire("mousedown");
      fire("mouseup");
    },
    key: () => (documentListeners.keydown ?? []).forEach((fn) => fn()),
    release: () => {
      library.HvGamePointerLockWant(0);
      library.HvGamePointerLockExit();
    },
    tick: (ms) => (clock.now += ms),
    requests,
    locked: () => library.HvGamePointerLocked() === 1,
  };
}

test("a click in play takes the lock in its mousedown (T-263)", () => {
  const p = plugin();
  p.want(true);
  assert.equal(p.requests.length, 0, "Want alone asks for nothing");
  p.click();
  assert.equal(p.requests.length, 1);
  assert.ok(p.locked());
});

test("a click on Resume locks when Want turns on right after it (T-269)", () => {
  const p = plugin();
  p.want(true);
  p.click();
  p.release(); // Esc: the pause screen opens
  assert.equal(p.locked(), false);
  p.click(); // on Resume: Want is still false, nothing asked
  assert.equal(p.requests.length, 1);
  p.tick(120); // Unity runs the button a few frames later
  p.want(false);
  p.want(true);
  assert.equal(p.requests.length, 2, "the resume click took the lock");
  assert.ok(p.locked());
  p.want(true);
  assert.equal(p.requests.length, 2, "asked once, not every frame");
});

test("a keyboard resume stays unlocked, even shortly after a click on the panel", () => {
  const p = plugin();
  p.want(false);
  p.want(true);
  assert.equal(p.requests.length, 0, "Want on without any click (e.g. Enter on Resume)");
  p.release();
  p.click(); // e.g. Restart, then Cancel: the panel stays open
  p.key(); // then Enter on Resume
  p.want(true);
  assert.equal(p.requests.length, 0);
});

test("a click long before Want turns on does not lock", () => {
  const p = plugin();
  p.want(false);
  p.click();
  p.tick(5000);
  p.want(true);
  assert.equal(p.requests.length, 0);
});

test("a click is used once, and not without user activation", () => {
  const p = plugin({ activation: false });
  p.want(false);
  p.click();
  p.want(true);
  assert.equal(p.requests.length, 0, "the browser reports no activation: no request");
  const q = plugin({ activation: null }); // no navigator.userActivation (older browsers): rely on the window
  q.want(false);
  q.click();
  q.want(true);
  assert.equal(q.requests.length, 1);
  q.release();
  q.want(true);
  assert.equal(q.requests.length, 1, "the click was used up");
});

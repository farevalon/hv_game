// Node tests for the icon library (run by tests/test_js.py, or directly: node --test tests/js).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import {
  drawIcon,
  iconDataUrl,
  hasIcon,
  ICON_IDS,
  ITEM_ICON_IDS,
  UI_ICON_IDS,
  FALLBACK_ICON,
} from "../../web/js/icons.js";

/** A fake 2D context that records every method call and property assignment. */
function fakeContext() {
  const calls = [];
  const target = {};
  const ctx = new Proxy(target, {
    get(_, key) {
      if (key === "calls") return calls;
      if (key in target) return target[key];
      return (...args) => calls.push([key, ...args]);
    },
    set(_, key, value) {
      target[key] = value;
      calls.push([`=${String(key)}`, value]);
      return true;
    },
  });
  return ctx;
}

const record = (id, opts, size = 24) => {
  const ctx = fakeContext();
  drawIcon(ctx, id, 0, 0, size, opts);
  return ctx.calls;
};
const paints = (calls) => calls.filter(([name]) => ["fill", "stroke", "fillText"].includes(name)).length;
const colours = (calls) => calls.filter(([name]) => name === "=fillStyle" || name === "=strokeStyle").map(([, v]) => v);

const POOL = JSON.parse(readFileSync(new URL("../../web/data/cases.json", import.meta.url), "utf8"));
const UI_TOGGLES = ["view_first", "view_third", "sound_on", "sound_off", "pause", "inventory", "interact", "lives",
  "clock", "warning", "electrocution", "emergency"];

test("every pool item has its own icon and draws something", () => {
  assert.ok(POOL.items.length > 0);
  for (const item of POOL.items) {
    assert.ok(hasIcon(item.id), `no icon for pool item ${item.id}`);
    assert.ok(paints(record(item.id)) >= 2, `icon ${item.id} paints nothing`);
  }
});

test("every UI toggle id draws something", () => {
  for (const id of UI_TOGGLES) {
    assert.ok(UI_ICON_IDS.includes(id), id);
    assert.ok(paints(record(id)) >= 2, `icon ${id} paints nothing`);
  }
  assert.deepEqual(ICON_IDS, [...ITEM_ICON_IDS, ...UI_ICON_IDS]);
  assert.ok(!ICON_IDS.includes(FALLBACK_ICON));
});

test("unknown ids use the fallback icon", () => {
  const fallback = record(FALLBACK_ICON);
  assert.ok(paints(fallback) > 0);
  assert.deepEqual(record("brand_new_item"), fallback);
  assert.deepEqual(record("toString"), fallback); // prototype names are not icons
  assert.equal(hasIcon("brand_new_item"), false);
});

test("icons are distinct from each other", () => {
  const seen = new Map();
  for (const id of ICON_IDS) {
    const key = JSON.stringify(record(id));
    assert.ok(!seen.has(key), `${id} draws the same as ${seen.get(key)}`);
    seen.set(key, id);
  }
});

test("active, inactive, unsafe and color change the drawing", () => {
  for (const id of ICON_IDS) {
    const active = record(id);
    const inactive = record(id, { active: false });
    const unsafe = record(id, { unsafe: true });
    assert.notDeepEqual(active, inactive, id);
    assert.notDeepEqual(active, unsafe, id);
    // inactive = greyed: no full-colour fills or strokes remain except the red unsafe marker
    for (const c of colours(inactive)) assert.match(String(c), /78909c|120, 144, 156/, `${id} inactive uses ${c}`);
    assert.ok(colours(unsafe).includes("#D55E00"), `${id} unsafe has no vermillion strike (palette zone-live)`);
    assert.ok(colours(record(id, { active: false, unsafe: true })).includes("#D55E00"));
  }
  assert.ok(colours(record("helmet", { color: "#123456" })).includes("#123456"));
  assert.notDeepEqual(record("helmet", { tile: true }), record("helmet"));
  assert.ok(colours(record("helmet", { dark: true })).includes("#dfe6ea"));
  assert.ok(!colours(record("helmet", { dark: true })).includes("#1f2a33"));
});

test("drawing is balanced and scaled to the size, for sizes 16 to 64", () => {
  for (let size = 16; size <= 64; size += 4) {
    for (const id of [...ICON_IDS, FALLBACK_ICON, "nope"]) {
      for (const opts of [{}, { active: false }, { unsafe: true, tile: true }]) {
        const calls = record(id, opts, size);
        const saves = calls.filter(([n]) => n === "save").length;
        assert.equal(saves, calls.filter(([n]) => n === "restore").length, id);
        const scale = calls.find(([n]) => n === "scale");
        assert.deepEqual(scale.slice(1), [size / 24, size / 24]);
        for (const [, ...args] of calls) {
          for (const a of args) if (typeof a === "number") assert.ok(Number.isFinite(a), `${id}: ${a}`);
        }
      }
    }
  }
});

test("bad sizes or a missing context draw nothing", () => {
  for (const size of [0, -5, NaN, Infinity]) assert.equal(record("helmet", {}, size).length, 0);
  assert.doesNotThrow(() => drawIcon(null, "helmet", 0, 0, 24));
});

test("iconDataUrl returns null without a canvas and a PNG data URL with one", () => {
  assert.equal(iconDataUrl("helmet", 24), null);
  const created = [];
  globalThis.document = {
    createElement(tag) {
      assert.equal(tag, "canvas");
      const ctx = fakeContext();
      const canvas = { getContext: () => ctx, toDataURL: (type) => `data:${type};base64,AAAA` };
      created.push(canvas);
      return canvas;
    },
  };
  try {
    const url = iconDataUrl("gloves_class0", 32, { scale: 2 });
    assert.equal(url, "data:image/png;base64,AAAA");
    assert.equal(created[0].width, 64);
    assert.equal(iconDataUrl("gloves_class0", 32, { scale: 2 }), url); // cached
    assert.equal(created.length, 1);
    iconDataUrl("gloves_class0", 32, { scale: 2, active: false });
    assert.equal(created.length, 2);
  } finally {
    delete globalThis.document;
  }
});

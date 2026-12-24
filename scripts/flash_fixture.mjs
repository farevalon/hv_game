// Electrocution flash fixture: tests/parity/flash.json, sampled from web/js/flash.js (T-91).
//
// Unity's FlashSchedule (unity/Assets/Scripts/Ui/FlashSchedule.cs) is the C# port of flash.js's pure schedule; its
// edit-mode test compares it with these samples (opacity at each time, strobe and "Reduce flashing", for several
// flash lengths). tests/js/flash.test.mjs fails when the file is stale.
//
//   node scripts/flash_fixture.mjs           # rewrite tests/parity/flash.json
//   node scripts/flash_fixture.mjs --check   # exit 1 if it is stale
import { readFileSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { DEATH_SECONDS } from "../web/js/game.js";
import * as flash from "../web/js/flash.js";

export const FIXTURE = fileURLToPath(new URL("../tests/parity/flash.json", import.meta.url));

/** The fixture's content as a string (JSON, trailing newline). */
export function flashFixture() {
  const times = [-0.01, Number.NaN];
  for (let i = 0; i <= 170; i++) times.push(i / 50); // 0 .. 3.4 s every 20 ms (past DEATH_SECONDS)
  times.push(0.15, 0.149999, 0.4, 0.55, 0.12, 0.5, 0.8, 0.799999);
  const samples = [];
  for (const seconds of [flash.FLASH_SECONDS, 0.6, 1.2, DEATH_SECONDS]) {
    for (const reduced of [false, true]) {
      for (const t of times) {
        samples.push([Number.isNaN(t) ? "NaN" : t, seconds, reduced, flash.flashOpacity(t, { reduced, seconds })]);
      }
    }
  }
  const constants = {
    REDUCE_FLASH_STORAGE_KEY: flash.REDUCE_FLASH_STORAGE_KEY,
    FLASH_SECONDS: flash.FLASH_SECONDS,
    FLASH_PERIOD_S: flash.FLASH_PERIOD_S,
    FLASH_ON_S: flash.FLASH_ON_S,
    FLASH_DIM: flash.FLASH_DIM,
    FADE_OUT_S: flash.FADE_OUT_S,
    REDUCED_PEAK: flash.REDUCED_PEAK,
    REDUCED_RISE_S: flash.REDUCED_RISE_S,
    DEATH_SECONDS,
  };
  const choose = [];
  for (const stored of [null, "on", "off", "garbage"]) {
    for (const prefers of [false, true]) choose.push({ stored, prefers, reduced: flash.chooseReduceFlash(stored, prefers) });
  }
  // One sample per line, [t, seconds, reduced, opacity] (t may be "NaN"), to keep the file small and diffable.
  const head = JSON.stringify({ source: "web/js/flash.js via scripts/flash_fixture.mjs", constants, choose }, null, 2);
  const rows = samples.map((row) => `    ${JSON.stringify(row)}`).join(",\n");
  return `${head.slice(0, -2)},\n  "samples": [\n${rows}\n  ]\n}\n`;
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const text = flashFixture();
  if (process.argv.includes("--check")) {
    let current = "";
    try {
      current = readFileSync(FIXTURE, "utf8");
    } catch {
      // missing counts as stale
    }
    if (current.replace(/\r\n/g, "\n") !== text) {
      console.error("tests/parity/flash.json is stale: run node scripts/flash_fixture.mjs");
      process.exit(1);
    }
    console.log("tests/parity/flash.json is up to date");
  } else {
    writeFileSync(FIXTURE, text);
    console.log(`wrote ${FIXTURE}`);
  }
}

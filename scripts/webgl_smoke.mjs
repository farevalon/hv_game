// Smoke test of the built Unity WebGL player (version 2): serve unity/Builds/WebGL, load it in headless Chromium
// (SwiftShader, no GPU) and wait for Boot's ready line "[Boot] seed ..." in the console. Fails on Boot's load error
// ("Could not start the game: ..."), the template's "[Template]" load error, an uncaught page error or a timeout.
// The Editor (Mono) cannot catch IL2CPP-only failures such as Newtonsoft building generic types by reflection; this can.
// It also checks that the canvas fills the window (the HvGame WebGL template).
//
// Usage: node scripts/webgl_smoke.mjs [build dir] [--timeout <seconds>] [--log <file>]
//        (defaults: unity/Builds/WebGL, 180, no log file). --log writes every console line and the result to <file>
//        (its folder is created), also when the test fails: CI writes it into webgl-playthrough/, which is uploaded
//        with if: always(), so a failed smoke test leaves its console (T-262).
// Needs playwright (npm) with Chromium: PW_NODE_MODULES names the node_modules folder that has it (CI installs it into
// a runner temp folder, never into the repo), else a plain import is tried. docs/unity-ci.md#webgl-smoke-test.

import { createReadStream, existsSync, mkdirSync, statSync, writeFileSync } from "node:fs";
import { createServer } from "node:http";
import { createRequire } from "node:module";
import path from "node:path";
import { pathToFileURL } from "node:url";

export const READY = /\[Boot\] seed \d+/;
export const FAILURES = [/Could not start the game/, /\[Boot\] /, /\[Template\] /];

/** "ready", "failed" or null (neither) for one console line. The ready line wins over the generic "[Boot] " match. */
export function classify(line) {
  if (READY.test(line)) return "ready";
  return FAILURES.some((pattern) => pattern.test(line)) ? "failed" : null;
}

const TYPES = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript",
  ".json": "application/json",
  ".wasm": "application/wasm",
  ".css": "text/css",
  ".png": "image/png",
  ".ico": "image/x-icon",
};

/** Content type by extension; Unity's .data/.unityweb and anything else are bytes. */
export function contentType(file) {
  return TYPES[path.extname(file).toLowerCase()] ?? "application/octet-stream";
}

/** Static file server on 127.0.0.1 (a free port) for `root`; resolves to { server, url }. */
export function serve(root) {
  const base = path.resolve(root);
  const server = createServer((request, response) => {
    const name = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
    let file = path.resolve(base, `.${name}`);
    if (file !== base && !file.startsWith(base + path.sep)) {
      response.writeHead(403).end();
      return;
    }
    if (existsSync(file) && statSync(file).isDirectory()) file = path.join(file, "index.html");
    if (!existsSync(file)) {
      response.writeHead(404).end();
      return;
    }
    response.writeHead(200, { "Content-Type": contentType(file) });
    createReadStream(file).pipe(response);
  });
  return new Promise((resolve) => server.listen(0, "127.0.0.1", () => {
    resolve({ server, url: `http://127.0.0.1:${server.address().port}/` });
  }));
}

/** Chromium flags for software WebGL on a runner without a GPU (SwiftShader). */
export const LAUNCH_ARGS = ["--use-gl=swiftshader", "--enable-unsafe-swiftshader", "--ignore-gpu-blocklist"];

/** Playwright from PW_NODE_MODULES (CI: a runner temp folder), else a plain import. */
export async function loadPlaywright() {
  const dir = process.env.PW_NODE_MODULES;
  if (dir) return createRequire(path.join(dir, "noop.js"))("playwright");
  return import("playwright");
}

export function parseArgs(argv) {
  const options = { dir: "unity/Builds/WebGL", timeout: 180, log: null };
  for (let i = 0; i < argv.length; i++) {
    if (argv[i] === "--timeout") options.timeout = Number(argv[++i]);
    else if (argv[i] === "--log") options.log = argv[++i];
    else options.dir = argv[i];
  }
  if (!(options.timeout > 0)) throw new Error("--timeout must be a positive number of seconds");
  if (options.log !== null && !options.log) throw new Error("--log needs a file");
  return options;
}

/** Writes the log lines to <file> (creating its folder); a no-op without a file. */
export function writeLog(file, lines) {
  if (!file) return;
  mkdirSync(path.dirname(path.resolve(file)), { recursive: true });
  writeFileSync(file, `${lines.join("\n")}\n`, "utf-8");
}

async function main() {
  const options = parseArgs(process.argv.slice(2));
  const lines = [];
  // Every line goes to the console and, with --log, to the log file (written in finally, also on failure).
  const out = (line) => {
    lines.push(line);
    console.log(line);
  };
  const fail = (line) => {
    lines.push(line);
    console.error(line);
  };
  try {
    return await run(options, out, fail);
  } catch (error) {
    fail(`::error::WebGL smoke test crashed: ${error.stack ?? error}`);
    return 1;
  } finally {
    writeLog(options.log, lines);
  }
}

async function run(options, out, fail) {
  if (!existsSync(path.join(options.dir, "index.html"))) {
    fail(`::error::no WebGL build at ${options.dir} (index.html missing)`);
    return 1;
  }
  const { chromium } = await loadPlaywright();
  const { server, url } = await serve(options.dir);
  const browser = await chromium.launch({
    headless: true,
    args: LAUNCH_ARGS,
  });
  let timer;
  try {
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
    const outcome = new Promise((resolve) => {
      page.on("console", (message) => {
        const text = message.text();
        out(`[console.${message.type()}] ${text.slice(0, 500)}`);
        const kind = classify(text);
        if (kind === "ready") resolve({ ok: true, why: text });
        else if (kind === "failed") resolve({ ok: false, why: `load error: ${text}` });
      });
      page.on("pageerror", (error) => resolve({ ok: false, why: `page error: ${error.message}` }));
      timer = setTimeout(
        () => resolve({ ok: false, why: `timeout: no "[Boot] seed" line within ${options.timeout} s` }),
        options.timeout * 1000,
      );
    });
    const started = Date.now();
    await page.goto(url, { waitUntil: "load" });
    const result = await outcome;
    const seconds = ((Date.now() - started) / 1000).toFixed(1);
    if (!result.ok) {
      fail(`::error::WebGL smoke test failed after ${seconds} s: ${result.why}`);
      return 1;
    }
    const canvas = await page.evaluate(() => {
      const box = document.querySelector("#unity-canvas").getBoundingClientRect();
      return { left: box.left, top: box.top, width: box.width, height: box.height, w: innerWidth, h: innerHeight };
    });
    if (canvas.left !== 0 || canvas.top !== 0 || canvas.width !== canvas.w || canvas.height !== canvas.h) {
      fail(`::error::the canvas does not fill the window: ${JSON.stringify(canvas)}`);
      return 1;
    }
    out(`WebGL smoke test passed in ${seconds} s: ${result.why}; canvas ${canvas.width}x${canvas.height}`);
    return 0;
  } finally {
    clearTimeout(timer);
    await browser.close();
    server.close();
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  main().then((code) => process.exit(code), (error) => {
    console.error(`::error::WebGL smoke test crashed: ${error.stack ?? error}`);
    process.exit(1);
  });
}

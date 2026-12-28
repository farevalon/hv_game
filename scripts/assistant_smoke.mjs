// Headless browser check of the v1.1 safety assistant panel with a fake transport (T-316). Never opens a visible
// window. Without the API (as on GitHub Pages) the page must stay v1: no buttons, no panel. With a faked
// /api/assistant the report's button opens the panel, a question is answered with sources, tools and cost.
//
//   node scripts/assistant_smoke.mjs http://localhost:8000/   (a running `uv run python main.py`)
// Needs playwright (npm): PW_NODE_MODULES names its node_modules folder; PW_CHROMIUM may name a Chromium binary.
import { LAUNCH_ARGS, loadPlaywright } from "./webgl_smoke.mjs";

const url = process.argv[2] ?? "http://localhost:8000/";
const ANSWER = {
  answer: "Keep 1.5 m from 24 kV parts without PPE [1].",
  sources: [{ n: 1, id: "S2", title: "1. Approach zones", url: "safety-basis/#1-approach-zones", cited: true }],
  tool_calls: [{ name: "search_safety_basis", args: { query: "vicinity 24 kV" }, summary: "[1] 1. Approach zones" }],
  usage: { calls: 2, input_tokens: 3000, output_tokens: 60, cost: 0.00035, cost_reported: true },
};

const fail = (message) => {
  console.error(`FAIL: ${message}`);
  process.exitCode = 1;
};

const { chromium } = await loadPlaywright();
const browser = await chromium.launch({ headless: true, args: LAUNCH_ARGS, executablePath: process.env.PW_CHROMIUM || undefined });
try {
  // 1. No API (GitHub Pages, plain static server): v1 unchanged.
  let page = await browser.newPage();
  const errors = [];
  page.on("pageerror", (e) => errors.push(String(e)));
  await page.goto(`${url}?seed=42`);
  await page.waitForSelector("#start:not([hidden])", { timeout: 60_000 });
  await page.waitForTimeout(1500);
  const hiddenV1 = await page.evaluate(() => ["sum-ask", "rep-ask", "assistant"].every((id) => document.getElementById(id).hidden));
  if (!hiddenV1) fail("without the API the assistant buttons or panel are visible");
  if (errors.length) fail(`page errors without the API: ${errors.join("; ")}`);
  console.log("ok: without /api/assistant the game stays version 1");
  await page.close();

  // 2. Fake API: the report button opens the panel; a question is answered.
  page = await browser.newPage();
  page.on("pageerror", (e) => errors.push(String(e)));
  let posted = null;
  await page.route("**/api/assistant/status", (route) => route.fulfill({ json: { enabled: true, access_code_required: false, model: "fake", max_question_chars: 1000 } }));
  await page.route("**/api/assistant", (route) => {
    posted = route.request().postDataJSON();
    return route.fulfill({ json: ANSWER });
  });
  await page.goto(`${url}?seed=42`);
  await page.waitForFunction(() => !document.getElementById("rep-ask").hidden, null, { timeout: 60_000 });
  await page.evaluate(() => document.getElementById("rep-ask").click());
  await page.waitForSelector("#assistant:not([hidden])");
  await page.fill("#as-question", "How far from 24 kV parts?");
  await page.click("#as-send");
  await page.waitForSelector(".as-answer");
  const shown = await page.evaluate(() => ({
    answer: document.querySelector(".as-answer").textContent,
    source: document.querySelector(".as-sources a")?.textContent,
    tools: document.querySelector(".as-tools")?.textContent,
    usage: document.getElementById("as-usage").textContent,
  }));
  if (!shown.answer.includes("Keep 1.5 m")) fail(`answer not shown: ${shown.answer}`);
  if (shown.source !== "1. Approach zones") fail(`source not shown: ${shown.source}`);
  if (!shown.tools?.includes("search_safety_basis")) fail("tool call not shown");
  if (!shown.usage.includes("$0.0003")) fail(`cost not shown: ${shown.usage}`);
  if (posted?.question !== "How far from 24 kV parts?" || posted?.context?.phase !== "report") fail(`request: ${JSON.stringify(posted)}`);
  await page.keyboard.press("Escape");
  if (!(await page.evaluate(() => document.getElementById("assistant").hidden))) fail("Esc does not close the panel");
  if (errors.length) fail(`page errors: ${errors.join("; ")}`);
  console.log(`ok: panel answered (${JSON.stringify(shown)})`);
} finally {
  await browser.close();
}

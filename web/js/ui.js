// HTML overlays (start, pause, inventory, question, case summary, report). They release the pointer lock while open.
import { iconDataUrl } from "./icons.js";
import { drawScada } from "./scadadraw.js";
import { runLabel } from "./taskpanel.js";
import { controlsHtml, zoneLegendHtml } from "./help.js";
import { clockLow, cssVariables } from "./palette.js";
import { validateQuestion, totalsText, MAX_QUESTION_CHARS } from "./assistantclient.js";
const $ = (id) => document.getElementById(id);

// The palette (palette.js) as CSS custom properties for the overlays and the task panel: one source of the colours.
if (typeof document !== "undefined") {
  for (const [name, value] of Object.entries(cssVariables())) document.documentElement.style.setProperty(name, value);
}

function escape(text) {
  return String(text).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
}

/** Inline icon for an inventory option (not marked unsafe: spotting distractors is part of the training). */
function icon(id, active) {
  const url = iconDataUrl(id, 36, { active: true, tile: !active });
  return url ? `<img class="item-icon" src="${url}" width="36" height="36" alt="">` : "";
}

const STATUS_MARK = { done: "✓", current: "▶", outage: "⚡", missed: "✗", todo: "○" };

/** m:ss for a clock in seconds (– without a clock). */
function clockText(seconds) {
  if (!Number.isFinite(seconds)) return "–";
  const s = Math.max(0, Math.ceil(seconds));
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
}

function img(id, size, opts) {
  const url = iconDataUrl(id, size, opts);
  return url ? `<img src="${url}" width="${size}" height="${size}" alt="">` : "";
}

/** A clock of the task panel; low time (palette.js clockLow) adds the class tp-low (orange outline) and the word LOW,
 * so the warning is not colour alone. */
function clockHtml(cls, title, iconId, seconds, total) {
  const low = clockLow(seconds, total);
  return `<span class="${cls}${low ? " tp-low" : ""}" title="${title}${low ? ": low time" : ""}">${img(iconId, 18, { dark: true })} ${clockText(seconds)}${low ? " <b>LOW</b>" : ""}</span>`;
}

/** HTML of the task panel for a taskPanelModel() result. All pool text is escaped. */
export function taskPanelHtml(m) {
  const hearts = Array.from({ length: m.maxLives }, (_, i) => img("lives", 18, { dark: true, active: i < m.lives })).join("");
  const head = `<div class="tp-head"><span class="tp-lives" title="Lives">${hearts || `♥ ${m.lives}`}</span>
    <span>Score <b>${m.score}</b></span>
    ${clockHtml("tp-clock", "Route clock", "clock", m.routeSeconds, m.routeTotal)}
    ${m.emergencySeconds === null ? "" : clockHtml("tp-emergency", "Emergency countdown", "emergency", m.emergencySeconds, m.emergencyTotal)}</div>`;
  const route = m.route.map((r) => {
    const extra = r.status === "done" ? `${r.points}` : r.status === "outage" ? "outage" : r.status === "missed" ? "not completed" : "";
    const label = r.emergency ? "!" : r.number;
    // Guide me: the number of the marker above the station replaces the plain station number.
    const name = r.guide === null || r.guide === undefined ? `<b>${label}</b>` : `<b class="tp-guide">${r.guide}</b>`;
    return `<li class="tp-${r.status}${r.emergency ? " tp-em" : ""}"><span class="tp-mark">${STATUS_MARK[r.status]}</span>
      <span class="tp-name">${name} ${escape(r.title)}${r.voltage ? ` <small>${escape(r.voltage)}</small>` : ""}</span>
      <span class="tp-pts">${escape(extra)}</span></li>`;
  }).join("");
  let task = "";
  const c = m.current;
  if (c) {
    const steps = c.steps.map((s) => `<li class="tp-${s.status}"><span class="tp-mark">${STATUS_MARK[s.status]}</span> ${escape(s.text)}</li>`).join("");
    const needs = c.needs.length
      ? `<p class="tp-needs">Needs: ${c.needs.map((n) => `<span>${img(n.id, 22, { tile: true })} ${escape(n.label)}</span>`).join(" ")}</p>`
      : "";
    task = `<h4>${c.emergency ? "Emergency" : "Current task"}</h4>
      <div class="tp-task${c.emergency ? " tp-em" : ""}"><b>${escape(c.title)}</b> <small>${escape(c.voltage)}</small>
      <p class="tp-brief">${escape(c.briefing)}</p><ol class="tp-steps">${steps}</ol>${needs}
      ${c.hint ? `<p class="tp-hint">${escape(c.hint)}</p>` : ""}</div>`;
  }
  return `${head}<h4>Route</h4><ol class="tp-route">${route}</ol>${task}<p class="tp-foot">T: hide or show this panel</p>`;
}

/** HTML of the pause screen's "Current task and goal" for a pauseSummary() (taskpanel.js). All pool text is escaped;
 * the clocks show as stopped. */
export function pauseTaskHtml(p) {
  const clock = (title, seconds, total) => {
    const low = clockLow(seconds, total);
    return `<span class="pause-clock">${title} <b>${clockText(seconds)}</b>${low ? ' <b class="low">LOW</b>' : ""} (stopped)</span>`;
  };
  const hearts = `${"♥".repeat(Math.max(0, p.lives))}${"♡".repeat(Math.max(0, p.maxLives - p.lives))}`;
  const extra = p.total - p.stations;
  // Entries passed without completing them count too (T-245): "Done 2 of 6, 1 outage, 1 missed".
  const passed = `${p.outage ? `, <b>${p.outage}</b> outage` : ""}${p.missed ? `, <b>${p.missed}</b> missed` : ""}`;
  const progress = `<p class="pause-progress"><span>Done <b>${p.done} of ${p.total}</b>${passed}${extra ? ` (${p.stations} stations + the emergency)` : ""}</span>
    <span>Score <b>${p.score}</b></span> <span>Lives <b aria-hidden="true">${hearts}</b> ${p.lives} of ${p.maxLives}</span></p>
    <p class="pause-progress">${clock("Route clock", p.routeSeconds, p.routeTotal)}
    ${p.emergencySeconds === null ? "" : clock("Emergency countdown", p.emergencySeconds, p.emergencyTotal)}</p>`;
  if (!p.title) return `<p>No station is open: the route is finished.</p>${progress}`;
  const step = p.step
    ? `<p class="pause-step"><b>Step ${p.step.number} of ${p.step.total}:</b> ${escape(p.step.text)}</p>`
    : "<p class=\"pause-step\">All steps of this station are done.</p>";
  const needs = p.needs.length
    ? `<p class="pause-needs"><b>It needs:</b> ${p.needs.map((n) => `<span>${img(n.id, 22, { tile: true })} ${escape(n.label)}</span>`).join(" ")}</p>`
    : "";
  return `<p class="pause-station${p.emergency ? " em" : ""}">${escape(p.station ?? "")}</p>
    <p class="pause-title"><b>${escape(p.title)}</b>${p.voltage ? ` <span class="pause-voltage">${escape(p.voltage)}</span>` : ""}</p>
    <p class="pause-goal"><b>Goal:</b> ${escape(p.goal)}</p>${step}${needs}
    ${p.hint ? `<p class="pause-hint">${escape(p.hint)}</p>` : ""}${progress}`;
}

/** The docs site (GitHub Pages) where the assistant's sources live: docs/safety-basis.md as a page. */
export const DOCS_BASE = "https://farevalon.github.io/hv_game/";

/** Where each assistant panel is opened from, as the panel's subtitle. */
export const ASSISTANT_PHASES = Object.freeze({
  play: "during play: the clocks are paused",
  between_stations: "between stations",
  report: "final report",
});

/**
 * The question of the "Explain this failure" button. During play it asks only why (the station is still running,
 * and the safe way would be its solution); between stations and in the report it also asks for the safe way.
 */
export function explainQuestion(phase) {
  return phase === "play"
    ? "Why was that wrong? Explain the safety principle behind it."
    : "Why was that wrong, and what is the safe way? Explain the failure.";
}

/**
 * HTML of one assistant answer: the text (escaped, line breaks kept) with [n] / [1, 2] citations linked to the
 * numbered sources, the sources it cites (all of them if it cites none), and the tool calls in one compact line.
 */
export function assistantAnswerHtml({ answer, sources = [], toolCalls = [] }) {
  const byNumber = new Map(sources.map((s) => [s.n, s]));
  const link = (n) => {
    const s = byNumber.get(n);
    return s ? `<a href="${escape(DOCS_BASE + s.url)}" target="_blank" rel="noopener" title="${escape(s.title)}">${n}</a>` : String(n);
  };
  const text = escape(answer)
    .replace(/\[(\d{1,2}(?:\s*,\s*\d{1,2})*)\]/g, (_, group) => `<sup class="as-cite">[${group.split(",").map((n) => link(Number(n.trim()))).join(", ")}]</sup>`)
    .replace(/\n/g, "<br>");
  const cited = sources.filter((s) => s.cited);
  const shown = cited.length ? cited : sources;
  const list = shown.length
    ? `<ol class="as-sources">${shown.map((s) => `<li value="${s.n}"><a href="${escape(DOCS_BASE + s.url)}" target="_blank" rel="noopener">${escape(s.title)}</a></li>`).join("")}</ol>`
    : "";
  const tools = toolCalls.length
    ? `<p class="as-tools">Tools: ${toolCalls.map((c) => `<code title="${escape(c.summary ?? "")}">${escape(c.name)}(${escape(Object.values(c.args ?? {}).map((v) => JSON.stringify(v)).join(", "))})</code>`).join(" · ")}</p>`
    : "";
  return `<div class="as-answer">${text}</div>${list}${tools}`;
}

/** Start screen for an unknown ?release=: the message names the known releases and Start stays disabled. */
export function showReleaseError(error) {
  for (const el of document.querySelectorAll(".overlay")) el.hidden = el.id !== "start";
  const known = error.known.length ? error.known.join(", ") : "none";
  const message = $("start-error");
  message.textContent = `Unknown release "${error.release}" in the address (?release=). Known releases: ${known}. ` +
    "Fix or remove the parameter, then reload.";
  message.hidden = false;
  $("start-cases").innerHTML = "";
  $("start-button").disabled = true;
  $("start-button").onclick = null;
}

/**
 * Focus trap of a modal dialog (T-246): where Tab (`back` false) or Shift+Tab (`back` true) must move the focus from
 * `active`, given the dialog's tab stops `stops` in order: the other end when it would leave the dialog, the first
 * (or, going back, the last) stop when the focus is outside it, else null (the browser moves it). Pure.
 */
export function trapFocus(stops, active, back) {
  if (!stops.length) return null;
  const i = stops.indexOf(active);
  if (i < 0) return back ? stops[stops.length - 1] : stops[0];
  if (back && i === 0) return stops[stops.length - 1];
  if (!back && i === stops.length - 1) return stops[0];
  return null;
}

const FOCUSABLE = 'button, input, select, textarea, a[href], [tabindex]:not([tabindex="-1"])';

/** The tab stops inside `root`, in order: enabled and not hidden; a radio group is one stop (its checked radio). */
function tabStops(root) {
  const stops = [];
  const groups = new Set();
  for (const el of root.querySelectorAll(FOCUSABLE)) {
    if (el.disabled || el.closest("[hidden]")) continue;
    if (el.type === "radio" && el.name) {
      if (groups.has(el.name)) continue;
      const group = [...root.querySelectorAll(`input[type="radio"][name="${el.name}"]`)].filter((r) => !r.disabled);
      groups.add(el.name);
      stops.push(group.find((r) => r.checked) ?? group[0]);
    } else stops.push(el);
  }
  return stops;
}

export class Ui {
  constructor() {
    this.open = null;
    this.onShow = null; // called when any overlay opens: main.js stops the controls there, for every dialog at once
    // The pause card is a modal dialog (aria-modal): Tab and Shift+Tab cycle inside it (T-246).
    document.addEventListener("keydown", (e) => {
      if (e.key !== "Tab" || this.open !== "pause") return;
      const stops = tabStops(document.querySelector("#pause [role=dialog]"));
      const target = trapFocus(stops, document.activeElement, e.shiftKey);
      if (target) {
        e.preventDefault();
        target.focus();
      }
    });
    // How to play: the start and pause screens render the same controls list and zone legend (web/js/help.js).
    for (const list of document.querySelectorAll("[data-controls]")) list.innerHTML = controlsHtml();
    for (const list of document.querySelectorAll("[data-zones]")) list.innerHTML = zoneLegendHtml();
  }

  show(id) {
    for (const el of document.querySelectorAll(".overlay")) el.hidden = el.id !== id;
    this.open = id;
    this.onShow?.();
    this.syncView();
    if (document.pointerLockElement) document.exitPointerLock();
  }

  /** Wire the "View: first / third person" choices (start and pause screens) to getter and setter. */
  bindView(get, set) {
    this.viewGet = get;
    for (const input of document.querySelectorAll("input.view-option")) {
      input.onchange = () => {
        if (!input.checked) return;
        set(input.value);
        this.syncView();
      };
    }
    this.syncView();
  }

  syncView() {
    const view = this.viewGet?.();
    for (const input of document.querySelectorAll("input.view-option")) input.checked = input.value === view;
    const sound = this.soundGet?.();
    for (const input of document.querySelectorAll("input.sound-option")) input.checked = Boolean(sound);
    const guide = this.guideGet?.();
    for (const input of document.querySelectorAll("input.guide-option")) input.checked = Boolean(guide);
    const reduce = this.reduceFlashGet?.();
    for (const input of document.querySelectorAll("input.reduce-flash-option")) input.checked = Boolean(reduce);
  }

  /** Wire the "Reduce flashing" checkboxes (start and pause screens): get() → on?, set(on). */
  bindReduceFlash(get, set) {
    this.reduceFlashGet = get;
    for (const input of document.querySelectorAll("input.reduce-flash-option")) {
      input.onchange = () => {
        set(input.checked);
        this.syncView();
      };
    }
    this.syncView();
  }

  /** Wire the "Guide me" checkboxes (start and pause screens): get() → on?, set(on). */
  bindGuide(get, set) {
    this.guideGet = get;
    for (const input of document.querySelectorAll("input.guide-option")) {
      input.onchange = () => {
        set(input.checked);
        this.syncView();
      };
    }
    this.syncView();
  }

  /** Wire the "Sound" checkboxes (start and pause screens): get() → on?, set(on). */
  bindSound(get, set) {
    this.soundGet = get;
    for (const input of document.querySelectorAll("input.sound-option")) {
      input.onchange = () => {
        set(input.checked);
        this.syncView();
      };
    }
    this.syncView();
  }

  hide() {
    for (const el of document.querySelectorAll(".overlay")) el.hidden = true;
    this.open = null;
  }

  /** Render the task panel (left sidebar) from a taskPanelModel(); the DOM is touched only when the HTML changes. */
  taskPanel(model) {
    const html = taskPanelHtml(model);
    if (html === this.taskPanelLast) return;
    this.taskPanelLast = html;
    const panel = $("task-panel");
    panel.innerHTML = html;
    // The panel ignores the mouse, so it cannot be scrolled by hand: if it overflows, keep the current task in view.
    const task = panel.querySelector(".tp-task");
    // If the task itself is taller than the panel, align its bottom instead so Needs and the hint stay visible.
    if (task && panel.scrollHeight > panel.clientHeight) {
      panel.scrollTop = Math.max(task.offsetTop - 8, task.offsetTop + task.offsetHeight - panel.clientHeight + 8);
    }
  }

  showTaskPanel(on) {
    $("task-panel").hidden = !on;
  }

  start(seed, cases, voltages, routeSeconds, release, onStart) {
    $("start-seed").textContent = seed;
    $("start-release").textContent = release ? `, release ${release}` : "";
    $("start-time").textContent = `${Math.floor(routeSeconds / 60)} min ${routeSeconds % 60} s`;
    $("start-cases").innerHTML = cases
      .map((c) => `<li><b>${escape(voltages[c.voltage].label)}</b> ${escape(c.title)}</li>`)
      .join("");
    $("start-button").onclick = () => {
      $("start-button").onclick = null; // Start acts once (a double-click must not start the run twice)
      onStart();
    };
    this.show("start");
  }

  /**
   * Pause screen (T-241): `summary` is a pauseSummary() and `run` the run label; Resume calls onResume, and Restart
   * this route / New random route call onRestart / onNew after a confirmation. Focus starts on Resume.
   */
  pause({ summary, run, onResume, onRestart, onNew }) {
    this.pauseResume = onResume;
    this.pausedAt = performance.now();
    $("pause-run").textContent = run ? `(${run})` : "";
    $("pause-task").innerHTML = pauseTaskHtml(summary);
    $("pause-button").onclick = onResume;
    $("pause-restart").onclick = () => this.pauseConfirm("restart", onRestart);
    $("pause-new").onclick = () => this.pauseConfirm("new", onNew);
    this.pauseCancel();
    this.show("pause");
    $("pause-button").focus();
  }

  /** Ask before a restart or a new route; Yes calls `onYes`, Cancel (or Esc) goes back to the pause buttons. */
  pauseConfirm(kind, onYes) {
    const restart = kind === "restart";
    $("pause-confirm-text").textContent = restart
      ? "Restart this route from the start (same stations and emergency)? Your progress in this run is lost."
      : "Start a new random route? Your progress in this run is lost.";
    $("pause-confirm-yes").textContent = restart ? "Yes, restart this route" : "Yes, new random route";
    $("pause-confirm-yes").onclick = onYes;
    $("pause-confirm-no").onclick = () => this.pauseCancel();
    this.confirmFrom = restart ? "pause-restart" : "pause-new";
    $("pause-actions").hidden = true;
    $("pause-confirm").hidden = false;
    $("pause-confirm-no").focus(); // the safe answer first
  }

  pauseCancel() {
    const open = !$("pause-confirm").hidden;
    $("pause-confirm").hidden = true;
    $("pause-actions").hidden = false;
    if (open && this.confirmFrom) $(this.confirmFrom).focus();
    this.confirmFrom = null;
  }

  /** Esc on the pause screen: closes the confirmation if open, else resumes. The Esc that released the pointer lock
   * (and opened this screen) must not close it again at once, so Esc within 400 ms of opening is ignored. */
  pauseEscape() {
    if (this.open !== "pause") return;
    if (!$("pause-confirm").hidden) this.pauseCancel();
    else if (performance.now() - this.pausedAt > 400) this.pauseResume?.();
  }

  inventory(items, equipped, onToggle, onClose) {
    const render = () => {
      for (const kind of ["ppe", "tool"]) {
        $(`inv-${kind}`).innerHTML = items
          .filter((item) => item.kind === kind)
          .map(
            (item) => `<button class="item ${equipped.has(item.id) ? "on" : ""}" data-id="${escape(item.id)}">
              ${icon(item.id, equipped.has(item.id))}
              <b>${escape(item.label)}</b><small>${escape(item.description)}</small></button>`,
          )
          .join("");
      }
      for (const button of document.querySelectorAll("#inventory .item")) {
        button.onclick = () => {
          onToggle(button.dataset.id);
          render();
        };
      }
    };
    render();
    $("inv-close").onclick = onClose;
    this.show("inventory");
  }

  /** Full-screen view of the kiosk's SCADA screen for a scadaModel(); Esc, E or Close calls onClose. */
  scada(model, onClose) {
    $("scada-close").onclick = onClose;
    this.show("scada");
    this.scadaRefresh(model);
  }

  /** Redraw the full-screen SCADA view (only while it is open), sized to the window and the pixel ratio. */
  scadaRefresh(model, blink = false) {
    if (this.open !== "scada") return;
    const canvas = $("scada-canvas");
    const ratio = Math.min(window.devicePixelRatio || 1, 2);
    const w = Math.round(canvas.clientWidth * ratio);
    const h = Math.round(canvas.clientHeight * ratio);
    if (canvas.width !== w || canvas.height !== h) {
      canvas.width = w;
      canvas.height = h;
    }
    drawScada(canvas.getContext("2d"), model, w, h, { blink });
  }

  question(step, onAnswer, onClose) {
    $("q-text").textContent = step.question;
    $("q-feedback").hidden = true;
    $("q-continue").hidden = true;
    const options = $("q-options");
    options.innerHTML = step.options
      .map((option, i) => `<button class="option" data-i="${i}"><span>${i + 1}</span> ${escape(option)}</button>`)
      .join("");
    const pick = (i) => {
      if (!$("q-feedback").hidden) return;
      const result = onAnswer(i);
      for (const b of options.querySelectorAll(".option")) {
        b.disabled = true;
        if (Number(b.dataset.i) === step.answer) b.classList.add("right");
        else if (Number(b.dataset.i) === i) b.classList.add("wrong");
      }
      const fb = $("q-feedback");
      fb.className = result.correct ? "feedback ok" : "feedback bad";
      fb.innerHTML = `<b>${result.correct ? "Correct." : "Not safe."}</b> ${escape(result.explanation)}`;
      fb.hidden = false;
      $("q-continue").hidden = false;
      $("q-continue").focus();
    };
    for (const b of options.querySelectorAll(".option")) b.onclick = () => pick(Number(b.dataset.i));
    this.questionKey = (key) => {
      const i = Number(key) - 1;
      if (i >= 0 && i < step.options.length) pick(i);
    };
    $("q-continue").onclick = () => {
      this.questionKey = null;
      onClose();
    };
    this.show("question");
  }

  caseSummary(kase, result, isLast, onContinue) {
    $("sum-title").textContent = kase.title;
    $("sum-score").textContent = `${result.points} / 100`;
    $("sum-events").innerHTML = result.events.length
      ? result.events.map((e) => `<li>−${e.penalty} ${escape(e.text)}</li>`).join("")
      : "<li>No mistakes. Well done.</li>";
    $("sum-recommendation").textContent = kase.recommendation;
    $("sum-mistake").textContent = kase.common_mistake;
    $("sum-sources").textContent = kase.sources.join(" · ");
    $("sum-continue").textContent = isLast ? "See the final report" : "Continue to the next station";
    $("sum-continue").onclick = onContinue;
    this.show("summary");
  }

  /**
   * Show or hide the "Ask the safety assistant" buttons of the case summary and the report (only when the server has
   * an assistant: on GitHub Pages and the plain static server they stay hidden and v1 is unchanged).
   */
  assistantAvailable(onAsk) {
    for (const id of ["sum-ask", "rep-ask"]) {
      const button = $(id);
      button.hidden = !onAsk;
      button.onclick = onAsk ? () => onAsk(id === "rep-ask" ? "report" : "between_stations") : null;
    }
  }

  /**
   * The assistant panel (T-316). phase: "play" | "between_stations" | "report"; offer: the flame's line after a
   * failure (or null); client: an AssistantClient; status: fetchStatus(); context(): the run context to send (built
   * fresh for each question); failure: sent with the first question only; onClose: back to where it was opened.
   */
  assistant({ phase, offer = null, client, status, context, failure = null, onClose }) {
    this.assistantLog ??= [];
    let pendingFailure = failure;
    $("as-phase").textContent = `(${ASSISTANT_PHASES[phase] ?? phase})`;
    $("as-offer").hidden = !offer;
    $("as-offer").textContent = offer ? `${offer.line} ${offer.question} Ask, or press "Explain this failure".` : "";
    $("as-explain").hidden = !failure;
    const question = $("as-question");
    question.maxLength = status?.maxChars ?? MAX_QUESTION_CHARS;
    question.value = "";
    const count = () => ($("as-count").textContent = `${question.value.length} / ${question.maxLength}`);
    question.oninput = count;
    count();
    const codeRow = $("as-code-row");
    const showCode = () => (codeRow.hidden = !(status?.accessCodeRequired && !client.accessCode));
    showCode();
    const render = () => {
      $("as-log").innerHTML = this.assistantLog
        .map((e) => `<div class="as-q"><b>You:</b> ${escape(e.question)}</div>${e.html ? `<div class="as-a">${e.html}</div>` : '<div class="as-a as-wait">The flame is thinking…</div>'}`)
        .join("");
      $("as-log").scrollTop = $("as-log").scrollHeight;
      $("as-usage").textContent = client.totals.questions ? `This session: ${totalsText(client.totals)}` : "";
    };
    const error = (text) => {
      $("as-error").textContent = text ?? "";
      $("as-error").hidden = !text;
    };
    const send = async (text) => {
      const invalid = validateQuestion(text, question.maxLength);
      if (invalid) return error(invalid);
      if (!codeRow.hidden) {
        const code = $("as-code").value.trim();
        if (!code) return error("Enter the access code the trainer gave you.");
        client.accessCode = code;
      }
      error(null);
      const entry = { question: text.trim(), html: null };
      this.assistantLog.push(entry);
      render();
      $("as-send").disabled = $("as-explain").disabled = true;
      const ctx = { ...context(), failure: pendingFailure };
      const result = await client.ask(text, ctx);
      $("as-send").disabled = $("as-explain").disabled = false;
      if (result.ok) {
        pendingFailure = null;
        $("as-explain").hidden = true;
        entry.html = assistantAnswerHtml(result);
        question.value = "";
        count();
      } else {
        this.assistantLog.pop();
        error(result.error);
        if (result.needCode) $("as-code").value = "";
      }
      showCode();
      render();
    };
    $("as-form").onsubmit = (e) => {
      e.preventDefault();
      send(question.value);
    };
    $("as-explain").onclick = () => send(explainQuestion(phase));
    $("as-close").onclick = onClose;
    this.assistantClose = onClose;
    error(null);
    render();
    this.show("assistant");
    (failure ? $("as-explain") : question).focus();
  }

  report(report, onReplay, onNew) {
    const { electrocutions, burns } = report; // counted apart: both cost lives
    $("rep-title").textContent = report.gameOver ? "Game over" : report.timeUp ? "Time is up" : "Final report";
    $("rep-score").textContent = `${report.score} / ${report.max} (${report.percent} %)`;
    $("rep-lives").textContent = `${report.lives} of ${report.maxLives}${electrocutions || burns ? ` (electrocuted: ${electrocutions}, clothes on fire: ${burns})` : ""}`;
    $("rep-completed").textContent = `${report.completed} of ${report.cases.length}`;
    $("rep-verdict").textContent = report.gameOver
      ? `Game over: ${burns ? "no lives left" : "electrocuted three times"}. In a real installation each ${burns ? "accident" : "one"} could have been fatal. Review the recommendations and try again.`
      : report.timeUp
        ? "Time is up before the route was finished. Plan your moves, but never skip a safety step to save time."
        : report.passed
        ? "Passed: you worked safely."
        : `Not passed (pass mark ${report.passPercent} %): review the recommendations and try again.`;
    $("rep-seed").textContent = runLabel(report.seed, report.release); // "seed N[, release v2.0]": enough to replay it
    $("rep-cases").innerHTML = report.cases
      .map(
        (c) => `<tr><td>${escape(c.title)}</td><td>${c.completed ? c.points : c.events.some((e) => e.kind === "outage") ? "outage (0)" : "not completed (0)"}</td><td>${c.events.length}</td><td>${escape(c.recommendation)}</td></tr>`,
      )
      .join("");
    $("rep-replay").onclick = onReplay;
    $("rep-new").onclick = onNew;
    this.show("report");
  }
}

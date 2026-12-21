// HTML overlays (start, pause, inventory, question, case summary, report). They release the pointer lock while open.
const $ = (id) => document.getElementById(id);
const PASS_PERCENT = 80;

function escape(text) {
  return String(text).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
}

export class Ui {
  constructor() {
    this.open = null;
  }

  show(id) {
    for (const el of document.querySelectorAll(".overlay")) el.hidden = el.id !== id;
    this.open = id;
    if (document.pointerLockElement) document.exitPointerLock();
  }

  hide() {
    for (const el of document.querySelectorAll(".overlay")) el.hidden = true;
    this.open = null;
  }

  start(seed, cases, voltages, routeSeconds, onStart) {
    $("start-seed").textContent = seed;
    $("start-time").textContent = `${Math.floor(routeSeconds / 60)} min ${routeSeconds % 60} s`;
    $("start-cases").innerHTML = cases
      .map((c) => `<li><b>${escape(voltages[c.voltage].label)}</b> ${escape(c.title)}</li>`)
      .join("");
    $("start-button").onclick = onStart;
    this.show("start");
  }

  pause(onResume) {
    $("pause-button").onclick = onResume;
    this.show("pause");
  }

  inventory(items, equipped, onToggle, onClose) {
    const render = () => {
      for (const kind of ["ppe", "tool"]) {
        $(`inv-${kind}`).innerHTML = items
          .filter((item) => item.kind === kind)
          .map(
            (item) => `<button class="item ${equipped.has(item.id) ? "on" : ""}" data-id="${escape(item.id)}">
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

  report(report, onReplay, onNew) {
    const pct = Math.round((100 * report.score) / report.max);
    const passed = !report.gameOver && !report.timeUp && report.completed === report.cases.length && pct >= PASS_PERCENT;
    $("rep-title").textContent = report.gameOver ? "Game over" : report.timeUp ? "Time is up" : "Final report";
    $("rep-score").textContent = `${report.score} / ${report.max} (${pct} %)`;
    $("rep-lives").textContent = `${report.lives} of ${report.maxLives}`;
    $("rep-completed").textContent = `${report.completed} of ${report.cases.length}`;
    $("rep-verdict").textContent = report.gameOver
      ? "Game over: three accidents. In a real installation each one could have been fatal. Review the recommendations and try again."
      : report.timeUp
        ? "Time is up before the route was finished. Plan your moves, but never skip a safety step to save time."
        : passed
        ? "Passed: you worked safely."
        : `Not passed (pass mark ${PASS_PERCENT} %): review the recommendations and try again.`;
    $("rep-seed").textContent = report.seed;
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

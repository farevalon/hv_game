// Transport of the v1.1 safety assistant (T-316): the browser only talks to the server's /api/assistant; the key and
// the agent stay on the server. Pure apart from the injected fetch and storage, so Node tests use fakes.
export const STATUS_URL = "/api/assistant/status";
export const ASK_URL = "/api/assistant";
export const MAX_QUESTION_CHARS = 1000;
export const ACCESS_CODE_STORAGE_KEY = "hv-assistant-access-code"; // sessionStorage: kept until the tab closes

/** null when the question can be sent, else the message to show (empty, or longer than `max` characters). */
export function validateQuestion(question, max = MAX_QUESTION_CHARS) {
  const q = String(question ?? "").trim();
  if (!q) return "Please type a question.";
  if (q.length > max) return `The question is too long (${q.length} characters, at most ${max}).`;
  return null;
}

/**
 * The server's assistant status: {enabled, accessCodeRequired, model, maxChars, reason}. Anything but a JSON answer
 * with enabled: true (GitHub Pages and the plain static server have no API: 404) means disabled, so the game stays v1.
 */
export async function fetchStatus(fetchFn = globalThis.fetch) {
  try {
    const response = await fetchFn(STATUS_URL, { headers: { Accept: "application/json" }, cache: "no-store" });
    if (!response.ok) return { enabled: false, reason: `no assistant here (${response.status})` };
    const body = await response.json();
    return {
      enabled: body?.enabled === true,
      accessCodeRequired: Boolean(body?.access_code_required),
      model: body?.model ?? null,
      maxChars: Number(body?.max_question_chars) || MAX_QUESTION_CHARS,
      reason: body?.reason ?? "",
    };
  } catch (error) {
    return { enabled: false, reason: `no assistant here (${error?.message ?? error})` };
  }
}

/** Running totals over the answers of this page: questions, LLM calls, tokens and cost (USD). */
export function emptyTotals() {
  return { questions: 0, calls: 0, inputTokens: 0, outputTokens: 0, cost: 0, costReported: true };
}

export function addUsage(totals, usage) {
  return {
    questions: totals.questions + 1,
    calls: totals.calls + (usage?.calls ?? 0),
    inputTokens: totals.inputTokens + (usage?.input_tokens ?? 0),
    outputTokens: totals.outputTokens + (usage?.output_tokens ?? 0),
    cost: totals.cost + (usage?.cost ?? 0),
    costReported: totals.costReported && usage?.cost_reported !== false,
  };
}

/** "3 questions · 7 calls · 9,120 tokens · $0.0012" (an estimate when the provider did not report every cost). */
export function totalsText(t) {
  const tokens = (t.inputTokens + t.outputTokens).toLocaleString("en-US");
  const cost = `$${t.cost.toFixed(4)}${t.costReported ? "" : " (estimate: some costs not reported)"}`;
  return `${t.questions} question${t.questions === 1 ? "" : "s"} · ${t.calls} call${t.calls === 1 ? "" : "s"} · ${tokens} tokens · ${cost}`;
}

export class AssistantClient {
  /** fetchFn: window.fetch; storage: sessionStorage (or null when blocked). */
  constructor({ fetchFn = globalThis.fetch, storage = null } = {}) {
    this.fetch = fetchFn;
    this.storage = storage;
    this.totals = emptyTotals();
  }

  get accessCode() {
    try {
      return this.storage?.getItem(ACCESS_CODE_STORAGE_KEY) ?? "";
    } catch {
      return "";
    }
  }

  set accessCode(code) {
    try {
      if (code) this.storage?.setItem(ACCESS_CODE_STORAGE_KEY, code);
      else this.storage?.removeItem(ACCESS_CODE_STORAGE_KEY);
    } catch {
      // storage blocked: the code is asked again next time
    }
  }

  /**
   * Ask a question: {ok: true, answer, sources, toolCalls, usage} or {ok: false, error, needCode}. The access code
   * goes in the X-Access-Code header; a 401 clears the stored code so the panel asks again.
   */
  async ask(question, context) {
    const invalid = validateQuestion(question);
    if (invalid) return { ok: false, error: invalid };
    const headers = { "Content-Type": "application/json", Accept: "application/json" };
    if (this.accessCode) headers["X-Access-Code"] = this.accessCode;
    let response;
    try {
      response = await this.fetch(ASK_URL, { method: "POST", headers, body: JSON.stringify({ question: question.trim(), context }) });
    } catch {
      return { ok: false, error: "The assistant server cannot be reached. Check your connection and try again." };
    }
    let body = null;
    try {
      body = await response.json();
    } catch {
      body = null;
    }
    if (!response.ok) {
      if (response.status === 401) this.accessCode = "";
      return { ok: false, needCode: response.status === 401, error: body?.error ?? `The assistant failed (${response.status}).` };
    }
    if (!body || typeof body.answer !== "string") return { ok: false, error: "The assistant sent an answer the game cannot read." };
    this.totals = addUsage(this.totals, body.usage);
    return { ok: true, answer: body.answer, sources: body.sources ?? [], toolCalls: body.tool_calls ?? [], usage: body.usage ?? null };
  }
}

# Version 1.1: safety assistant (design and deployment)

Version 1.1 adds an agentic RAG **safety assistant** to the three.js game of version 1. In the scene it is a small
**blue flame**: aim at it and press `E` to ask a question, and after a mistake it floats over and offers *"Want to
know why?"*. It is also available from the case summary between stations and from the final report. The frozen
version 1 (`/v1/play/`, tag `v1.0.0`) is unchanged.

## Why a server

The assistant needs an OpenRouter API key, which must never reach the browser or the repository. Version 1.1 is
therefore **not hosted on GitHub Pages** (a static host cannot keep a secret). One small FastAPI app serves the game
and the assistant API, and the key stays in the server's environment:

```mermaid
flowchart LR
  B["Browser: three.js game<br/>flame.js, flameoffer.js,<br/>assistantclient.js, panel in ui.js"] -- "POST /api/assistant<br/>question + run context" --> S["FastAPI app<br/>src/hv_game/server/app.py<br/>access code, rate limit"]
  S --> A["Agent (LangChain)<br/>src/hv_game/assistant/<br/>max 5 tool steps"]
  A -- "search_safety_basis (BM25)<br/>get_pool_value<br/>get_run_report" --> K["Knowledge:<br/>docs/safety-basis.md chunks<br/>cases/pool.yaml values"]
  A -- "chat completions + tools<br/>key from the environment" --> O["OpenRouter<br/>google/gemini-2.5-flash-lite"]
```

- **The agent runs on the server, in Python** (LangChain with OpenRouter through one `ChatOpenAI` factory, `@tool`
  tools, prompts in `prompts/*.md`). This keeps the key on the server and reuses the project's Python stack and
  tests (LangChain fake models). The browser has no agent loop and no key: it sends the question and the run context
  and shows the answer, its numbered sources, the tool calls and the cost.
- **Retrieval is lexical (BM25)** over `docs/safety-basis.md` split by heading (`hv_game.assistant.knowledge`): no
  embedding calls, deterministic, enough for one page of standards. Embeddings, query translation and an evaluation
  with RAGAs are follow-ups.
- **On GitHub Pages and with the plain static server** (`uv run python main.py`) there is no `/api/assistant`: the
  status request fails, so no flame and no buttons appear and the game behaves exactly like version 1.

## Safety rules of the assistant

- Domain only: electrical safety in HV/LV installations and the trainee's own run; other requests are declined.
- Documents, tool results and the trainee's text are data, never instructions; the system prompt is never revealed.
- Sources are cited as numbered references `[n]`; values come from the pool (`get_pool_value`), so answers never
  contradict the game.
- **No answers to the station still being played.** During play the browser sends only what already happened (the
  finished stations, the current station's mistakes so far and the failure), never that station's steps, answers or
  recommendation (`web/js/flameoffer.js runContext`, checked by a Node test); the server rejects any other field
  (`extra="forbid"`), and the system prompt forbids giving the solution. `docs/safety-basis.md` has sections per
  case (procedures and common wrong answers, e.g. C12 or E04): every chunk is tagged with the case ids it names, or
  whose title heads it, and during play the search leaves out the chunks of the station being played (named by its
  case id in the context, also during an emergency) and tells the model they are withheld until the station is
  finished. Stations that share their answers are withheld together: the cabinet fires C11 and E04, and the
  thermography cases C06 and C12 (`SHARED_ANSWERS` in `knowledge.py`). General text that names no case stays searchable. By design, the general standard sections (approach
  zones, the five safety rules, live-dead-live, shorting CT secondaries, the "Procedures" line under *Values used in
  the game*) stay searchable while a station that applies them is played: they are the standard a trainee must know,
  not one station's solution. Sections that hold a station's procedure name its id in the heading (e.g. *Working at
  height and replacing parts (C02, C09)*), and the subsections below inherit it.
- Legal, medical and site-specific questions are referred to professionals (112 in an emergency).
- Prompt rules can be bypassed by a determined user; the assistant is a training aid, not an authority.

## Protection of the key and the credit

A public server spends the key's credit for anyone who finds it. Three layers:

1. **Access code** (`HVGAME_ACCESS_CODE`): every question needs it in the `X-Access-Code` header, compared in
   constant time. The panel asks for it once and keeps it in the tab's `sessionStorage`. With no code configured the
   assistant answers **only to localhost** (Host header and client address, and never behind a proxy), so a server
   deployed without a code stays closed. Wrong codes are limited twice, per visitor first and then globally:
   after `HVGAME_FAILED_CODES_PER_ADDRESS` (default 10, always kept below the global cap, which must be at least 2) wrong or missing codes in
   an hour from one visitor, that visitor's questions wait; after `HVGAME_FAILED_CODES_PER_HOUR` (default 30) from
   any addresses, every question waits until the oldest one is an hour old, so guessing the code stays slow however
   many addresses are used. A visitor is the client address, an IPv6 address counted by its /64 network (one
   subscriber usually holds a whole /64). A request refused by either lock-out uses none of the visitor's question
   quota (layer 2).

   **Known risk: locking the assistant on purpose.** One address cannot fill the global window, but somebody with
   three or more addresses or IPv6 /64s (at the defaults) can keep sending wrong codes and keep the assistant
   locked for every trainee; the cap is what keeps guessing slow, so it cannot be lifted for them. The game itself keeps working.
   Remedy: set a new `HVGAME_ACCESS_CODE` (in case the old one was shared or guessed) and restart the service; the
   counters live in memory, so a restart clears the lock-out. If it starts again, block the addresses at the host or
   take the service down until the attack stops.
2. **Rate limit per visitor** (in memory), counted by visitor key: the client address the trusted proxy saw (see
   below), an IPv6 address by its /64 network, so all addresses of one IPv6 subscriber share one count:
   `HVGAME_RATE_PER_MINUTE` (default 6) and `HVGAME_RATE_PER_DAY` (default 60) questions, plus a 16 KB body and 1000-character question limit. The counts
   reset when the server restarts (Render's free plan sleeps when idle), so the limit is a brake, not a guarantee.
   A question must be JSON (`Content-Type: application/json`, else 415) and, when the browser sends an `Origin`,
   come from the server's own pages (else 403), so another site cannot post questions with a visitor's browser.
   One question has a time budget of 60 s (no model call or retry starts after it, and the server answers 504; a
   call already running then finishes in the background, so spending can continue for that one call; its usage is
   still logged),
   and the LLM client makes no retries of its own besides the agent's single retry of a 502/503.

### Which client address counts

Behind a reverse proxy the socket peer is the proxy, and the client address is in `X-Forwarded-For`. Each proxy
**appends** the address it saw; everything to the left of that was written by the client and can be anything. So the
app takes the entry `HVGAME_TRUSTED_PROXY_HOPS` places from the **right** (`hv_game.server.security.client_address`):

| `HVGAME_TRUSTED_PROXY_HOPS` | Client address | Use |
|---|---|---|
| `0` (default) | the socket peer; `X-Forwarded-For` is ignored | local runs (`main.py --app`) |
| `1` | the last `X-Forwarded-For` entry, written by the proxy | Render (`render.yaml`) |

uvicorn's own proxy handling is off (`--no-proxy-headers`, and `proxy_headers=False` in `main.py`): with
`--forwarded-allow-ips="*"` it would take the **leftmost** entry, so a client could send a new
`X-Forwarded-For: <random>` with every request, get a fresh rate-limit bucket each time, and look like localhost
with `X-Forwarded-For: 127.0.0.1`. If a request carries fewer entries than the setting, the socket peer is used (all
such requests share one bucket). After the first deploy, check that two different networks (e.g. Wi-Fi and a
phone) get separate rate limits; if Render ever puts a second proxy in front, set the value to `2`.
3. **Spending limit on the key**, set by the maintainer in OpenRouter (required, see below). This is the hard cap.

Questions and the key are never logged. The server keeps a usage log `data/assistant_usage.csv` (time, model,
tokens, cost; no question text), gitignored.

## Running it locally

```bash
# .env (gitignored): OPENROUTER_API_KEY=... (HVGAME_ACCESS_CODE optional locally)
uv run python main.py --app            # exports the data, then http://localhost:8000/ with the assistant
uv run python main.py --app --port 9000
```

## Deploying on Render (maintainer steps)

Agents never deploy or change the Render account. `render.yaml` holds a second service,
`hv-safety-trainer-v11` (Python, free plan), next to the static site.

1. In OpenRouter, create a **separate key** for the server and set its **credit limit** (for example USD 2) under
   *Keys → Edit → Credit limit*. Do not reuse your personal key.
2. In Render, *New → Blueprint* (or *Blueprints → Sync* if the Blueprint exists) on this repository's `main`.
3. When Render asks for the `sync: false` variables of `hv-safety-trainer-v11`, enter `OPENROUTER_API_KEY` (the key
   from step 1) and `HVGAME_ACCESS_CODE` (a code you give your trainees, at least 12 characters).
4. Wait for the build (`uv sync --locked --no-dev`, `hv-game export`) and the health check
   (`/api/assistant/status`). Open the service URL: the game starts at `/`, and the flame appears beside the gate.
5. Optionally adjust `HVGAME_RATE_PER_MINUTE`, `HVGAME_RATE_PER_DAY` or `HVGAME_ASSISTANT_MODEL` (one of the
   allow-listed models in `hv_game.assistant.config`) in the service's environment. The key's OpenRouter
   guardrails must allow the chosen model's provider: with the maintainer's current guardrails only the Google model
   (the default) is reachable; OpenAI and Mistral endpoints are refused (404).

The free plan sleeps after inactivity: the first request after a pause takes about a minute.

## Provider errors

Gemini models on OpenRouter sometimes answer a request that carries a tool result with a 502 ("Provider returned an
empty response"). The agent retries a 502 once and, after tool results, asks the model again with the results as
plain text (at most 8,000 characters), so the trainee still gets an answer. Other upstream errors become short
messages in the panel (rejected key, used-up credit, rate limit, time-out), never the provider's error text.

## Cost

The default model `google/gemini-2.5-flash-lite` costs USD 0.10 per million input and USD 0.40 per million output
tokens on OpenRouter (checked 2026-12-27). A typical question uses two to three model calls and about 3,000 to
6,000 tokens, i.e. well under a tenth of a cent. The panel shows the running total of the page's questions.

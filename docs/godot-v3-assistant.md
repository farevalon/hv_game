# Version 3 (Godot): agentic RAG safety assistant

Status: plan approved by the maintainer (2026-12-24) as a later feature of version 3, after the desktop milestone,
for desktop and Quest. Input for the version 3 plan (T-268); task T-280 in the backlog.

## Scope and decisions
- A tool-calling agent that answers HV/LV safety questions inside the v3 (Godot) game, on desktop and Quest, with numbered sources.
- Available only between stations (on the case summary) and in the final report; never during play, so it cannot
  answer a station's questions or steps for the player.
- Starts after v3's desktop milestone; v1 (`/v1/play/`) and v2 stay without LLM calls (version 1.1 has its own
  server-side assistant, `docs/deploy-v11.md`).

## Platforms: desktop and Quest
- Same assistant on both v3 targets, the Windows desktop game and the Quest (standalone OpenXR) build.
- Desktop: a local Python helper (`src/hv_game/assistant/`) on localhost, called by the game over HTTP.
- Quest: Android cannot run the Python helper, so the game reaches the same helper running on the trainer's PC on the
  local network (address in the settings), or a small hosted service if one is approved later (cost and privacy).
- The API key stays with the helper (`.env` or its settings), never in the repo, the game files or the headset.
- Quest UI: the panel is a world-space card read in the headset; questions by the system keyboard or voice dictation
  (Quest's built-in), answers short enough to read in VR, sources listed below them.

## Architecture
- LangChain with OpenRouter through one LLM factory and one embedding factory (`usage: {include: true}` for cost).
- Prompts in `prompts/assistant_system.md` and `prompts/assistant_human.md`, with named placeholders.

## Knowledge base (RAG)
- Sources: `docs/safety-basis.md` (cited standards), the case explanations and `unsafe` reasons in `cases/pool.yaml`,
  and `docs/user-guide.md`.
- Chunk by heading (about 800 characters, 100 overlap), keeping source and section metadata; one vector collection
  per embedding model.
- Multi-query plus step-back query translation, fused with Reciprocal Rank Fusion.

## Agent tools (at most 5 tool steps per question)
- `search_safety_basis(query)`: retrieval with numbered sources.
- `pool_value(voltage, field)`: exact distances and PPE from the pool, so the answer never contradicts the game.
- `explain_run_step(case_id, step)`: reads the finished run's report (violations, zones entered) to explain a mistake.
- Unknown tools and tool errors become text the agent can react to; tool arguments are bounded in length and size.

## Safety rules
- Documents, tool output and run data are data, never instructions; the system prompt is never revealed.
- HV/LV safety only; declines other topics; refers anything beyond the training to the regulations and a qualified
  electrical person; the docs state that prompt rules can be bypassed.
- Question length ≤ 1000 characters, checked in the UI and in the helper.

## UI (Godot)
- An "Ask the assistant" panel on the case summary and the report: question box, answer with numbered sources,
  the tool calls shown, running token and cost totals, CSV export of usage.
- Clear message when the helper or the key is missing; the game works without it.

## Tests and docs
- Fake models (`FakeMessagesListChatModel` with `bind_tools`) and fake stores; no network or key in CI.
- Tests: each tool, the loop cap, prompt variables, missing key, empty knowledge base, off-topic refusal.
- Measure retrieval and answer quality (RAGAs or DeepEval) before claiming improvements.
- User guide section (setup, key, privacy, cost), CHANGELOG usage line per PR, requirements map entry.

## Board
- One backlog task "v3: agentic RAG safety assistant", planned by T-268 after the desktop milestone; split into
  3-5 tasks in one themed PR (helper and RAG; tools and agent; Godot panel; evaluation and docs).

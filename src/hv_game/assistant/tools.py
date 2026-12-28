"""The agent's tools, built per question so they see only that question's context and number its sources."""

from __future__ import annotations

import json
from typing import Literal

from langchain_core.tools import BaseTool, tool

from hv_game.assistant.knowledge import ITEM_CASES, THERMOGRAPHY_CASES, withheld_with
from hv_game.assistant.models import Context, Source
from hv_game.assistant.search import Bm25

MAX_QUERY_CHARS = 200
MAX_NAME_CHARS = 60
MAX_RESULTS = 5
EXCERPT_CHARS = 900


class SourceList:
    """Numbers the chunks the searches return, once each, in the order they first appear ([1], [2], ...)."""

    def __init__(self) -> None:
        self.items: list[Source] = []

    def number(self, chunk: dict) -> int:
        for source in self.items:
            if source.id == chunk["id"]:
                return source.n
        self.items.append(Source(n=len(self.items) + 1, id=chunk["id"], title=chunk["title"], url=chunk["url"]))
        return len(self.items)


def _pool_value(pool: dict, topic: str, name: str, hidden: frozenset[str] = frozenset()) -> str:
    """The pool values of a topic as JSON; `hidden` are the withheld case ids (their answers stay hidden)."""
    name = name.strip().lower()[:MAX_NAME_CHARS]
    if topic == "voltage":
        levels = pool["voltages"].values()
        hits = [v for v in levels if not name or name in (v["id"].lower(), v["label"].lower())]
        hits = hits or [v for v in levels if name.replace(" ", "") in v["label"].lower().replace(" ", "")]
        if not hits:
            known = ", ".join(v["label"] for v in levels)
            return f"No voltage level '{name}'. Known levels: {known}."
        data = hits
    elif topic == "item":
        hits = [i for i in pool["items"] if not name or name in i["id"].lower() or name in i["label"].lower()]
        if not hits:
            return f"No item matches '{name}'. Ask with part of a label, e.g. 'gloves' or 'detector'."
        data = [
            {**i, "description": ITEM_WITHHELD_NOTE} if hidden & ITEM_CASES.get(i["id"], frozenset()) else i
            for i in hits[:8]
        ]
    elif topic == "heights":
        data = pool["heights"]
    elif topic == "timing":
        data = pool["timing"]
    elif topic == "pass_mark":
        data = {"pass_percent": pool["pass_percent"]}
    elif topic == "thermography":
        if hidden & THERMOGRAPHY_CASES:
            return WITHHELD_NOTE
        data = pool["thermography"] or "No thermography criteria in the pool."
    elif topic == "fire":
        data = pool["fire"] or "No fire distances in the pool."
        if hidden.intersection((pool["fire"] or {}).get("cases", ())):
            return WITHHELD_NOTE
    else:
        return f"Unknown topic '{topic}'."
    return json.dumps(data, ensure_ascii=False)


def run_report_text(context: Context) -> str:
    """The trainee's run as the game sent it: finished stations and the failure, never a station's steps."""
    lines = [f"Phase: {context.phase}."]
    if context.current_station:
        lines.append(f"Station still being played: {context.current_station} (do not reveal its steps or answers).")
    for i, s in enumerate(context.run, start=1):
        state = f"{s.points} points" if s.completed else "not completed"
        lines.append(f"{i}. {s.title}: {state}.")
        lines.extend(f"   - mistake: {m}" for m in s.mistakes)
        if s.recommendation:
            lines.append(f"   - recommendation: {s.recommendation}")
        if s.common_mistake:
            lines.append(f"   - common mistake: {s.common_mistake}")
    if context.failure:
        f = context.failure
        lines.append(f"Last failure ({f.kind}) at {f.case or 'the route'}: {f.text}")
        if f.rule:
            lines.append(f"Rule: {f.rule}")
        if f.explanation:
            lines.append(f"Explanation shown in the game: {f.explanation}")
    if len(lines) == 1:
        lines.append("No station finished yet and no failure.")
    return "\n".join(lines)


EMERGENCY_PREFIX = "Emergency: "
"""The game titles an emergency ``Emergency: <title>`` (web/js/game.js), the pool by its bare title."""


def withheld_case(knowledge: dict, context: Context) -> str:
    """The id of the station being played (phase play), whose safety-basis excerpts are withheld; else "".

    ``knowledge.withheld_with`` adds the stations that share its answers.

    The context's ``current_case`` (the pool id) wins; without it the exact title is looked up first (C10's pool
    title itself starts with "Emergency: "), then the title with the game's ``Emergency: `` prefix removed, so an
    older client still gets its station withheld.
    """
    if context.phase != "play":
        return ""
    if context.current_case:
        return context.current_case
    ids = knowledge.get("case_ids", {})
    title = context.current_station.strip()
    stripped = title.removeprefix(EMERGENCY_PREFIX).strip()
    return (ids.get(title) or ids.get(stripped) or "") if title else ""


WITHHELD_NOTE = (
    "Excerpts about the station being played are withheld until the station is finished;"
    " explain the general principle instead, without that station's steps or answers."
)

ITEM_WITHHELD_NOTE = "Withheld while this station is played; the trainee's inventory shows the item's description."


def make_tools(knowledge: dict, index: Bm25, context: Context, sources: SourceList) -> list[BaseTool]:
    """``search_safety_basis``, ``get_pool_value`` and ``get_run_report`` bound to this question.

    In play the search skips the chunks tagged with the station being played (``knowledge.tag_cases``) or with one that
    shares its answers (``knowledge.withheld_with``) and says so.
    """
    hidden = withheld_with(withheld_case(knowledge, context))

    @tool
    def search_safety_basis(query: str, k: int = 4) -> str:
        """Search the trainer's safety basis (EN 50110-1, DGUV, IEC sources) for a safety question.

        Returns numbered excerpts; cite them in the answer as [n] with these numbers.

        Args:
            query: a few keywords, e.g. "vicinity zone 24 kV distance" (at most 200 characters).
            k: how many excerpts (1 to 5).
        """
        query = query.strip()[:MAX_QUERY_CHARS]
        if not query:
            return "Empty query: give a few keywords."
        k = max(1, min(int(k), MAX_RESULTS))
        hits = index.search(query, len(index.chunks) if hidden else k)
        note = ""
        if hidden:
            if any(
                hidden.intersection(chunk.get("cases", ())) for chunk, _ in hits[:k]
            ):  # it would have been among the top k
                note = WITHHELD_NOTE
            hits = [(chunk, score) for chunk, score in hits if not hidden.intersection(chunk.get("cases", ()))][:k]
        if not hits:
            return note or f"No excerpt matches '{query}'. Try other keywords."
        parts = [note] if note else []
        for chunk, _ in hits:
            n = sources.number(chunk)
            text = chunk["text"][:EXCERPT_CHARS]
            parts.append(f"[{n}] {chunk['title']}\n{text}")
        return "\n\n".join(parts)

    @tool
    def get_pool_value(
        topic: Literal["voltage", "item", "heights", "timing", "pass_mark", "thermography", "fire"], name: str = ""
    ) -> str:
        """Exact values the game uses, so answers never contradict it.

        Args:
            topic: "voltage" (live working zone dl_m, vicinity/warning distance dv_m and required PPE per level),
                "item" (PPE and tools), "heights" (minimum height of live parts), "timing" (clocks), "pass_mark",
                "thermography" (temperature-difference bands) or "fire" (distances to open flames).
            name: for voltage a level such as "24 kV", "460 V" or "240 V"; for item part of its name; else empty.
        """
        return _pool_value(knowledge["pool"], topic, name, hidden)

    @tool
    def get_run_report() -> str:
        """The trainee's own run: finished stations with points and mistakes, and the failure that just happened."""
        return run_report_text(context)

    return [search_safety_basis, get_pool_value, get_run_report]

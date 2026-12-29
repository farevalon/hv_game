"""The server-side agent's knowledge (``hv_game.assistant.agent.Knowledge.load``), built in memory per process.

- Chunks of ``docs/safety-basis.md`` by heading, each with a source id ``S<n>`` for numbered citations, its heading
  path, the anchor of the docs page and the case ids it names.
- The pool's exact values (voltage levels, items, heights, clocks, pass mark, thermography bands).
- ``prompts/assistant_system.md`` and ``prompts/assistant_human.md`` with their named ``{placeholders}``.

Nothing of it is exported to ``web/``: the browser has no agent, and the system prompt is not published.

What the agent can and cannot see of a case:

- The pool part holds no case steps, questions, answers or explanations; a finished station reaches the agent
  only through the game's report (``get_run_report``).
- ``docs/safety-basis.md`` itself has per-case sections (procedures and common wrong answers, e.g. for C11, C12 and
  E04). Each chunk is tagged with the pool ids it names (``C12``) or whose title is its heading (``cases``), and
  in play ``search_safety_basis`` withholds the chunks tagged with the station being played (the context's
  ``current_case`` id; ``case_ids`` maps a bare station title to its id as a fallback). General text that names
  no case (e.g. the thermography basics) stays searchable: it is the standard, not the station's solution, so the
  guarantee is "no excerpt that names the current case", not "nothing related to it".
- Some stations share their answers (``SHARED_ANSWERS``: the cabinet fires C11 and E04, the thermography cases C06
  and C12). Playing one of them withholds the chunks and pool values of the whole group (``withheld_with``).
- A weather question (``pool.weather``) is answered by the weather sections, so their headings name every case that asks
  one (tested against each question's ``sources``); its texts are in no pool value.
"""

from __future__ import annotations

import re
from pathlib import Path

from hv_game.cases.loader import ROOT
from hv_game.cases.schema import Pool

SAFETY_BASIS = ROOT / "docs" / "safety-basis.md"
PROMPTS_DIR = ROOT / "prompts"
PROMPT_FILES = {"system": "assistant_system.md", "human": "assistant_human.md"}
MAX_CHUNK_CHARS = 1600
"""Chunks longer than this are split at paragraph boundaries (tables and lists stay whole when they fit)."""
DOCS_PAGE = "safety-basis/"
"""The page in the docs site; the game at /play/ links to ``../safety-basis/#anchor``."""

SHARED_ANSWERS = (frozenset({"C11", "E04"}), frozenset({"C06", "C12"}))
"""Groups of stations whose sections give away each other's answers: C11 and E04 (alarm, isolate upstream, CO2 and its
distance), C06 and C12 (IR window with the door closed, report, repair with the power off)."""

THERMOGRAPHY_CASES = frozenset({"C06", "C12"})
"""While one of these is played, the pool's thermography bands (the answer to "how severe?") are withheld."""
ITEM_CASES = {"co2_extinguisher": frozenset({"C11", "E04"}), "water_extinguisher": frozenset({"C11", "E04"})}
"""Items whose description answers a station (which extinguisher, from where): withheld while it is played."""

_CASE_ID = re.compile(r"\b([CE]\d{2})\b")
_PLACEHOLDER = re.compile(r"\{([a-z_][a-z0-9_]*)\}")
_HEADING = re.compile(r"^(#{2,3})\s+(.*\S)\s*$")


def slugify(title: str) -> str:
    """The anchor MkDocs (Python-Markdown toc) gives a heading: lower case, word characters and hyphens only."""
    text = re.sub(r"[^\w\s-]", "", title.lower(), flags=re.UNICODE).strip()
    return re.sub(r"[-\s]+", "-", text)


def _split(text: str, limit: int = MAX_CHUNK_CHARS) -> list[str]:
    """Split ``text`` at blank lines into pieces of at most ``limit`` characters; a longer paragraph (a big table or
    list) is split at line ends, and only a single line longer than ``limit`` stays whole."""
    pieces, current = [], ""
    paras = []
    for para in re.split(r"\n\s*\n", text.strip()):
        paras.extend(_split_lines(para, limit) if len(para) > limit else [para])
    for para in paras:
        if current and len(current) + len(para) + 2 > limit:
            pieces.append(current)
            current = para
        else:
            current = f"{current}\n\n{para}" if current else para
    if current:
        pieces.append(current)
    return pieces


def _split_lines(para: str, limit: int) -> list[str]:
    pieces, current = [], ""
    for line in para.splitlines():
        if current and len(current) + len(line) + 1 > limit:
            pieces.append(current)
            current = line
        else:
            current = f"{current}\n{line}" if current else line
    return [*pieces, current] if current else pieces


def chunk_markdown(text: str, page: str = DOCS_PAGE) -> list[dict]:
    """Chunks of a Markdown page by ``##``/``###`` heading: ``{id, title, section, url, text}``, ids ``S1``, ``S2``...

    ``title`` is the heading path ("Emergencies > Transformer overtemperature"); the text before the first ``##``
    heading is the page introduction. Empty sections are skipped.
    """
    sections: list[tuple[list[str], str, list[str]]] = []
    path: list[str] = ["Introduction"]
    anchor, lines = "", []
    for line in text.splitlines():
        match = _HEADING.match(line)
        if match:
            sections.append((path, anchor, lines))
            level, title = len(match.group(1)), match.group(2)
            path = [title] if level == 2 else [path[0], title]
            anchor, lines = slugify(title), []
        elif not line.startswith("# "):
            lines.append(line)
    sections.append((path, anchor, lines))
    chunks = []
    for heading, anchor, body in sections:
        for piece in _split("\n".join(body)):
            chunks.append(
                {
                    "id": f"S{len(chunks) + 1}",
                    "title": " > ".join(heading),
                    "section": heading[-1],
                    "url": f"{page}#{anchor}" if anchor else page,
                    "text": piece,
                }
            )
    return chunks


def pool_values(pool: Pool) -> dict:
    """The pool's exact values the agent may quote (``get_pool_value``): never steps, answers or explanations."""
    labels = {item.id: item.label for item in pool.items}
    return {
        "voltages": {
            key: {
                "id": key,
                "label": level.label,
                "description": level.description,
                "dl_m": level.dl_m,
                "dv_m": level.dv_m,
                "required_ppe": [labels.get(i, i) for i in level.required_ppe],
            }
            for key, level in pool.voltages.items()
        },
        "items": [
            {"id": item.id, "label": item.label, "kind": item.kind, "description": item.description}
            for item in pool.items
        ],
        "heights": {
            "live_part_min_height_m": pool.layout.live_part_min_height_m,
            "max_structure_height_m": pool.layout.max_structure_height_m,
            "area_m": pool.layout.area_m,
        },
        "timing": pool.timing.model_dump(mode="json"),
        "pass_percent": pool.pass_percent,
        "fire": {
            **pool.fire.model_dump(mode="json"),
            "note": "game values, from the body surface to the visible flames; not safe distances",
            "cases": [case.id for case in pool.cases if case.station == "fire_cabinet"],
        }
        if pool.fire
        else None,
        "thermography": pool.thermography.model_dump(mode="json") if pool.thermography else None,
    }


def case_ids(pool: Pool) -> dict[str, str]:
    """``{title: id}`` of every case and emergency: the game names the station being played by its title."""
    return {case.title: case.id for case in [*pool.cases, *pool.emergencies]}


def withheld_with(case_id: str) -> frozenset[str]:
    """The ids withheld while ``case_id`` is played: itself and the stations that share its answers; "" gives none."""
    group = {case_id} if case_id else set()
    return frozenset(group.union(*(shared for shared in SHARED_ANSWERS if case_id in shared)))


def tag_cases(chunks: list[dict], titles: dict[str, str]) -> list[dict]:
    """Add ``cases`` to each chunk: the pool ids named in its heading or text, plus the id whose title is a heading
    of its path (e.g. "Emergencies > Transformer overtemperature" -> E01). Ids not in the pool (C37.2) are ignored."""
    known = set(titles.values())
    by_title = {title.lower(): case_id for title, case_id in titles.items()}
    for chunk in chunks:
        named = {m for m in _CASE_ID.findall(f"{chunk['title']}\n{chunk['text']}") if m in known}
        named |= {by_title[h.lower()] for h in chunk["title"].split(" > ") if h.lower() in by_title}
        chunk["cases"] = sorted(named)
    return chunks


def storm_sections(pool: Pool) -> set[str]:
    """Sections of the safety basis that answer a question asked during a thunderstorm. It comes while any station may be
    the open one, so these sections count as naming every case."""
    prefix = "docs/safety-basis.md § "
    questions = [question for weather in pool.weather if weather.storm for question in weather.storm.questions]
    return {source.removeprefix(prefix) for q in questions for source in q.sources if source.startswith(prefix)}


def knowledge(pool: Pool, basis: Path = SAFETY_BASIS) -> dict:
    """The agent's knowledge base: safety-basis chunks tagged with the cases they name, the pool values and the
    station titles' ids (to withhold the station being played)."""
    titles = case_ids(pool)
    chunks = tag_cases(chunk_markdown(basis.read_text(encoding="utf-8")), titles)
    storm = storm_sections(pool)
    for chunk in chunks:
        if chunk["section"] in storm:
            chunk["cases"] = sorted(set(titles.values()))
    return {
        "source": "docs/safety-basis.md",
        "chunks": chunks,
        "pool": pool_values(pool),
        "case_ids": titles,
    }


def placeholders(template: str) -> set[str]:
    """Named ``{placeholders}`` of a prompt template (lower-case identifiers; JSON-like braces are not matched)."""
    return set(_PLACEHOLDER.findall(template))


def load_prompts(directory: Path = PROMPTS_DIR) -> dict:
    """``{name: {"text", "variables"}}`` for the system and human prompt files."""
    prompts = {}
    for name, file in PROMPT_FILES.items():
        text = (directory / file).read_text(encoding="utf-8").strip() + "\n"
        prompts[name] = {"text": text, "variables": sorted(placeholders(text))}
    return prompts

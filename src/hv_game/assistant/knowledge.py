"""Export the assistant's knowledge and prompts for the browser agent (``web/js/assistant.js``).

- ``web/data/knowledge.json``: ``docs/safety-basis.md`` split into chunks by heading (each with a source id ``S<n>``
  for numbered citations, its heading path and the anchor of the docs page) plus the pool's exact values (voltage
  levels, items, heights, clocks, pass mark, thermography bands).
- ``web/data/prompts.json``: ``prompts/assistant_system.md`` and ``prompts/assistant_human.md`` with their named
  ``{placeholders}``.

Case steps and answers are deliberately not in the knowledge: the agent sees a case only through the game's report
of a finished station (``get_run_report``), so it cannot give away a station still to be played.
"""

from __future__ import annotations

import json
import re
from pathlib import Path

from hv_game.cases.loader import ROOT
from hv_game.cases.schema import Pool

SAFETY_BASIS = ROOT / "docs" / "safety-basis.md"
PROMPTS_DIR = ROOT / "prompts"
PROMPT_FILES = {"system": "assistant_system.md", "human": "assistant_human.md"}
DATA_DIR = ROOT / "web" / "data"
MAX_CHUNK_CHARS = 1600
"""Chunks longer than this are split at paragraph boundaries (tables and lists stay whole when they fit)."""
DOCS_PAGE = "safety-basis/"
"""The page in the docs site; the game at /play/ links to ``../safety-basis/#anchor``."""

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
        "thermography": pool.thermography.model_dump(mode="json") if pool.thermography else None,
    }


def knowledge(pool: Pool, basis: Path = SAFETY_BASIS) -> dict:
    """The knowledge base of the browser agent: safety-basis chunks and the pool values."""
    return {
        "source": "docs/safety-basis.md",
        "chunks": chunk_markdown(basis.read_text(encoding="utf-8")),
        "pool": pool_values(pool),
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


def _write(path: Path, data: dict) -> Path:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return path


def export_assistant(pool: Pool, directory: Path = DATA_DIR) -> list[Path]:
    """Write ``knowledge.json`` and ``prompts.json`` for the browser agent into ``directory``; returns the paths."""
    return [_write(directory / "knowledge.json", knowledge(pool)), _write(directory / "prompts.json", load_prompts())]

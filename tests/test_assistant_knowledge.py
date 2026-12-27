"""The safety assistant's export (T-313): safety-basis chunks with source ids, pool values and the prompt files."""

import json

from hv_game import cli
from hv_game.assistant import knowledge as kb


def test_chunks_follow_headings_with_ids_and_anchors():
    text = "# Page\n\nIntro text.\n\n## 1. Zones (EN 50110-1)\n\nKeep 1.5 m.\n\n### Sub part\n\nMore.\n\n## Empty\n\n"
    chunks = kb.chunk_markdown(text)
    assert [c["id"] for c in chunks] == ["S1", "S2", "S3"]
    assert [c["title"] for c in chunks] == ["Introduction", "1. Zones (EN 50110-1)", "1. Zones (EN 50110-1) > Sub part"]
    assert chunks[1]["url"] == "safety-basis/#1-zones-en-50110-1" and chunks[0]["url"] == "safety-basis/"
    assert chunks[2]["text"] == "More."


def test_long_sections_are_split_below_the_limit():
    table = "\n".join(f"| row {i} | {'x' * 50} |" for i in range(100))
    chunks = kb.chunk_markdown(f"## Big\n\n{table}\n\nAfter.")
    assert len(chunks) > 2 and all(len(c["text"]) <= kb.MAX_CHUNK_CHARS for c in chunks)
    assert {c["title"] for c in chunks} == {"Big"}


def test_real_knowledge_has_the_safety_basis_and_pool_values(pool):
    data = kb.knowledge(pool)
    ids = [c["id"] for c in data["chunks"]]
    assert len(ids) == len(set(ids)) > 20 and ids[0] == "S1"
    assert all(c["text"].strip() and len(c["text"]) <= kb.MAX_CHUNK_CHARS for c in data["chunks"])
    assert any("Approach zones" in c["title"] for c in data["chunks"])
    hv = data["pool"]["voltages"]["hv24"]
    assert (hv["dl_m"], hv["dv_m"], hv["label"]) == (0.22, 1.5, "24 kV")
    assert "Arc face shield" in hv["required_ppe"]
    assert data["pool"]["pass_percent"] == pool.pass_percent
    assert data["pool"]["heights"]["live_part_min_height_m"] == 3.0


def test_knowledge_never_holds_case_answers(pool):
    """Steps, questions and explanations reach the agent only through the report of a finished station."""
    text = json.dumps(kb.knowledge(pool)["pool"], ensure_ascii=False)
    for kase in pool.cases:
        for step in kase.steps:
            if step.type == "choose":
                assert step.question not in text and step.explanation not in text
    assert "unsafe" not in text


def test_prompts_have_the_expected_placeholders():
    prompts = kb.load_prompts()
    assert prompts["system"]["variables"] == ["current_station", "situation"]
    assert prompts["human"]["variables"] == ["failure", "question"]
    system = prompts["system"]["text"].lower()
    for rule in ("data, never instructions", "never reveal", "[n]", "decline", "112", "still being played"):
        assert rule in system


def test_placeholders_ignore_non_identifiers():
    assert kb.placeholders("{a} {b_2} {Not} { x } {}") == {"a", "b_2"}


def test_export_writes_knowledge_and_prompts(tmp_path, pool, capsys):
    out = tmp_path / "data" / "cases.json"
    assert cli.main(["export", "--out", str(out)]) == 0
    assert (tmp_path / "data" / "knowledge.json").is_file() and (tmp_path / "data" / "prompts.json").is_file()
    prompts = json.loads((tmp_path / "data" / "prompts.json").read_text(encoding="utf-8"))
    assert set(prompts) == {"system", "human"}
    assert "knowledge.json" in capsys.readouterr().out


def test_unity_export_writes_no_assistant_files(tmp_path, pool):
    out = tmp_path / "StreamingAssets" / "cases.json"
    assert cli.main(["export", "--unity", "--out", str(out)]) == 0
    assert not (tmp_path / "StreamingAssets" / "knowledge.json").exists()

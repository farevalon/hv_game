"""The MkDocs hook that renders docs/cases.md handles every step type in the pool (mkdocs build --strict)."""

import importlib.util
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[1]


@pytest.fixture(scope="module")
def hooks():
    spec = importlib.util.spec_from_file_location("docs_hooks", ROOT / "docs" / "hooks.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def _labels(ids):
    names = {"co2_extinguisher": "CO2 fire extinguisher", "helmet": "Helmet"}
    return ", ".join(names.get(i, i) for i in ids) or "nothing"


def test_use_step_lists_tool_target_window_and_needs(hooks):
    step = {
        "type": "use",
        "id": "u",
        "text": "Spray at the base",
        "tool": "co2_extinguisher",
        "target": "fire_base",
        "min_m": 1.25,
        "max_m": 2.25,
        "requires": ["helmet"],
        "done_text": "Out.",
    }
    (line,) = hooks._step_lines(3, step, _labels)
    assert line.startswith("3. *Use tool:* Spray at the base (CO2 fire extinguisher on target `fire_base`")
    assert "from 1.25 to 2.25 m" in line
    assert line.endswith("Needs: CO2 fire extinguisher, Helmet.")


def test_use_step_without_requires_still_needs_its_tool(hooks):
    step = {"type": "use", "text": "Use", "tool": "co2_extinguisher", "target": "t", "min_m": 0, "max_m": 1}
    (line,) = hooks._step_lines(1, step, _labels)
    assert line.endswith("Needs: CO2 fire extinguisher.")


def test_cases_page_renders_the_real_pool(hooks, raw_pool):
    page = hooks.render_cases(raw_pool)
    assert f"5 of these {len(raw_pool['cases'])} cases" in page
    for case in raw_pool["cases"]:
        assert f"### {case['id']}: " in page
    uses = [s for c in raw_pool["cases"] for s in c["steps"] if s["type"] == "use"]
    assert uses, "the pool has a use step (C11)"
    assert page.count("*Use tool:*") == len(uses) + sum(
        s["type"] == "use" for e in raw_pool.get("emergencies", []) for s in e["steps"]
    )


def test_use_step_outside_zones_and_thermography_section(hooks, raw_pool):
    step = {
        "type": "use",
        "text": "Scan",
        "tool": "thermal_camera",
        "target": "t",
        "min_m": 1.5,
        "max_m": 8,
        "outside_zones": True,
    }
    (line,) = hooks._step_lines(1, step, _labels)
    assert line.endswith("Only from outside every vicinity zone.")
    page = hooks.render_cases(raw_pool)
    assert "## Thermography" in page and "| Critical (> 15 K) | no limit |" in page


def test_cases_page_shows_the_pass_mark_from_the_pool(hooks, raw_pool):
    assert f"Pass mark: {raw_pool['pass_percent']} %" in hooks.render_cases(raw_pool)
    raw_pool["pass_percent"] = 75
    assert "Pass mark: 75 %" in hooks.render_cases(raw_pool)

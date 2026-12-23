"""The Unity workflow (.github/workflows/unity.yml): triggers, pins, secrets handling and the shared size check."""

import re
from pathlib import Path

import pytest
import yaml

WORKFLOW = Path(__file__).parents[1] / ".github" / "workflows" / "unity.yml"


@pytest.fixture(scope="module")
def text() -> str:
    return WORKFLOW.read_text(encoding="utf-8")


@pytest.fixture(scope="module")
def flow(text) -> dict:
    data = yaml.safe_load(text)
    data["on"] = data.pop(True, data.get("on"))  # YAML 1.1 reads the key `on` as True
    return data


def steps(flow, job):
    return flow["jobs"][job]["steps"]


def uses(flow, job):
    return [step["uses"] for step in steps(flow, job) if "uses" in step]


def test_triggers(flow):
    on = flow["on"]
    assert set(on) == {"push", "pull_request"}  # never pull_request_target
    assert on["push"]["branches"] == ["main"]
    for event in ("push", "pull_request"):
        paths = on[event]["paths"]
        for path in ("unity/**", "rules/**", "cases/**", ".github/workflows/unity.yml"):
            assert path in paths, (event, path)


def test_job_names_are_fixed(flow):
    # The names go into the branch ruleset later (T-228); renaming a required job blocks merging.
    assert {job: spec["name"] for job, spec in flow["jobs"].items()} == {
        "unity-test": "unity-test",
        "unity-build": "unity-build",
    }


def test_fork_pull_requests_are_skipped(flow):
    for spec in flow["jobs"].values():
        assert "head.repo.full_name == github.repository" in spec["if"]


def test_actions_are_pinned(flow):
    for job in flow["jobs"]:
        for ref in uses(flow, job):
            assert re.search(r"@v\d+(\.\d+)*$", ref), ref
    assert "game-ci/unity-test-runner@v4.4.1" in uses(flow, "unity-test")
    assert "game-ci/unity-builder@v6.0.1" in uses(flow, "unity-build")
    assert flow["env"]["UNITY_IMAGE"] == "unityci/editor:ubuntu-6000.7.1f1-webgl-4.0.0"


def test_editor_image_matches_the_project(flow):
    version = re.search(
        r"m_EditorVersion:\s*(\S+)",
        (Path(__file__).parents[1] / "unity" / "ProjectSettings" / "ProjectVersion.txt").read_text(encoding="utf-8"),
    ).group(1)
    assert f"-{version}-webgl-" in flow["env"]["UNITY_IMAGE"]


def test_secrets_are_never_printed(text):
    for line in text.splitlines():
        if re.search(r"\b(echo|printf|cat)\b", line):
            assert "UNITY_" not in line.replace("Unity secrets not set:$missing", ""), line
    assert "set -x" not in text


def test_unity_steps_get_the_licence_and_run_the_export_first(flow):
    for job in flow["jobs"]:
        names = [step.get("name", step.get("uses", step.get("run", ""))) for step in steps(flow, job)]
        export = next(i for i, step in enumerate(steps(flow, job)) if "hv-game export --unity" in step.get("run", ""))
        unity = next(i for i, step in enumerate(steps(flow, job)) if "game-ci/" in step.get("uses", ""))
        assert export < unity, names
        env = steps(flow, job)[unity]["env"]
        assert set(env) == {"UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD"}
        assert all(value == f"${{{{ secrets.{key} }}}}" for key, value in env.items())


def test_build_uses_the_build_script_and_the_shared_size_check(flow):
    build = next(step for step in steps(flow, "unity-build") if "unity-builder" in step.get("uses", ""))
    assert build["with"]["buildMethod"] == "HvGame.Editor.BuildScript.WebGL"
    assert build["with"]["targetPlatform"] == "WebGL"
    assert build["with"]["cliVersion"] == "v0.1.85"
    runs = [step.get("run", "") for step in steps(flow, "unity-build")]
    assert "uv run python scripts/unity.py size unity/Builds/WebGL" in runs
    upload = next(step for step in steps(flow, "unity-build") if "upload-artifact" in step.get("uses", ""))
    assert upload["with"]["name"] == "unity-webgl"
    assert upload["with"]["path"] == "unity/Builds/WebGL"
    assert upload["with"]["retention-days"] <= 7


def test_lfs_cache_and_library_cache(flow):
    for job in flow["jobs"]:
        caches = [step["with"]["path"] for step in steps(flow, job) if "actions/cache" in step.get("uses", "")]
        assert ".git/lfs" in caches and "unity/Library" in caches

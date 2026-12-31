"""The simulated headset of the Quest app (T-425): ``godot_quest.py prepare --simulated`` and ``check-simulated``,
``.github/workflows/godot-quest-simulated.yml``. OpenXR, Monado and Godot run only in CI."""

import importlib.util
import re
import shutil
from pathlib import Path

import pytest
import yaml

ROOT = Path(__file__).parents[1]
GODOT = ROOT / "godot"
WORKFLOWS = ROOT / ".github" / "workflows"
FLOW = (WORKFLOWS / "godot-quest-simulated.yml").read_text(encoding="utf-8")

_SPEC = importlib.util.spec_from_file_location("godot_quest", ROOT / "scripts" / "godot_quest.py")
quest = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(quest)

NAMES = [f"{number:02}-{view}" for number, view in enumerate(quest.VIEWS, 1)]
TOUCH = "/interaction_profiles/oculus/touch_controller"
PICTURE = "[Sim] picture {}: 1440 x 1080, 5000 colours, most common 12.5 %, right eye differs in 30.0 %"
LOG = "\n".join(
    [
        "[XR] OpenXR on GenericDevice (made for the Quest 3)",
        "[Sim] rig XrRig, OpenXR runtime Monado(XRT) by Collabora et al '25.0.0' 25.0.0, llvmpipe, 2 views",
        f"[Sim] controllers {TOUCH} and {TOUCH}",
        "[Sim] Start pressed with the right hand's ray",
        "[Sim] teleported in 2 throws to (-5.10, 4.00)",
        "[Sim] step done: C01 c01-reach, answered on the board",
        "[Sim] step done: C01 c01-barrier, the right hand on barrier",
        *(PICTURE.format(name) for name in NAMES),
        "[Sim] passed",
        "[Shutdown] scene freed, 2 nodes and 21 resources left",
        "ERROR: 2 RID allocations of type 'N5GLES37TextureE' were leaked at exit.",
    ]
)
FILES = {f"{name}.png" for name in NAMES}


def test_a_good_run_passes_and_the_engines_own_leftovers_do_not_count():
    assert quest.simulated_problems(LOG, FILES) == []


@pytest.mark.parametrize(
    ("line", "problem"),
    [
        ("[XR] OpenXR on", "no OpenXR session"),
        ("[Sim] rig XrRig, OpenXR runtime Monado", "did not run on Monado"),
        ("[Sim] controllers", "not Touch controllers"),
        ("[Sim] Start pressed", "Start was not pressed"),
        ("[Sim] teleported", "no teleport"),
        ("[Sim] step done: C01 c01-barrier", "no step was done by a hand"),
        ("[Sim] passed", "did not come to its end"),
        ("[Shutdown]", "did not close cleanly"),
        ("[Sim] picture 03-teleport", "no picture 03-teleport"),
    ],
)
def test_every_proof_is_needed(line, problem):
    log = "\n".join(entry for entry in LOG.splitlines() if not entry.startswith(line))
    problems = quest.simulated_problems(log.split("ERROR:")[0], FILES)
    assert len(problems) == 1 and problem in problems[0], problems


def test_the_desktop_rig_is_a_failure():
    assert any("Monado" in p for p in quest.simulated_problems(LOG.replace("rig XrRig", "rig DesktopRig"), FILES))


@pytest.mark.parametrize(
    "line",
    [
        "ERROR: Something is null.",
        "SCRIPT ERROR: x",
        "SHADER ERROR: x",
        "ERROR in xrLocateSpace: y",
        "Unhandled exception. System.Exception",
        "[Sim] FAILED: OpenXR did not start: the game fell back to the desktop rig",
    ],
)
def test_errors_during_the_run_are_failures(line):
    assert any(line in problem for problem in quest.simulated_problems(f"{line}\n{LOG}", FILES))


def test_empty_equal_and_missing_pictures_are_failures(tmp_path, capsys):
    first = PICTURE.format(NAMES[0])
    for old, new in (("5000 colours", "1 colours"), ("12.5 %", "99.0 %"), ("30.0 %", "0.0 %")):
        problems = quest.simulated_problems(LOG.replace(first, first.replace(old, new)), FILES)
        assert len(problems) == 1 and NAMES[0] in problems[0]
    for name in FILES:
        (tmp_path / name).write_bytes(b"png")
    (tmp_path / "log.txt").write_text(LOG, encoding="utf-8")
    assert quest.main(["check-simulated", str(tmp_path)]) == quest.OK
    (tmp_path / f"{NAMES[4]}.png").write_bytes(b"")
    assert quest.main(["check-simulated", str(tmp_path)]) == quest.FAILED
    assert f"no picture {NAMES[4]}" in capsys.readouterr().err
    assert quest.main(["check-simulated", str(tmp_path / "none")]) == quest.FAILED


def test_the_views_are_those_of_the_run_in_its_order():
    code = (GODOT / "runtime_tests" / "simulated" / "SimulatedRun.cs").read_text(encoding="utf-8")
    named = set(re.findall(r'Shot\("([a-z-]+)"[,)]', code)) | set(re.findall(r'middle, "([a-z-]+)"\)', code))
    assert named == set(quest.VIEWS)


def test_prepare_switches_openxr_on_and_adds_only_the_scene(tmp_path):
    shutil.copy(GODOT / "project.godot", tmp_path)
    (tmp_path / "quest").mkdir()
    shutil.copy(GODOT / "quest" / "settings.cfg", tmp_path / "quest")
    assert quest.prepare_simulated(tmp_path) == quest.OK
    before, after = (
        (folder / "project.godot").read_text(encoding="utf-8").splitlines() for folder in (GODOT, tmp_path)
    )
    added = [line for line in after if line and line not in before]
    assert "openxr/enabled=true" in added and not any("etc2" in line for line in added)
    assert [line for line in after if line in before and line] == [line for line in before if line]
    script = re.search(r'path="res://([^"]+)"', (tmp_path / "simulated.tscn").read_text(encoding="utf-8"))[1]
    assert (GODOT / script).is_file()
    assert not (GODOT / "simulated.tscn").exists()  # never committed: an export would carry it


def test_only_the_debug_build_compiles_the_simulated_run():
    project = (GODOT / "HvGame.csproj").read_text(encoding="utf-8")
    assert re.search(r"'\$\(Configuration\)' != 'Debug'\">\s*<Compile Remove=\"runtime_tests/\*\*\" />", project)


def test_workflow_runs_only_for_the_vr_part_without_secrets():
    flow = yaml.safe_load(FLOW)
    on = flow.pop(True, flow.get("on"))  # YAML 1.1 reads the key `on` as True
    assert set(on) == {"push", "pull_request", "workflow_dispatch"}
    assert on["push"]["paths"] == on["pull_request"]["paths"]
    assert "godot/src/Xr/**" in on["push"]["paths"] and "godot/**" not in on["push"]["paths"]
    assert flow["permissions"] == {"contents": "read"} and "secrets." not in FLOW
    desktop = yaml.safe_load((WORKFLOWS / "godot.yml").read_text(encoding="utf-8"))
    assert flow["env"]["GODOT_VERSION"] == desktop["env"]["GODOT_VERSION"]
    job = flow["jobs"]["godot-quest-simulated"]
    assert job["timeout-minutes"] <= 20
    known = "".join(
        file.read_text(encoding="utf-8") for file in WORKFLOWS.glob("godot*.yml") if "simulated" not in file.name
    )
    assert all(step["uses"] in known for step in job["steps"] if "uses" in step)  # the versions of the other workflows
    runs = "\n".join(step.get("run", "") for step in job["steps"])
    assert "prepare --simulated" in runs and "check-simulated" in runs and "XRT_COMPOSITOR_NULL=1" in runs

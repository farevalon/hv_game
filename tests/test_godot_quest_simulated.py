"""The simulated headset of the Quest app (T-425): ``godot_quest.py prepare --simulated`` and ``check-simulated``,
``.github/workflows/godot-quest-simulated.yml``. OpenXR, Monado and Godot run only in CI."""

import importlib.util
import re
import shutil
from pathlib import Path

import pytest
import yaml

from hv_game.cases.generator import select_run
from hv_game.cases.loader import POOL_PATH, load_pool

ROOT = Path(__file__).parents[1]
GODOT = ROOT / "godot"
WORKFLOWS = ROOT / ".github" / "workflows"
FLOW = (WORKFLOWS / "godot-quest-simulated.yml").read_text(encoding="utf-8")

_SPEC = importlib.util.spec_from_file_location("godot_quest", ROOT / "scripts" / "godot_quest.py")
quest = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(quest)

NAMES = [f"{number:02}-{view}" for number, view in enumerate(quest.VIEWS, 1)]
TOUCH = "/interaction_profiles/oculus/touch_controller"
PICTURE = (
    "[Sim] picture {}: 1440 x 1080, left 5000 colours, most common 12.5 %, "
    "right 4000 colours, most common 14.5 %, the eyes differ in 30.0 %"
)
FREE = "[Sim] free: message and prompt in {}"
STATUS = "[Sim] in view: status in 04-teleport, its edges up to 40 degrees beside and 19 above or below the gaze"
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
        STATUS,
        FREE.format("07-step-aimed"),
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
        ("[Sim] free", "07-step-aimed: no prompt that nothing covers"),
        ("[Sim] in view: status", "the status is not in view"),
        ("[Sim] passed", "did not come to its end"),
        ("[Shutdown]", "did not close cleanly"),
        ("[Sim] picture 04-teleport", "no picture 04-teleport"),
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
        "XR_ERROR_VALIDATION_FAILURE in xrEndFrame: (frameEndInfo->layers[0]->subImage) is bad",
        "XR_ERROR_VALIDATION_FAILURE: xrEndFrame(frameEndInfo->displayTime == 0) zero is not a valid XrTime",
        "OpenXR: failed to end frame [XR_ERROR_VALIDATION_FAILURE]. Repeats are only printed with --verbose.",
        "OpenXR: xrWaitFrame() was not successful [XR_ERROR_SESSION_LOST]. Repeats are only printed with --verbose.",
        "OpenXR: Couldn't locate views [XR_ERROR_POSE_INVALID]",
        "OpenXR: No swapchain could be acquired to render to!",
        "Unhandled exception. System.Exception",
        "[Sim] FAILED: OpenXR did not start: the game fell back to the desktop rig",
    ],
)
def test_errors_during_the_run_are_failures(line):
    assert any(line in problem for problem in quest.simulated_problems(f"{line}\n{LOG}", FILES))


@pytest.mark.parametrize("line", ["Fatal error. System.AccessViolationException", "Program crashed with signal 11"])
def test_a_crash_while_the_game_closes_is_a_failure(line):
    assert quest.simulated_problems(f"{LOG}\n{line}", FILES) == [f"crash in the log: {line}"]


def test_what_openxr_reports_while_it_closes_does_not_count():
    late = "XR_ERROR_SESSION_NOT_STOPPING in xrEndSession: Session is not stopping"
    assert quest.simulated_problems(f"{LOG}\n{late}", FILES) == []


def test_a_line_for_every_picture_while_the_game_closes_is_a_failure():
    line = "OpenXR: No viewport was marked with use_xr, there is no rendered output!\n"
    head, tail = LOG.split("[Shutdown]")
    assert quest.simulated_problems(f"{head}{line * 2}[Shutdown]{tail}", FILES) == []
    problems = quest.simulated_problems(f"{head}{line * 16}[Shutdown]{tail}", FILES)
    assert problems == ["the headset asked 16 times for a picture and got none"]


def test_empty_equal_and_missing_pictures_are_failures(tmp_path, capsys):
    first = PICTURE.format(NAMES[0])
    for old, new, eye in (
        ("5000 colours", "1 colours", "left eye"),
        ("12.5 %", "99.0 %", "left eye"),
        ("4000 colours, most common 14.5 %", "1 colours, most common 100.0 %", "right eye"),  # a black right eye
        ("30.0 %", "0.0 %", "both eyes"),
    ):
        problems = quest.simulated_problems(LOG.replace(first, first.replace(old, new)), FILES)
        assert len(problems) == 1 and NAMES[0] in problems[0] and eye in problems[0]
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


TOUR = "\n".join(
    [
        *LOG.splitlines()[:3],
        "[Sim] hand on C08 c08-prove proving_unit, 0.61 m away, with lv_tester",
        *(PICTURE.format(name) for name in ("C08-approach", "C08-lv_tester")),
        FREE.format("C08-approach"),
        "[Sim] passed",
        "[Shutdown] scene freed, 2 nodes and 21 resources left",
    ]
)
SEEN = {"C08-approach.png", "C08-lv_tester.png"}


def test_a_tour_needs_its_views_and_every_target_in_reach():
    views = ["C08-approach", "C08-"]
    assert quest.simulated_problems(TOUR, SEEN, views) == []
    without = TOUR.replace(PICTURE.format("C08-lv_tester"), "")
    assert quest.simulated_problems(without, SEEN, views) == ["no picture C08-..."]
    only = TOUR.replace("C08-lv_tester", "C08-summary")  # the summary is no view of the station
    assert quest.simulated_problems(only, {"C08-approach.png", "C08-summary.png"}, views) == ["no picture C08-..."]
    assert quest.simulated_problems(TOUR, SEEN, [*views, "scada"]) == ["no picture scada"]
    assert quest.simulated_problems(TOUR, {"C08-approach.png"}, views) == ["no picture C08-lv_tester"]
    missed = f"[Sim] out of reach: C08 c08-prove proving_unit\n{TOUR}"
    assert quest.simulated_problems(missed, SEEN, views) == ["out of reach: C08 c08-prove proving_unit"]
    for problem in (
        "covered: message and Tasks of the left hand in C08-lv_tester",
        "out of view: prompt in C08-lv_tester, its edges",
    ):
        assert quest.simulated_problems(f"[Sim] {problem}\n{TOUR}", SEEN, views) == [problem]
    alone = TOUR.replace("message and prompt", "message")
    assert quest.simulated_problems(alone, SEEN, views) == ["picture C08-approach: no prompt that nothing covers"]
    assert any("Start was not pressed" in problem for problem in quest.simulated_problems(TOUR, SEEN))


def test_the_tours_of_the_workflow_show_every_station_and_every_extreme_weather():
    pool = load_pool(POOL_PATH)
    parts = yaml.safe_load(FLOW)["jobs"]["godot-quest-simulated"]["strategy"]["matrix"]["include"]
    tours = [tour for part in parts for tour in part.get("tours", "").split()]
    seeds = [int(tour) for tour in tours if ":" not in tour]
    runs = [select_run(pool, seed, None) for seed in seeds]
    assert {case.id for cases, _ in runs for case in cases} == {case.id for case in pool.cases}
    assert len({emergency.id for _, emergency in runs}) == len(runs)
    stations = {case.station for cases, emergency in runs for case in (*cases, emergency)}
    assert len(stations) == 13
    weathers = {tour.split(":")[1] for tour in tours if ":" in tour}
    assert {"heavy_rain", "snow", "volcanic_ash", "thunderstorm"} == weathers
    assert quest.tour_views(9, "thunderstorm") == ["C03-approach", "C03-", "storm", "in-the-van"]
    hands = ["sleeves", "forearms", "forearms-leather"]
    assert quest.tour_views(4)[-8:] == ["E03-approach", "E03-", "C02-summary", *hands, "scada-aimed", "scada"]
    kept = [view for seed in seeds for view in quest.tour_views(seed) if view.endswith("-summary")]
    assert sorted(kept) == [f"{case}-summary" for case in quest.SUMMARIES]  # each in one part only
    code = (GODOT / "runtime_tests" / "simulated" / "SimulatedRun.Tour.cs").read_text(encoding="utf-8")
    assert re.findall(r'"(\w+)"', re.search(r"Summaries = \{(.*?)\}", code)[1]) == list(quest.SUMMARIES)
    assert f'Sleeved = "{quest.SLEEVED}"' in code and any("sleeves" in quest.tour_views(seed) for seed in seeds)


def test_a_missing_picture_fails_the_run():
    line = "[Assets] missing: textures/Gravel/Gravel_albedo.jpg"
    assert quest.simulated_problems(f"{line}\n{LOG}", FILES) == [
        "a file of the game is missing: textures/Gravel/Gravel_albedo.jpg"
    ]


def test_prepare_switches_openxr_on_and_adds_only_the_scene(tmp_path):
    shutil.copy(GODOT / "project.godot", tmp_path)
    (tmp_path / "quest").mkdir()
    shutil.copy(GODOT / "quest" / "settings.cfg", tmp_path / "quest")
    shutil.copy(GODOT / "quest" / "preset.cfg", tmp_path / "quest")
    shutil.copytree(GODOT / "textures", tmp_path / "textures")
    for folder in ("models", "props", "textures"):
        shutil.copytree(ROOT / "web" / "assets" / folder, tmp_path / "assets" / folder)
    assert quest.prepare_simulated(tmp_path) == quest.OK
    left = {f.relative_to(tmp_path).as_posix() for f in tmp_path.rglob("*") if f.suffix in quest.MODELS_AND_PICTURES}
    assert left == {f for f in quest.game_files() if not quest.is_left_out(f, quest.left_out())}  # as in the package
    assert len(quest.game_files()) - len(left) == 17
    before, after = (
        (folder / "project.godot").read_text(encoding="utf-8").splitlines() for folder in (GODOT, tmp_path)
    )
    added = [line for line in after if line and line not in before]
    assert "openxr/enabled=true" in added and not any("etc2" in line for line in added)
    version = next(line for line in before if line.startswith("config/version="))
    assert [line for line in after if line in before and line] == [line for line in before if line and line != version]
    assert sum(line.startswith(f'config/version="{quest.VERSION}+') for line in added) == 1  # as the app calls itself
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
    paths = on["push"]["paths"]
    assert "godot/**" not in paths
    for path in paths:
        assert any(ROOT.glob(path.removesuffix("/**"))), f"{path} does not exist"
    # every folder of the game that the VR part names, and what it is built with
    used = {"Xr"}
    for file in (GODOT / "src" / "Xr").rglob("*.cs"):
        used |= set(re.findall(r"^using HvGame\.(\w+);", file.read_text(encoding="utf-8"), re.M)) - {"Rules"}
    assert {f"godot/src/{folder}/**" for folder in used} <= set(paths)
    assert {"godot/src/Main.cs", "godot/project.godot", "godot/HvGame.csproj", "godot/global.json"} <= set(paths)
    assert flow["permissions"] == {"contents": "read"} and "secrets." not in FLOW
    desktop = yaml.safe_load((WORKFLOWS / "godot.yml").read_text(encoding="utf-8"))
    assert flow["env"]["GODOT_VERSION"] == desktop["env"]["GODOT_VERSION"]
    job = flow["jobs"]["godot-quest-simulated"]
    assert job["timeout-minutes"] <= 30  # room for a slow mirror
    play = next(step for step in job["steps"] if step.get("name") == "Play in the simulated headset")
    assert play["timeout-minutes"] <= 15  # a game that hangs ends early
    known = "".join(
        file.read_text(encoding="utf-8") for file in WORKFLOWS.glob("godot*.yml") if "simulated" not in file.name
    )
    assert all(step["uses"] in known for step in job["steps"] if "uses" in step)  # the versions of the other workflows
    runs = "\n".join(step.get("run", "") for step in job["steps"])
    assert "prepare --simulated" in runs and "check-simulated" in runs and "XRT_COMPOSITOR_NULL=1" in runs

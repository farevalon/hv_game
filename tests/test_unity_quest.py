"""The Meta Quest build of the Unity game (T-550): ``scripts/unity_quest.py`` and ``unity-quest.yml``. The build itself
runs only in CI."""

import hashlib
import importlib.util
import io
import json
import re
import subprocess
import zipfile
from pathlib import Path

import pytest
import yaml

ROOT = Path(__file__).parents[1]
UNITY = ROOT / "unity"
WORKFLOW = ROOT / ".github" / "workflows" / "unity-quest.yml"
EDITOR = UNITY / "Assets" / "Editor" / "Quest"

_SPEC = importlib.util.spec_from_file_location("unity_quest", ROOT / "scripts" / "unity_quest.py")
quest = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(quest)

MANIFEST = (UNITY / "Packages" / "manifest.json").read_text(encoding="utf-8")
QUALITY = (UNITY / "ProjectSettings" / "QualitySettings.asset").read_text(encoding="utf-8")
MANIFEST_OF_4_0_1 = "652bdbde4cee5aa23e519ea7fabe605e020c24b5f1408ac3885d29a8d8680399"
"""SHA-256 of ``git show v4.0.1:unity/Packages/manifest.json``."""


# --- the desktop game stays as released ---------------------------------------------------------------------------


def test_the_committed_project_has_the_packages_of_4_0_1():
    assert hashlib.sha256(MANIFEST.encode()).hexdigest() == MANIFEST_OF_4_0_1
    lock = (UNITY / "Packages" / "packages-lock.json").read_text(encoding="utf-8")
    assert "com.unity.xr." not in MANIFEST + lock
    assert not (UNITY / "Assets" / "XR").exists()


def test_the_editor_part_needs_the_package():
    asmdef = json.loads((EDITOR / "HvGame.Quest.Editor.asmdef").read_text(encoding="utf-8"))
    assert asmdef["defineConstraints"] == ["HVGAME_OPENXR"]
    (define,) = asmdef["versionDefines"]
    assert (define["name"], define["expression"]) == ("com.unity.xr.openxr", quest.PACKAGES["com.unity.xr.openxr"])
    only_there = (EDITOR, EDITOR.parent / "Mock")  # each needs its package, and compiles only with it
    others = [f for f in (UNITY / "Assets").rglob("*.cs") if not set(only_there) & set(f.parents)]
    assert not [f.name for f in others if re.search(r"^using .*XR\.(OpenXR|Management)", f.read_text("utf-8"), re.M)]


# --- prepare ------------------------------------------------------------------------------------------------------


def test_packages_are_added_and_nothing_else_changes():
    before = json.loads(MANIFEST)["dependencies"]
    after = json.loads(quest.add_packages(MANIFEST, quest.PACKAGES))["dependencies"]
    assert after == before | quest.PACKAGES
    with pytest.raises(quest.QuestError, match="already has"):
        quest.add_packages(MANIFEST, {"com.unity.inputsystem": "1"})


def test_android_gets_the_levels_of_the_desktop():
    after = quest.levels_for_android(QUALITY)
    web, *desktop = after.split("    name: ")[1:]
    assert web.startswith("Web\n") and "    - Android\n" in web
    assert len(desktop) == 3 and not [level for level in desktop if "- Android\n" in level]
    assert "    Android: 2\n" in after and desktop[1].startswith("Desktop medium\n")
    changed = set(after.splitlines()) ^ set(QUALITY.splitlines())
    assert changed == {"    - Android", "    Android: 2", "    Android: 0"}
    with pytest.raises(quest.QuestError):
        quest.levels_for_android(after)


def test_prepare_writes_both_files(tmp_path):
    for name, text in {"Packages/manifest.json": MANIFEST, "ProjectSettings/QualitySettings.asset": QUALITY}.items():
        (tmp_path / name).parent.mkdir()
        (tmp_path / name).write_text(text, encoding="utf-8")
    assert quest.prepare(tmp_path) == quest.OK
    assert "com.unity.xr.openxr" in (tmp_path / "Packages/manifest.json").read_text(encoding="utf-8")
    assert "Android: 2" in (tmp_path / "ProjectSettings/QualitySettings.asset").read_text(encoding="utf-8")


def test_the_mock_headset_is_only_for_pictures(tmp_path):
    (tmp_path / "Packages").mkdir()
    (tmp_path / "Packages/manifest.json").write_text(MANIFEST, encoding="utf-8")
    assert quest.prepare(tmp_path, mock=True) == quest.OK
    after = json.loads((tmp_path / "Packages/manifest.json").read_text(encoding="utf-8"))["dependencies"]
    assert after == json.loads(MANIFEST)["dependencies"] | quest.MOCK_PACKAGES
    assert not any("mock" in name for name in quest.PACKAGES)
    asmdef = json.loads((EDITOR.parent / "Mock" / "HvGame.Mock.Editor.asmdef").read_text(encoding="utf-8"))
    assert asmdef["defineConstraints"] == ["HVGAME_MOCK_HMD"] and asmdef["includePlatforms"] == ["Editor"]
    (define,) = asmdef["versionDefines"]
    assert (define["name"], define["expression"]) == ("com.unity.xr.mock-hmd", quest.MOCK_PACKAGES[define["name"]])


def test_the_packages_are_named_in_the_notices():
    notices = (ROOT / "THIRD_PARTY_NOTICES.md").read_text(encoding="utf-8")
    brought = ("com.unity.xr.core-utils", "com.unity.xr.legacyinputhelpers")
    for package in (*quest.PACKAGES, *quest.MOCK_PACKAGES, *brought):
        assert f"`{package}`" in notices, package


def test_both_sides_name_the_app_alike():
    code = (EDITOR / "QuestBuild.cs").read_text(encoding="utf-8")
    for name, value in {"PackageName": quest.PACKAGE, "Title": quest.LABEL, "Device": quest.DEVICES}.items():
        assert f'public const string {name} = "{value}";' in code
    assert f"AndroidApiLevel{quest.MIN_SDK};" in code and f"AndroidApiLevel{quest.TARGET_SDK};" in code
    godot = (ROOT / "scripts" / "godot_quest.py").read_text(encoding="utf-8")
    assert f'PACKAGE = "{quest.PACKAGE}"' not in godot  # both apps fit on one headset


# --- check-apk ----------------------------------------------------------------------------------------------------

DATA = {"cases.json": b'{"cases": []}', "scene.json": b"{}"}


def _good() -> dict[str, bytes]:
    files = {f"lib/{quest.ABI}/{lib}": b"x" for lib in quest.LIBRARIES}
    return files | {f"assets/{name}": content for name, content in DATA.items()}


def _bytes(files: dict[str, bytes]) -> bytes:
    data = io.BytesIO()
    with zipfile.ZipFile(data, "w") as archive:
        for name, content in files.items():
            archive.writestr(name, content)
    return data.getvalue()


def _apk(files: dict[str, bytes]) -> zipfile.ZipFile:
    return zipfile.ZipFile(io.BytesIO(_bytes(files)))


def test_contents():
    assert quest.check_contents(_apk(_good()), DATA) == []
    bad = _good() | {"lib/armeabi-v7a/libunity.so": b"x", "lib/arm64-v8a/libmock_api.so": b"x"}
    del bad["lib/arm64-v8a/libopenxr_loader.so"], bad["assets/scene.json"]
    bad["assets/cases.json"] = b"old"
    assert quest.check_contents(_apk(bad), DATA) == [
        "libraries for arm64-v8a, armeabi-v7a, not only arm64-v8a",
        "no lib/arm64-v8a/libopenxr_loader.so",
        "lib/arm64-v8a/libmock_api.so belongs to a mock headset",
        "assets/cases.json differs from this checkout's",
        "no assets/scene.json",
    ]


A = "http://schemas.android.com/apk/res/android"
GOOD_MANIFEST = f"""N: android={A} (line=2)
  E: manifest (line=2)
    A: {A}:versionName(0x0101021c)="{quest.VERSION}" (Raw: "{quest.VERSION}")
    A: package="{quest.PACKAGE}" (Raw: "{quest.PACKAGE}")
      E: uses-sdk (line=7)
        A: {A}:minSdkVersion(0x0101020c)=32
        A: {A}:targetSdkVersion(0x01010270)=34
      E: uses-permission (line=9)
        A: {A}:name(0x01010003)="{quest.OWN_PERMISSION}" (Raw: "{quest.OWN_PERMISSION}")
      E: uses-permission (line=10)
        A: {A}:name(0x01010003)="{quest.LOADER_PERMISSIONS[0]}" (Raw: "{quest.LOADER_PERMISSIONS[0]}")
      E: application (line=20)
          E: meta-data (line=22)
            A: {A}:name(0x01010003)="com.oculus.supportedDevices" (Raw: "com.oculus.supportedDevices")
            A: {A}:value(0x01010024)="quest3" (Raw: "quest3")
                E: category (line=33)
                  A: {A}:name(0x01010003)="{quest.IN_THE_HEADSET}" (Raw: "{quest.IN_THE_HEADSET}")
"""


def test_manifest():
    assert quest.check_manifest(GOOD_MANIFEST) == []
    bad = GOOD_MANIFEST.replace('"quest3"', '"quest2|quest3"').replace(quest.IN_THE_HEADSET, "x").replace("=34", "=36")
    bad += f'E: uses-permission (line=9)\n A: {A}:name(0x01010003)="android.permission.INTERNET" (Raw: "")\n'
    assert quest.check_manifest(bad) == [
        "supported devices quest2|quest3, not quest3",
        "targetSdkVersion 36, not 34",
        "no com.oculus.intent.category.VR: the app would open as a flat window",
        "asks for the permission android.permission.INTERNET",
    ]
    assert quest.check_manifest("")[0] == f"package missing, not {quest.PACKAGE}"


def test_the_version_and_the_commit_go_into_the_checkout(tmp_path):
    (tmp_path / "ProjectSettings").mkdir()
    settings = Path("ProjectSettings/ProjectSettings.asset")
    before = (UNITY / settings).read_text(encoding="utf-8")
    (tmp_path / settings).write_text(before, encoding="utf-8")
    assert quest.stamp(tmp_path) == quest.OK
    changed = set((tmp_path / settings).read_text(encoding="utf-8").splitlines()) - set(before.splitlines())
    assert re.fullmatch(rf"  bundleVersion: {re.escape(quest.VERSION)}\+[0-9a-f]{{7}}", changed.pop()) and not changed
    assert quest.check_manifest(GOOD_MANIFEST, "4.1.0") == [f"version {quest.VERSION}, not 4.1.0"]
    assert "bundleVersion" not in (EDITOR / "QuestBuild.cs").read_text(encoding="utf-8")  # no second copy


@pytest.mark.parametrize("name", ["unity-quest.yml", "unity-mock-hmd.yml"])
def test_the_version_is_written_after_the_cache_and_before_the_build(name):
    """The cache's key holds the project's settings: with the commit in them every build would store its own cache."""
    jobs = yaml.safe_load((WORKFLOW.parent / name).read_text(encoding="utf-8"))["jobs"].values()
    steps = next(job["steps"] for job in jobs if "unity_quest.py stamp" in str(job))
    cache, stamp, build = (
        next(i for i, step in enumerate(steps) if text in str(step))
        for text in ("unity/Library", "unity_quest.py stamp", "unity-builder")
    )
    assert cache < stamp < build


def test_exit_codes(tmp_path, monkeypatch):
    apk = tmp_path / "a.apk"
    apk.write_bytes(_bytes(_good()))
    for name, content in DATA.items():
        (tmp_path / name).write_bytes(content)
    label = [quest.LABEL]

    def aapt2(command, **options):
        text = GOOD_MANIFEST if command[2] == "xmltree" else f"package: name='x'\napplication-label:'{label[0]}'\n"
        return subprocess.CompletedProcess(command, 0, text)

    monkeypatch.setattr(quest.subprocess, "run", aapt2)
    assert quest.check_apk(apk, "aapt2", tmp_path) == quest.OK
    label[0] = "HV Safety Trainer"
    assert quest.check_apk(apk, "aapt2", tmp_path) == quest.FAILED
    label[0] = quest.LABEL
    monkeypatch.setattr(quest, "MAX_MB", 0.0)
    assert quest.check_apk(apk, "aapt2", tmp_path) == quest.TOO_BIG
    assert quest.main(["check-apk", "--aapt2", "none", str(tmp_path / "missing.apk")]) == quest.FAILED


# --- the workflow -------------------------------------------------------------------------------------------------


@pytest.fixture(scope="module")
def flow() -> dict:
    data = yaml.safe_load(WORKFLOW.read_text(encoding="utf-8"))
    data["on"] = data.pop(True, data.get("on"))  # YAML 1.1 reads the key `on` as True
    return data


def test_workflow_triggers_and_rights(flow):
    assert set(flow["on"]) == {"push", "pull_request", "workflow_dispatch"}  # never pull_request_target
    assert flow["permissions"] == {"contents": "read"}
    paths = flow["on"]["pull_request"]["paths"]
    assert "unity/**" not in paths  # only what the headset's app is made of
    for path in ("unity/Assets/Scripts/Xr/**", "unity/Assets/Editor/**", "unity/Packages/**", "scripts/unity_quest.py"):
        assert path in paths
    assert "unity/**" in flow["on"]["push"]["paths"]
    assert "head.repo.full_name == github.repository" in flow["jobs"]["unity-quest"]["if"]


def test_workflow_prepares_builds_and_checks(flow):
    steps = flow["jobs"]["unity-quest"]["steps"]
    texts = [step.get("run", "") + str(step.get("with", {}).get("buildMethod", "")) for step in steps]
    order = [
        next(i for i, text in enumerate(texts) if part in text)
        for part in ("hv-game export --unity", "unity_quest.py prepare", "HvGame.Editor.Quest.QuestBuild.Apk")
    ]
    assert order == sorted(order)
    checks = "\n".join(step.get("run", "") for step in flow["jobs"]["check-apk"]["steps"])
    assert "unity_quest.py check-apk" in checks and "apksigner" in checks
    version = re.search(r"m_EditorVersion:\s*(\S+)", (UNITY / "ProjectSettings/ProjectVersion.txt").read_text("utf-8"))
    assert flow["env"]["UNITY_IMAGE"] == f"unityci/editor:ubuntu-{version[1]}-android-4.0.0"
    pins = {
        step["uses"].split("@")[0]: step["uses"]
        for job in yaml.safe_load(WORKFLOW.with_name("unity-desktop.yml").read_text("utf-8"))["jobs"].values()
        for step in job["steps"]
        if "uses" in step
    }
    for job in flow["jobs"].values():
        assert all(step["uses"] == pins[step["uses"].split("@")[0]] for step in job["steps"] if "uses" in step)


def test_the_texts_for_the_tester_warn_and_name_this_app():
    texts = {file.name: file.read_text(encoding="utf-8") for file in (ROOT / "unity" / "quest").glob("*.txt")}
    assert sorted(texts) == ["1 READ FIRST.txt", "2 Install from Windows.txt", "3 Check sheet Quest 3.txt"]
    first, install, sheet = (texts[name] for name in sorted(texts))
    assert "FLASHING LIGHT HAS EVER MADE YOU UNWELL, DO NOT TRY THE APP" in first
    assert "HvGameVR-Unity.apk" in first and "adb install HvGameVR-Unity.apk" in install
    assert f"adb shell pm uninstall {quest.PACKAGE}\n" in install
    assert "HvGameVR.apk" not in install and "WHICH ONE DO YOU LIKE BETTER" in sheet
    boards = (ROOT / "unity/Assets/Scripts/Ui/Desktop/Models/HeadsetText.cs").read_text(encoding="utf-8")
    for name in ("Vibration", "NoHands"):  # quoted as the app shows them
        assert f'"{re.search(rf'string {name} = "([^"]+)"', boards)[1]}"' in first
    assert "edge of the picture can be blurred" in first and "panel at your left hand" in sheet
    assert "unity/quest/*.txt" in WORKFLOW.read_text(encoding="utf-8")

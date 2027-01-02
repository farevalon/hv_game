"""The Meta Quest build of the Godot game (T-304): ``scripts/godot_quest.py``, ``godot/quest/`` and
``.github/workflows/godot-quest.yml``. The build itself runs only in CI."""

import configparser
import hashlib
import importlib.util
import io
import re
import subprocess
import sys
import zipfile
from pathlib import Path

import pytest
import yaml

ROOT = Path(__file__).parents[1]
GODOT = ROOT / "godot"
WORKFLOWS = ROOT / ".github" / "workflows"

_SPEC = importlib.util.spec_from_file_location("godot_quest", ROOT / "scripts" / "godot_quest.py")
quest = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(quest)

PROJECT = (GODOT / "project.godot").read_text(encoding="utf-8")
PRESETS = (GODOT / "export_presets.cfg").read_text(encoding="utf-8")
SETTINGS = (GODOT / "quest" / "settings.cfg").read_text(encoding="utf-8")
PRESET = (GODOT / "quest" / "preset.cfg").read_text(encoding="utf-8")


def _zip(files: dict[str, bytes]) -> bytes:
    data = io.BytesIO()
    with zipfile.ZipFile(data, "w") as archive:
        for name, content in files.items():
            archive.writestr(name, content)
    return data.getvalue()


# --- the desktop project stays as released ------------------------------------------------------------------------


def test_the_committed_desktop_project_has_no_openxr_and_no_android_preset():
    assert "[xr]" not in PROJECT
    assert "openxr" not in PROJECT.lower()
    assert "Android" not in PRESETS


# --- prepare ------------------------------------------------------------------------------------------------------


def test_settings_are_merged_into_their_sections():
    merged = quest.merge_settings(PROJECT, SETTINGS)
    lines = merged.splitlines()
    assert lines.count("[rendering]") == lines.count("[xr]") == 1
    rendering = merged.split("[rendering]")[1].split("\n[")[0]
    assert "textures/vram_compression/import_etc2_astc=true" in rendering
    xr = merged.split("[xr]")[1]
    assert "openxr/enabled=true" in xr
    assert "shaders/enabled=true" in xr
    for setting in ("foveation_level=3", "foveation_dynamic=true", "extensions/meta/dynamic_resolution=true"):
        assert f"openxr/{setting}" in xr.splitlines()
    assert set(PROJECT.splitlines()) <= set(lines)  # nothing of the desktop's settings is lost


def test_a_setting_the_project_already_has_is_an_error():
    with pytest.raises(quest.QuestError, match="already sets a/b"):
        quest.merge_settings("[x]\n\na/b=1\n", "[x]\na/b=2\n")
    with pytest.raises(quest.QuestError, match="not a setting"):
        quest.merge_settings("[x]\n", "a/b=2\n")


def _presets(text: str) -> configparser.RawConfigParser:
    parser = configparser.RawConfigParser()
    parser.read_string(text)
    return parser


def test_the_preset_is_added_after_the_desktop_ones():
    added = quest.add_preset(PRESETS, PRESET)
    assert added.startswith(PRESETS.rstrip("\n"))
    presets = _presets(added)
    assert presets["preset.2"]["name"] == '"Meta Quest"'
    assert presets["preset.2"]["platform"] == '"Android"'
    assert presets["preset.2"]["include_filter"] == '"data/*.json"'
    options = dict(presets["preset.2.options"])
    assert [k for k, v in options.items() if k.startswith("architectures/") and v == "true"] == [
        "architectures/arm64-v8a"
    ]
    assert options["xr_features/xr_mode"] == "1"
    assert options["xr_features/enable_meta_plugin"] == "true"
    supported = [k for k, v in options.items() if k.startswith("meta_xr_features/") and v == "true"]
    assert supported == ["meta_xr_features/quest_3_support"]  # the plugin's own defaults are true: each must be written
    assert {f"meta_xr_features/quest_{n}_support" for n in ("1", "2", "3", "pro")} <= set(options)
    assert options["package/unique_name"] == f'"{quest.PACKAGE}"'
    with pytest.raises(quest.QuestError, match="already has"):
        quest.add_preset(added, PRESET)


def test_the_preset_holds_no_key_and_asks_for_no_permission():
    lines = [line for line in PRESET.splitlines() if not line.startswith(";")]
    assert not [line for line in lines if re.search(r"keystore|password|permissions/", line, re.I)]


def test_plugin_is_unpacked_only_with_the_pinned_checksum(tmp_path):
    archive = _zip({quest.PLUGIN_PREFIX + "plugin.gdextension": b"x", "asset/LICENSE": b"other"})
    with pytest.raises(quest.QuestError, match="SHA-256"):
        quest.install_plugin(archive, tmp_path)
    assert not (tmp_path / "addons").exists()
    assert quest.install_plugin(archive, tmp_path, hashlib.sha256(archive).hexdigest()) == 1
    assert (tmp_path / "addons" / "godotopenxrvendors" / "plugin.gdextension").read_bytes() == b"x"


def test_plugin_never_writes_outside_its_folder(tmp_path):
    archive = _zip({quest.PLUGIN_PREFIX + "../../evil": b"x"})
    with pytest.raises(quest.QuestError, match="outside"):
        quest.install_plugin(archive, tmp_path, hashlib.sha256(archive).hexdigest())
    assert not (tmp_path / "evil").exists()


def test_plugin_and_build_template_are_never_committed():
    ignored = (GODOT / ".gitignore").read_text(encoding="utf-8").splitlines()
    assert "/android/" in ignored
    assert "/addons/godotopenxrvendors/" in ignored
    assert re.fullmatch(r"[0-9a-f]{64}", quest.PLUGIN_SHA256)
    assert quest.PLUGIN_VERSION in (ROOT / "docs" / "assets.md").read_text(encoding="utf-8")


# --- check-apk ----------------------------------------------------------------------------------------------------


def _files() -> dict[str, bytes]:
    names = [f"lib/{quest.ABI}/{lib}" for lib in quest.LIBRARIES]
    names += [quest.ASSEMBLY_FOLDER + dll for dll in quest.ASSEMBLIES]
    built = {quest.ASSEMBLY_FOLDER + dll: bytes(least * 1000) for dll, least in quest.MIN_KB.items()}
    return dict.fromkeys(names, b"x") | built | {quest.POOL: b"{}"} | _pictures()


def _pictures() -> dict[str, bytes]:
    """The models and pictures of a good package, as Godot stores them."""
    files: dict[str, bytes] = {}
    for file in quest.game_files():
        if quest.is_left_out(file, quest.left_out()):
            continue
        kind, end = ("", "scn") if file.endswith(".glb") else (".etc2", "etc2.ctex")
        stored = f".godot/imported/{file.replace('/', '-')}.{end}"
        files |= {
            f"assets/{file}.import": f'[remap]\n\npath{kind}="res://{stored}"\n'.encode(),
            f"assets/{stored}": b"x",
        }
    return files


def _problems(files: dict[str, bytes]) -> list[str]:
    return quest.check_contents(zipfile.ZipFile(io.BytesIO(_zip(files))), b"{}")


def test_contents_of_a_good_package_pass():
    assert _problems(_files()) == []


def _pictures_wrong(files: dict[str, bytes]) -> list[str]:
    return quest.check_pictures(zipfile.ZipFile(io.BytesIO(_zip(files))), quest.game_files(), quest.left_out())


def test_the_package_holds_the_pictures_that_the_game_loads_and_no_others():
    good = _pictures()
    assert len(good) > 40 and _pictures_wrong(good) == []
    gravel, stripes = "textures/Gravel/Gravel_albedo.jpg", "assets/textures/HazardStripes/HazardStripes_albedo.jpg"
    lost = {name: data for name, data in good.items() if name != f"assets/{gravel}.import"}
    assert _pictures_wrong(lost) == [f"no {gravel}"]
    empty = {name: data for name, data in good.items() if not name.endswith("Gravel_albedo.jpg.etc2.ctex")}
    assert _pictures_wrong(empty) == [f"{gravel}: its imported file is not in the package"]
    dead = "assets/textures/Gravel/Gravel_rm.jpg"
    assert _pictures_wrong(good | {f"assets/{dead}.import": b""}) == [f"{dead} is never loaded, but in the package"]
    plain = {
        f"assets/{stripes}.import": b'path="res://.godot/imported/a.ctex"\n',
        "assets/.godot/imported/a.ctex": b"x",
    }
    assert _pictures_wrong(good | plain) == [f"{stripes} is not compressed for the headset"]


def test_the_filter_compares_as_godot_does():
    assert quest.is_left_out("assets/textures/Gravel/Gravel_rm.jpg", ["assets/textures/gravel/*"])
    assert quest.is_left_out("build/quest/a.apk", ["build/*"])
    assert not quest.is_left_out("textures/Gravel/Gravel_albedo.jpg", quest.left_out())  # the game's own set


def test_only_the_quest_build_compresses_the_stripes(tmp_path):
    with pytest.raises(quest.QuestError, match="godot_assets"):
        quest.compress_pictures(tmp_path)
    for picture, settings in quest.COMPRESSED.items():
        for file, source in ((picture, ROOT / "web" / picture), (settings, GODOT / settings)):
            (tmp_path / file).parent.mkdir(parents=True, exist_ok=True)
            (tmp_path / file).write_bytes(source.read_bytes())
    assert quest.compress_pictures(tmp_path) == 2
    for picture in quest.COMPRESSED:
        written = (tmp_path / f"{picture}.import").read_text(encoding="utf-8")
        assert "compress/mode=2" in written and "mipmaps/generate=true" in written
        assert f"compress/normal_map={1 if picture.endswith('_normal.jpg') else 2}" in written


def test_missing_rules_pool_and_other_architectures_are_reported():
    files = _files()
    del files[quest.ASSEMBLY_FOLDER + "HvGame.Rules.dll"], files[quest.POOL]
    files["lib/armeabi-v7a/libgodot_android.so"] = b"x"
    text = "\n".join(_problems(files))
    assert "HvGame.Rules.dll" in text
    assert "no assets/data/cases.json" in text
    assert "armeabi-v7a" in text


@pytest.mark.parametrize("dll", quest.MIN_KB)
def test_an_assembly_without_code_is_reported(dll):
    name = quest.ASSEMBLY_FOLDER + dll
    assert _problems(_files() | {name: b"x"}) == [f"{name} has only 1 bytes"]


def test_an_old_pool_is_reported():
    assert _problems(_files() | {quest.POOL: b"old"}) == [f"{quest.POOL} differs from the exported pool"]


ANDROID = "http://schemas.android.com/apk/res/android"
MANIFEST = f"""N: android={ANDROID} (line=2)
  E: manifest (line=2)
    A: {ANDROID}:versionCode(0x0101021b)=1
    A: {ANDROID}:versionName(0x0101021c)="{quest.VERSION}" (Raw: "{quest.VERSION}")
    A: package="hvgame.safetytrainer.vr" (Raw: "hvgame.safetytrainer.vr")
      E: application (line=20)
          E: meta-data (line=30)
            A: {ANDROID}:name(0x01010003)="com.oculus.supportedDevices" (Raw: "com.oculus.supportedDevices")
            A: {ANDROID}:value(0x01010024)="quest3|quest3s" (Raw: "quest3|quest3s")
          E: category (line=60)
            A: {ANDROID}:name(0x01010003)="{quest.IMMERSIVE}" (Raw: "{quest.IMMERSIVE}")
"""


def test_the_version_and_the_commit_go_into_the_project_and_from_there_into_the_package():
    (line,) = set(quest.stamp(PROJECT).splitlines()) - set(PROJECT.splitlines())
    assert re.fullmatch(rf'config/version="{re.escape(quest.VERSION)}\+[0-9a-f]{{7}}"', line)
    with pytest.raises(ValueError):
        quest.stamp("")
    assert 'version/name=""' in (GODOT / "quest" / "preset.cfg").read_text(
        encoding="utf-8"
    )  # Godot takes the project's


def test_manifest_for_the_quest_3_passes():
    assert quest.check_manifest(MANIFEST) == []


def test_manifest_problems_are_reported():
    text = "\n".join(quest.check_manifest(MANIFEST.replace("quest3|", "quest2|quest3|").replace(quest.IMMERSIVE, "x")))
    assert "supported devices quest2|quest3" in text
    assert "flat window" in text
    assert quest.check_manifest(MANIFEST, "3.1.0") == [f"version {quest.VERSION}, not 3.1.0"]
    assert len(quest.check_manifest("")) == 4


def test_check_apk_exit_codes(tmp_path, monkeypatch, capsys):
    apk, pool = tmp_path / "a.apk", tmp_path / "cases.json"
    apk.write_bytes(_zip(_files()))
    pool.write_bytes(b"{}")
    run = subprocess.run

    def aapt2(command, **options):  # Python prints the manifest: Windows starts no shell script as a program
        assert command == ["aapt2", "dump", "xmltree", "--file", "AndroidManifest.xml", str(apk)]
        return run([sys.executable, "-c", f"print({MANIFEST!r}, end='')"], **options)

    monkeypatch.setattr(quest.subprocess, "run", aapt2)
    monkeypatch.setattr(quest, "stamped", lambda version, root: version)  # no git here
    assert quest.check_apk(apk, "aapt2", pool) == quest.OK
    assert "passed" in capsys.readouterr().out
    monkeypatch.setattr(quest, "MAX_MB", 0.0)
    assert quest.check_apk(apk, "aapt2", pool) == quest.TOO_BIG
    pool.write_bytes(b"new")
    assert quest.check_apk(apk, "aapt2", pool) == quest.FAILED
    assert quest.main(["check-apk", "--aapt2", "none", str(tmp_path / "missing.apk")]) == quest.FAILED


# --- the workflow -------------------------------------------------------------------------------------------------


@pytest.fixture(scope="module")
def flow() -> dict:
    data = yaml.safe_load((WORKFLOWS / "godot-quest.yml").read_text(encoding="utf-8"))
    data["on"] = data.pop(True, data.get("on"))  # YAML 1.1 reads the key `on` as True
    return data


def test_workflow_triggers_rights_and_version(flow):
    on = flow["on"]
    assert set(on) == {"push", "pull_request", "workflow_dispatch"}
    assert on["push"]["branches"] == ["main"]
    assert on["push"]["paths"] == on["pull_request"]["paths"]
    assert {"godot/**", "rules/**", "cases/**", "scripts/godot_quest.py"} <= set(on["push"]["paths"])
    assert flow["permissions"] == {"contents": "read"}
    desktop = yaml.safe_load((WORKFLOWS / "godot.yml").read_text(encoding="utf-8"))
    assert flow["env"]["GODOT_VERSION"] == desktop["env"]["GODOT_VERSION"]
    assert "secrets." not in (WORKFLOWS / "godot-quest.yml").read_text(encoding="utf-8")


def test_workflow_prepares_exports_checks_and_keeps_the_apk_a_week(flow):
    assert list(flow["jobs"]) == ["godot-quest"]
    steps = flow["jobs"]["godot-quest"]["steps"]
    runs = "\n".join(step.get("run", "") for step in steps)
    order = [
        "hv-game export --godot",
        "godot_assets.py",
        "godot_quest.py prepare",
        "keytool",
        "--import",
        f'--export-debug "{quest.PRESET_NAME}"',
        "godot_quest.py check-apk",
        "apksigner",
    ]
    places = [runs.index(text) for text in order]
    assert places == sorted(places)
    for step in steps:
        if "uses" in step:
            assert re.search(r"@v\d", step["uses"]), step["uses"]
    upload = steps[-1]["with"]
    assert (upload["name"], upload["retention-days"]) == ("godot-quest-apk", 7)
    apk, texts = upload["path"].split()
    assert texts == "godot/build/quest/*.txt" and "cp godot/quest/*.txt godot/build/quest/" in runs
    assert apk.endswith(quest.sections(PRESET)["preset"][9].split('"')[1].rsplit("/", 1)[1])

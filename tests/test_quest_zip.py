"""The zip file for the person who tries a Quest app: what goes in, and what is refused (T-569)."""

import hashlib
import re
import struct
import sys
import zipfile
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
import quest_zip  # noqa: E402

sys.path.remove(str(ROOT / "scripts"))

COMMIT = "1a2b3c4"
both = pytest.mark.parametrize("name", ["godot", "unity"])


def manifest(package: str, version: str, utf8: bool) -> bytes:
    """A compiled manifest with the one element ``manifest``, as aapt2 writes it."""
    texts = ["versionCode", "versionName", "package", "manifest", package, version]
    pool, offsets = b"", []
    for text in texts:
        offsets.append(len(pool))
        raw = text.encode() if utf8 else text.encode("utf-16-le")
        pool += bytes([len(text), len(raw)]) + raw + b"\0" if utf8 else struct.pack("<H", len(text)) + raw + b"\0\0"
    pool += b"\0" * (-len(pool) % 4)
    start = 28 + 4 * len(texts)
    strings = struct.pack("<HHI5I", 1, 28, start + len(pool), len(texts), 0, 0x100 if utf8 else 0, start, 0)
    strings += struct.pack(f"<{len(texts)}I", *offsets) + pool
    none = 0xFFFFFFFF
    fields = b"".join(
        struct.pack("<3IHBBI", none, key, value, 8, 0, 3, value) for key, value in ((0, none), (1, 5), (2, 4))
    )
    element = struct.pack("<HHI2I2I6H", 0x102, 16, 36 + len(fields), 1, none, none, 3, 20, 20, 3, 0, 0, 0) + fields
    resources = struct.pack("<HHI", 0x180, 8, 12) + struct.pack("<I", 0x0101021B)
    body = strings + resources + element
    return struct.pack("<HHI", 3, 8, 8 + len(body)) + body


@pytest.fixture
def git(monkeypatch):
    """The checkout stands on COMMIT; the value "status" is what git calls changed."""
    answers = {"status": "", "show": "2027-01-02"}
    monkeypatch.setattr(quest_zip, "stamped", lambda version, root: f"{version}+{COMMIT}")
    monkeypatch.setattr(quest_zip, "_git", lambda root, command, *rest: answers[command])
    return answers


def build(folder: Path, app: quest_zip.App, utf8: bool = True, **other: str) -> Path:
    told = {"package": app.package, "version": f"{app.version}+{COMMIT}"} | other
    file = folder / app.apk
    with zipfile.ZipFile(file, "w") as apk:
        apk.writestr("AndroidManifest.xml", manifest(told["package"], told["version"], utf8))
    return file


@both
@pytest.mark.parametrize("utf8", [True, False])
def test_the_zip_file_holds_the_app_the_texts_and_the_licences(name, utf8, tmp_path, git):
    app = quest_zip.APPS[name]
    apk = build(tmp_path, app, utf8)
    target = quest_zip.pack(app, apk, tmp_path / "out")
    number = app.version.split("-test")[1]
    assert target.name.endswith(f"-Quest3-test{number}.zip")
    checksum = hashlib.sha256(apk.read_bytes()).hexdigest()
    with zipfile.ZipFile(target) as packed:
        names = [entry.removeprefix(f"{target.stem}/") for entry in packed.namelist()]
        assert names[:4] == [*quest_zip.TEXTS, app.apk]
        assert packed.read(f"{target.stem}/{app.apk}") == apk.read_bytes()
        first = packed.read(f"{target.stem}/1 READ FIRST.txt").decode()
        ours = [packed.read(f"{target.stem}/{text}") for text in (*quest_zip.TEXTS, "licences/README.txt")]
        for file in app.licences[1:]:
            assert packed.read(f"{target.stem}/licences/{Path(file).name}") == (ROOT / file).read_bytes()
        licences = {entry for entry in names[4:]}
    assert f"4 emergencies; built from commit {COMMIT} of 2027-01-02)" in first and checksum in first
    assert {
        "licences/README.txt",
        "licences/newtonsoft-json-LICENSE.txt",
        "licences/openxr-loader-LICENSE.txt",
    } <= licences
    for text in (*ours, (tmp_path / "out" / "README.txt").read_bytes()):
        assert (
            text.count(b"\r\n") == text.count(b"\n") == text.count(b"\r") > 5
        )  # Windows' line ends, as in test build 4
    beside = (tmp_path / "out" / "README.txt").read_text(encoding="utf-8")
    assert checksum in beside and quest_zip.WARNING in beside and quest_zip.WARNING in first and COMMIT in beside
    assert (quest_zip.UNTRIED in beside) == (quest_zip.UNTRIED in first)
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    assert (tmp_path / "out" / "SHA-256.txt").read_text(encoding="utf-8").split() == [digest, target.name]


@both
def test_a_package_that_does_not_fit_is_refused(name, tmp_path, git, capsys):
    app, other = quest_zip.APPS[name], quest_zip.APPS["unity" if name == "godot" else "godot"]
    version, number = app.version.split("-test")
    for wrong in (
        {"package": other.package},
        {"version": f"{version}-test{int(number) + 1}+{COMMIT}"},
        {"version": f"{app.version}+7654321"},
        {"version": app.version},
    ):
        apk = build(tmp_path, app, **wrong)
        assert quest_zip.main([name, str(apk), str(tmp_path / "out")]) == 1
        assert f"{next(iter(wrong.values()))}, not " in capsys.readouterr().err
    apk.write_bytes(b"no package")
    assert quest_zip.main([name, str(apk), str(tmp_path / "out")]) == 1
    assert not (tmp_path / "out").exists()


@both
def test_changed_texts_are_refused(name, tmp_path, git):
    app = quest_zip.APPS[name]
    apk = build(tmp_path, app)
    git["status"] = ' M "1 READ FIRST.txt"'
    with pytest.raises(quest_zip.RefusedError, match="not those of the commit"):
        quest_zip.pack(app, apk, tmp_path / "out")
    assert not (tmp_path / "out").exists()


@both
@pytest.mark.parametrize("taken", ["zip", "README.txt", "SHA-256.txt"])
def test_a_folder_that_holds_one_of_the_files_stays_as_it_is(name, taken, tmp_path, git):
    """The folder of the other app, of the same number, or a frozen one in builds/."""
    app, out = quest_zip.APPS[name], tmp_path / "out"
    apk = build(tmp_path, app)
    target = quest_zip.pack(app, apk, tmp_path / "first")
    out.mkdir()
    old = out / (target.name if taken == "zip" else taken)
    old.write_bytes(b"frozen")
    with pytest.raises(quest_zip.RefusedError, match="already there"):
        quest_zip.pack(app, apk, out)
    assert [file.name for file in out.iterdir()] == [old.name] and old.read_bytes() == b"frozen"


def test_both_apps_never_share_a_folder(tmp_path, git):
    godot, unity = quest_zip.APPS["godot"], quest_zip.APPS["unity"]
    quest_zip.pack(godot, build(tmp_path, godot), tmp_path / "out")
    before = {file.name: file.read_bytes() for file in (tmp_path / "out").iterdir()}
    with pytest.raises(quest_zip.RefusedError, match="already there"):
        quest_zip.pack(unity, build(tmp_path, unity), tmp_path / "out")
    assert {file.name: file.read_bytes() for file in (tmp_path / "out").iterdir()} == before


def test_texts_of_another_test_build_are_refused(tmp_path):
    app = quest_zip.APPS["godot"]
    for name in quest_zip.TEXTS:
        text = (ROOT / app.texts / name).read_text(encoding="utf-8")
        (tmp_path / name).write_text(re.sub(r"TEST BUILD \d+", "TEST BUILD 999", text), encoding="utf-8")
    with pytest.raises(quest_zip.RefusedError, match="does not say TEST BUILD"):
        quest_zip.texts(app, tmp_path, COMMIT, "2027-01-02", "0" * 64)


@both
def test_every_licence_in_the_list_is_there_and_explained(name):
    app = quest_zip.APPS[name]
    explained = (ROOT / app.licences[0]).read_text(encoding="utf-8")
    assert app.apk in explained
    for file in app.licences[1:]:
        assert (ROOT / file).is_file(), file
        assert Path(file).name in explained, file


@both
def test_the_sheets_warn_first_and_tell_the_two_apps_apart(name):
    app, other = quest_zip.APPS[name], quest_zip.APPS["unity" if name == "godot" else "godot"]
    first, install, sheet = ((ROOT / app.texts / file).read_text(encoding="utf-8") for file in quest_zip.TEXTS)
    titles = re.findall(r"(?m)^[A-Z][A-Z ,:]+$", first)
    assert titles[0] == "BEFORE ANYTHING ELSE: FLASHING LIGHT"
    assert quest_zip.WARNING in first and 'Leave "Reduce flashing" on.' in first
    assert "Both apps can be in the headset at the same time." in first
    assert f'This one is called "{app.label}", the other one "{other.label}".' in first
    here, there = (each.version.split("-")[0] for each in (app, other))
    assert f"is {here} in this one and {there} in the other" in first
    assert f"adb install {app.apk}\n" in install and f"adb shell pm uninstall {app.package}\n" in install
    assert f'Unknown Sources, "{app.label}".' in install
    assert install.splitlines()[2].startswith("FIRST UNPACK THE ZIP FILE: right-click it, Extract All.")
    assert "That app stays where it is: remove nothing of it." in install
    assert "If you feel unwell, stop at once." in sheet


def test_godots_label_is_the_one_in_the_export_preset():
    preset = (ROOT / "godot" / "quest" / "preset.cfg").read_text(encoding="utf-8")
    assert f'package/name="{quest_zip.APPS["godot"].label}"' in preset

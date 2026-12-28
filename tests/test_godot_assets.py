"""scripts/godot_assets.py: v1's CC0 assets copied into the Godot project (gitignored), with a --check."""

import importlib.util
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
_SPEC = importlib.util.spec_from_file_location("godot_assets", ROOT / "scripts" / "godot_assets.py")
godot_assets = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(godot_assets)


@pytest.fixture
def web(tmp_path):
    source = tmp_path / "web" / "assets"
    for name, data in {
        "models/Worker.glb": b"worker",
        "props/Toolbox.glb": b"box",
        "textures/Gravel/albedo.jpg": b"gravel",
        "trailer/trailer.mp4": b"not game data",
    }.items():
        (source / name).parent.mkdir(parents=True, exist_ok=True)
        (source / name).write_bytes(data)
    return source


def test_the_real_asset_folders_exist_and_the_trailer_is_left_out():
    files = godot_assets.source_files()
    assert "models/Worker.glb" in files
    assert any(name.startswith("textures/") for name in files)
    assert not any(name.startswith("trailer/") for name in files)


def test_copy_replaces_the_target_and_check_passes(web, tmp_path):
    target = tmp_path / "godot" / "assets"
    (target / "old").mkdir(parents=True)
    (target / "old" / "gone.png").write_bytes(b"x")
    assert godot_assets.copy_assets(web, target) == 3
    assert (target / "textures" / "Gravel" / "albedo.jpg").read_bytes() == b"gravel"
    assert not (target / "old").exists() and not (target / "trailer").exists()
    assert godot_assets.differences(web, target) == []
    (target / "models" / "Worker.glb.import").write_text("[remap]")  # Godot's import file is no difference
    assert godot_assets.differences(web, target) == []


def test_check_reports_missing_extra_and_changed_files(web, tmp_path):
    target = tmp_path / "assets"
    assert godot_assets.differences(web, target) == [
        "missing: models/Worker.glb",
        "missing: props/Toolbox.glb",
        "missing: textures/Gravel/albedo.jpg",
    ]
    godot_assets.copy_assets(web, target)
    (target / "props" / "Toolbox.glb").write_bytes(b"edited")
    (target / "props" / "Extra.glb").write_bytes(b"x")
    (target / "models" / "Worker.glb").unlink()
    assert godot_assets.differences(web, target) == [
        "missing: models/Worker.glb",
        "extra: props/Extra.glb",
        "changed: props/Toolbox.glb",
    ]


def test_copy_without_assets_fails(tmp_path):
    with pytest.raises(FileNotFoundError):
        godot_assets.copy_assets(tmp_path / "none", tmp_path / "target")


def test_main_copies_then_checks(web, tmp_path, monkeypatch, capsys):
    target = tmp_path / "godot" / "assets"
    monkeypatch.setattr(godot_assets, "SOURCE", web)
    monkeypatch.setattr(godot_assets, "TARGET", target)
    monkeypatch.setattr(godot_assets.copy_assets, "__defaults__", (web, target))
    monkeypatch.setattr(godot_assets.differences, "__defaults__", (web, target))
    assert godot_assets.main(["--check"]) == 1
    assert "out of date" in capsys.readouterr().err
    assert godot_assets.main([]) == 0
    assert "copied 3 files" in capsys.readouterr().out
    assert godot_assets.main(["--check"]) == 0


def test_main_reports_missing_assets(tmp_path, monkeypatch, capsys):
    monkeypatch.setattr(godot_assets.copy_assets, "__defaults__", (tmp_path / "none", tmp_path / "target"))
    assert godot_assets.main([]) == 1
    assert "no assets" in capsys.readouterr().err


def test_generated_folders_are_gitignored():
    lines = (ROOT / "godot" / ".gitignore").read_text(encoding="utf-8").splitlines()
    assert "/data/" in lines and "/assets/" in lines  # anchored: a src/Data/ folder must stay tracked

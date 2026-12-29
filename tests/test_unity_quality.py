"""The desktop's quality levels (T-421): the URP assets hold what SceneQuality.cs says; the browser keeps its own."""

import re
from pathlib import Path

import pytest

UNITY = Path(__file__).resolve().parent.parent / "unity"
SETTINGS = UNITY / "Assets" / "Settings"
LEVELS = {"Desktop low": "Low", "Desktop medium": "Medium", "Desktop high": "High"}


def table() -> dict[str, dict[str, str]]:
    source = (UNITY / "Assets/Scripts/Scene/SceneQuality.cs").read_text(encoding="utf-8")
    rows = re.findall(r'= new SceneQuality\("([^"]+)", (.+?)\),\n', source, re.S)
    return {name: dict(re.findall(r"(\w+): ([\w.]+)", values)) for name, values in rows}


def value(text: str, key: str) -> str:
    found = re.findall(rf"^\s*{key}: (.*)$", text, re.M)
    assert len(found) == 1, key
    return found[0]


def guid(path: Path) -> str:
    return value(path.with_name(path.name + ".meta").read_text(encoding="utf-8"), "guid")


def quality_levels() -> dict[str, str]:
    text = (UNITY / "ProjectSettings/QualitySettings.asset").read_text(encoding="utf-8")
    parts = text.split("  - serializedVersion: 5\n    name: ")[1:]
    return {part.partition("\n")[0]: part.partition("m_TextureMipmapLimitGroupNames")[0] for part in parts}


def test_the_levels_exist():
    assert list(table()) == list(LEVELS)
    assert list(quality_levels()) == ["Web", *LEVELS]


@pytest.mark.parametrize("name", LEVELS)
def test_the_assets_hold_the_table(name):
    row = table()[name]
    asset_file = SETTINGS / f"URP-Desktop-{LEVELS[name]}.asset"
    asset = asset_file.read_text(encoding="utf-8")
    assert guid(asset_file) in value(quality_levels()[name], "customRenderPipeline")
    for key, column in {
        "m_MSAA": "msaa",
        "m_MainLightShadowmapResolution": "shadowMap",
        "m_SoftShadowQuality": "softShadows",
        "m_ShadowCascadeCount": "shadowSplits",
        "m_ShadowDistance": "shadowDistanceM",
    }.items():
        assert float(value(asset, key)) == float(row[column]), key
    occlusion = "_Occlusion" if row["ambientOcclusion"] == "true" else ""
    renderer = SETTINGS / f"URP-Desktop_Renderer{occlusion}.asset"
    assert guid(renderer) in asset
    assert ("m_Name: ScreenSpaceAmbientOcclusion" in renderer.read_text(encoding="utf-8")) == bool(occlusion)


def test_each_program_has_only_its_own_levels():
    levels = quality_levels()
    assert "- Standalone" in levels["Web"] and "- WebGL" not in levels["Web"]
    assert guid(SETTINGS / "URP-Web.asset") in levels["Web"]
    for name in LEVELS:
        assert "- WebGL" in levels[name] and "- Standalone" not in levels[name]
        assert value(levels[name], "vSyncCount") == "1"
    text = (UNITY / "ProjectSettings/QualitySettings.asset").read_text(encoding="utf-8")
    assert (value(text, "WebGL"), value(text, "Standalone")) == ("0", "2"), "the browser's level, and medium"

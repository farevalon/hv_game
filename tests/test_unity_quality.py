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


def inverse(m: list[float]) -> list[float]:
    def minor(row: int, column: int) -> float:
        def at(i: int, j: int) -> float:
            return m[(row + i) % 3 * 3 + (column + j) % 3]

        return at(1, 1) * at(2, 2) - at(1, 2) * at(2, 1)

    whole = sum(m[i] * minor(0, i) for i in range(3))
    return [minor(i % 3, i // 3) / whole for i in range(9)]


def numbers(text: str) -> list[float]:
    return [float(n) for n in text.split(",")]


def test_the_desktop_maps_tones_as_the_code_says():
    """T-475: SceneCurve gives the renderer ToneMap's curve; the volume adds nothing, the shaders have its inverse."""
    volume_file = SETTINGS / "DesktopVolume.asset"
    volume = volume_file.read_text(encoding="utf-8")
    assert "mode:\n    m_OverrideState: 1\n    m_Value: 0\n" in volume, "no curve of the renderer's own"
    assert re.search(r"postExposure:\n    m_OverrideState: 1\n    m_Value: 0\n", volume)
    code = (UNITY / "Assets/Scripts/SceneData/ToneMap.cs").read_text(encoding="utf-8")
    shader = (UNITY / "Assets/Shaders/ToneMap.hlsl").read_text(encoding="utf-8")
    scale = re.search(r"double Scale = ([\d.]+);", code).group(1)
    assert re.search(r"HvScale = ([\d.]+);", shader).group(1) == scale
    ours = re.search(r"const double (A = .+?);", code).group(1)
    assert re.search(r"const float (HvA = .+?);", shader).group(1).replace("Hv", "") == ours
    for name in ("Into", "Back"):
        matrix = numbers(re.search(rf"double\[\] {name} = {{ (.+?) }};", code).group(1))
        twin = numbers(re.search(rf"HvFrom{name} = float3x3\((.+?)\);", shader).group(1))
        assert twin == pytest.approx(inverse(matrix), abs=1e-6), name
    assert "lerp(behind, over, opacity)" in shader, "the twin of ToneMap.Opacity"
    side = re.search(r"int TableSide = (\d+);", code).group(1)
    for name in LEVELS.values():
        asset = (SETTINGS / f"URP-Desktop-{name}.asset").read_text(encoding="utf-8")
        assert guid(volume_file) in value(asset, "m_VolumeProfile")
        # What SceneCurve's picture needs: its size, and that it comes after the light was limited to 0-1.
        assert value(asset, "m_ColorGradingLutSize") == side
        assert value(asset, "m_ColorGradingMode") == "1"
        assert value(asset, "m_UseFastSRGBLinearConversion") == "0"
    assert guid(volume_file) not in (SETTINGS / "URP-Web.asset").read_text(encoding="utf-8")

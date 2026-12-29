"""The Godot game's light, sky, textures and signs, checked without Godot (T-361, T-348, T-376).

Signs and the chain-link fence follow scene.js; light and sky are version 3's own. The C# `SceneLightTests` check the
light in the renderer's units.
"""

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCENE_JS = (ROOT / "web" / "js" / "scene.js").read_text(encoding="utf-8")
GODOT = ROOT / "godot"
LIGHT = (GODOT / "src" / "World" / "SceneLight.cs").read_text(encoding="utf-8")


def _js(pattern: str) -> tuple[str, ...]:
    match = re.search(pattern, SCENE_JS)
    assert match, f"scene.js no longer has {pattern}"
    return match.groups()


def test_version_3_has_its_own_light_and_sky() -> None:
    """Different from scene.js on purpose (maintainer request 2026-12-28, T-376, docs/versions.md)."""
    sun = _js(r"sun\.position\.set\((\d+), (\d+), (\d+)\)")
    _, _, fog_end = _js(r"new THREE\.Fog\(0x(\w{6}), (\d+), (\d+)\)")
    ours = re.search(r"SunPosition = \((\d+), (\d+), (\d+)\);", LIGHT)
    assert ours
    # Lower and more to the side, but from the same quarter of the sky as in scene.js.
    assert float(ours[1]) > 0 and float(ours[3]) > 0 and ours.groups() != sun
    end = re.search(r"FogEnd = (\d+);", LIGHT)
    assert end and int(end[1]) > int(fog_end), "version 3 sees further than version 1"
    dimensions = (GODOT / "src" / "World" / "SiteDimensions.cs").read_text(encoding="utf-8")
    side = re.search(r"SurroundingsM = (\d+)", dimensions)
    assert side and int(side[1]) / 2 - 10 > int(end[1]), "the ground ends in full haze from anywhere in the section"
    versions = (ROOT / "docs" / "versions.md").read_text(encoding="utf-8")
    assert "maintainer request, 2026-12-28" in versions


def test_textures_are_imported_with_mipmaps() -> None:
    # Without them the gravel and the walkway turn into speckle a few metres away (CI imports without the editor).
    project = (GODOT / "project.godot").read_text(encoding="utf-8")
    assert re.search(r'^\[importer_defaults\]$.*?^texture=\{\n"mipmaps/generate": true\n\}$', project, re.M | re.S)


def test_the_chain_link_follows_scene_js() -> None:
    surface = (GODOT / "src" / "World" / "Surface.cs").read_text(encoding="utf-8")
    materials = (GODOT / "src" / "World" / "Materials.cs").read_text(encoding="utf-8")
    (colour,) = _js(r"CHAIN_LINK_COLOR = 0x(\w{6})")
    (boost,) = _js(r"CHAIN_LINK_MIP_BOOST = ([\d.]+)")
    assert f"ChainLinkColour = 0x{colour};" in surface
    assert f"ChainLinkMipBoost = {boost};" in surface
    assert "AlphaScissor" not in materials, "an alpha test leaves speckle (no mipmaps) or nothing (mipmaps)"


def test_signs_follow_scene_js() -> None:
    art = (GODOT / "src" / "World" / "SignArt.cs").read_text(encoding="utf-8")
    board, info = _js(r'g\.fillStyle = kind === "hv" \? "#(\w{6})" : "#(\w{6})"')
    text, info_text = _js(r'g\.fillStyle = kind === "hv" \? "#(\w{3})" : "#(\w{3})"')
    (triangle,) = _js(r'g\.closePath\(\);\s+g\.fillStyle = "#(\w{6})"')
    top, size = _js(r"const cx = 128, top = (\d+), size = (\d+);")
    (stroke,) = _js(r"g\.lineWidth = (\d+);")
    (font,) = _js(r'g\.font = "bold (\d+)px')
    assert f"WarningBoard = 0x{board};" in art
    assert f"InfoBoard = 0x{info};" in art
    assert f"WarningText = 0x{text * 2};" in art
    assert f"InfoText = 0x{info_text * 2};" in art
    assert f"uint Triangle = 0x{triangle};" in art
    assert f"Top = {top}, Size = {size}, Stroke = {stroke};" in art
    assert f"FontPx = {font}," in art
    body = SCENE_JS[SCENE_JS.index("// lightning flash") :]
    flash = re.findall(r"\(cx ([+-] \d+), top \+ (\d+)\)", body[: body.index("closePath")])
    assert len(flash) == 6
    for x, y in flash:
        assert f"(CentreX {x}, Top + {y})" in art


def test_the_world_uses_the_converted_light() -> None:
    world = (GODOT / "src" / "Run" / "WorldRoot.cs").read_text(encoding="utf-8")
    # Per weather (T-434); C# tests check that a normal day keeps SceneLight's values.
    assert "LightEnergy = (float)(look.SunStrength * day * (_sun.ShadowEnabled ? SceneLight.SunShare : 1))" in world
    assert "TonemapExposure = (float)SceneLight.Exposure" in world
    assert "AdjustmentEnabled = true" in world, "else each light is tone-mapped before the sum (burnt-out walkway)"
    assert "TonemapWhite = (float)SceneLight.White" in world
    assert "AmbientLightColor = Materials.FromLinear(look.Fill)" in world
    assert "AmbientLightSkyContribution = (float)SceneLight.SkyShare" in world
    assert "ReflectedLightSource = Godot.Environment.ReflectionSource.Sky" in world
    assert "FogLightColor = Materials.Displayed(look.Haze)" in world
    assert "FogSkyAffect = 0" in world, "the haze is painted into the sky"


def test_textures_need_one_sample() -> None:
    materials = (GODOT / "src" / "World" / "Materials.cs").read_text(encoding="utf-8")
    assert "Triplanar" not in materials, "three samples per texture; StaticMeshes gives coordinates in metres"

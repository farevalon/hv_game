"""The Godot game's light, tone mapping, sky and textures follow version 1 (T-361, T-348), checked without Godot.

`godot/src/World/SceneLight.cs` must carry scene.js's light values; the C# `SceneLightTests` check the conversion to
Godot's units.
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


def test_light_values_match_scene_js() -> None:
    sky, ground, hemisphere = _js(r"new THREE\.HemisphereLight\(0x(\w{6}), 0x(\w{6}), ([\d.]+)\)")
    sun, intensity = _js(r"new THREE\.DirectionalLight\(0x(\w{6}), ([\d.]+)\)")
    position = _js(r"sun\.position\.set\((\d+), (\d+), (\d+)\)")
    (exposure,) = _js(r"toneMappingExposure = ([\d.]+)")
    assert "renderer.toneMapping = THREE.ACESFilmicToneMapping" in SCENE_JS
    assert f"HemisphereSky = 0x{sky};" in LIGHT
    assert f"HemisphereGround = 0x{ground};" in LIGHT
    assert f"HemisphereIntensity = {hemisphere};" in LIGHT
    assert f"uint Sun = 0x{sun};" in LIGHT
    assert f"SunIntensity = {intensity};" in LIGHT
    assert f"SunPosition = ({', '.join(position)});" in LIGHT
    assert f"V1Exposure = {exposure};" in LIGHT


def test_sky_and_fog_match_scene_js() -> None:
    (sky,) = _js(r"scene\.background = new THREE\.Color\(0x(\w{6})\)")
    fog, start, end = _js(r"new THREE\.Fog\(0x(\w{6}), (\d+), (\d+)\)")
    assert fog == sky
    assert f"uint Sky = 0x{sky};" in LIGHT
    assert f"FogStart = {start};" in LIGHT
    assert f"FogEnd = {end};" in LIGHT
    world = (GODOT / "src" / "Run" / "WorldRoot.cs").read_text(encoding="utf-8")
    assert "BackgroundColor = Materials.Displayed(SceneLight.Sky)" in world
    assert "FogLightColor = Materials.Displayed(SceneLight.Sky)" in world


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
    assert "LightEnergy = (float)SceneLight.SunEnergy" in world
    assert "TonemapExposure = (float)SceneLight.Exposure" in world
    assert "AdjustmentEnabled = true" in world, "else each light is tone-mapped before the sum (burnt-out walkway)"
    assert "TonemapWhite = (float)SceneLight.White" in world
    assert "AmbientLightColor = Materials.FromLinear(SceneLight.Ambient)" in world
    assert "ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled" in world

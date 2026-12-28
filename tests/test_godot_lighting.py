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
    materials = (GODOT / "src" / "World" / "Materials.cs").read_text(encoding="utf-8")
    assert "surface == Surface.ChainLink" in materials, "its mipmaps would fail the alpha test"


def test_the_world_uses_the_converted_light() -> None:
    world = (GODOT / "src" / "Run" / "WorldRoot.cs").read_text(encoding="utf-8")
    assert "LightEnergy = (float)SceneLight.SunEnergy" in world
    assert "TonemapExposure = (float)SceneLight.Exposure" in world
    assert "TonemapWhite = (float)SceneLight.White" in world
    assert "AmbientLightColor = Materials.FromLinear(SceneLight.Ambient)" in world
    assert "ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled" in world

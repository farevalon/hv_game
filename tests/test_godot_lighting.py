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


def test_the_world_uses_the_converted_light() -> None:
    world = (GODOT / "src" / "Run" / "WorldRoot.cs").read_text(encoding="utf-8")
    assert "LightEnergy = (float)SceneLight.SunEnergy" in world
    assert "TonemapExposure = (float)SceneLight.Exposure" in world
    assert "TonemapWhite = (float)SceneLight.White" in world
    assert "AmbientLightColor = Materials.FromLinear(SceneLight.Ambient)" in world
    assert "ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled" in world

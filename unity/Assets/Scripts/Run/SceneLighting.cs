#nullable enable

using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// v1's sky, fog and lights (web/js/scene.js <c>createScene</c>, lines 171-187) in the Game scene (T-266).
    /// v1's sky is flat: <c>scene.background</c> is one colour, so the eye camera clears to <see cref="Sky"/> and no
    /// skybox or sky dome is drawn (T-260: URP does not draw the built-in Default-Skybox). Linear fog in the sky colour
    /// from <see cref="FogStart"/> to <see cref="FogEnd"/> m hides the far side of the installation as in v1 (Game.unity's
    /// lighting turns linear fog on too, so the build keeps its shader variant). No post-processing.
    /// <para>
    /// Intensities: three.js 0.170 (no legacy lights) divides diffuse light by π and its ACES tone mapping scales by
    /// exposure / 0.6 (1.05 here) before the curve; URP-Web has no tone mapping. A mid-grey (albedo 0.5) surface in
    /// v1 then shows ACES(0.5 · (2.6 + 1.25) / π · 1.75) ≈ 0.81 in sunlight and ACES(0.5 · 1.25 / π · 1.75) ≈ 0.50 in
    /// shade. URP shows 0.5 · (sun + ambient) and 0.5 · ambient: <see cref="AmbientScale"/> 1.0 and
    /// <see cref="SunIntensity"/> 0.62 give the same two values (the ACES fit is Narkowicz's, close to three.js's).
    /// </para>
    /// Change a value here together with scene.js; tests/test_unity_lighting.py compares the colours and positions.
    /// </summary>
    public static class SceneLighting
    {
        /// <summary>scene.js:174 <c>scene.background = 0xbfd4e6</c>, also the fog colour (scene.js:175).</summary>
        public static readonly Color Sky = new Color32(0xBF, 0xD4, 0xE6, 0xFF);

        /// <summary>scene.js:175 <c>new THREE.Fog(0xbfd4e6, 14, 32)</c>: fog starts at 14 m.</summary>
        public const float FogStart = 14f;

        /// <summary>scene.js:175: fog is full at 32 m.</summary>
        public const float FogEnd = 32f;

        /// <summary>scene.js:176 <c>HemisphereLight(0xe8f1ff, ...)</c>: the sky colour of the ambient light.</summary>
        public static readonly Color HemisphereSky = new Color32(0xE8, 0xF1, 0xFF, 0xFF);

        /// <summary>scene.js:176 <c>HemisphereLight(..., 0x6b6250, 1.25)</c>: the ground colour.</summary>
        public static readonly Color HemisphereGround = new Color32(0x6B, 0x62, 0x50, 0xFF);

        /// <summary>Scale of the ambient colours (scene.js:176's intensity 1.25, mapped as in the summary).</summary>
        public const float AmbientScale = 1.0f;

        /// <summary>scene.js:177 <c>DirectionalLight(0xfff4e0, 2.6)</c>: the sun's colour.</summary>
        public static readonly Color SunColour = new Color32(0xFF, 0xF4, 0xE0, 0xFF);

        /// <summary>scene.js:177's intensity 2.6, mapped to URP as in the summary.</summary>
        public const float SunIntensity = 0.62f;

        /// <summary>scene.js:178 <c>sun.position.set(7, 14, 5)</c>, shining at the origin (pool x/z = Unity x/z).</summary>
        public static readonly Vector3 SunPosition = new Vector3(7f, 14f, 5f);

        /// <summary>
        /// The trilight equator colour: three.js's hemisphere light gives a vertical face the mean of sky and ground
        /// in linear light.
        /// </summary>
        public static Color HemisphereEquator =>
            Color.Lerp(HemisphereSky.linear, HemisphereGround.linear, 0.5f).gamma;

        /// <summary>
        /// Sets the ambient light and fog and adds the sun under <paramref name="parent"/> (soft shadows; the shadow
        /// distance and cascades are URP-Web's, kept small for WebGL). Returns the sun.
        /// </summary>
        public static Light Apply(Transform parent)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Scaled(HemisphereSky);
            RenderSettings.ambientEquatorColor = Scaled(HemisphereEquator);
            RenderSettings.ambientGroundColor = Scaled(HemisphereGround);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.color = SunColour;
            sun.intensity = SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.transform.rotation = Quaternion.LookRotation(-SunPosition.normalized);
            RenderSettings.sun = sun;
            return sun;
        }

        /// <summary>
        /// As <see cref="Apply(Transform)"/>, with the direction and colour of the sun and the haze of the scene data; their strengths stay
        /// version 1's until the pictures are compared (T-421).
        /// </summary>
        public static Light Apply(Transform parent, SceneLight light)
        {
            var sun = Apply(parent);
            RenderSettings.fogColor = SceneLooks.Colour(light.Haze);
            RenderSettings.fogStartDistance = (float)light.HazeFromM;
            RenderSettings.fogEndDistance = (float)light.HazeFullM;
            sun.color = SceneLooks.Colour(light.Sun);
            var to = SceneAxes.Point(light.ToSun);
            sun.transform.rotation = Quaternion.LookRotation(-new Vector3((float)to.X, (float)to.Y, (float)to.Z));
            return sun;
        }

        private static Color Scaled(Color colour) => (colour.linear * AmbientScale).gamma;
    }
}

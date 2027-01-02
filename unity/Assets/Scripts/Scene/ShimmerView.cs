#nullable enable

using System.Collections.Generic;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HvGame.Game
{
    /// <summary>
    /// Draws <see cref="HeatShimmer"/> (T-471): one card over the whole view that shows the picture behind it slightly shifted, where the depth says that a thing is
    /// far and low. It is drawn before everything see-through (volcano, wire mesh, smoke), so that nothing of that is lost, and below all panels. The copies of the
    /// picture and its depths that it needs are asked for only while it shows, and only from the game's own camera; the thermographic camera does not see it.
    /// </summary>
    internal sealed class ShimmerView : MonoBehaviour
    {
        private const float ReachM = 1000; // the shader puts the card before the camera: never cull it
        private const int BeforeAll = 480; // of what is see-through, also the volcano

        private static readonly int RiseId = Shader.PropertyToID("_Rise");

        private Atmosphere _air = null!;
        private Material? _material;
        private MeshRenderer _card = null!;
        private Mesh _mesh = null!;
        private UniversalAdditionalCameraData? _eye;
        private double _clock;

        /// <summary>False only while the benchmark measures what it costs, and in one picture to compare.</summary>
        internal bool Shown { get; set; } = true;

        /// <summary>It is drawn now.</summary>
        internal bool Visible => _card.enabled;

        /// <summary>The air of <paramref name="air"/>, or null if it never shimmers; <paramref name="half"/> is half of the fenced site's side, metres.</summary>
        internal static ShimmerView? Build(Atmosphere air, double half, SceneLooks looks, Transform parent)
        {
            if (!HeatShimmer.On(air, true, false))
            {
                return null;
            }
            var view = SceneView.Holder("Shimmering air", parent).gameObject.AddComponent<ShimmerView>();
            view._air = air;
            view._mesh = new Mesh { name = "Shimmer" };
            view._mesh.SetVertices(new List<Vector3> { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) });
            view._mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            view._mesh.bounds = new Bounds(Vector3.zero, 2 * ReachM * Vector3.one);
            view._card = SceneView.Renderer("Card", view.transform, view._mesh);
            (view._card.shadowCastingMode, view._card.receiveShadows, view._card.enabled) = (ShadowCastingMode.Off, false, false);
            view._material = looks.Own("Shimmer", SceneLooks.ShimmerResource);
            if (view._material != null)
            {
                view._material.renderQueue -= BeforeAll;
                view._material.SetTexture("_Patches", looks.Patches);
                view._material.SetFloat("_Most", (float)(HeatShimmer.Most * air.Shimmer));
                view._material.SetFloat("_Inside", (float)(half + 0.3)); // with the fence itself
            }
            view._card.sharedMaterial = view._material;
            return view;
        }

        /// <summary>Moves it on by <paramref name="dt"/> seconds before <paramref name="eye"/>.</summary>
        internal void Show(float dt, Camera? eye, bool reduced)
        {
            var on = Shown && eye != null && _material != null && HeatShimmer.On(_air, SceneQuality.Current.Shimmer && !Headset.Is, reduced);
            var data = on ? _eye != null && _eye.gameObject == eye!.gameObject ? _eye : eye!.GetUniversalAdditionalCameraData() : null;
            if (data != _eye)
            {
                Ask(false);
                _eye = data;
                Ask(true);
            }
            _card.enabled = on;
            if (on)
            {
                _clock += dt;
                _material!.SetVector(RiseId, new Vector4((float)(_clock * HeatShimmer.RiseA % 1), (float)(_clock * HeatShimmer.RiseB % 1)));
            }
        }

        private void LateUpdate() => Show(SceneView.PlaySeconds, Camera.main, ElectrocutionPanel.ReduceFlash);

        // Without them the camera copies nothing, which saves time in every other weather.
        private void Ask(bool on)
        {
            if (_eye != null)
            {
                var option = on ? CameraOverrideOption.On : CameraOverrideOption.UsePipelineSettings;
                (_eye.requiresColorOption, _eye.requiresDepthOption) = (option, option);
            }
        }

        private void OnDisable()
        {
            Ask(false);
            _eye = null;
            if (_card != null)
            {
                _card.enabled = false;
            }
        }

        private void OnDestroy() => SiteBuilder.DestroyNow(_mesh);
    }
}

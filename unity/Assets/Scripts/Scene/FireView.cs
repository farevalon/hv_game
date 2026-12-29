#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The fire of C11 (T-417) as version 3's <c>FireEffect</c>: soft flames at the foot of the cabinet, smoke that rises and drifts away, and
    /// their light, until the step on <see cref="SceneFire.Out"/> puts it out; then thin grey wisps. The rules' fire is a box of its own.
    /// </summary>
    public sealed class FireView
    {
        private const int Puffs = 18;
        private const float WispDensity = 0.4f;
        private static readonly Color Dark = SceneLooks.Colour("#3d3d3d"), Wisp = SceneLooks.Colour("#9e9e9e");

        private readonly SceneFire _fire;
        private readonly List<SceneCards.Flame> _flames;
        private readonly List<SceneCards.Card> _smoke;
        private readonly Light _light;

        /// <summary>The burning fire of <paramref name="station"/>.</summary>
        public FireView(SceneFire fire, StationScene station, Transform parent, SceneCards cards)
        {
            _fire = fire;
            var root = SceneView.Holder("Fire", parent);
            SceneView.Put(root, station.Pose);
            var colours = fire.Colours.Select(SceneLooks.Colour).ToList();
            _flames = fire.Flames.Select((f, i) =>
            {
                var flame = cards.MakeFlame($"Flame {i + 1}", root, colours, i * 0.37 + 0.11);
                flame.Card.Put(SceneView.ToUnity(SceneAxes.Point(f.At)), (float)f.Size.A, (float)f.Size.B);
                return flame;
            }).ToList();
            var smoke = SceneView.Holder("Smoke", root);
            smoke.localPosition = SceneView.ToUnity(SceneAxes.Point(fire.Smoke.At));
            _smoke = Enumerable.Range(0, Puffs)
                .Select(i => cards.Make($"Puff {i + 1}", smoke, SceneLooks.TranslucentResource, cards.Spot)).ToList();
            _light = SceneEffects.PointLight("Firelight", root, SceneLooks.Colour(fire.Light.Colour), (float)fire.Light.RangeM);
            _light.transform.localPosition = SceneView.ToUnity(SceneAxes.Point(fire.Light.At));
            Show(0, false);
        }

        /// <summary>It burns.</summary>
        public bool Burns { get; private set; } = true;

        /// <summary>The flames that are seen.</summary>
        public int Flames => _flames.Count(f => f.Card.Shown);

        /// <summary>The cards of its flames and of its smoke.</summary>
        internal (IEnumerable<SceneCards.Card> Flames, IReadOnlyList<SceneCards.Card> Smoke) Cards => (_flames.Select(f => f.Card), _smoke);

        /// <summary>The height of the smoke's source in the world, and how far it rises, metres.</summary>
        internal (float From, float Rise) SmokeRise => (_smoke[0].Renderer.transform.parent.position.y, (float)_fire.Smoke.RiseM);

        /// <summary>The strength of its light.</summary>
        public float Light => _light.enabled ? _light.intensity : 0;

        /// <summary>The rules' event <c>effect</c> at the station.</summary>
        public void Done(string target)
        {
            if (target == _fire.Out)
            {
                Burns = false;
            }
        }

        /// <summary>Shows it at <paramref name="time"/> seconds.</summary>
        public void Show(double time, bool reduced)
        {
            _light.enabled = Burns;
            _light.intensity = (float)FlameLook.InUnity(FlameLook.Light(time, reduced));
            for (var i = 0; i < _flames.Count; i++)
            {
                if (!Burns)
                {
                    _flames[i].Card.Shown = false;
                    continue;
                }
                _flames[i].Show(time, reduced);
                var size = _fire.Flames[i].Size;
                _flames[i].Card.Put(_flames[i].Card.Renderer.transform.localPosition, (float)size.A, (float)(size.B * FlameLook.Sway(time, i, reduced)));
            }
            for (var i = 0; i < Puffs; i++)
            {
                var puff = ParticleMotion.Smoke(i, Puffs, time, _fire.Smoke.RiseM, _fire.Smoke.DriftM, Burns ? 1 : WispDensity);
                _smoke[i].Smoke(puff, new Vector3((float)puff.X, (float)puff.Y, -(float)puff.Z), _fire.Smoke.PuffM,
                    Burns ? Dark : Wisp, Burns ? 0.75 : 0.12 + 0.3 * WispDensity);
            }
        }
    }
}

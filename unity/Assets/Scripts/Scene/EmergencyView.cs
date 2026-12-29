#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What an emergency shows in the scene (T-417): the smoke over the kiosk's 460 V panel rises and drifts as C11's does, and the overheated
    /// transformer tank glows. The panels let the alarm lamp blink (<c>SceneWorld</c>).
    /// </summary>
    public sealed class EmergencyView
    {
        /// <summary>The tank takes this long to glow and to cool, seconds, so it is never a flash.</summary>
        public const float GlowSeconds = 1.5f;

        private const int Puffs = 12;
        private const float GlowOpacity = 0.35f;

        private readonly SceneSmoke _air;
        private readonly List<(Transform Group, SceneCards.Card Card, Color Colour, double WidthM)> _smoke =
            new List<(Transform, SceneCards.Card, Color, double)>();
        private readonly SceneCards _cards;
        private readonly MeshRenderer? _tank;
        private readonly Mesh? _shell;
        private readonly Material? _look;
        private readonly Color _colour;

        /// <summary>A cold tank and no smoke.</summary>
        public EmergencyView(SceneRun run, Transform parent, SceneCards cards, SceneLooks looks)
        {
            _cards = cards;
            _air = run.File.Stations.Values.Select(s => s.Fire).First(f => f != null)!.Smoke;
            var tank = run.Site.Parts.First(p => p.Id == run.File.Site.Overheat.Part);
            var shapes = new ShapeBook(run.File);
            var shape = new ShapeMesh();
            foreach (var piece in tank.Source.Draw)
            {
                shape.Add(shapes.Mesh(piece.Shape), piece.Pose);
            }
            // A clear shell just around the tank, so that the tank's own material needs no other shader variant.
            _shell = SceneView.ToMesh("Overheat", shape.InUnity());
            _tank = SceneView.Renderer("Overheat", parent, _shell);
            _tank.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SceneView.Put(_tank.transform, tank.World);
            _tank.transform.localPosition -= Vector3.up * 0.004f;
            _tank.transform.localScale = Vector3.one * 1.005f;
            _tank.enabled = false;
            _look = looks.Own("Overheat", SceneLooks.LettersResource);
            _tank.sharedMaterial = _look;
            // The shell takes its share away from what is behind it, so it glows by so much more.
            _colour = (SceneLooks.Colour(run.File.Site.Overheat.Emission).linear * (1 / GlowOpacity)).gamma;
        }

        /// <summary>The transformer is overheating.</summary>
        public bool Overheats { get; set; }

        /// <summary>How much the tank glows, 0..1.</summary>
        public float Glow { get; private set; }

        /// <summary>Puffs that are seen.</summary>
        public int Smoke => _smoke.Count(s => s.Group.gameObject.activeInHierarchy && s.Card.Shown);

        /// <summary>The cards of the smoke.</summary>
        internal IEnumerable<SceneCards.Card> Cards => _smoke.Select(s => s.Card);

        /// <summary>Smoke that rises from <paramref name="group"/> while that is active.</summary>
        public void Rise(Transform group, Color colour, double widthM)
        {
            for (var i = 0; i < Puffs; i++)
            {
                _smoke.Add((group, _cards.Make($"Puff {i + 1}", group, SceneLooks.TranslucentResource, _cards.Spot), colour, widthM));
            }
        }

        /// <summary>Shows it at <paramref name="time"/> seconds, <paramref name="dt"/> after the last time.</summary>
        public void Show(float dt, double time)
        {
            Glow = Mathf.MoveTowards(Glow, Overheats ? 1 : 0, dt / GlowSeconds);
            _tank!.enabled = Glow > 0;
            SceneLooks.Shine(_look, _colour, GlowOpacity * Glow);
            for (var i = 0; i < _smoke.Count; i++)
            {
                var (group, card, colour, width) = _smoke[i];
                if (group.gameObject.activeInHierarchy)
                {
                    var puff = ParticleMotion.Smoke(i % Puffs, Puffs, time, _air.RiseM, _air.DriftM);
                    // A new puff is small; the widest of the file's is reached half-way up.
                    card.Smoke(puff, new Vector3((float)puff.X, (float)puff.Y, -(float)puff.Z), width / 1.7, colour, colour.a);
                }
            }
        }

        /// <summary>Destroys the shell.</summary>
        public void Dispose() => SiteBuilder.DestroyNow(_shell);
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What is seen around a worker who falls (T-417), as version 3's <c>ElectrocutionEffect</c> and <c>BurnEffect</c>: the arc from the live part to
    /// the chest with its light and sparks, then smoke over the body; or flames on the burning clothes until they are rolled out. The time
    /// is the rules' (<see cref="PlayerView.FallSeconds"/>), and the brightness comes from <see cref="ElectrocutionLook"/> and <see cref="BurnLook"/>: at most
    /// 2.5 flashes a second, or one steady fade with "Reduce flashing".
    /// </summary>
    public sealed class FallView : IDisposable
    {
        private const int SparksAtChest = 30, SparksAtPart = 18, Puffs = 10;
        private const float FlameWidth = 0.26f, FlameHeight = 0.4f, FromBone = 0.13f;

        // Where flames stand on the clothes: a share of the way from one bone to another (version 3's BurnEffect.Places).
        private static readonly (string From, string To, float Share)[] Places =
        {
            ("Abdomen", "Torso", 0.5f), ("UpperArm.L", "UpperLeg.L", 0.35f), ("UpperArm.R", "UpperLeg.R", 0.35f),
            ("UpperLeg.L", "UpperLeg.R", 0.5f), ("UpperLeg.L", "LowerLeg.L", 0.35f), ("UpperLeg.R", "LowerLeg.R", 0.35f),
            ("LowerLeg.L", "UpperLeg.L", 0.05f), ("LowerLeg.R", "UpperLeg.R", 0.05f),
        };

        private static readonly Color Smoke = SceneLooks.Colour("#555555"), SparkColour = SceneLooks.Colour("#cfe6ff"),
            Edge = SceneLooks.Colour("#5b3cff");

        private readonly Transform _root;
        private readonly Mesh _arc = new Mesh { name = "Arc" };
        private readonly MeshRenderer _bolts;
        private readonly Material? _boltLook;
        private readonly Texture2D _boltPicture;
        private readonly Light _light;
        private readonly List<SceneCards.Card> _sparks, _smoke;
        private readonly List<SceneCards.Flame> _flames;
        private IReadOnlyList<(System.Numerics.Vector3 From, System.Numerics.Vector3 To, float Width)> _pieces;
        private System.Numerics.Vector3 _from, _to;
        private int _shape = -1;

        /// <summary>Nothing is seen yet.</summary>
        public FallView(IReadOnlyList<Color> flames, Transform parent, SceneCards cards, SceneLooks looks)
        {
            _root = SceneView.Holder("Fall", parent);
            _bolts = SceneView.Renderer("Arc", _root, _arc);
            _bolts.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _bolts.enabled = false;
            _boltPicture = SceneCards.Picture("Arc", 64, 1, (x, _) =>
            {
                var off = Mathf.Abs(x);
                var core = 1 - Mathf.SmoothStep(0, 1, (off - 0.1f) / 0.14f);
                var colour = Color.Lerp(Edge, Color.white, core);
                colour.a = Mathf.Max(core, 0.6f * (1 - off) * (1 - off));
                return colour;
            });
            _boltLook = looks.Own("Arc", SceneLooks.LettersResource);
            SceneLooks.ShinePicture(_boltLook, _boltPicture);
            _bolts.sharedMaterial = _boltLook;
            _pieces = ElectrocutionLook.Arc(System.Numerics.Vector3.Zero, System.Numerics.Vector3.UnitY, 0); // never an empty mesh
            Draw(Vector3.back);
            _light = SceneEffects.PointLight("Light", _root, Color.white, (float)ElectrocutionLook.LightRangeM);
            _sparks = Enumerable.Range(0, SparksAtChest + SparksAtPart)
                .Select(i => cards.Make($"Spark {i + 1}", _root, SceneLooks.LettersResource, cards.Spot)).ToList();
            _smoke = Enumerable.Range(0, Puffs).Select(i => cards.Make($"Puff {i + 1}", _root, SceneLooks.TranslucentResource, cards.Spot)).ToList();
            _flames = Places.Select((_, i) => cards.MakeFlame($"Flame {i + 1}", _root, flames, i * 0.37 + 2)).ToList();
        }

        /// <summary>
        /// How bright the arc's light and its bolts are now, for a view that shows fewer flashes than a screen (<see cref="XrArc"/>); null: as
        /// <see cref="ElectrocutionLook"/> has them.
        /// </summary>
        public Func<(double Light, double Bolts)>? Seen { get; set; }

        /// <summary>The arc is seen.</summary>
        public bool Arc => _bolts.enabled;

        /// <summary>The strength of the light now.</summary>
        public float Light => _light.enabled ? _light.intensity : 0;

        /// <summary>The flames that are seen on the clothes.</summary>
        public int Flames => _flames.Count(f => f.Card.Shown);

        /// <summary>An arc strikes from <paramref name="part"/> to the chest above <paramref name="feet"/> (the pool's axes).</summary>
        public void Strike(Vec3 part, FloorPoint feet, double elevation)
        {
            static System.Numerics.Vector3 In(double x, double y, double z)
            {
                var p = SceneAxes.Point(new Point3(x, y, z));
                return new System.Numerics.Vector3((float)p.X, (float)p.Y, (float)p.Z);
            }
            _from = In(part.X, part.Y, part.Z);
            _to = In(feet.X, elevation + ElectrocutionLook.ChestM, feet.Z);
            _shape = -1;
        }

        /// <summary>Shows the fall of <paramref name="worker"/> as it is now, seen by <paramref name="eye"/>.</summary>
        public void Show(PlayerView worker, Transform eye, bool reduced)
        {
            var seconds = worker.FallSeconds;
            ShowArc(worker.Burning ? -1 : seconds, eye.position, reduced);
            ShowFlames(worker, worker.Burning ? seconds : -1, eye, reduced);
            var since = seconds - (worker.Burning ? 0.2 : 1);
            var smokes = since > 0 && !(worker.Burning && (worker.View == ViewMode.First || BurnLook.Level(seconds) <= 0));
            var body = smokes ? worker.BoneAt("Torso", 0.3f) + Vector3.up * 0.25f : Vector3.zero;
            for (var i = 0; i < Puffs; i++)
            {
                // None is half-way up when it begins: a puff comes only when it starts anew at the body.
                var puff = ParticleMotion.Smoke(i, Puffs, Math.Max(0, since), 1.4, 0.2);
                var born = since * ParticleMotion.PlumeRate >= puff.Y / 1.4;
                _smoke[i].Smoke(puff, body + new Vector3((float)puff.X, (float)puff.Y, -(float)puff.Z), 0.3, Smoke, smokes && born ? 0.4 : 0);
            }
        }

        /// <summary>Destroys the arc's mesh and picture.</summary>
        public void Dispose()
        {
            SiteBuilder.DestroyNow(_arc);
            SiteBuilder.DestroyNow(_boltPicture);
        }

        private void ShowArc(double seconds, Vector3 eye, bool reduced)
        {
            var level = seconds >= 0 ? (float)ElectrocutionLook.ArcLevel(seconds, reduced) : 0;
            var bolts = (float)ElectrocutionLook.BoltLevel(seconds, reduced);
            if (Seen != null && seconds >= 0)
            {
                var (light, lines) = Seen();
                (level, bolts) = ((float)light, (float)lines);
            }
            Lit(level > 0, SceneLooks.Colour("#b3d9ff"), (float)ElectrocutionLook.LightEnergy * level,
                Of((_from + _to) / 2) + Vector3.up * 0.6f);
            _bolts.enabled = bolts > 0;
            if (bolts > 0)
            {
                SceneLooks.Shine(_boltLook, Color.white, bolts);
                var shape = ElectrocutionLook.BoltShape(seconds, reduced);
                if (shape != _shape)
                {
                    _shape = shape;
                    _pieces = ElectrocutionLook.Arc(_from, _to, shape);
                }
                Draw(eye);
            }
            for (var i = 0; i < _sparks.Count; i++)
            {
                var chest = i < SparksAtChest;
                var spark = chest ? ParticleMotion.Spark(i, SparksAtChest, seconds, ElectrocutionLook.ArcSeconds, 3)
                    : ParticleMotion.Spark(i - SparksAtChest, SparksAtPart, seconds, ElectrocutionLook.ArcSeconds, 2.5);
                _sparks[i].Shown = spark.Opacity > 0;
                if (spark.Opacity > 0)
                {
                    _sparks[i].Put(Of(chest ? _to : _from) + new Vector3((float)spark.X, (float)spark.Y, (float)spark.Z), (float)spark.Size, (float)spark.Size);
                    SceneLooks.Shine(_sparks[i].Material, SparkColour, (float)spark.Opacity);
                }
            }
        }

        // Every piece is a strip along itself with its face to the camera, a little longer than itself, so that no gap opens at a bend.
        private void Draw(Vector3 eye)
        {
            var corners = new List<Vector3>(_pieces.Count * 4);
            var normals = new List<Vector3>(_pieces.Count * 4);
            var uvs = new List<Vector2>(_pieces.Count * 4);
            var triangles = new List<int>(_pieces.Count * 6);
            foreach (var (from, to, width) in _pieces)
            {
                var (a, b) = (Of(from), Of(to));
                var along = (b - a).normalized;
                var side = Vector3.Cross(along, eye - a).normalized * (width / 2);
                b += along * (0.1f * width);
                var n = corners.Count;
                corners.AddRange(new[] { a - side, a + side, b + side, b - side });
                for (var i = 0; i < 4; i++)
                {
                    normals.Add((eye - a).normalized);
                    uvs.Add(new Vector2(i == 1 || i == 2 ? 1 : 0, 0.5f));
                }
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3, n, n + 2, n + 1, n, n + 3, n + 2 }); // seen from both sides
            }
            _arc.Clear();
            _arc.SetVertices(corners);
            _arc.SetNormals(normals);
            _arc.SetUVs(0, uvs);
            _arc.SetTriangles(triangles, 0);
            _arc.RecalculateBounds();
        }

        private void ShowFlames(PlayerView worker, double seconds, Transform eye, bool reduced)
        {
            var level = (float)BurnLook.Level(seconds);
            if (level <= 0)
            {
                foreach (var flame in _flames)
                {
                    flame.Card.Shown = false;
                }
                return;
            }
            var middle = Vector3.zero;
            for (var i = 0; i < _flames.Count; i++)
            {
                var (from, to, share) = Places[i];
                var at = Vector3.Lerp(worker.BoneAt(from, 0.3f + 0.12f * i), worker.BoneAt(to, 0.3f + 0.12f * i), share);
                middle += at / _flames.Count;
                var height = FlameHeight * level * (float)FlameLook.Sway(seconds, i, reduced);
                if (Headset.Is)
                {
                    var (x, y, z) = BurnLook.AroundTheEyes(i, _flames.Count);
                    at = eye.position + new Vector3((float)x, (float)y, -(float)z);
                    height *= 0.6f;
                }
                else if (worker.View == ViewMode.First)
                {
                    // Along the lower edge of the view.
                    at = eye.position + eye.rotation * new Vector3((i - (_flames.Count - 1) / 2f) * 0.15f, -0.46f, 0.5f + i % 2 * 0.06f);
                    height *= 0.6f;
                }
                else
                {
                    // On the side of the body that faces the camera, so that it burns on the clothes and never beside them.
                    at += (eye.position - at).normalized * FromBone;
                    at.y = Mathf.Max(at.y - 0.08f, 0.01f);
                }
                _flames[i].Show(seconds, reduced);
                _flames[i].Card.Put(at, FlameWidth * (0.4f + 0.6f * level), height);
            }
            Lit(true, SceneLooks.Colour("#ff7a1a"), (float)BurnLook.LightEnergy * level, middle + Vector3.up * 0.5f);
        }

        private void Lit(bool on, Color colour, float strength, Vector3 at)
        {
            _light.enabled = on;
            _light.color = colour;
            _light.intensity = strength;
            _light.transform.localPosition = at;
        }

        private static Vector3 Of(System.Numerics.Vector3 p) => new Vector3(p.X, p.Y, p.Z);
    }
}

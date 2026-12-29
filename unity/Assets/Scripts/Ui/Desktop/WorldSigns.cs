#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HvGame.Game
{
    /// <summary>
    /// The signs that lead along the route (T-418; <see cref="RouteCues"/>): the Guide-me numbers above the stations, a disc on
    /// the ground at the next station and a cone above the target of the current step. The numbers are elements of the panel at
    /// the place where the camera sees them, so they are sharp, show through the equipment as in the Godot version and need no
    /// shader. Display only.
    /// </summary>
    internal sealed class WorldSigns : IDisposable
    {
        private readonly IDesktopWorld _world;
        private readonly VisualElement _layer = Dt.Box("dt-layer", "guide-markers");
        private readonly List<(VisualElement Disc, Label Text)> _markers = new List<(VisualElement, Label)>();
        private readonly List<Vector3> _spots = new List<Vector3>();
        private readonly GameObject _root = new GameObject("Route signs");
        private readonly List<Object> _made = new List<Object>(); // kept: at the end of the scene the objects may be gone first
        private double _time;

        /// <summary>The signs of <paramref name="game"/> in <paramref name="world"/>; the numbers go into <paramref name="panel"/>.</summary>
        public WorldSigns(HvGame.Rules.Game game, IDesktopWorld world, VisualElement panel)
        {
            _world = world;
            for (var i = 0; i < game.Stations.Count; i++)
            {
                var approach = game.Stations[i].Approach;
                _spots.Add(world.StationBounds(i) is { } box
                    ? new Vector3(box.center.x, (float)RouteCues.GuideHeight(box.max.y), box.center.z)
                    : world.At(approach.X, RouteCues.GuideMinHeightM, approach.Z));
                var disc = Dt.Box("dt-marker").In(_layer);
                Dt.Show(disc, false);
                _markers.Add((disc, Dt.Text("", Dt.Lead, bold: true, wrap: false).In(disc)));
            }
            _layer.In(panel);
            Beacon = Part("Beacon", Disc((float)RouteCues.BeaconRadiusM, (float)RouteCues.BeaconRadiusM, (float)RouteCues.BeaconHeightM));
            Cone = Part("Target cone", Disc((float)RouteCues.ConeRadiusM, 0, (float)RouteCues.ConeHeightM)); // the tip points down
        }

        /// <summary>The disc at the next station.</summary>
        public GameObject Beacon { get; }

        /// <summary>The cone above the current target.</summary>
        public GameObject Cone { get; }

        /// <summary>The places of the numbers, in route order.</summary>
        public IReadOnlyList<Vector3> Spots => _spots;

        /// <summary>The number shown at <paramref name="index"/>, or null while it is hidden.</summary>
        public string? MarkerAt(int index) =>
            _markers[index].Disc.style.display == DisplayStyle.None ? null : _markers[index].Text.text;

        /// <summary>Each frame: the feet at (x, z) in the rules' axes, seen by <paramref name="camera"/>; <paramref name="guide"/>: Guide me is on.</summary>
        public void Tick(HvGame.Rules.Game game, IReadOnlyList<GuideLabel> labels, double x, double z, Camera camera, float dt, bool guide)
        {
            _time += dt;
            _world.ShowWay(RouteCues.ShowsWay(game, guide));
            Place(Beacon, RouteCues.Beacon(game, x, z, guide));
            Place(Cone, RouteCues.Cone(game, x, z, _time));
            var (width, height) = (_layer.layout.width, _layer.layout.height);
            for (var i = 0; i < _markers.Count; i++)
            {
                var label = i < labels.Count && labels[i].State != "hidden" ? labels[i] : null;
                var current = label?.State is "current" or "next";
                var share = label == null || !(width > 0) ? 0 : Share(game, i, current, x, z, camera);
                var at = _spots[i] + Vector3.up * (current ? (float)RouteCues.GuideBob(_time) : 0f);
                var seen = camera.WorldToViewportPoint(at); // x and y as shares of the view from the bottom left, z the depth
                var (disc, text) = _markers[i];
                var shown = share > 0 && seen.z > camera.nearClipPlane;
                Dt.Show(disc, shown);
                if (!shown)
                {
                    continue;
                }
                var badge = GuideBadge.Of(label!.State);
                var metre = height / (2 * seen.z * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2));
                var size = (float)(RouteCues.GuideSizeM * (current ? GuideBadge.CurrentScale : 1)) * metre;
                disc.style.width = disc.style.height = size;
                disc.style.left = seen.x * width - size / 2;
                disc.style.top = (1 - seen.y) * height - size / 2;
                disc.style.borderLeftWidth = disc.style.borderRightWidth = disc.style.borderTopWidth = disc.style.borderBottomWidth = size * 0.06f;
                disc.style.opacity = (float)(badge.Opacity * share);
                Dt.Fill(disc, badge.Fill);
                Dt.Edge(disc, badge.Ring);
                Dt.Ink(text, badge.Text);
                text.text = label.State == "done" ? "✓" : label.State == "missed" ? "✗" : label.Text;
                text.style.fontSize = Mathf.Max(1, size * (float)GuideBadge.FontShare);
            }
        }

        private double Share(HvGame.Rules.Game game, int i, bool current, double x, double z, Camera camera)
        {
            var approach = game.Stations[i].Approach;
            var (eye, spot) = (camera.transform.position, _spots[i]);
            static double Far(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);
            static (double, double, double) Triple(Vector3 p) => (p.x, p.y, p.z);
            var share = RouteCues.GuideShare(current, Far(x - approach.X, z - approach.Z), Far(eye.x - spot.x, eye.z - spot.z));
            return current || game.Finished || !game.AtStation(x, z) ? share
                : share * RouteCues.GuideBeside(Triple(eye), Triple(spot), Triple(_spots[game.CaseIndex]));
        }

        private void Place(GameObject sign, (double X, double Y, double Z)? at)
        {
            if (sign.activeSelf != (at != null))
            {
                sign.SetActive(at != null);
            }
            if (at is { } p)
            {
                sign.transform.position = _world.At(p.X, p.Y, p.Z);
            }
        }

        private GameObject Part(string name, Mesh mesh)
        {
            var part = new GameObject(name);
            part.transform.SetParent(_root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            var material = SiteBuilder.MaterialFor(PictogramView.InkOf(Palette.Token("accent-held")), new Dictionary<Color32, Material>());
            renderer.sharedMaterial = material;
            _made.Add(mesh);
            if (material != null)
            {
                _made.Add(material);
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.SetActive(false);
            return part; // no collider: never in the way of the player or the aim
        }

        /// <summary>A cylinder, or with one radius 0 a cone, around the origin.</summary>
        private static Mesh Disc(float top, float bottom, float height)
        {
            const int sides = 24;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                if ((b - a).sqrMagnitude < 1e-9f || (c - a).sqrMagnitude < 1e-9f || (c - b).sqrMagnitude < 1e-9f)
                {
                    return;
                }
                triangles.Add(points.Count);
                triangles.Add(points.Count + 1);
                triangles.Add(points.Count + 2);
                points.Add(a);
                points.Add(b);
                points.Add(c);
            }
            var up = Vector3.up * (height / 2);
            for (var i = 0; i < sides; i++)
            {
                Vector3 At(int k, float radius) =>
                    new Vector3(Mathf.Cos(k * 2 * Mathf.PI / sides) * radius, 0, Mathf.Sin(k * 2 * Mathf.PI / sides) * radius);
                Triangle(up, up + At(i + 1, top), up + At(i, top)); // clockwise seen from outside
                Triangle(-up, -up + At(i, bottom), -up + At(i + 1, bottom));
                Triangle(up + At(i, top), up + At(i + 1, top), -up + At(i + 1, bottom));
                Triangle(up + At(i, top), -up + At(i + 1, bottom), -up + At(i, bottom));
            }
            var mesh = new Mesh { name = "Route sign" };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _layer.RemoveFromHierarchy();
            SiteBuilder.DestroyNow(_root);
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }
    }
}

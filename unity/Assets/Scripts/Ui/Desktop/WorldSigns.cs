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
    /// shader. In a headset, which has no panel over its view, they stand in the room, turned to the eyes: each has its place in the headset's picture
    /// (<see cref="XrPicture.SignArea"/>) and a rectangle above its station that shows it (T-552). Display only.
    /// </summary>
    internal sealed class WorldSigns : IDisposable
    {
        private readonly IDesktopWorld _world;
        private readonly VisualElement _layer = Dt.Box("dt-layer", "guide-markers");
        private readonly List<(VisualElement Disc, Label Text)> _markers = new List<(VisualElement, Label)>();
        private readonly List<Vector3> _spots = new List<Vector3>();
        private readonly List<MeshRenderer> _faces = new List<MeshRenderer>(); // a headset's
        private readonly XrCone _fit = new XrCone();
        private readonly bool _inRoom = Headset.Is;
        private readonly GameObject _root = new GameObject("Route signs");
        private readonly List<Object> _made = new List<Object>(); // kept: at the end of the scene the objects may be gone first
        private readonly List<GuideLabel?> _shown = new List<GuideLabel?>();
        private readonly Material? _see; // the cues' colour without light, a little transparent
        private GameObject? _stormLine;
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
                AddMarker();
            }
            if (game.Shelter is { } van)
            {
                var (x, y, z) = RouteCues.ShelterSpot(van);
                _spots.Add(world.At(x, y, z));
                AddMarker();
            }
            _layer.In(panel);
            if (_inRoom)
            {
                Stand();
            }
            var colour = PictogramView.InkOf(Palette.Token("accent-held"));
            _see = Keep(GlowMaterial.SeeThrough(colour, (float)RouteCues.Opacity));
            MarkPaint = Keep(GlowMaterial.Of(null, colour));
            Beacon = Part("Beacon", Disc((float)RouteCues.BeaconRadiusM, (float)RouteCues.BeaconRadiusM, (float)RouteCues.BeaconHeightM));
            Cone = Part("Target cone", Disc((float)RouteCues.ConeRadiusM, 0, (float)RouteCues.ConeHeightM)); // the tip points down
        }

        private void AddMarker()
        {
            var disc = Dt.Box("dt-marker").In(_layer);
            Dt.Show(disc, false);
            _markers.Add((disc, Dt.Text("", Dt.Lead, bold: true, wrap: false).In(disc)));
        }

        /// <summary>The hand aims at the current step's target: a headset's cone then goes (<see cref="XrCone"/>).</summary>
        public bool Aimed { get; set; }

        /// <summary>Counts the changes of the numbers' looks; their places and opacities need no new picture.</summary>
        public int News { get; private set; }

        /// <summary>In a headset: the numbers in the room, in the order of <see cref="Spots"/>.</summary>
        internal IReadOnlyList<MeshRenderer> Faces => _faces;

        private const int OverTheScene = 10; // the layer, far below the boards'
        private const float InPicture = 0.97f; // of its area, so that no neighbour shows at the edge

        // The elements keep one place and size in the picture; what moves, grows and fades are the rectangles in the room.
        private void Stand()
        {
            for (var i = 0; i < _markers.Count && i < XrPicture.Signs; i++)
            {
                var (area, disc) = (XrPicture.SignArea(i), _markers[i].Disc);
                var size = area.width * InPicture;
                (disc.style.left, disc.style.top) = (area.x + (area.width - size) / 2, area.y + (area.height - size) / 2);
                Sized(disc, size);
                _markers[i].Text.style.fontSize = size * (float)GuideBadge.FontShare;
                var mesh = XrBoard.Shape(area, (float)RouteCues.GuideSizeM / InPicture, (float)RouteCues.GuideSizeM / InPicture);
                _made.Add(mesh);
                var face = XrRoom.Part($"Guide {i}", _root.transform, mesh, Keep(XrLooks.Picture(XrPicture.Current, OverTheScene)));
                face.enabled = false;
                _faces.Add(face);
            }
        }

        private static void Sized(VisualElement disc, float size)
        {
            disc.style.width = disc.style.height = size;
            disc.style.borderLeftWidth = disc.style.borderRightWidth = disc.style.borderTopWidth = disc.style.borderBottomWidth = size * 0.06f;
        }

        // The mark and its colours; true if it looks different now.
        private static bool Look(VisualElement disc, Label text, GuideLabel label)
        {
            var words = label.State == "done" ? "✓" : label.State == "missed" ? "✗" : label.Text;
            var badge = GuideBadge.Of(label.State);
            var changed = text.text != words || !disc.ClassListContains("dt-fill-" + badge.Fill);
            Dt.Fill(disc, badge.Fill);
            Dt.Edge(disc, badge.Ring);
            Dt.Ink(text, badge.Text);
            text.text = words;
            return changed;
        }

        private void TickFaces(HvGame.Rules.Game game, double x, double z, Camera camera)
        {
            var eyes = camera.transform.position;
            for (var i = 0; i < _faces.Count; i++)
            {
                var label = _shown[i] is { } there && there.State != "hidden" ? there : null;
                var current = label?.State is "current" or "next";
                var share = label == null ? 0 : Share(game, i, current, x, z, camera);
                var face = _faces[i];
                face.enabled = share > 0;
                var (disc, text) = _markers[i];
                News += (disc.style.display != DisplayStyle.None) == (share > 0) ? 0 : 1;
                Dt.Show(disc, share > 0);
                if (share <= 0)
                {
                    continue;
                }
                News += Look(disc, text, label!) ? 1 : 0;
                var at = _spots[i] + Vector3.up * (current ? (float)RouteCues.GuideBob(_time) : 0f);
                var away = at - eyes;
                face.transform.SetPositionAndRotation(at, away.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(away) : face.transform.rotation);
                face.transform.localScale = Vector3.one * (current ? (float)GuideBadge.CurrentScale : 1);
                if (face.sharedMaterial is { } paint && paint != null)
                {
                    paint.color = new Color(1, 1, 1, (float)(GuideBadge.Of(label!.State).Opacity * share));
                }
            }
        }

        // It shrinks towards its tip, which stays where it is.
        private void FitCone(Camera camera, float dt)
        {
            var size = (float)_fit.Tick(dt, Vector3.Distance(camera.transform.position, Cone.transform.position), 2 * RouteCues.ConeRadiusM, Aimed);
            Cone.GetComponent<MeshRenderer>().enabled = size > 0;
            Cone.transform.localScale = Vector3.one * Mathf.Max(size, 0.01f);
            Cone.transform.position += Vector3.down * ((1 - size) * (float)RouteCues.ConeHeightM / 2);
        }

        /// <summary>What the edges around the aimed part are painted with (T-482), or null without the asset.</summary>
        public Material? MarkPaint { get; }

        private Material? Keep(Material? material)
        {
            if (material != null)
            {
                _made.Add(material);
            }
            return material;
        }

        /// <summary>The line to the van, or null before a storm came near (T-450).</summary>
        public GameObject? StormLine => _stormLine;

        /// <summary>The disc at the next station.</summary>
        public GameObject Beacon { get; }

        /// <summary>The cone above the current target.</summary>
        public GameObject Cone { get; }

        /// <summary>The places of the numbers, in route order; after them the van of a storm.</summary>
        public IReadOnlyList<Vector3> Spots => _spots;

        /// <summary>The number shown at <paramref name="index"/>, or null while it is hidden.</summary>
        public string? MarkerAt(int index) =>
            _markers[index].Disc.style.display == DisplayStyle.None ? null : _markers[index].Text.text;

        /// <summary>Each frame: the feet at (x, z) in the rules' axes, seen by <paramref name="camera"/>; <paramref name="guide"/>: Guide me is on;
        /// <paramref name="van"/>: the sign over the van while a storm is near, also without Guide me; <paramref name="dark"/>: how black the view is (<see cref="RouteCues.UnderBlack"/>).</summary>
        public void Tick(HvGame.Rules.Game game, IReadOnlyList<GuideLabel> labels, GuideLabel? van, double x, double z, Camera camera, float dt, bool guide, double dark = 0)
        {
            _time += dt;
            var storm = game.StormGoal;
            _world.ShowWay(storm == null && RouteCues.ShowsWay(game, guide));
            if (storm != null && _stormLine == null)
            {
                _stormLine = Line(storm);
            }
            if (_stormLine != null && _stormLine.activeSelf != (storm != null))
            {
                _stormLine.SetActive(storm != null);
            }
            _shown.Clear();
            for (var i = 0; i < game.Stations.Count; i++)
            {
                _shown.Add(i < labels.Count ? labels[i] : null);
            }
            _shown.Add(van);
            Place(Beacon, RouteCues.Beacon(game, x, z, guide));
            Place(Cone, RouteCues.Cone(game, x, z, _time));
            if (_inRoom)
            {
                if (Cone.activeSelf)
                {
                    FitCone(camera, dt);
                }
                TickFaces(game, x, z, camera);
                return;
            }
            var (width, height) = (_layer.layout.width, _layer.layout.height);
            for (var i = 0; i < _markers.Count; i++)
            {
                var label = _shown[i] is { } there && there.State != "hidden" ? there : null;
                var current = label?.State is "current" or "next";
                var share = label == null || !(width > 0) ? 0 : RouteCues.UnderBlack(Share(game, i, current, x, z, camera), dark);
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
                Sized(disc, size);
                disc.style.left = seen.x * width - size / 2;
                disc.style.top = (1 - seen.y) * height - size / 2;
                disc.style.opacity = (float)(badge.Opacity * share);
                Look(disc, text, label);
                text.style.fontSize = Mathf.Max(1, size * (float)GuideBadge.FontShare);
            }
        }

        private double Share(HvGame.Rules.Game game, int i, bool current, double x, double z, Camera camera)
        {
            var (ax, az) = i < game.Stations.Count ? (game.Stations[i].Approach.X, game.Stations[i].Approach.Z) : (game.Shelter!.Approach.X, game.Shelter.Approach.Z);
            var (eye, spot) = (camera.transform.position, _spots[i]);
            static double Far(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);
            static (double, double, double) Triple(Vector3 p) => (p.x, p.y, p.z);
            var share = RouteCues.GuideShare(current, Far(x - ax, z - az), Far(eye.x - spot.x, eye.z - spot.z));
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

        // As wide and as high as the route's own line, which it replaces.
        private GameObject Line(StormGoal goal)
        {
            var line = new GameObject("Storm line");
            line.transform.SetParent(_root.transform, false);
            var mesh = new Mesh { name = "Storm line" };
            var (points, triangles) = (new List<Vector3>(), new List<int>());
            foreach (var (x, y, z, yaw, length) in RouteCues.StormLine(goal))
            {
                var (sin, cos) = (Math.Sin(yaw * Math.PI / 180), Math.Cos(yaw * Math.PI / 180));
                Vector3 Corner(double across, double along) => _world.At(x + across * cos + along * sin, y + RouteCues.LineLiftM / 2, z - across * sin + along * cos);
                var (w, l, first) = (RouteCues.LineWidthM / 2, length / 2, points.Count);
                points.AddRange(new[] { Corner(-w, -l), Corner(-w, l), Corner(w, l), Corner(w, -l) });
                var up = Vector3.Cross(points[first + 1] - points[first], points[first + 2] - points[first]).y > 0;
                triangles.AddRange(up ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 } : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _made.Add(mesh);
            line.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = line.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _world.WayPaint != null ? _world.WayPaint : Beacon.GetComponent<MeshRenderer>().sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        private GameObject Part(string name, Mesh mesh)
        {
            var part = new GameObject(name);
            part.transform.SetParent(_root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _see;
            _made.Add(mesh);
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

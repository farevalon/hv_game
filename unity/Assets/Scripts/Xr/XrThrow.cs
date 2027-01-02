#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The arc of the teleport from the left hand to the floor and the ring where it ends (T-550), drawn in the scene: cyan where the player can stand, gray where not.
    /// The path is <see cref="TeleportArc"/>; whether there is room, the caller says.
    /// </summary>
    internal sealed class XrThrow
    {
        /// <summary>A hit below this height is the ground or something to walk over, metres.</summary>
        private const float GroundM = 0.1f;

        private const float DotM = 0.012f;
        private const int RingSides = 32;

        // One dot: eight faces.
        private static readonly Vector3[] Corners = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        private static readonly int[] Faces = { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 };

        private readonly List<(double X, double Y, double Z)> _path = new List<(double, double, double)>(TeleportArc.MaxPoints);
        private readonly Vector3[] _points = new Vector3[TeleportArc.MaxPoints * 6];
        private readonly Mesh _dots = new Mesh { name = "Teleport arc" };
        private readonly Vector3[] _band = new Vector3[RingSides * 2];
        private readonly Mesh _round;
        private readonly MeshRenderer _arc, _ring;
        private readonly Material? _can, _cannot;
        private float _inner;

        /// <summary>The hidden arc.</summary>
        public XrThrow()
        {
            _can = XrLooks.InScene(PictogramView.InkOf(Palette.Token("accent-held")));
            _cannot = XrLooks.InScene(PictogramView.InkOf("#b0bec5", 0.6));
            _dots.MarkDynamic();
            _dots.vertices = _points;
            var triangles = new int[TeleportArc.MaxPoints * Faces.Length];
            for (var i = 0; i < triangles.Length; i++)
            {
                triangles[i] = i / Faces.Length * 6 + Faces[i % Faces.Length];
            }
            _dots.triangles = triangles;
            _dots.bounds = new Bounds(Vector3.zero, Vector3.one * 200);
            _round = Ring();
            (_arc, _ring) = (XrRoom.Part("Teleport arc", null, _dots, _can), XrRoom.Part("Teleport ring", null, _round, _can));
            Hide();
        }

        /// <summary>The arc is seen.</summary>
        public bool Shown => _arc.enabled;

        /// <summary>Where a jump would end, in the pool's axes, or null.</summary>
        public (double X, double Z)? Spot { get; private set; }

        /// <summary>No arc.</summary>
        public void Hide()
        {
            Spot = null;
            (_arc.enabled, _ring.enabled) = (false, false);
        }

        /// <summary>Shows the arc along <paramref name="ray"/> up to the first solid thing; the player can stand at its end if <paramref name="free"/> says so. <paramref name="eyes"/>: the player's, for the ring.</summary>
        public void Show(Ray ray, System.Func<double, double, bool> free, Vector3 eyes)
        {
            var (from, way) = (ray.origin, ray.direction.normalized);
            var lands = TeleportArc.Fill(_path, from.x, from.y, from.z, way.x, way.y, way.z);
            var shown = _path.Count;
            for (var i = 1; i < _path.Count; i++)
            {
                if (Physics.Linecast(At(_path[i - 1]), At(_path[i]), out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    _path[i] = (hit.point.x, hit.point.y, hit.point.z);
                    lands = hit.point.y < GroundM;
                    shown = i + 1;
                    break;
                }
            }
            var end = _path[shown - 1];
            Spot = lands && free(end.X, -end.Z) ? (end.X, -end.Z) : ((double, double)?)null; // z the other way in the pool
            for (var i = 0; i < _points.Length; i++)
            {
                _points[i] = At(_path[Mathf.Min(i / 6, shown - 1)]) + Corners[i % 6] * DotM;
            }
            _dots.vertices = _points;
            (_arc.enabled, _ring.enabled) = (true, lands);
            var middle = new Vector3((float)end.X, 0.03f, (float)end.Z);
            _ring.transform.position = middle;
            Band((float)(Zones.BodyRadiusM - TeleportArc.RingBandM(Vector3.Distance(eyes, middle), eyes.y - middle.y)));
            _ring.sharedMaterial = _arc.sharedMaterial = Spot != null ? _can : _cannot;
        }

        /// <summary>Destroys what it made.</summary>
        public void Free()
        {
            SiteBuilder.DestroyNow(_dots);
            SiteBuilder.DestroyNow(_round);
            SiteBuilder.DestroyNow(_can);
            SiteBuilder.DestroyNow(_cannot);
            foreach (var part in new[] { _arc, _ring })
            {
                if (part != null) // when a scene goes, each may have gone before the rig, in any order
                {
                    SiteBuilder.DestroyNow(part.gameObject);
                }
            }
        }

        private static Vector3 At((double X, double Y, double Z) p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        // Flat on the ground, as wide as the body.
        private Mesh Ring()
        {
            var triangles = new int[RingSides * 6];
            for (var i = 0; i < RingSides; i++)
            {
                _band[2 * i + 1] = Way(i) * (float)Zones.BodyRadiusM;
                var (a, b) = (2 * i, 2 * (i + 1) % (2 * RingSides));
                var at = i * 6;
                (triangles[at], triangles[at + 1], triangles[at + 2]) = (a, a + 1, b);
                (triangles[at + 3], triangles[at + 4], triangles[at + 5]) = (b, a + 1, b + 1);
            }
            var mesh = new Mesh { name = "Teleport ring", vertices = _band, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 Way(int side) => new Vector3(Mathf.Sin(side * 2 * Mathf.PI / RingSides), 0, Mathf.Cos(side * 2 * Mathf.PI / RingSides));

        // The ring's inner edge.
        private void Band(float inner)
        {
            if (Mathf.Abs(inner - _inner) < 0.0005f)
            {
                return;
            }
            _inner = inner;
            for (var i = 0; i < RingSides; i++)
            {
                _band[2 * i] = Way(i) * inner;
            }
            _round.vertices = _band;
        }
    }
}

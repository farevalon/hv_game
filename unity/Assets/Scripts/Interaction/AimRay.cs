#nullable enable

using System.Collections.Generic;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The scene half of aiming (T-90): casts the ray from the camera centre through every collider (triggers
    /// included) and turns each hit into an <see cref="AimCandidate"/>, using the markers the builders put on the
    /// colliders (<see cref="StationTarget"/>, <see cref="StationLive"/>, <see cref="StationScreen"/>) and the station
    /// roots of the run. <see cref="Aiming.FirstInReach"/> then picks the aimed one. No rules here.
    /// </summary>
    public sealed class AimRay
    {
        /// <summary>Longest ray, metres: well beyond any reach, short enough to stay inside the site.</summary>
        public const float MaxDistanceM = 8f;

        /// <summary>
        /// The layer of a body that only pulls the camera in (the scene data's <c>camera_only</c>); without a name in the
        /// project's settings. Version 2 has nothing on it.
        /// </summary>
        public const int CameraOnlyLayer = 8;

        private const int Layers = Physics.DefaultRaycastLayers & ~(1 << CameraOnlyLayer);

        private readonly Dictionary<Transform, int> _stationRoots = new Dictionary<Transform, int>();
        private readonly Dictionary<GameObject, AimKind> _site = new Dictionary<GameObject, AimKind>();
        private readonly WorldAxes _axes;
        private RaycastHit[] _hits = new RaycastHit[32];

        /// <summary>
        /// Maps the run's built stations and site. The background live parts have no collider (they are no obstacle):
        /// they get a trigger collider and a <see cref="StationLive"/> with their index in the background list here,
        /// so the touch rule can reach them (main.js registers their meshes).
        /// </summary>
        public AimRay(IReadOnlyList<BuiltStation?> stations, BuiltSite? site)
        {
            _axes = WorldAxes.Pool;
            for (var i = 0; i < stations.Count; i++)
            {
                if (stations[i] is { } station)
                {
                    _stationRoots[station.Root.transform] = i;
                }
            }
            if (site == null)
            {
                return;
            }
            var live = 0;
            foreach (var (part, go) in site.Objects)
            {
                switch (part.Kind)
                {
                    case SitePartKind.Live:
                    {
                        if (go.GetComponent<Collider>() == null)
                        {
                            go.AddComponent<BoxCollider>().isTrigger = true;
                        }
                        var marker = go.GetComponent<StationLive>();
                        if (marker == null) // not ??: a missing component is a fake null in the Editor
                        {
                            marker = go.AddComponent<StationLive>();
                        }
                        marker.Index = live++;
                        marker.Label = part.Label ?? part.Name;
                        break;
                    }
                    case SitePartKind.Fence:
                    case SitePartKind.Gate:
                        _site[go] = AimKind.Fence;
                        break;
                    case SitePartKind.Structure:
                        _site[go] = part.Name == "Transformer tank" ? AimKind.Tank : AimKind.Mast;
                        break;
                    default:
                        _site[go] = AimKind.Ignore; // the ground: the ray passes it, as in main.js
                        break;
                }
            }
            Physics.SyncTransforms();
        }

        /// <summary>A run on the scene data: its colliders say themselves what they are (<see cref="AimMarker"/>).</summary>
        public AimRay(WorldAxes axes) => _axes = axes;

        /// <summary>The candidates along <paramref name="ray"/>, nearest first, with the collider of each.</summary>
        public IReadOnlyList<(AimCandidate Candidate, Collider Collider)> Cast(Ray ray)
        {
            int count;
            while ((count = Physics.RaycastNonAlloc(ray, _hits, MaxDistanceM, Layers,
                       QueryTriggerInteraction.Collide)) == _hits.Length)
            {
                _hits = new RaycastHit[_hits.Length * 2];
            }
            var result = new List<(AimCandidate, Collider)>(count);
            for (var i = 0; i < count; i++)
            {
                var hit = _hits[i];
                result.Add((Classify(hit.collider, hit.point, hit.distance), hit.collider));
            }
            result.Sort((a, b) => a.Item1.Distance.CompareTo(b.Item1.Distance));
            return result;
        }

        /// <summary>What <paramref name="collider"/> is for the aim (see <see cref="AimKind"/>); the point in the pool's axes.</summary>
        public AimCandidate Classify(Collider collider, Vector3 at, float distance)
        {
            var (x, z) = _axes.Ground(at.x, at.z);
            var point = (x, z);
            var go = collider.gameObject;
            var marker = go.GetComponent<AimMarker>();
            if (marker != null)
            {
                return marker.Candidate(x, z, distance);
            }
            if (collider.GetComponentInParent<FirstPersonPlayer>() != null)
            {
                return new AimCandidate(AimKind.Ignore, distance: distance);
            }
            var station = StationOf(go.transform);
            var live = go.GetComponent<StationLive>();
            if (live != null)
            {
                return new AimCandidate(AimKind.Live, station, live: live.Index, x: point.x, z: point.z, distance: distance);
            }
            if (station == null)
            {
                var kind = _site.TryGetValue(go, out var k) ? k : AimKind.Ignore;
                return new AimCandidate(kind, x: point.x, z: point.z, distance: distance);
            }
            var target = go.GetComponent<StationTarget>();
            if (target != null)
            {
                return new AimCandidate(AimKind.Target, station, target.TargetName, x: point.x, z: point.z, distance: distance);
            }
            if (go.GetComponent<StationScreen>() != null)
            {
                return new AimCandidate(AimKind.Screen, station, x: point.x, z: point.z, distance: distance);
            }
            return new AimCandidate(AimKind.Equipment, station, x: point.x, z: point.z, distance: distance);
        }

        private int? StationOf(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
            {
                if (_stationRoots.TryGetValue(p, out var index))
                {
                    return index;
                }
            }
            return null;
        }
    }
}

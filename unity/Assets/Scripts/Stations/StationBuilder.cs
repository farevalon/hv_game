#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// Builds a station (T-88) at runtime from a <see cref="StationPlan"/>: a root "Station &lt;case id&gt;" at the slot,
    /// turned by <c>facing_deg</c>, with one primitive per part in URP Simple Lit (v1's textured sets per
    /// <see cref="StationPart.Surface"/>, else the flat colour; T-264). Solid parts get box colliders
    /// (obstacles); targets, pick volumes, live parts and the SCADA screen get trigger colliders with a
    /// <see cref="StationTarget"/>, <see cref="StationLive"/> or <see cref="StationScreen"/> for the aim raycast (T-90);
    /// details get none. No rules: GameRunner (T-252) hands <see cref="BuiltStation.Data"/> to the rules' <c>Game</c>
    /// and calls <see cref="BuiltStation.ApplyEffect"/> when a step is done.
    /// </summary>
    public static class StationBuilder
    {
        private static readonly Dictionary<StationColour, Color32> Colours = new Dictionary<StationColour, Color32>
        {
            [StationColour.Cabinet] = new Color32(0xE6, 0xE8, 0xEA, 0xFF),
            [StationColour.CabinetDark] = new Color32(0x3A, 0x3F, 0x45, 0xFF),
            [StationColour.Live] = new Color32(0xD5, 0x5E, 0x00, 0xFF),
            [StationColour.Steel] = new Color32(0x8C, 0x91, 0x96, 0xFF),
            [StationColour.Yellow] = new Color32(0xF2, 0xC2, 0x00, 0xFF),
            [StationColour.Red] = new Color32(0xC6, 0x28, 0x28, 0xFF),
            [StationColour.Workwear] = new Color32(0x1F, 0x4E, 0x8C, 0xFF),
            [StationColour.Screen] = new Color32(0x1D, 0x35, 0x57, 0xFF),
            [StationColour.Smoke] = new Color32(0x55, 0x55, 0x55, 0xFF),
        };

        private static readonly Dictionary<SiteBuilder.MaterialKey, Material> Materials =
            new Dictionary<SiteBuilder.MaterialKey, Material>();

        /// <summary>Builds the station of <paramref name="kase"/> at <paramref name="slot"/>.</summary>
        public static BuiltStation Build(Case kase, Slot slot, Transform? parent = null) =>
            Build(StationPlan.For(kase, slot), parent);

        /// <summary>Builds the plan's parts under a new root GameObject and returns the built station.</summary>
        public static BuiltStation Build(StationPlan plan, Transform? parent = null)
        {
            var root = new GameObject($"Station {plan.Case.Id}");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.localPosition = new Vector3((float)plan.Slot.X, 0f, (float)plan.Slot.Z);
            root.transform.localRotation = Quaternion.Euler(0f, (float)plan.Slot.FacingDeg, 0f);
            var groups = new Dictionary<string, GameObject>();
            foreach (var g in plan.Groups)
            {
                var go = new GameObject(g.Name);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = ToVector(g.Position);
                groups[g.Name] = go;
            }
            var objects = new List<(StationPart Part, GameObject Object)>();
            var live = 0;
            foreach (var part in plan.Parts)
            {
                var holder = part.Group == null ? root.transform : groups[part.Group].transform;
                var go = Create(part, holder);
                if (part.Kind == StationPartKind.Live)
                {
                    var marker = go.AddComponent<StationLive>();
                    marker.Index = live++;
                    marker.Label = part.Label ?? part.Name;
                }
                else if (part.Kind is StationPartKind.Target or StationPartKind.Pick)
                {
                    go.AddComponent<StationTarget>().TargetName = part.Name;
                }
                else if (part.Kind == StationPartKind.Screen)
                {
                    go.AddComponent<StationScreen>();
                }
                objects.Add((part, go));
            }
            // Hidden groups after their parts exist (an inactive parent would still build them).
            foreach (var g in plan.Groups)
            {
                groups[g.Name].SetActive(g.Visible);
            }
            Physics.SyncTransforms();
            return new BuiltStation(plan, root, objects, groups);
        }

        private static GameObject Create(StationPart part, Transform parent)
        {
            GameObject go;
            if (part.Kind == StationPartKind.Pick)
            {
                go = new GameObject(part.Name); // invisible: only the pick volume
                go.AddComponent<BoxCollider>();
            }
            else
            {
                go = GameObject.CreatePrimitive(part.Shape == StationShape.Box ? PrimitiveType.Cube : PrimitiveType.Sphere);
                go.name = part.Name;
                var material = SiteBuilder.MaterialFor(part.Surface, Colours[part.Colour], part.Tiling, Materials,
                    part.Smoothness);
                if (material != null)
                {
                    go.GetComponent<Renderer>().sharedMaterial = material;
                }
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)part.X, (float)part.CentreY, (float)part.Z);
            // three.js Euler XYZ is the matrix product Rx * Ry * Rz (the same matrices in Unity's frame).
            var (rx, ry, rz) = part.Rotation;
            go.transform.localRotation = Quaternion.AngleAxis((float)(rx * Mathf.Rad2Deg), Vector3.right)
                * Quaternion.AngleAxis((float)(ry * Mathf.Rad2Deg), Vector3.up)
                * Quaternion.AngleAxis((float)(rz * Mathf.Rad2Deg), Vector3.forward);
            var size = new Vector3((float)part.W, (float)part.H, (float)part.D);
            var mesh = part.Kind == StationPartKind.Pick
                ? null
                : SiteBuilder.ShapeMesh(part.Mesh, part.W, part.H, part.D, part.Rounding);
            go.transform.localScale = mesh != null ? Vector3.one : size;
            var collider = go.GetComponent<Collider>();
            if (mesh != null)
            {
                // A generated mesh is drawn at its real size (T-276); the collider stays the part's box.
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                if (collider is BoxCollider box)
                {
                    box.center = Vector3.zero;
                    box.size = size;
                }
            }
            switch (part.Kind)
            {
                case StationPartKind.Solid:
                    break;
                case StationPartKind.Detail:
                    SiteBuilder.DestroyNow(collider);
                    break;
                default:
                    collider.isTrigger = true; // aimable, never an obstacle
                    break;
            }
            return go;
        }

        private static Vector3 ToVector((double X, double Y, double Z) p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        /// <summary>Moves or shows/hides a group as the effect says (visual only).</summary>
        internal static void Apply(StationEffect effect, GameObject group)
        {
            if (effect.MoveTo is { } to)
            {
                group.transform.localPosition = ToVector(to);
                group.transform.localRotation = Quaternion.identity;
            }
            if (effect.Visible is { } visible)
            {
                group.SetActive(visible);
            }
        }
    }

    /// <summary>A built station: its plan, root, the GameObject of each part and its groups.</summary>
    public sealed class BuiltStation
    {
        private readonly Dictionary<string, GameObject> _groups;

        internal BuiltStation(StationPlan plan, GameObject root, IReadOnlyList<(StationPart Part, GameObject Object)> objects,
            Dictionary<string, GameObject> groups)
        {
            Plan = plan;
            Root = root;
            Objects = objects;
            _groups = groups;
        }

        /// <summary>The plan the station was built from.</summary>
        public StationPlan Plan { get; }

        /// <summary>The root GameObject "Station &lt;case id&gt;".</summary>
        public GameObject Root { get; }

        /// <summary>Each part with its GameObject, in plan order.</summary>
        public IReadOnlyList<(StationPart Part, GameObject Object)> Objects { get; }

        /// <summary>The groups effects change (e.g. "Barrier", "Smoke").</summary>
        public IReadOnlyDictionary<string, GameObject> Groups => _groups;

        /// <summary>What the rules get about this station (<see cref="StationPlan.Data"/>).</summary>
        public StationData Data() => Plan.Data();

        /// <summary>Runs the visual effects of the step on <paramref name="target"/> (stations.js' <c>s.effects</c>).</summary>
        /// <returns>True if the target has an effect.</returns>
        public bool ApplyEffect(string target)
        {
            var any = false;
            foreach (var effect in Plan.Effects)
            {
                if (effect.Target == target)
                {
                    StationBuilder.Apply(effect, _groups[effect.Group]);
                    any = true;
                }
            }
            if (any)
            {
                Physics.SyncTransforms();
            }
            return any;
        }

        /// <summary>The GameObject of a step target, or null.</summary>
        public GameObject? Target(string name)
        {
            foreach (var (part, go) in Objects)
            {
                if (part.Kind is StationPartKind.Target or StationPartKind.Pick && part.Name == name)
                {
                    return go;
                }
            }
            return null;
        }
    }
}

#nullable enable

using System.Collections.Generic;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// Builds the greybox site (T-87) at runtime from a <see cref="SitePlan"/>: one primitive per part under a root
    /// "Site", flat URP Simple Lit colours, box colliders on solid parts (ground, fence, gate, structures) and none on the
    /// route line, insulators and live parts. Positions are the pool's x/z as Unity world x/z, the same frame as
    /// <see cref="FirstPersonPlayer"/>. No rules: GameRunner (T-252) hands <see cref="SitePlan.BackgroundLive"/> to the
    /// rules' <c>Game</c>.
    /// </summary>
    public static class SiteBuilder
    {
        // Colours: the route and live parts take docs/unity-ui.md's palette tokens (--accent-current, --zone-live);
        // neutral materials keep scene.js's colours (ground 0xb8b2a4, transformer RAL 7033 0x7d8c80, chain link
        // 0xc3c9ce, insulator 0x7a4a2a).
        private static readonly Dictionary<SitePartKind, Color32> Colours = new Dictionary<SitePartKind, Color32>
        {
            [SitePartKind.Ground] = new Color32(0xB8, 0xB2, 0xA4, 0xFF),
            [SitePartKind.Fence] = new Color32(0xC3, 0xC9, 0xCE, 0xFF),
            [SitePartKind.Gate] = new Color32(0x9E, 0x9E, 0x9E, 0xFF),
            [SitePartKind.Route] = new Color32(0xF0, 0xE4, 0x42, 0xFF),
            [SitePartKind.Structure] = new Color32(0x7D, 0x8C, 0x80, 0xFF),
            [SitePartKind.Insulator] = new Color32(0x7A, 0x4A, 0x2A, 0xFF),
            [SitePartKind.Live] = new Color32(0xD5, 0x5E, 0x00, 0xFF),
        };

        /// <summary>Colour of the surroundings outside the fence (a darker ground).</summary>
        private static readonly Color32 Surroundings = new Color32(0x8F, 0x8A, 0x7E, 0xFF);

        /// <summary>Builds the plan's parts under a new root GameObject "Site" and returns the built site.</summary>
        public static BuiltSite Build(SitePlan plan, Transform? parent = null)
        {
            var root = new GameObject("Site");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            var materials = new Dictionary<Color32, Material>();
            var objects = new List<(SitePart Part, GameObject Object)>();
            foreach (var part in plan.Parts)
            {
                var colour = part.Name == "Surroundings" ? Surroundings : Colours[part.Kind];
                objects.Add((part, Create(part, root.transform, MaterialFor(colour, materials))));
            }
            Physics.SyncTransforms();
            return new BuiltSite(plan, root, objects);
        }

        private static GameObject Create(SitePart part, Transform parent, Material? material)
        {
            var go = GameObject.CreatePrimitive(part.Shape == SiteShape.Box ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            go.name = part.Name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)part.X, (float)(part.Y + part.H / 2), (float)part.Z);
            go.transform.localRotation = Quaternion.Euler(0f, (float)part.YawDeg, 0f);
            // Unity's cylinder is 2 units high: half the height on y.
            var sy = part.Shape == SiteShape.Cylinder ? part.H / 2 : part.H;
            go.transform.localScale = new Vector3((float)part.W, (float)sy, (float)part.D);
            // Every solid part gets a box collider (the cylinder's capsule would round the post tops); others none.
            var primitiveCollider = go.GetComponent<Collider>();
            if (part.Shape == SiteShape.Cylinder || !part.Solid)
            {
                DestroyNow(primitiveCollider);
                if (part.Solid)
                {
                    go.AddComponent<BoxCollider>();
                }
            }
            if (material != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = material;
            }
            return go;
        }

        /// <summary>One material per colour, a copy of the greybox asset Resources/Greybox.mat (URP Simple Lit).</summary>
        internal static Material? MaterialFor(Color32 colour, Dictionary<Color32, Material> cache)
        {
            if (cache.TryGetValue(colour, out var material))
            {
                return material;
            }
            var template = DefaultMaterial();
            if (template == null)
            {
                return null;
            }
            material = new Material(template) { name = $"Site #{colour.r:X2}{colour.g:X2}{colour.b:X2}", color = colour };
            cache[colour] = material;
            return material;
        }

        /// <summary>The greybox material asset's path under <c>Assets/Resources</c> (URP Simple Lit, white).</summary>
        internal const string GreyboxResource = "Greybox";

        private static Material? _default;

        // T-260: a real asset, never the material CreatePrimitive assigns. In a player build that is the built-in
        // Default-Material, which URP cannot draw (magenta in WebGL); an asset in Resources is always in the build,
        // and with it its shader and the variants of its keyword set.
        private static Material? DefaultMaterial()
        {
            if (_default == null)
            {
                _default = Resources.Load<Material>(GreyboxResource);
                if (_default == null)
                {
                    Debug.LogError($"[Site] material Resources/{GreyboxResource} is missing: parts stay unshaded");
                }
            }
            return _default;
        }

        // Immediate also in play mode: the primitive's own collider must be gone before the site is used.
        internal static void DestroyNow(Object? o)
        {
            if (o != null)
            {
                Object.DestroyImmediate(o);
            }
        }
    }

    /// <summary>A built site: its plan, root and the GameObject of each part.</summary>
    public sealed class BuiltSite
    {
        internal BuiltSite(SitePlan plan, GameObject root, IReadOnlyList<(SitePart Part, GameObject Object)> objects)
        {
            Plan = plan;
            Root = root;
            Objects = objects;
        }

        /// <summary>The plan the site was built from.</summary>
        public SitePlan Plan { get; }

        /// <summary>The root GameObject "Site".</summary>
        public GameObject Root { get; }

        /// <summary>Each part with its GameObject, in plan order.</summary>
        public IReadOnlyList<(SitePart Part, GameObject Object)> Objects { get; }
    }
}

#nullable enable

using System.Collections.Generic;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// Builds the greybox site (T-87) at runtime from a <see cref="SitePlan"/>: one primitive per part under a root
    /// "Site", URP Simple Lit materials (v1's textured sets per <see cref="SitePart.Surface"/>, else the flat greybox
    /// colour; T-264), box colliders on solid parts (ground, fence, gate, structures) and none on the
    /// route line, insulators, radiators and live parts. v1's shapes (rounded housings, shed insulators, round bars;
    /// <see cref="SitePart.Mesh"/>) replace the primitive's mesh, drawn at real size; colliders stay the part's box. Positions are the pool's x/z as Unity world x/z, the same frame as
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
            [SitePartKind.Paving] = new Color32(0xA0, 0xA0, 0xA0, 0xFF),
            [SitePartKind.Detail] = new Color32(0x7D, 0x8C, 0x80, 0xFF), // the radiators: the tank's RAL 7033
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
            var materials = new Dictionary<MaterialKey, Material>();
            var objects = new List<(SitePart Part, GameObject Object)>();
            foreach (var part in plan.Parts)
            {
                var colour = part.Name == "Surroundings" ? Surroundings : Colours[part.Kind];
                objects.Add((part, Create(part, root.transform,
                    MaterialFor(part.Surface, colour, part.Tiling, materials))));
            }
            var props = BuildProps(plan, root.transform);
            Physics.SyncTransforms();
            return new BuiltSite(plan, root, objects, props);
        }

        private static readonly Dictionary<(Color32, Texture?), Material> PropMaterials =
            new Dictionary<(Color32, Texture?), Material>();

        /// <summary>
        /// v1's props (T-278, scene.js <c>placeProp</c>) under a child "Props": each glb from Resources (imported by
        /// glTFast, as the worker), scaled uniformly to its height, its footprint centred on (x, z) and its bottom on
        /// the ground, turned by its yaw. Drawn with greybox copies in each glTF material's colour (and base texture),
        /// never glTFast's shaders; colliders removed (decoration, as in v1). A missing model is skipped with a warning.
        /// </summary>
        private static List<(SiteProp Prop, GameObject Object)> BuildProps(SitePlan plan, Transform root)
        {
            var holder = new GameObject("Props");
            holder.transform.SetParent(root, false);
            var built = new List<(SiteProp, GameObject)>();
            foreach (var prop in plan.Props)
            {
                var place = PlaceProp(prop.Resource, holder.transform, prop.HeightM);
                if (place == null)
                {
                    continue;
                }
                place.transform.localPosition = new Vector3((float)prop.X, 0f, (float)prop.Z);
                place.transform.localRotation = Quaternion.Euler(0f, (float)prop.YawDeg, 0f);
                built.Add((prop, place));
            }
            return built;
        }

        /// <summary>
        /// One prop under <paramref name="parent"/>, standing at its origin: scaled, centred and recoloured as
        /// <see cref="BuildProps"/> says; null with a warning if the model is missing. <paramref name="halfTurn"/> turns the model
        /// by 180 degrees inside, as docs/scene-data.md (Models) wants it for what glTFast has read.
        /// </summary>
        internal static GameObject? PlaceProp(string resource, Transform parent, double heightM, bool halfTurn = false)
        {
            var prefab = Resources.Load<GameObject>(resource);
            if (prefab == null)
            {
                Debug.LogWarning($"[Site] prop Resources/{resource} not found (glTFast import missing?); skipped");
                return null;
            }
            var place = new GameObject(prefab.name);
            place.transform.SetParent(parent, false);
            var model = Object.Instantiate(prefab, place.transform, false);
            model.name = prefab.name;
            if (halfTurn)
            {
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
            }
            foreach (var c in model.GetComponentsInChildren<Collider>(true))
            {
                DestroyNow(c);
            }
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                RecolourWithGreybox(r, PropMaterials);
            }
            var size = LocalBounds(place.transform, renderers).size;
            if (size.y > 1e-6f)
            {
                model.transform.localScale *= (float)heightM / size.y;
            }
            var bounds = LocalBounds(place.transform, renderers);
            model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return place;
        }

        /// <summary>The renderers' bounds in <paramref name="frame"/>'s space (the eight corners of each world box).</summary>
        private static Bounds LocalBounds(Transform frame, Renderer[] renderers)
        {
            var first = true;
            var bounds = new Bounds();
            foreach (var r in renderers)
            {
                var b = r.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    var p = frame.InverseTransformPoint(corner);
                    if (first)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }
            return bounds;
        }

        /// <summary>
        /// The base colour of an imported material: glTFast's <c>baseColorFactor</c>, else URP's <c>_BaseColor</c> or
        /// the built-in <c>_Color</c>; null if it has none.
        /// </summary>
        internal static Color? BaseColourOf(Material m) =>
            m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor")
            : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor")
            : m.HasProperty("_Color") ? m.GetColor("_Color")
            : (Color?)null;

        /// <summary>The base colour texture of an imported material (glTFast's <c>baseColorTexture</c>), or null.</summary>
        internal static Texture? BaseTextureOf(Material m)
        {
            foreach (var name in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
            {
                if (m.HasProperty(name) && m.GetTexture(name) is { } texture && texture != null)
                {
                    return texture;
                }
            }
            return null;
        }

        /// <summary>
        /// Replaces each material of an imported model by a copy of the greybox asset in its base colour and base
        /// texture (one copy per colour and texture): one URP shader for the whole scene, never the importer's.
        /// </summary>
        internal static void RecolourWithGreybox(Renderer renderer, Dictionary<(Color32, Texture?), Material> cache)
        {
            var shared = renderer.sharedMaterials;
            for (var i = 0; i < shared.Length; i++)
            {
                var m = shared[i];
                var colour = m == null ? null : BaseColourOf(m);
                if (m == null || colour is not { } c)
                {
                    continue;
                }
                var texture = BaseTextureOf(m);
                var key = ((Color32)c, texture);
                if (!cache.TryGetValue(key, out var copy) || copy == null)
                {
                    var template = DefaultMaterial();
                    if (template == null)
                    {
                        continue;
                    }
                    copy = new Material(template) { name = $"Prop #{ColorUtility.ToHtmlStringRGB(c)}", color = c };
                    if (texture != null)
                    {
                        copy.mainTexture = texture;
                    }
                    cache[key] = copy;
                }
                shared[i] = copy;
            }
            renderer.sharedMaterials = shared;
        }

        private static GameObject Create(SitePart part, Transform parent, Material? material)
        {
            var go = GameObject.CreatePrimitive(part.Shape == SiteShape.Box ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            // (an insulator starts as a cylinder too; its lathe mesh replaces the primitive's below)
            go.name = part.Name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)part.X, (float)(part.Y + part.H / 2), (float)part.Z);
            go.transform.localRotation = Quaternion.Euler(0f, (float)part.YawDeg, 0f);
            var mesh = ShapeMesh(part.Mesh, part.W, part.H, part.D, part.Rounding);
            if (mesh != null)
            {
                // A generated mesh is drawn at its real size (T-276).
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.transform.localScale = Vector3.one;
            }
            else
            {
                // Unity's cylinder is 2 units high: half the height on y.
                var sy = part.Shape == SiteShape.Cylinder ? part.H / 2 : part.H;
                go.transform.localScale = new Vector3((float)part.W, (float)sy, (float)part.D);
            }
            // Every solid part gets a box collider (the cylinder's capsule would round the post tops); others none.
            var primitiveCollider = go.GetComponent<Collider>();
            if (part.Shape != SiteShape.Box || !part.Solid)
            {
                DestroyNow(primitiveCollider);
                if (part.Solid)
                {
                    go.AddComponent<BoxCollider>();
                }
            }
            if (mesh != null && go.TryGetComponent<BoxCollider>(out var box))
            {
                // The collider stays the part's box, whatever the mesh draws inside it.
                box.center = Vector3.zero;
                box.size = new Vector3((float)part.W, (float)part.H, (float)part.D);
            }
            if (material != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = material;
            }
            return go;
        }

        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        /// <summary>
        /// The generated mesh of a part of size w × h × d (one per kind and size, shared), or null for
        /// <see cref="PartMesh.Primitive"/>, which keeps the primitive's own mesh.
        /// </summary>
        internal static Mesh? ShapeMesh(PartMesh kind, double w, double h, double d, double rounding)
        {
            if (kind == PartMesh.Primitive)
            {
                return null;
            }
            var key = System.FormattableString.Invariant($"{kind} {w:R} {h:R} {d:R} {rounding:R}");
            if (Meshes.TryGetValue(key, out var mesh) && mesh != null)
            {
                return mesh;
            }
            var data = kind switch
            {
                PartMesh.Rounded => ShapeMeshes.RoundedBox(w, h, d, rounding),
                PartMesh.Box => ShapeMeshes.Box(w, h, d),
                PartMesh.Cylinder => ShapeMeshes.Cylinder(w, h, d),
                PartMesh.Insulator => ShapeMeshes.Insulator(w / 2, h),
                _ => throw new System.ArgumentOutOfRangeException(nameof(kind), kind, null),
            };
            mesh = data.ToMesh(key);
            Meshes[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// One material per (surface, tint, tiling): a copy of the surface's asset in <c>Resources/Materials</c> (URP
        /// Simple Lit with v1's texture set) or of the greybox asset <c>Resources/Greybox.mat</c>, tinted with the
        /// surface's fixed tint (<see cref="Surfaces.LinearTint"/>) or else <paramref name="colour"/>, its texture
        /// repeated <paramref name="tiling"/> times across the part (all maps share <c>_BaseMap</c>'s tiling), with the
        /// asset's smoothness unless <paramref name="smoothness"/> gives the part's own (T-279: v1's per-material
        /// roughness; Simple Lit reads it from <c>_SpecColor.a</c>, so both are set).
        /// </summary>
        internal static Material? MaterialFor(Surface surface, Color32 colour, (double U, double V) tiling,
            Dictionary<MaterialKey, Material> cache, double? smoothness = null)
        {
            var tint = Tint(surface, colour);
            var scale = new Vector2((float)tiling.U, (float)tiling.V);
            var key = new MaterialKey(surface, tint, scale, smoothness);
            if (cache.TryGetValue(key, out var material))
            {
                return material;
            }
            var template = Template(surface);
            if (template == null)
            {
                return null;
            }
            material = new Material(template)
            {
                name = $"Site {surface} #{ColorUtility.ToHtmlStringRGB(tint)} {scale.x}x{scale.y}",
                color = tint,
            };
            if (surface != Surface.Greybox)
            {
                material.mainTextureScale = scale;
            }
            if (smoothness is { } s)
            {
                material.SetFloat("_Smoothness", (float)s);
                var spec = material.GetColor("_SpecColor");
                spec.a = (float)s;
                material.SetColor("_SpecColor", spec);
            }
            cache[key] = material;
            return material;
        }

        /// <summary>One flat-colour greybox material per colour (the aim highlight): <see cref="Surface.Greybox"/>.</summary>
        internal static Material? MaterialFor(Color32 colour, Dictionary<Color32, Material> cache)
        {
            if (cache.TryGetValue(colour, out var material))
            {
                return material;
            }
            material = MaterialFor(Surface.Greybox, colour, (1, 1), new Dictionary<MaterialKey, Material>());
            if (material != null)
            {
                cache[colour] = material;
            }
            return material;
        }

        /// <summary>
        /// The tint of a part: the surface's fixed linear tint as a colour property value (material colours are sRGB,
        /// Unity converts them to linear in the project's linear colour space), else the part's own colour.
        /// </summary>
        internal static Color Tint(Surface surface, Color32 colour)
        {
            if (Surfaces.LinearTint(surface) is { } t)
            {
                return new Color(Mathf.LinearToGammaSpace((float)t.R), Mathf.LinearToGammaSpace((float)t.G),
                    Mathf.LinearToGammaSpace((float)t.B), 1f);
            }
            return colour;
        }

        /// <summary>The cache key of <see cref="MaterialFor"/>.</summary>
        internal readonly struct MaterialKey : System.IEquatable<MaterialKey>
        {
            public MaterialKey(Surface surface, Color tint, Vector2 tiling, double? smoothness = null)
            {
                Surface = surface;
                Tint = tint;
                Tiling = tiling;
                Smoothness = smoothness;
            }

            public Surface Surface { get; }

            public Color Tint { get; }

            public Vector2 Tiling { get; }

            public double? Smoothness { get; }

            public bool Equals(MaterialKey other) =>
                Surface == other.Surface && Tint.Equals(other.Tint) && Tiling.Equals(other.Tiling)
                && Smoothness == other.Smoothness;

            public override bool Equals(object? obj) => obj is MaterialKey other && Equals(other);

            public override int GetHashCode() => System.HashCode.Combine(Surface, Tint, Tiling, Smoothness);
        }

        private static readonly Dictionary<Surface, Material?> Textured = new Dictionary<Surface, Material?>();

        // The textured surfaces' assets in Resources (always in the player build, with their textures, shader and
        // keyword variants); a missing one falls back to the greybox, never to CreatePrimitive's default material.
        private static Material? Template(Surface surface)
        {
            var resource = Surfaces.Resource(surface);
            if (resource == null)
            {
                return DefaultMaterial();
            }
            if (!Textured.TryGetValue(surface, out var material))
            {
                material = Resources.Load<Material>(resource);
                if (material == null)
                {
                    Debug.LogError($"[Site] material Resources/{resource} is missing: {surface} parts stay greybox");
                }
                Textured[surface] = material;
            }
            return material != null ? material : DefaultMaterial();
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
        internal BuiltSite(SitePlan plan, GameObject root, IReadOnlyList<(SitePart Part, GameObject Object)> objects,
            IReadOnlyList<(SiteProp Prop, GameObject Object)> props)
        {
            Plan = plan;
            Root = root;
            Objects = objects;
            Props = props;
        }

        /// <summary>The plan the site was built from.</summary>
        public SitePlan Plan { get; }

        /// <summary>The root GameObject "Site".</summary>
        public GameObject Root { get; }

        /// <summary>Each part with its GameObject, in plan order.</summary>
        public IReadOnlyList<(SitePart Part, GameObject Object)> Objects { get; }

        /// <summary>Each placed prop with its GameObject (under the child "Props"); a prop whose model is missing is left out.</summary>
        public IReadOnlyList<(SiteProp Prop, GameObject Object)> Props { get; }
    }
}

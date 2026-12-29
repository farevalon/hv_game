#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The closed van beside the gate (<see cref="Van"/>, T-450): one mesh for each finish. Its lamps are on while it waits in the storm; light behind the windows
    /// shows that someone is in it. Both change slowly and lie far below a flash. For the eye only: its box is a <see cref="SceneBody"/>.
    /// </summary>
    public sealed class VanView : MonoBehaviour
    {
        /// <summary>From dark to lit, seconds.</summary>
        public const float SwitchSeconds = 1.2f;

        private static readonly int Emission = Shader.PropertyToID("_EmissionColor"), Smoothness = Shader.PropertyToID("_Smoothness"), Metallic = Shader.PropertyToID("_Metallic");

        private readonly List<(Material Material, Color Glow)> _lamps = new List<(Material, Color)>();
        private readonly List<Object> _made = new List<Object>();
        private (Material Material, Color Glow)? _glass;
        private float _on, _inside;

        /// <summary>The lamps are to be on.</summary>
        public bool Lamps { get; set; }

        /// <summary>Someone sits in it: light behind the windows.</summary>
        public bool Lived { get; set; }

        /// <summary>How bright the lamps and the windows are, 0-1.</summary>
        public (float Lamps, float Windows) Lit => (_on, _inside);

        /// <summary>The van of <paramref name="shelter"/> under a new object "Van".</summary>
        internal static VanView Build(Shelter shelter, SceneLooks looks, Transform parent)
        {
            var van = Van.Of(shelter);
            var root = SceneView.Holder("Van", parent);
            SceneView.Put(root, van.Pose);
            var view = root.gameObject.AddComponent<VanView>();
            var paint = new Texture2D(ColourSheet.Width, ColourSheet.Height, TextureFormat.RGBA32, false) { name = "Van", wrapMode = TextureWrapMode.Clamp };
            paint.SetPixelData(van.Colours.Paint(), 0);
            paint.Apply(false, true);
            view._made.Add(paint);
            foreach (var pair in van.Meshes)
            {
                var mesh = SceneView.ToMesh(pair.Key.ToString(), pair.Value);
                view._made.Add(mesh);
                SceneView.Renderer(mesh.name, root, mesh).sharedMaterial = view.MaterialOf(pair.Key, looks, paint);
            }
            view.Step(0);
            return view;
        }

        /// <summary><paramref name="dt"/> seconds on.</summary>
        public void Step(float dt)
        {
            _on = Mathf.MoveTowards(_on, Lamps ? 1 : 0, dt / SwitchSeconds);
            _inside = Mathf.MoveTowards(_inside, Lived ? 1 : 0, dt / SwitchSeconds);
            foreach (var (material, glow) in _lamps)
            {
                material.SetColor(Emission, glow * _on);
            }
            if (_glass is { } glass)
            {
                glass.Material.SetColor(Emission, glass.Glow * _inside);
            }
        }

        private void Update() => Step(Lived ? Time.deltaTime : SceneView.PlaySeconds); // in the van the question is open and the storm goes on

        // Lamps and windows always glow, if only in black: another shader variant would be built when they go on.
        private Material? MaterialOf(VanFinish finish, SceneLooks looks, Texture paint)
        {
            var (colour, glow, energy, roughness) = finish switch
            {
                VanFinish.Paint => ("#ffffff", null, 0f, 0.28f),
                VanFinish.Glass => ("#1a2329", "#ffd9a0", 0.5f, 0.06f),
                VanFinish.HeadLamp => ("#c9d2d8", "#fff3dc", 1.6f, 0.12f),
                VanFinish.TailLamp => ("#8e1414", "#ff2a1c", 0.9f, 0.2f),
                _ => ("#ffffff", (string?)null, 0f, 0.7f),
            };
            var material = looks.Own($"Van {finish}", glow == null ? SceneSurfaces.Surface : SceneSurfaces.Shining);
            if (material == null)
            {
                return null;
            }
            material.SetFloat(Smoothness, 1 - roughness);
            material.SetFloat(Metallic, 0);
            if (glow == null)
            {
                material.mainTexture = paint; // its colours have the tone curve already
                material.mainTextureScale = Vector2.one;
                material.color = Color.white;
                return material;
            }
            var own = SceneLooks.Colour(colour).linear;
            material.color = new Color((float)ToneMap.Dark(own.r), (float)ToneMap.Dark(own.g), (float)ToneMap.Dark(own.b)).gamma;
            var lit = (material, SceneLooks.Colour(glow).linear * energy); // an HDR property: Unity does not convert it
            if (finish == VanFinish.Glass)
            {
                _glass = lit;
            }
            else
            {
                _lamps.Add(lit);
            }
            return material;
        }

        private void OnDestroy()
        {
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }
    }
}

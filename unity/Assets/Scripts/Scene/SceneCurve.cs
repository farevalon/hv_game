#nullable enable

using System;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HvGame.Game
{
    /// <summary>
    /// Gives the cameras of the desktop version the curve of <see cref="ToneMap"/> (T-475): the renderer has none like it, but it looks colours up in a picture of a
    /// volume (<see cref="ColorLookup"/>) after its own curve, which <c>Settings/DesktopVolume.asset</c> turns off. That step takes light from 0 to 1, as version 3's
    /// frame does, and needs no shader variant of its own.
    /// </summary>
    internal sealed class SceneCurve : MonoBehaviour
    {
        private VolumeProfile? _profile;
        private Texture2D? _table;
        private ColorLookup? _lookup;

        /// <summary>The renderer takes the curve; it silently draws without one that it does not like.</summary>
        public bool Works => _lookup != null && _lookup.IsActive() && _lookup.ValidateLUT();

        /// <summary>The curve under <paramref name="parent"/>, for as long as that exists.</summary>
        public static SceneCurve Build(Transform parent)
        {
            var holder = new GameObject("Tone curve");
            holder.transform.SetParent(parent, false);
            var made = holder.AddComponent<SceneCurve>();
            made._table = Picture();
            made._profile = ScriptableObject.CreateInstance<VolumeProfile>();
            made._profile.name = "Tone curve";
            made._lookup = made._profile.Add<ColorLookup>();
            made._lookup.texture.Override(made._table);
            made._lookup.contribution.Override(1);
            var volume = holder.AddComponent<Volume>(); // on layer 0, which every camera's volumes come from
            (volume.isGlobal, volume.priority) = (true, 1);
            volume.sharedProfile = made._profile;
            if (UniversalRenderPipeline.asset != null && !made.Works)
            {
                Debug.LogError("[Scene] the renderer does not take the tone curve: the colours are pale");
            }
            return made;
        }

        /// <summary><see cref="ToneMap.Table"/> as the renderer wants it: a strip of squares, its numbers as they are.</summary>
        internal static Texture2D Picture()
        {
            const int side = ToneMap.TableSide;
            var table = new Texture2D(side * side, side, TextureFormat.RGBAHalf, false, true)
            {
                name = "Tone curve",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
            };
            table.SetPixels(Array.ConvertAll(ToneMap.Table(), c => new Color((float)c.X, (float)c.Y, (float)c.Z, 1)));
            table.Apply(false, true);
            return table;
        }

        private void OnDestroy()
        {
            SiteBuilder.DestroyNow(_profile);
            SiteBuilder.DestroyNow(_table);
        }
    }
}

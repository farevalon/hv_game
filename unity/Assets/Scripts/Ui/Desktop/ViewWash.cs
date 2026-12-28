#nullable enable

using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The colours over the whole view (T-418): a short red one at a violation (<see cref="ViolationFlash"/>, at most one a
    /// second) and the glow of a fire around the edge (<see cref="HeatGlow"/>). Below every panel; display only.
    /// </summary>
    internal sealed class ViewWash : VisualElement
    {
        private const int Size = 64;

        private readonly VisualElement _alarm, _heat;
        private readonly Texture2D _edge;

        /// <summary>The empty wash.</summary>
        public ViewWash()
        {
            name = "view-wash";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-layer");
            _heat = Dt.Box("dt-layer dt-wash", "heat").In(this);
            _alarm = Dt.Box("dt-layer dt-wash", "violation").In(this);
            Dt.Fill(_alarm, ViolationFlash.Token);
            _edge = Edge();
            _heat.style.backgroundImage = new StyleBackground(_edge);
            _heat.style.unityBackgroundImageTintColor = PictogramView.InkOf(Palette.Token(HeatGlow.Token));
            Show(0, 0);
        }

        /// <summary>Shows both, 0..1.</summary>
        public void Show(double alarm, double heat)
        {
            Set(_alarm, (float)alarm);
            Set(_heat, (float)heat);
        }

        /// <summary>Lets go of the picture.</summary>
        public void Free() => SiteBuilder.DestroyNow(_edge);

        private static void Set(VisualElement part, float opacity)
        {
            Dt.Show(part, opacity > 0.001f);
            part.style.opacity = opacity;
        }

        /// <summary>White, clear in the middle and full at the corners.</summary>
        private static Texture2D Edge()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Heat edge", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Size * Size];
            for (var i = 0; i < pixels.Length; i++)
            {
                var x = (i % Size + 0.5f) / Size * 2 - 1;
                var y = (i / Size + 0.5f) / Size * 2 - 1;
                var far = Mathf.Sqrt(x * x + y * y);
                pixels[i] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0, 1, (far - 0.55f) / 0.75f)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }
    }
}

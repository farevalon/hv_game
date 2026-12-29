#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The thermographic camera's live viewfinder (C12; <see cref="ViewfinderModel"/>, T-418): the heat map with the spot
    /// meter, the phases, the readings and the colour scale, at the right edge below the status panel.
    /// </summary>
    internal sealed class ViewfinderPanel : VisualElement
    {
        private const float Unit = 0.52f; // panel units per pixel of the 480 x 360 canvas: 250 x 187
        private const float Frame = 5; // .dt-viewfinder's border, around the picture

        private readonly VisualElement _heat, _band, _scale, _texts;
        private readonly Texture2D _map, _colours;

        /// <summary>The hidden viewfinder.</summary>
        public ViewfinderPanel()
        {
            name = "viewfinder";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-viewfinder");
            Dt.Fill(this, "panel");
            var (w, h) = ViewfinderModel.Cells;
            _map = Picture(w, h);
            _colours = Picture(1, 256);
            var colours = new byte[256 * 3];
            for (var y = 0; y < 256; y++)
            {
                ViewfinderModel.ColourAt(1 - y / 255.0).CopyTo(colours, y * 3);
            }
            Fill(_colours, colours);
            float imageW = ViewfinderModel.ImageWidth, height = ViewfinderModel.Height;
            _heat = Place(new VisualElement(), 0, 0, imageW, height);
            _heat.style.backgroundImage = new StyleBackground(_map);
            var spot = Place(new VisualElement(), imageW / 2 - 14, height / 2 - 14, 28, 28);
            spot.AddToClassList("dt-viewfinder-spot");
            _band = Place(new VisualElement(), 0, height - 36 - Thermal.ReadoutFontPx - 4, imageW, Thermal.ReadoutFontPx + 10);
            _band.AddToClassList("dt-viewfinder-band");
            _scale = Place(new VisualElement(), imageW + 8, 30, 16, height - 60);
            _scale.style.backgroundImage = new StyleBackground(_colours);
            _texts = Dt.Box("dt-layer").In(this);
            style.width = ViewfinderModel.Width * Unit + 2 * Frame;
            style.height = height * Unit + 2 * Frame;
            Dt.Show(this, false);
        }

        /// <summary>The texts shown.</summary>
        public IReadOnlyList<ViewfinderLine> Lines { get; private set; } = Array.Empty<ViewfinderLine>();

        /// <summary>
        /// Shows <paramref name="view"/>, or hides the viewfinder for null; <paramref name="differences"/>: without temperatures
        /// (<see cref="ViewfinderModel.OnlyDifferences"/>).
        /// </summary>
        public void Show(ViewfinderView? view, bool differences = false)
        {
            Dt.Show(this, view != null);
            if (view == null)
            {
                return;
            }
            Fill(_map, ViewfinderModel.HeatMap(view));
            Lines = differences ? ViewfinderModel.Differences(view) : ViewfinderModel.Lines(view);
            Dt.Show(_band, Lines.Any(l => l.Row));
            for (var i = 0; i < Lines.Count; i++)
            {
                var line = Lines[i];
                var label = i < _texts.childCount ? (Label)_texts[i] : Text();
                label.text = line.Text;
                label.style.fontSize = Mathf.Max(11, line.Px * Unit);
                label.style.left = (float)line.X * Unit;
                label.style.top = (float)line.Y * Unit; // the baseline: the label ends a little below it
                label.style.translate = new Translate(Length.Percent(line.Centred ? -50 : 0), Length.Percent(-80));
                Dt.Ink(label, line.Token);
            }
            while (_texts.childCount > Lines.Count)
            {
                _texts.RemoveAt(_texts.childCount - 1);
            }
        }

        /// <summary>Lets go of the pictures.</summary>
        public void Free()
        {
            SiteBuilder.DestroyNow(_map);
            SiteBuilder.DestroyNow(_colours);
        }

        private Label Text()
        {
            var label = Dt.Text("", Dt.Small, bold: true, wrap: false).In(_texts, "dt-viewfinder-text");
            label.style.position = Position.Absolute;
            return label;
        }

        private VisualElement Place(VisualElement part, float x, float y, float w, float h)
        {
            part.pickingMode = PickingMode.Ignore;
            part.style.position = Position.Absolute;
            part.style.left = x * Unit;
            part.style.top = y * Unit;
            part.style.width = w * Unit;
            part.style.height = h * Unit;
            Add(part);
            return part;
        }

        internal static Texture2D Picture(int w, int h) => new Texture2D(w, h, TextureFormat.RGB24, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        /// <summary>Writes RGB rows from the top; a texture's first row is the lowest.</summary>
        internal static void Fill(Texture2D texture, byte[] rgb)
        {
            var row = texture.width * 3;
            var turned = new byte[rgb.Length];
            for (var y = 0; y < texture.height; y++)
            {
                Array.Copy(rgb, y * row, turned, (texture.height - 1 - y) * row, row);
            }
            texture.SetPixelData(turned, 0);
            texture.Apply(false);
        }
    }

    /// <summary>
    /// The heat picture of the overheated joint (C06, <c>Thermal.Thermogram</c>) for the station's effect that shows it. The
    /// station's builder puts it on its surface.
    /// </summary>
    public static class ThermogramPicture
    {
        /// <summary>Its size, pixels.</summary>
        public const int Width = 96, Height = 160;

        /// <summary>The picture as RGB bytes, row by row from the top.</summary>
        public static byte[] Pixels()
        {
            var thermogram = Thermal.Thermogram;
            var rgb = new byte[Width * Height * 3];
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var celsius = Thermal.TemperatureAt((x + 0.5) / Width, (y + 0.5) / Height);
                    ViewfinderModel.ColourAt(thermogram.Norm(celsius)).CopyTo(rgb, (y * Width + x) * 3);
                }
            }
            return rgb;
        }

        /// <summary>A new texture with the picture; the caller destroys it.</summary>
        public static Texture2D Create()
        {
            var texture = ViewfinderPanel.Picture(Width, Height);
            texture.name = "Thermogram";
            ViewfinderPanel.Fill(texture, Pixels());
            return texture;
        }
    }
}

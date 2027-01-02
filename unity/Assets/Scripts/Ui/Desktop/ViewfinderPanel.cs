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
    /// The thermographic camera's live viewfinder (<see cref="ViewfinderModel"/>, T-418), at the right edge below the status panel: the heat of the
    /// whole site (<see cref="HeatView"/>, T-445), over it C12's measured joints with the spot meter and their readings, and the colour scale.
    /// </summary>
    internal sealed class ViewfinderPanel : VisualElement
    {
        private const float Unit = (float)(ViewfinderModel.HeightShare * DesktopWindow.MinHeight / ViewfinderModel.Height); // panel units per pixel of the canvas: 326 x 245
        private const float SmallestPx = 14; // as every text of the panels (Desktop.uss); Godot's are 9.5 to 13.6 at 1280 x 720
        private const float Frame = 5; // .dt-viewfinder's border, around the picture

        private readonly VisualElement _site, _heat, _spot, _band, _scale, _texts;
        private readonly Texture2D _map, _joints, _colours;
        private readonly byte[] _rgb = new byte[ViewfinderModel.Cells.X * ViewfinderModel.Cells.Y * 3]; // written again every frame
        private readonly byte[] _rgba = new byte[ViewfinderModel.Cells.X * ViewfinderModel.Cells.Y * 4], _row = new byte[ViewfinderModel.Cells.X * 4];
        private RenderTexture? _picture;

        /// <summary>The hidden viewfinder.</summary>
        public ViewfinderPanel()
        {
            name = "viewfinder";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-viewfinder");
            Dt.Fill(this, "panel");
            var (w, h) = ViewfinderModel.Cells;
            _map = Picture(w, h);
            _joints = Picture(w, h, TextureFormat.RGBA32);
            _colours = Picture(1, 256);
            var colours = new byte[256 * 3];
            for (var y = 0; y < 256; y++)
            {
                ViewfinderModel.ColourAt(1 - y / 255.0).CopyTo(colours, y * 3);
            }
            Fill(_colours, colours);
            float imageW = ViewfinderModel.ImageWidth, height = ViewfinderModel.Height;
            _site = Place(new VisualElement(), 0, 0, imageW, height);
            _heat = Place(new VisualElement(), 0, 0, imageW, height);
            _spot = Place(new VisualElement(), imageW / 2 - 14, height / 2 - 14, 28, 28);
            _spot.AddToClassList("dt-viewfinder-spot");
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
        /// (<see cref="ViewfinderModel.OnlyDifferences"/>); <paramref name="site"/>: the picture of the whole site, or null for the joints alone.
        /// </summary>
        public void Show(ViewfinderView? view, bool differences = false, HeatView? site = null)
        {
            Dt.Show(this, view != null);
            if (view == null)
            {
                return;
            }
            var picture = site != null ? site.Picture : null; // none without a graphics card
            if (_picture != picture)
            {
                _picture = picture;
                _site.style.backgroundImage = picture != null ? new StyleBackground(Background.FromRenderTexture(picture)) : new StyleBackground(StyleKeyword.None);
            }
            // There is something to measure only at C12's joints, and nothing through heavy rain.
            var measures = picture == null || (!site!.Veiled && ViewfinderModel.ShowsJoint(view));
            Dt.Show(_heat, measures);
            Dt.Show(_spot, measures);
            if (measures)
            {
                var texture = picture == null ? _map : _joints;
                Fill(texture, picture == null ? ViewfinderModel.HeatMap(view, _rgb) : ViewfinderModel.Joints(view, _rgba), _row);
                _heat.style.backgroundImage = new StyleBackground(texture);
            }
            // The tags are kept apart as wide as they are drawn here.
            static double Wide(string text, double px) => HvGame.Rules.Thermal.EstimateTextWidth(text, Math.Max(px, SmallestPx / Unit));
            Lines = !measures ? ViewfinderModel.SiteLines(view, site!.Veiled) : differences ? ViewfinderModel.Differences(view, Wide) : ViewfinderModel.Lines(view, Wide);
            Dt.Show(_band, Lines.Any(l => l.Row));
            for (var i = 0; i < Lines.Count; i++)
            {
                var line = Lines[i];
                var label = i < _texts.childCount ? (Label)_texts[i] : Text();
                label.text = Wording.Of(line.Text);
                label.style.fontSize = Mathf.Max(SmallestPx, line.Px * Unit);
                // The scale's words stand in the column of its numbers: larger than in Godot, "cold" would touch the hint.
                label.style.left = (float)(line.X >= ViewfinderModel.ImageWidth ? ViewfinderModel.ImageWidth + 30 : line.X) * Unit;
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
            SiteBuilder.DestroyNow(_joints);
            SiteBuilder.DestroyNow(_colours);
        }

        private Label Text()
        {
            var label = Dt.Text("", Dt.Small, wrap: false).In(_texts, "dt-viewfinder-text");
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

        internal static Texture2D Picture(int w, int h, TextureFormat format = TextureFormat.RGB24) => new Texture2D(w, h, format, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        /// <summary>
        /// Writes the pixels, given row by row from the top; a texture's first row is the lowest, so they are turned over in place. <paramref name="spare"/>: room
        /// for a row, for who writes every frame.
        /// </summary>
        internal static void Fill(Texture2D texture, byte[] pixels, byte[]? spare = null)
        {
            var row = pixels.Length / texture.height;
            spare ??= new byte[row];
            for (int top = 0, low = texture.height - 1; top < low; top++, low--)
            {
                Array.Copy(pixels, top * row, spare, 0, row);
                Array.Copy(pixels, low * row, pixels, top * row, row);
                Array.Copy(spare, 0, pixels, low * row, row);
            }
            texture.SetPixelData(pixels, 0);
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

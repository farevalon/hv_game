#nullable enable

using System;
using System.Collections.Generic;
using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// Shows the picture of an item (<see cref="Pictograms"/>, T-396) at the screen's own pixels: rendered once per picture and size,
    /// then a texture. A larger window (the content scale) gets a new one.
    /// </summary>
    public partial class PictogramView : Control
    {
        private const int MostCached = 256; // a window dragged larger asks for every size on its way

        private static readonly Dictionary<(string Id, bool Unsuitable, int Pixels), ImageTexture> Cache = new();

        private string? _id;
        private bool _unsuitable;
        private Viewport? _view;
        private ImageTexture? _texture; // the canvas does not keep it alive when the cache lets go

        /// <summary>A picture of 48 units.</summary>
        public PictogramView() : this(48) { }

        /// <summary>A picture of <paramref name="size"/> units.</summary>
        public PictogramView(float size)
        {
            CustomMinimumSize = new Vector2(size, size);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        /// <summary>Show the picture of item <paramref name="id"/>; the same one again costs nothing.</summary>
        public void Set(string? id, bool unsuitable = false)
        {
            if (id != _id || unsuitable != _unsuitable)
            {
                (_id, _unsuitable) = (id, unsuitable);
                QueueRedraw();
            }
        }

        /// <summary>Releases the textures (<c>Run.Shutdown</c>).</summary>
        public static void Clear() => Cache.Clear();

        /// <inheritdoc/>
        public override void _EnterTree()
        {
            _view = GetViewport();
            _view.SizeChanged += QueueRedraw;
        }

        /// <inheritdoc/>
        public override void _ExitTree()
        {
            if (_view != null)
            {
                _view.SizeChanged -= QueueRedraw;
                _view = null;
            }
        }

        /// <inheritdoc/>
        public override void _Draw()
        {
            var size = Mathf.Min(Size.X, Size.Y);
            var pixels = Mathf.RoundToInt(size * GetViewport().GetFinalTransform().Scale.X);
            if (pixels > 0)
            {
                _texture = Texture(_id, _unsuitable, pixels);
                DrawTextureRect(_texture, new Rect2(0, 0, size, size), false);
            }
        }

        /// <summary>The picture of <paramref name="id"/> with <paramref name="pixels"/> to a side.</summary>
        public static ImageTexture Texture(string? id, bool unsuitable, int pixels)
        {
            var key = (Pictograms.Has(id) ? id! : "", unsuitable, pixels);
            if (!Cache.TryGetValue(key, out var texture))
            {
                using var image = new Image();
                var error = image.LoadSvgFromString(Pictograms.Svg(id, pixels, unsuitable));
                if (error != Error.Ok)
                {
                    throw new InvalidOperationException($"the picture of '{id}' did not load: {error}");
                }
                if (Cache.Count >= MostCached)
                {
                    Cache.Clear();
                }
                Cache[key] = texture = ImageTexture.CreateFromImage(image);
            }
            return texture;
        }
    }
}

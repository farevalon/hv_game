#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;

namespace HvGame.World
{
    /// <summary>
    /// The Guide-me markers above the stations (T-369; guide.js <c>GuideMarkers</c>): discs that face the camera and
    /// show through walls, with the labels of <c>UiFlow.GuideLabels</c>. Display only: no colliders, never aimed at.
    /// </summary>
    public partial class GuideMarkers : Node3D
    {
        private const int DiscPriority = 10; // over the scene: disc, ring, then the tick, cross or number
        private const int LayerCount = 3;

        private readonly List<Marker> _markers = new();
        private readonly Dictionary<string, List<StandardMaterial3D>> _discs = new();

        /// <summary>One hidden marker per place of <paramref name="spots"/> (route order).</summary>
        public static GuideMarkers At(IReadOnlyList<(double X, double Y, double Z)> spots)
        {
            var all = new GuideMarkers { Name = "GuideMarkers" };
            for (var i = 0; i < spots.Count; i++)
            {
                var (x, y, z) = spots[i];
                var root = new Node3D { Name = $"Guide {i}", Position = new Vector3((float)x, (float)y, (float)z), Visible = false };
                var layers = new List<MeshInstance3D>();
                for (var k = 0; k < LayerCount; k++)
                {
                    layers.Add(new MeshInstance3D { Name = $"Layer {k}", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                    root.AddChild(layers[k]);
                }
                var number = new Label3D
                {
                    Name = "Number",
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                    NoDepthTest = true,
                    RenderPriority = DiscPriority + LayerCount,
                    OutlineSize = 0,
                    FontSize = 96,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                root.AddChild(number);
                all.AddChild(root);
                all._markers.Add(new Marker(root, layers, number, (float)y));
            }
            return all;
        }

        /// <summary>
        /// Shows <paramref name="labels"/> (empty: none) at <paramref name="time"/> seconds (the current or suggested one bobs);
        /// <paramref name="share"/> gives the opacity 0..1 of a marker from its index and whether it is the current one.
        /// </summary>
        public void Show(IReadOnlyList<GuideLabel?> labels, double time, Func<int, bool, double> share)
        {
            for (var i = 0; i < _markers.Count; i++)
            {
                var marker = _markers[i];
                var label = i < labels.Count && labels[i]?.State is not (null or "hidden") ? labels[i] : null;
                var current = label?.State is "current" or "next";
                var shown = label == null ? 0 : (float)share(i, current);
                marker.Root.Visible = shown > 0;
                if (label == null || shown <= 0)
                {
                    continue;
                }
                marker.Root.Position = marker.Root.Position with { Y = marker.Y + (current ? (float)RouteCues.GuideBob(time) : 0) };
                var key = $"{label.State}|{label.Text}";
                if (key == marker.Key)
                {
                    Fade(marker, shown);
                    continue;
                }
                (marker.Key, marker.Share) = (key, 1);
                var size = (float)(RouteCues.GuideSizeM * (current ? GuideBadge.CurrentScale : 1));
                var quad = new QuadMesh { Size = new Vector2(size, size) };
                var materials = MaterialsOf(label.State);
                for (var k = 0; k < LayerCount; k++)
                {
                    marker.Layers[k].Visible = k < materials.Count;
                    marker.Layers[k].Mesh = quad;
                    marker.Layers[k].MaterialOverride = k < materials.Count ? (Material)materials[k].Duplicate() : null; // it fades alone
                }
                var badge = GuideBadge.Of(label.State);
                marker.Number.Text = GuideBadge.Drawn(label.State) ? "" : label.Text;
                marker.Number.PixelSize = (float)(size * GuideBadge.FontShare / marker.Number.FontSize);
                marker.Number.Modulate = Shown(badge.Text, badge.Opacity);
                marker.NumberOpacity = marker.Number.Modulate.A;
                Fade(marker, shown);
            }
        }

        private static void Fade(Marker marker, float share)
        {
            if (Mathf.Abs(share - marker.Share) < 0.004f)
            {
                return;
            }
            marker.Share = share;
            foreach (var layer in marker.Layers)
            {
                if (layer.MaterialOverride is StandardMaterial3D material)
                {
                    material.AlbedoColor = material.AlbedoColor with { A = share }; // the picture holds the badge's own opacity
                }
            }
            marker.Number.Modulate = marker.Number.Modulate with { A = marker.NumberOpacity * share };
        }

        /// <summary>A token's colour as the scene's tone mapping shows it unchanged (T-348; guide.js <c>toneMapped: false</c>).</summary>
        private static Color Shown(string token, double alpha = 1) =>
            Materials.Displayed(Convert.ToUInt32(Palette.Token(token)[1..], 16), (float)alpha);

        private List<StandardMaterial3D> MaterialsOf(string state)
        {
            if (!_discs.TryGetValue(state, out var materials))
            {
                _discs[state] = materials = new List<StandardMaterial3D>();
                foreach (var (token, mask) in GuideBadge.Layers(state))
                {
                    var image = Image.CreateFromData(GuideBadge.Size, GuideBadge.Size, false, Image.Format.Rgba8, mask);
                    image.GenerateMipmaps();
                    materials.Add(new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                        NoDepthTest = true,
                        RenderPriority = DiscPriority + materials.Count,
                        AlbedoColor = Shown(token),
                        AlbedoTexture = ImageTexture.CreateFromImage(image),
                        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
                    });
                }
            }
            return materials;
        }

        private sealed class Marker
        {
            public Marker(Node3D root, List<MeshInstance3D> layers, Label3D number, float y)
            {
                Root = root;
                Layers = layers;
                Number = number;
                Y = y;
            }

            public Node3D Root { get; }
            public List<MeshInstance3D> Layers { get; }
            public Label3D Number { get; }
            public float Y { get; }
            public string Key { get; set; } = "";
            public float Share { get; set; } = 1;
            public float NumberOpacity { get; set; } = 1;
        }
    }
}

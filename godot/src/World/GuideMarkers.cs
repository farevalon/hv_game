#nullable enable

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
        private const int DiscPriority = 10; // over the scene; the number over its disc

        private readonly List<Marker> _markers = new();
        private readonly Dictionary<string, StandardMaterial3D> _discs = new();

        /// <summary>One hidden marker per place of <paramref name="spots"/> (route order).</summary>
        public static GuideMarkers At(IReadOnlyList<(double X, double Y, double Z)> spots)
        {
            var all = new GuideMarkers { Name = "GuideMarkers" };
            for (var i = 0; i < spots.Count; i++)
            {
                var (x, y, z) = spots[i];
                var root = new Node3D { Name = $"Guide {i}", Position = new Vector3((float)x, (float)y, (float)z), Visible = false };
                var disc = new MeshInstance3D { Name = "Disc", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                var number = new Label3D
                {
                    Name = "Number",
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                    NoDepthTest = true,
                    RenderPriority = DiscPriority + 1,
                    OutlineSize = 0,
                    FontSize = 96,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                root.AddChild(disc);
                root.AddChild(number);
                all.AddChild(root);
                all._markers.Add(new Marker(root, disc, number, (float)y));
            }
            return all;
        }

        /// <summary>Shows <paramref name="labels"/> (empty: none) at <paramref name="time"/> seconds (the current one bobs).</summary>
        public void Show(IReadOnlyList<GuideLabel> labels, double time)
        {
            for (var i = 0; i < _markers.Count; i++)
            {
                var marker = _markers[i];
                var label = i < labels.Count && labels[i].State != "hidden" ? labels[i] : null;
                marker.Root.Visible = label != null;
                if (label == null)
                {
                    continue;
                }
                var current = label.State == "current";
                marker.Root.Position = marker.Root.Position with { Y = marker.Y + (current ? (float)RouteCues.GuideBob(time) : 0) };
                var key = $"{label.State}|{label.Text}";
                if (key == marker.Key)
                {
                    continue;
                }
                marker.Key = key;
                var size = (float)(RouteCues.GuideSizeM * (current ? GuideBadge.CurrentScale : 1));
                marker.Disc.Mesh = new QuadMesh { Size = new Vector2(size, size) };
                marker.Disc.MaterialOverride = DiscOf(label.State);
                var badge = GuideBadge.Of(label.State);
                marker.Number.Text = GuideBadge.Drawn(label.State) ? "" : label.Text;
                marker.Number.PixelSize = (float)(size * GuideBadge.FontShare / marker.Number.FontSize);
                marker.Number.Modulate = UiTheme.Token(badge.Text, badge.Opacity);
            }
        }

        private StandardMaterial3D DiscOf(string state)
        {
            if (!_discs.TryGetValue(state, out var material))
            {
                var image = Image.CreateFromData(GuideBadge.Size, GuideBadge.Size, false, Image.Format.Rgba8, GuideBadge.Rgba(state));
                image.GenerateMipmaps();
                material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                    NoDepthTest = true,
                    RenderPriority = DiscPriority,
                    AlbedoTexture = ImageTexture.CreateFromImage(image),
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
                };
                _discs[state] = material;
            }
            return material;
        }

        private sealed class Marker
        {
            public Marker(Node3D root, MeshInstance3D disc, Label3D number, float y)
            {
                Root = root;
                Disc = disc;
                Number = number;
                Y = y;
            }

            public Node3D Root { get; }
            public MeshInstance3D Disc { get; }
            public Label3D Number { get; }
            public float Y { get; }
            public string Key { get; set; } = "";
        }
    }
}

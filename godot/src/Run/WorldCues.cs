#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// The cues of main.js in the scene (T-369), each frame from the rules and the UI: the outline of the aimed object,
    /// the beacon at the next station, the cone above the current target and the Guide-me markers. Display only: it
    /// never calls a rule that changes the run, and its nodes have no colliders.
    /// </summary>
    public partial class WorldCues : Node3D
    {
        private WorldRoot _world = null!;
        private UiRoot _ui = null!;
        private double _time;
        private IReadOnlyList<(double X, double Y, double Z)> _spots = Array.Empty<(double, double, double)>();
        private Func<int, bool, double> _share = null!; // made once, not in every frame

        /// <summary>The outline of the aimed object.</summary>
        public AimMark Mark { get; private set; } = null!;

        /// <summary>The disc at the next station.</summary>
        public MeshInstance3D Beacon { get; private set; } = null!;

        /// <summary>The cone above the current step's target.</summary>
        public MeshInstance3D Cone { get; private set; } = null!;

        /// <summary>The Guide-me markers.</summary>
        public GuideMarkers Guide { get; private set; } = null!;

        /// <summary>The cues of <paramref name="world"/> under <paramref name="ui"/>; add the node to the world.</summary>
        public static WorldCues For(WorldRoot world, UiRoot ui)
        {
            var colour = Convert.ToUInt32(Palette.Token("accent-held")[1..], 16);
            var see = Materials.Unshaded(colour, (float)RouteCues.Opacity);
            var cues = new WorldCues { Name = "Cues", _world = world, _ui = ui };
            cues.Mark = AimMark.Create(Materials.Unshaded(colour));
            cues.Beacon = Cylinder("Beacon", RouteCues.BeaconRadiusM, RouteCues.BeaconRadiusM, RouteCues.BeaconHeightM, see);
            cues.Cone = Cylinder("Cone", RouteCues.ConeRadiusM, 0, RouteCues.ConeHeightM, see); // the tip points down
            cues._spots = RouteCues.GuideSpots(world.Run);
            cues.Guide = GuideMarkers.At(cues._spots);
            cues._share = cues.Share;
            foreach (var node in new Node3D[] { cues.Mark, cues.Beacon, cues.Cone, cues.Guide })
            {
                cues.AddChild(node);
            }
            return cues;
        }

        public override void _Process(double delta)
        {
            _time += delta;
            var game = _world.Run.Game;
            var (x, z) = (_world.Actions.X, _world.Actions.Z);
            Mark.Show(AimModel.Aims(game, _ui.BlocksPlay) ? _world.Player.Aimed : null);
            var guide = _ui.Flow?.Guide == true;
            _world.RouteLine.Visible = RouteCues.ShowsWay(game, guide);
            Place(Beacon, RouteCues.Beacon(game, x, z, guide));
            Place(Cone, RouteCues.Cone(game, x, z, _time));
            Guide.Show(_ui.Flow?.GuideMarks ?? Array.Empty<HvGame.Rules.GuideLabel>(), _time, _share);
        }

        /// <summary>How much of marker <paramref name="i"/> shows from where the player and the camera are.</summary>
        private double Share(int i, bool current)
        {
            var game = _world.Run.Game;
            var (x, z) = (_world.Actions.X, _world.Actions.Z);
            var (spot, approach) = (_spots[i], game.Stations[i].Approach);
            var at = GetViewport().GetCamera3D()?.GlobalPosition ?? new Vector3((float)x, 1.6f, (float)z);
            static double Far(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);
            var share = RouteCues.GuideShare(current, Far(x - approach.X, z - approach.Z), Far(at.X - spot.X, at.Z - spot.Z));
            return current || game.Finished || !game.AtStation(x, z) ? share
                : share * RouteCues.GuideBeside((at.X, at.Y, at.Z), spot, _spots[game.CaseIndex]);
        }

        private static void Place(Node3D node, (double X, double Y, double Z)? at)
        {
            node.Visible = at != null;
            if (at is { } p)
            {
                node.Position = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
            }
        }

        private static MeshInstance3D Cylinder(string name, double top, double bottom, double height, Material material) => new()
        {
            Name = name,
            Mesh = new CylinderMesh { TopRadius = (float)top, BottomRadius = (float)bottom, Height = (float)height, RadialSegments = 24, Rings = 1 },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
    }
}

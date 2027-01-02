#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Player;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;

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
        private readonly XrCone _cone = new();
        private double _time;
        private IReadOnlyList<(double X, double Y, double Z)> _spots = Array.Empty<(double, double, double)>();
        private readonly List<HvGame.Rules.GuideLabel?> _marks = new();
        private Func<int, bool, double> _share = null!; // made once, not in every frame

        /// <summary>The outline of the aimed object.</summary>
        public AimMark Mark { get; private set; } = null!;

        /// <summary>The disc at the next station.</summary>
        public MeshInstance3D Beacon { get; private set; } = null!;

        /// <summary>The cone above the current step's target.</summary>
        public MeshInstance3D Cone { get; private set; } = null!;

        /// <summary>The yellow line to the van while a thunderstorm stops the work (T-449), instead of the route's.</summary>
        public Node3D? StormLine { get; private set; }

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
            cues._spots = world.Run.Game.Shelter is { } van
                ? new List<(double, double, double)>(RouteCues.GuideSpots(world.Run)) { RouteCues.ShelterSpot(van) }
                : RouteCues.GuideSpots(world.Run);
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
            var aimed = AimModel.Aims(game, _ui.BlocksPlay) ? _world.Player.Aimed : null;
            Mark.Show(_world.Headset?.Screen?.Steady is { } boards ? Steady(aimed, boards) : aimed, _world.Headset?.Camera.GlobalPosition);
            var guide = _ui.Flow?.Guide == true;
            var storm = game.StormGoal;
            _world.RouteLine.Visible = storm == null && RouteCues.ShowsWay(game, guide);
            if (storm != null && StormLine == null)
            {
                AddChild(StormLine = Line(storm));
            }
            if (StormLine != null)
            {
                StormLine.Visible = storm != null;
            }
            Place(Beacon, RouteCues.Beacon(game, x, z, guide));
            Place(Cone, RouteCues.Cone(game, x, z, _time));
            if (_world.Headset is { } rig && Cone.Visible)
            {
                Fit(rig, delta);
            }
            Guide.Show(Marks(storm != null), _time, _share);
        }

        private CollisionObject3D? _last;

        /// <summary>
        /// In a headset the outline does not flicker at the edge of an object, nor jump to and fro between two (T-572): it stays at the last one while it has to. The prompt
        /// always says what the hand really aims at.
        /// </summary>
        private CollisionObject3D? Steady(CollisionObject3D? aimed, SteadyBoards boards)
        {
            _last = IsInstanceValid(_last) ? _last : null;
            var shown = boards.Show(boards.Outline, aimed != null, aimed != _last);
            if (boards.Outline.Changed && shown)
            {
                _last = aimed;
            }
            return shown ? _last : null;
        }

        /// <summary>In a headset the cone shrinks towards its tip, which stays where it is (<see cref="XrCone"/>).</summary>
        private void Fit(XrRig rig, double delta)
        {
            var size = (float)_cone.Tick(delta, rig.Camera.GlobalPosition.DistanceTo(Cone.GlobalPosition), 2 * RouteCues.ConeRadiusM,
                Aiming.IsStepTarget(_world.Run.Game, rig.AimedHit));
            Cone.Visible = size > 0;
            Cone.Scale = Vector3.One * Mathf.Max(size, 0.01f);
            Cone.Position += Vector3.Down * ((1 - size) * (float)RouteCues.ConeHeightM / 2);
        }

        /// <summary>The stations' labels and, in a thunderstorm also without Guide me, the "!" over the van.</summary>
        private IReadOnlyList<HvGame.Rules.GuideLabel?> Marks(bool storm)
        {
            var marks = _ui.Flow?.GuideMarks ?? Array.Empty<HvGame.Rules.GuideLabel>();
            if (!storm || _ui.Flow?.StormMark is not { } van)
            {
                return marks;
            }
            _marks.Clear();
            for (var i = 0; i < _spots.Count - 1; i++)
            {
                _marks.Add(i < marks.Count ? marks[i] : null);
            }
            _marks.Add(van);
            return _marks;
        }

        private static Node3D Line(HvGame.Rules.StormGoal goal)
        {
            var line = new Node3D { Name = "Storm line" };
            foreach (var (x, y, z, yaw, length) in RouteCues.StormLine(goal))
            {
                line.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3((float)SiteDimensions.RouteWidthM, (float)SiteDimensions.RouteLiftM, (float)length) },
                    MaterialOverride = Materials.SharedUnshaded(SitePlan.RouteColour),
                    Position = new Vector3((float)x, (float)y, (float)z),
                    RotationDegrees = new Vector3(0, (float)yaw, 0),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
            return line;
        }

        /// <summary>How much of marker <paramref name="i"/> shows from where the player and the camera are.</summary>
        private double Share(int i, bool current)
        {
            var game = _world.Run.Game;
            var (x, z) = (_world.Actions.X, _world.Actions.Z);
            var van = i == game.Stations.Count;
            var (spot, approach) = (_spots[i], van ? (game.Shelter!.Approach.X, game.Shelter.Approach.Z) : (game.Stations[i].Approach.X, game.Stations[i].Approach.Z));
            var at = GetViewport().GetCamera3D()?.GlobalPosition ?? new Vector3((float)x, 1.6f, (float)z);
            static double Far(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);
            var share = RouteCues.GuideShare(current, Far(x - approach.Item1, z - approach.Item2), Far(at.X - spot.X, at.Z - spot.Z));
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

#nullable enable

using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>
    /// A part of the site or of a station where it is now, in the axes of the pool: <see cref="SceneAxes"/> converts every
    /// pose and box. Effects change the state of a station's part; the site's parts never change.
    /// </summary>
    public sealed class PlacedPart
    {
        private readonly ScenePose _owner;
        private readonly PlacedGroup? _group;
        private Point3? _newSize;
        private bool _shown;

        internal PlacedPart(ScenePart source, ScenePose owner, PlacedGroup? group = null)
        {
            Source = source;
            _owner = owner;
            _group = group;
            Local = source.Pose;
            _shown = !(source is SceneStationPart { Hidden: true });
        }

        /// <summary>The part in the file: what it is, what it draws, its sign.</summary>
        public ScenePart Source { get; }

        /// <summary>Its name.</summary>
        public string Id => Source.Id;

        /// <summary>The group it moves and hides with, or null.</summary>
        public PlacedGroup? Group => _group;

        /// <summary>Its place and turn in the frame of its group, else of its station.</summary>
        public ScenePose Local { get; private set; }

        /// <summary>Its place and turn in the world.</summary>
        public ScenePose World => _owner.Of(_group == null ? Local : _group.Local.Of(Local));

        /// <summary>The size of its box, or null if it has none.</summary>
        public Point3? Size => _newSize ?? Source.Size;

        /// <summary>It is seen now, if it draws anything. Its colliders and aim count either way.</summary>
        public bool Shown => _shown && (_group == null || _group.Shown);

        /// <summary>The look that replaces the look of everything it draws, or null.</summary>
        public string? Look { get; private set; }

        /// <summary>The aim finds it.</summary>
        public bool AimOn { get; private set; } = true;

        /// <summary>The pose of the casualty, or null before an effect gives one.</summary>
        public string? CasualtyPose { get; private set; }

        /// <summary>The box of its collider and of its obstacle in the world; null without a size.</summary>
        public PlacedBox? Body() => Size is { } size ? InWorld(BodyMiddle(size), size) : null;

        /// <summary>What it stops (<see cref="Body"/> is the box), or null.</summary>
        public SceneCollider? Collider => Source.Collider;

        /// <summary>The box the aim finds in the world, or null if the aim does not find the part.</summary>
        public PlacedBox? AimBox()
        {
            if (Source.Aim is not { } aim || !AimOn)
            {
                return null;
            }
            // A part with a new size has one box for everything, standing on its place (Godot's StationBuilder.Reshape).
            return _newSize == null && aim.At is { } at && aim.Size is { } size ? InWorld(at, size) : Body();
        }

        internal void Change(SceneChange change)
        {
            Local = new ScenePose(change.At ?? Local.At, change.Turn ?? Local.Turn);
            _newSize = change.Size ?? _newSize;
            _shown = change.Shown ?? _shown;
            Look = change.Look ?? Look;
            AimOn = change.Aim ?? AimOn;
            CasualtyPose = change.Pose ?? CasualtyPose;
        }

        private Point3 BodyMiddle(Point3 size) =>
            Source is SceneStationPart { Centred: true } ? Point3.Zero : new Point3(0, size.Y / 2, 0);

        private PlacedBox InWorld(Point3 middle, Point3 size)
        {
            var world = World;
            return new PlacedBox(new ScenePose(world.Point(middle), world.Turn), size);
        }
    }

    /// <summary>A group of a station where it is now.</summary>
    public sealed class PlacedGroup
    {
        internal PlacedGroup(SceneGroup source)
        {
            Id = source.Id;
            Local = new ScenePose(source.At);
            Shown = !source.Hidden;
        }

        /// <summary>Its name.</summary>
        public string Id { get; }

        /// <summary>Its place and turn in the station's frame.</summary>
        public ScenePose Local { get; private set; }

        /// <summary>Its parts are seen, if they are not hidden themselves.</summary>
        public bool Shown { get; internal set; }

        internal void Change(SceneChange change)
        {
            Local = new ScenePose(change.At ?? Local.At, change.Turn ?? Local.Turn);
            Shown = change.Shown ?? Shown;
        }
    }

    /// <summary>A ladder of a station in the world.</summary>
    public sealed class PlacedLadder
    {
        internal PlacedLadder(SceneLadder source, ScenePose station)
        {
            Source = source;
            var stand = station.Point(new Point3(source.Stand.A, 0, source.Stand.B));
            Stand = new FloorPoint(stand.X, stand.Z);
            Stored = station.Of(source.Stored.Pose);
            Raised = station.Of(source.Raised.Pose);
        }

        /// <summary>The ladder in the file: its target, length and what it draws.</summary>
        public SceneLadder Source { get; }

        /// <summary>Where the player stands on it, as the rules get it.</summary>
        public FloorPoint Stand { get; }

        /// <summary>Its foot when it lies aside.</summary>
        public ScenePose Stored { get; }

        /// <summary>Its foot when it stands.</summary>
        public ScenePose Raised { get; }

        /// <summary>It stands: somebody has climbed it.</summary>
        public bool IsRaised { get; internal set; }

        /// <summary>Its foot now.</summary>
        public ScenePose World => IsRaised ? Raised : Stored;
    }

    /// <summary>A ball around a step target that has no part of its own to aim at.</summary>
    public sealed class AimBall
    {
        internal AimBall(string target, string label, Point3 at, double radius)
        {
            Target = target;
            Label = label;
            At = at;
            Radius = radius;
        }

        /// <summary>The step target.</summary>
        public string Target { get; }

        /// <summary>Its label.</summary>
        public string Label { get; }

        /// <summary>Its middle in the world.</summary>
        public Point3 At { get; }

        /// <summary>Its radius, metres.</summary>
        public double Radius { get; }
    }
}

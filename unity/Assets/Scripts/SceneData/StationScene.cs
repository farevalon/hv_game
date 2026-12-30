#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>
    /// A station of a run from scene.json: any case or emergency at any slot, where everything is now, and what the rules get
    /// about it (<see cref="Data"/>). All places are in the axes of the pool, which the rules count in; a builder converts them
    /// with <see cref="SceneAxes"/>. It has no rules and no safety distances of its own.
    /// </summary>
    public sealed class StationScene
    {
        private const double SameM = 1e-4;

        private readonly Dictionary<string, PlacedPart> _parts;
        private readonly Dictionary<string, PlacedGroup> _groups;
        private readonly Dictionary<string, Extent> _obstacles;
        private readonly Dictionary<string, SceneTarget> _targets;
        private readonly Dictionary<string, int> _done = new Dictionary<string, int>();

        private StationScene(SceneCase entry, SceneStation station, Case kase, SceneSlot slot)
        {
            Case = kase;
            Entry = entry;
            Station = station;
            Slot = slot;
            // From the angle, not from the file's rounded quaternion: exact to the rules' last digits.
            Pose = new ScenePose(slot.At, Turn.AboutUp(slot.FacingDeg));
            _groups = station.Groups.ToDictionary(g => g.Id, g => new PlacedGroup(g));
            _parts = station.Parts.ToDictionary(p => p.Id, p => new PlacedPart(p, Pose, p.Group == null ? null : _groups[p.Group]));
            _obstacles = new Dictionary<string, Extent>(station.Obstacles);
            _targets = new Dictionary<string, SceneTarget>(station.Targets);
            Parts = station.Parts.Select(p => _parts[p.Id]).ToList();
            Groups = station.Groups.Select(g => _groups[g.Id]).ToList();
            Ladders = station.Ladders.Select(l => new PlacedLadder(l, Pose)).ToList();
        }

        /// <summary>The case or emergency of the pool.</summary>
        public Case Case { get; }

        /// <summary>The case in the file: its thermal data and steps.</summary>
        public SceneCase Entry { get; }

        /// <summary>The station type in the file: details, connections, cables, fire, lamp and sound.</summary>
        public SceneStation Station { get; }

        /// <summary>The slot it stands at.</summary>
        public SceneSlot Slot { get; }

        /// <summary>Its place and turn in the world.</summary>
        public ScenePose Pose { get; }

        /// <summary>Its parts, in the file's order.</summary>
        public IReadOnlyList<PlacedPart> Parts { get; }

        /// <summary>Its groups.</summary>
        public IReadOnlyList<PlacedGroup> Groups { get; }

        /// <summary>Its ladders.</summary>
        public IReadOnlyList<PlacedLadder> Ladders { get; }

        /// <summary>The station of <paramref name="kase"/> at a slot of the pool's layout.</summary>
        /// <exception cref="ArgumentException">The scene has no such case or slot: it does not belong to this pool.</exception>
        public static StationScene For(SceneFile scene, Case kase, Slot slot)
        {
            if (slot == null)
            {
                throw new ArgumentNullException(nameof(slot));
            }
            var found = scene.Layout.Slots.Append(scene.Layout.EmergencySlot).FirstOrDefault(s =>
                Math.Abs(s.At.X - slot.X) < SameM && Math.Abs(s.At.Z - slot.Z) < SameM && Math.Abs(s.FacingDeg - slot.FacingDeg) < SameM);
            return For(scene, kase, found ?? throw new ArgumentException(
                FormattableString.Invariant($"scene.json has no slot at ({slot.X}, {slot.Z}) facing {slot.FacingDeg}: write it again from this pool"), nameof(slot)));
        }

        /// <summary>The station of <paramref name="kase"/> at a slot of the scene.</summary>
        /// <exception cref="ArgumentException">The scene has no such case, or with another station.</exception>
        public static StationScene For(SceneFile scene, Case kase, SceneSlot slot)
        {
            if (kase == null)
            {
                throw new ArgumentNullException(nameof(kase));
            }
            if (!scene.Cases.TryGetValue(kase.Id, out var entry) || entry.Station != kase.Station)
            {
                throw new ArgumentException($"scene.json has no case {kase.Id} with the station {kase.Station}: write it again from this pool", nameof(kase));
            }
            return new StationScene(entry, scene.Stations[entry.Station], kase, slot);
        }

        /// <summary>A part by its id.</summary>
        public PlacedPart Part(string id) => _parts[id];

        /// <summary>What the player cannot enter now, by part: boxes in the world.</summary>
        public Dictionary<string, Extent> Obstacles() => _obstacles.ToDictionary(o => o.Key, o => o.Value.In(Pose));

        /// <summary>
        /// The <see cref="Obstacles"/> that are equipment: around these lies the shade of <see cref="ContactRim"/>. A casualty's box is seen by nobody, and
        /// the body has spots of its own (<see cref="ShadeSpots"/>); a rim drew a dark frame on the ground around it (T-499).
        /// </summary>
        public IEnumerable<Extent> Equipment()
        {
            var people = Station.Live.Where(l => l.Victim).Select(l => l.Target).ToList();
            return Obstacles().Where(o => !people.Contains(o.Key)).Select(o => o.Value);
        }

        /// <summary>The balls the aim finds at targets without a part of their own, where they are now.</summary>
        public List<AimBall> AimBalls() => _targets.Where(t => t.Value.AimRadiusM != null)
            .Select(t => new AimBall(t.Key, t.Value.Label, Pose.Point(t.Value.Point), t.Value.AimRadiusM!.Value)).ToList();

        /// <summary>Where a step target is now, in the world.</summary>
        public Point3 TargetPoint(string target) => Pose.Point(_targets[target].Point);

        /// <summary>The cables and wires that are seen now.</summary>
        public IEnumerable<SceneConnection> ShownConnections() => Station.Connections.Where(c =>
            (c.Until == null || !_done.ContainsKey(c.Until)) && (c.After == null || _done.ContainsKey(c.After)));

        /// <summary>
        /// The rules' event <c>effect</c>: a step on <paramref name="target"/> is done. Changes parts, groups, obstacles and
        /// targets, and returns the changes for the builder. Give the rules <see cref="Targets"/> again afterwards.
        /// </summary>
        public List<SceneChange> ApplyEffect(string target)
        {
            var nth = _done[target] = _done.TryGetValue(target, out var before) ? before + 1 : 1;
            if (Entry.Steps.Where(s => s.Target == target).ElementAtOrDefault(nth - 1) is { } step)
            {
                foreach (var moved in step.Obstacles ?? new Dictionary<string, Extent>())
                {
                    _obstacles[moved.Key] = moved.Value;
                }
                foreach (var moved in step.Targets ?? new Dictionary<string, SceneTarget>())
                {
                    _targets[moved.Key] = moved.Value;
                }
            }
            var changes = Station.Effects.Where(e => e.Target == target && (e.Nth ?? nth) == nth).SelectMany(e => e.Changes).ToList();
            foreach (var change in changes)
            {
                if (change.Part != null)
                {
                    _parts[change.Part].Change(change);
                }
                else
                {
                    _groups[change.Group!].Change(change);
                }
            }
            return changes;
        }

        /// <summary>Shows or hides the smoke of the kiosk (an emergency with <c>effect: smoke</c>); false if it has none.</summary>
        public bool ShowEmergencySmoke(bool on)
        {
            if (Station.EmergencySmoke == null)
            {
                return false;
            }
            _groups[Station.EmergencySmoke].Shown = on;
            return true;
        }

        /// <summary>The rules' event <c>climb</c>: the ladder at <paramref name="target"/> stands from now on.</summary>
        public void RaiseLadder(string target)
        {
            foreach (var ladder in Ladders.Where(l => l.Source.Target == target))
            {
                ladder.IsRaised = true;
            }
        }

        /// <summary>The step targets as the rules see them now, in the world.</summary>
        public Dictionary<string, Target> Targets() => _targets.ToDictionary(t => t.Key, t =>
        {
            var at = Pose.Point(t.Value.Point);
            var facing = t.Value.Facing is { } f ? Pose.Turn.Apply(new Point3(f.A, 0, f.B)) : null;
            return new Target(at.X, at.Y, at.Z, t.Value.Box?.In(Pose).ToRules(), facing == null ? null : new FloorPoint(facing.X, facing.Z));
        });

        /// <summary>
        /// What the rules get about this station when the run starts, as main.js <c>toGameStation</c>: the live parts as they
        /// were before any step, the targets, the approach, where the player stands on a ladder, and the fire.
        /// </summary>
        public StationData Data() => new StationData
        {
            Approach = new FloorPoint(Slot.Approach.A, Slot.Approach.B),
            Live = Station.Live.Select(l => new LivePart
            {
                Label = l.Label,
                Voltage = Case.Voltage,
                Box = l.Box.In(Pose).ToRules(),
                Deenergisable = l.Deenergisable ?? !string.IsNullOrEmpty(Case.DeenergisedBy),
                CoveredBy = l.CoveredBy,
                Victim = l.Victim,
                Target = l.Target,
            }).ToList(),
            Targets = Targets(),
            Stands = Ladders.ToDictionary(l => l.Source.Target, l => l.Stand),
            Fire = Station.Fire is { } fire ? new StationFire { Label = fire.Label, Out = fire.Out, Box = fire.Box.In(Pose).ToRules() } : null,
        };
    }
}

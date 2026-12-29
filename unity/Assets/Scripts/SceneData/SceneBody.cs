#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>
    /// Something the aim ray or the camera ray meets: a box or a ball, where it is now. Whether it is seen does not matter.
    /// What stops the player is not here: that are the footprints (<see cref="StationScene.Obstacles"/>). Pure, in the pool's axes.
    /// </summary>
    public sealed class SceneBody
    {
        private readonly Func<PlacedBox?> _box;

        private SceneBody(string name, ScenePart? part, Func<PlacedBox?> box, SceneCollider? stops, SceneAim? aim, string? ball = null, double radius = 0)
        {
            Name = name;
            Part = part;
            _box = box;
            Stops = stops;
            Aim = aim;
            BallTarget = ball;
            Radius = radius;
        }

        /// <summary>A name for the scene.</summary>
        public string Name { get; }

        /// <summary>The part it belongs to, or null for a ball.</summary>
        public ScenePart? Part { get; }

        /// <summary>What it stops: the aim and the camera, only the camera, or nothing (the aim only finds it).</summary>
        public SceneCollider? Stops { get; }

        /// <summary>What the aim finds, or null (the ground, a ball).</summary>
        public SceneAim? Aim { get; }

        /// <summary>The step target of a ball, or null for a box.</summary>
        public string? BallTarget { get; }

        /// <summary>The radius of a ball, metres.</summary>
        public double Radius { get; }

        /// <summary>Its box in the world now (of a ball: the box around it), or null while nothing finds it.</summary>
        public PlacedBox? Box() => _box();

        /// <summary>True for the closed van.</summary>
        public bool IsShelter { get; private set; }

        /// <summary>The body of the closed van: the rules' box.</summary>
        public static SceneBody Of(HvGame.Rules.Shelter van)
        {
            var (low, high) = (van.Box.Min, van.Box.Max);
            var box = new PlacedBox(new ScenePose(new Point3((low.X + high.X) / 2, (low.Y + high.Y) / 2, (low.Z + high.Z) / 2), Turn.None),
                new Point3(high.X - low.X, high.Y - low.Y, high.Z - low.Z));
            return new SceneBody("Van", null, () => box, SceneCollider.Solid, null) { IsShelter = true };
        }

        /// <summary>The bodies of a station.</summary>
        public static List<SceneBody> Of(StationScene station)
        {
            var bodies = station.Parts.SelectMany(Of).ToList();
            foreach (var ball in station.AimBalls())
            {
                var (target, size) = (ball.Target, new Point3(2 * ball.Radius, 2 * ball.Radius, 2 * ball.Radius));
                bodies.Add(new SceneBody($"Aim {target}", null, () => new PlacedBox(new ScenePose(station.TargetPoint(target)), size), null, null, target, ball.Radius));
            }
            return bodies;
        }

        /// <summary>The bodies of the site.</summary>
        public static List<SceneBody> Of(SiteScene site) => site.Parts.SelectMany(Of).ToList();

        private static IEnumerable<SceneBody> Of(PlacedPart part)
        {
            var aim = part.Source.Aim;
            if (part.Collider is { } stops)
            {
                yield return new SceneBody(part.Id, part.Source, part.Body, stops, aim is { Kind: SceneAimKind.Solid } ? aim : null);
            }
            if (aim != null && aim.Kind != SceneAimKind.Solid)
            {
                yield return new SceneBody($"Aim {part.Id}", part.Source, part.AimBox, null, aim);
            }
        }
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using HvGame.SceneData;
using NUnit.Framework;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Tests
{
    /// <summary>
    /// A player who does every step of a run on the scene data right (T-416): stands among the run's footprints, looks from the eye in
    /// Unity's axes at the step's target and does the step only if the aim ray reaches it. The ray is given: edit-mode tests cast it at
    /// the colliders, <c>dotnet test rules</c> (which links this file) at the same bodies without Unity.
    /// </summary>
    public sealed class ScenePlayer
    {
        private const double Eps = 0.02;

        private readonly RunPlan _plan;
        private readonly Func<Point3, Point3, IEnumerable<AimCandidate>> _cast;
        private readonly RulesGame _game;
        private readonly FootprintMover _mover;
        private readonly List<(SceneBody Body, AimCandidate What)> _bodies;

        /// <param name="limit">The movement limit, or null for the game's; a wider one shows whether the fence stops the player.</param>
        public ScenePlayer(RunPlan plan, Func<Point3, Point3, IEnumerable<AimCandidate>> cast, Action<int>? changed = null, double? limit = null)
        {
            _plan = plan;
            _cast = cast;
            _game = plan.Game;
            var scene = plan.Scene!;
            _mover = new FootprintMover(limit ?? PlayerMotion.Limit(plan.Layout.AreaM)) { X = plan.Spawn.X, Z = plan.Spawn.Z, Obstacles = scene.Obstacles() };
            Heading = plan.Axes.Heading(plan.Spawn.Yaw);
            _bodies = SceneBody.Of(scene.Site).Select(b => (b, SceneAiming.Of(b, null)))
                .Concat(scene.Stations.SelectMany((s, i) => SceneBody.Of(s).Select(b => (b, SceneAiming.Of(b, i))))).ToList();
            _game.Emitted += e =>
            {
                switch (e.Name)
                {
                    case "effect":
                        var index = Convert.ToInt32(e.Args[0]);
                        scene.ApplyEffect(index, (string)e.Args[1]!);
                        changed?.Invoke(index);
                        _mover.Obstacles = scene.Obstacles();
                        break;
                    case "climb":
                        var info = e.Arg<ClimbInfo>(0);
                        scene.Climb(info);
                        changed?.Invoke(info.Station);
                        (_mover.X, _mover.Z) = (info.X, info.Z);
                        break;
                    case "electrocuted":
                        if (!MayBeStruck)
                        {
                            Assert.Fail($"electrocuted at {_game.Kase?.Id}");
                        }
                        Struck = e.Arg<ElectrocutionInfo>(0);
                        break;
                }
            };
        }

        public double X => _mover.X;

        public double Z => _mover.Z;

        /// <summary>The heading in Unity's axes, as the player's transform has it.</summary>
        public float Heading { get; set; }

        /// <summary>The test wants an electrocution; else one fails it.</summary>
        public bool MayBeStruck { get; set; }

        /// <summary>The last electrocution.</summary>
        public ElectrocutionInfo? Struck { get; private set; }

        /// <summary>An obstacle stopped the last step.</summary>
        public bool Bumped => _mover.Bumped;

        public void Place(double x, double z) => (_mover.X, _mover.Z) = (x, z);

        /// <summary>Free places around (x, z), the nearest first, outside every live working zone.</summary>
        public IEnumerable<FloorPoint> FreeAround(double x, double z) =>
            from r in Enumerable.Range(1, 30)
            from k in Enumerable.Range(0, 36)
            let at = new FloorPoint(x + 0.05 * r * Math.Cos(k * Math.PI / 18), z + 0.05 * r * Math.Sin(k * Math.PI / 18))
            where _mover.IsFree(at.X, at.Z) && _game.VerdictAt(at.X, at.Z) != Verdict.ViolationLiveZone
            select at;

        /// <summary>
        /// Walks towards (x, z) of the pool as <c>GameRunner</c> lets a player walk: the rules see the feet and whether an obstacle stopped them.
        /// Ends with an electrocution or after <paramref name="seconds"/>.
        /// </summary>
        public void WalkTowards(double x, double z, double seconds)
        {
            Struck = null;
            for (var t = 0.0; t < seconds && Struck == null; t += 0.02)
            {
                Heading = _plan.Axes.Heading((float)Math.Atan2(x - X, z - Z));
                Walk(0.02f);
                _game.Update(0.02, X, Z, _mover.Bumped);
            }
        }

        /// <summary>Looks at a place of the pool and presses E.</summary>
        public void PressEAt(Point3 at) => _game.InteractWith(Aiming.HitFor(_game, Look(SceneAxes.Point(at))), X, Z);

        /// <summary>What E would do on a place of the pool.</summary>
        public GameAction ActionAt(Point3 at) => _game.ActionFor(Aiming.HitFor(_game, Look(SceneAxes.Point(at))), X, Z);

        public void Walk(float seconds)
        {
            var (ux, uz) = PlayerMotion.Step(0, 1, Heading, false, seconds);
            var (x, z) = _plan.Axes.Ground(ux, uz);
            _mover.Move(x, z);
        }

        /// <summary>Does the current step as a player does, and checks that the rules took it.</summary>
        public void DoStep()
        {
            var step = _game.Step!;
            var before = (_game.CaseIndex, _game.StepIndex);
            var where = $"{_game.Kase!.Id} step {_game.StepIndex + 1} ({step.Type})";
            switch (step)
            {
                case ChooseStep choose:
                    if (_game.Elevation == 0)
                    {
                        Stand(_game.Station!.Approach);
                    }
                    _game.InteractWith(null, X, Z);
                    _game.Answer(choose.Answer);
                    _game.CloseQuestion();
                    break;
                case EquipStep equip:
                    Take(equip.Items);
                    break;
                case InteractStep interact:
                    Take(interact.Requires);
                    AimAt(interact.Target, interact.MinM, interact.MaxM, where);
                    _game.InteractWith(_aimed, X, Z);
                    break;
                case UseStep use:
                    Take(use.Requires.Append(use.Tool));
                    _game.Hold(use.Tool);
                    AimAt(use.Target, use.MinM, use.MaxM, where);
                    _game.UseHeldTool(_aimed, X, Z);
                    break;
            }
            Assert.That(_game.Finished || _game.Paused || (_game.CaseIndex, _game.StepIndex) != before, $"{where} is not done");
            var update = _game.Update(0.02, X, Z, false);
            Assert.That(update.Verdict.ToString(), Does.Not.StartWith("Violation"), where);
        }

        private Hit? _aimed;

        private void Take(IEnumerable<string> items)
        {
            foreach (var id in items.Where(i => !_game.Equipped.Contains(i)).ToList())
            {
                _game.ToggleItem(id);
            }
            _game.CheckEquip();
        }

        private void Stand(FloorPoint at) => (_mover.X, _mover.Z) = (at.X, at.Z);

        private void AimAt(string target, double lo, double hi, string where)
        {
            var spots = _game.Elevation > 0 ? new[] { new FloorPoint(X, Z) } : Spots(_game.Station!.Targets[target], lo, hi);
            var tried = 0;
            foreach (var spot in spots)
            {
                tried++;
                Stand(spot);
                foreach (var at in PointsOf(target))
                {
                    if (Look(at) is { } hit && hit.Station == _game.CaseIndex && Aiming.TargetOf(_game, hit) == target)
                    {
                        _aimed = Aiming.HitFor(_game, hit);
                        return;
                    }
                }
            }
            Assert.Fail($"{where}: the aim ray reaches {target} from none of {tried} places");
        }

        /// <summary>The middle of everything that is this target, in Unity's axes.</summary>
        private IEnumerable<Point3> PointsOf(string target) => _bodies
            .Where(b => b.What.Station == _game.CaseIndex && Aiming.TargetOf(_game, b.What) == target)
            .Select(b => b.Body.Box()).OfType<PlacedBox>().Select(b => SceneAxes.Point(b.Pose.At));

        /// <summary>
        /// Looks from the eye along the way to a point: the nearest thing on the ray, if it is in reach (<see cref="Aiming.FirstInReach"/>).
        /// </summary>
        private AimCandidate? Look(Point3 at)
        {
            var (ex, ez) = _plan.Axes.Ground(X, Z);
            var eye = new Point3(ex, _game.Elevation + PlayerMotion.EyeHeight, ez);
            var way = new Point3(at.X - eye.X, at.Y - eye.Y, at.Z - eye.Z);
            var length = Math.Sqrt(way.X * way.X + way.Y * way.Y + way.Z * way.Z);
            way = new Point3(way.X / length, way.Y / length, way.Z / length);
            return Aiming.FirstInReach(_game, _cast(eye, way), X, Z);
        }

        /// <summary>
        /// Free places at the right distance on the right side of a target, outside the zones first (as version 3's <c>Spots</c>).
        /// </summary>
        private IEnumerable<FloorPoint> Spots(Target goal, double lo, double hi)
        {
            var warned = new List<FloorPoint>();
            for (var r = 0.2; r < hi + 2; r += 0.1)
            {
                for (var k = 0; k < 360; k += 6)
                {
                    double x = goal.X + r * Math.Cos(k * Math.PI / 180), z = goal.Z + r * Math.Sin(k * Math.PI / 180);
                    var d = _game.TargetDistance(goal, x, z);
                    if (d < lo + Eps || d > hi - Eps || !_game.FacesTarget(goal, x, z) || !_game.AtStation(x, z) || !_mover.IsFree(x, z))
                    {
                        continue;
                    }
                    var verdict = _game.VerdictAt(x, z);
                    if (verdict == Verdict.Ok)
                    {
                        yield return new FloorPoint(x, z);
                    }
                    else if (verdict == Verdict.Warning)
                    {
                        warned.Add(new FloorPoint(x, z));
                    }
                }
            }
            foreach (var spot in warned)
            {
                yield return spot;
            }
        }
    }
}

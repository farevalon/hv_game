#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;

namespace HvGame.Game
{
    /// <summary>What the worker of a picture wears and holds (T-422).</summary>
    public sealed class ShotWorker
    {
        internal ShotWorker(IReadOnlyList<string> worn, string? held, double? burns = null) => (Worn, Held, Burns) = (worn, held, burns);

        /// <summary>The items of equipment.</summary>
        public IReadOnlyList<string> Worn { get; }

        /// <summary>The tool in the hand, or null.</summary>
        public string? Held { get; }

        /// <summary>Seconds since the clothes caught fire, or null.</summary>
        public double? Burns { get; }
    }

    /// <summary>One picture of the picture mode, in the pool's axes: the player stands somewhere, and may be seen by a camera of the picture's own.</summary>
    public sealed class Shot
    {
        internal Shot(string name, double x, double z, float yaw, double lookDown, bool first = false, (Point3 From, Point3 To)? free = null, ShotWorker? worker = null, bool heat = false, bool alarm = false, float fov = ShotPlan.FreeFovDeg, string? storm = null, string? fall = null, bool shimmer = true, ShotMood? mood = null, double? walked = null, double stood = 0, ShotScene? scene = null, bool panels = false)
        {
            Name = name;
            X = x;
            Z = z;
            Yaw = yaw;
            LookDown = lookDown;
            First = first;
            Free = free;
            Worker = worker;
            Shimmer = shimmer;
            Mood = mood;
            (Walked, Stood) = (walked, stood);
            (Scene, Panels) = (scene, panels);
            (Heat, Alarm, Fov, Storm, Fall) = (heat, alarm, fov, storm, fall);
        }

        /// <summary>The file's name without <c>.png</c>.</summary>
        public string Name { get; }

        /// <summary>The player's feet, metres.</summary>
        public double X { get; }

        /// <summary>The player's feet, metres.</summary>
        public double Z { get; }

        /// <summary>The player's heading, radians (<see cref="PlayerMotion.YawTowards"/>).</summary>
        public float Yaw { get; }

        /// <summary>How far the player looks down, radians.</summary>
        public double LookDown { get; }

        /// <summary>What the thermographic camera shows there (<see cref="HeatView"/>), not the site itself.</summary>
        public bool Heat { get; }

        /// <summary>With the oil alarm of E01: the transformer is hot.</summary>
        public bool Alarm { get; }

        /// <summary>The opening angle of a camera of the picture's own, degrees.</summary>
        public float Fov { get; }

        /// <summary>The moment of an active storm (<c>far</c>, <c>near</c>, <c>glow</c>, <c>van</c>, <c>van-front</c>, <c>passed</c>), or null.</summary>
        public string? Storm { get; }

        /// <summary>
        /// The moment of an ash fall or snowfall: <c>falls</c> and <c>stopped</c> at the first station with a question about it, <c>volcano</c> while the fountain of lava
        /// plays, else <c>""</c>; or null.
        /// </summary>
        public string? Fall { get; }

        /// <summary>False: without the shimmering air of extreme heat, to compare.</summary>
        public bool Shimmer { get; }

        /// <summary>The moment of the worker's mood, or null: as in every other picture there is none.</summary>
        public ShotMood? Mood { get; }

        /// <summary>He walks: the picture is taken after so many metres straight on, and the camera goes along (T-483). Null: he stands.</summary>
        public double? Walked { get; }

        /// <summary>Seconds that he stands again after the walk (T-495: the shoes must keep their size).</summary>
        public double Stood { get; }

        /// <summary>What has happened at a station of the whole pool (T-499), or null.</summary>
        public ShotScene? Scene { get; }

        /// <summary>With the panels over it, as the player sees it; <see cref="ShotPlan.PanelWidth"/> pixels wide.</summary>
        public bool Panels { get; }

        /// <summary>First person, else third.</summary>
        public bool First { get; }

        /// <summary>Where the picture is taken from and what it looks at, or null for the player's own view.</summary>
        public (Point3 From, Point3 To)? Free { get; }

        /// <summary>The worker's equipment, or null: as at the start of a run.</summary>
        public ShotWorker? Worker { get; }
    }

    /// <summary>
    /// The current station of a picture of the whole pool (T-499), and what has just happened there: a step on <see cref="Done"/>, the emergency begins
    /// (<see cref="Alarm"/>) or the section goes dark (<see cref="Outage"/>). Nothing is taken back: such pictures come last.
    /// </summary>
    public sealed class ShotScene
    {
        internal ShotScene(int station, string? done = null, bool alarm = false, bool outage = false) =>
            (Station, Done, Alarm, Outage) = (station, done, alarm, outage);

        /// <summary>The station on the route.</summary>
        public int Station { get; }

        /// <summary>The target of the step that is done now, or null.</summary>
        public string? Done { get; }

        /// <summary>The emergency has begun: the lamp glows, the transformer too or smoke rises.</summary>
        public bool Alarm { get; }

        /// <summary>The emergency has ended in an outage.</summary>
        public bool Outage { get; }
    }

    /// <summary>A moment of the worker's mood in a picture (T-471).</summary>
    public sealed class ShotMood
    {
        internal ShotMood(WorkerMood mood, MoodGesture? gesture = null, double at = 0, bool thumb = false, bool? up = null) =>
            (Mood, Gesture, At, Thumb, Up) = (mood, gesture, at, thumb, up);

        /// <summary>The mood.</summary>
        public WorkerMood Mood { get; }

        /// <summary>The gesture, or null: only the posture.</summary>
        public MoodGesture? Gesture { get; }

        /// <summary>How far it is, 0 to 1.</summary>
        public double At { get; }

        /// <summary>The thumbs-up after a station.</summary>
        public bool Thumb { get; }

        /// <summary>He walks: true at the highest place of a springy step, false at its end; null: he stands.</summary>
        public bool? Up { get; }
    }

    /// <summary>Finds the two moments of the cheerful walk (T-471): the highest place of a springy step, and its end. Pure.</summary>
    public sealed class SpringyStep
    {
        /// <summary>He walks evenly from here on, and far from every danger up to here, metres.</summary>
        public const double LeastM = 1, MostM = 6;

        private readonly bool _up;
        private double _last;
        private bool _highest, _rose;

        /// <summary>For the highest place (<paramref name="up"/>), or for the end of the step after it.</summary>
        public SpringyStep(bool up) => _up = up;

        /// <summary>
        /// One frame: true at the moment. The bounce follows the feet softly, so its top is lower than <see cref="MoodBody.BounceM"/> (about eight tenths, T-481): a step is at
        /// its highest when it begins to sink after it rose, not when it reaches a height and not when he is just sinking at <see cref="LeastM"/>.
        /// </summary>
        public bool Reached(double walked, double bounce)
        {
            var top = walked > LeastM && _rose && bounce < _last && _last > 0.6 * MoodBody.BounceM;
            _rose = bounce > _last;
            _last = bounce;
            _highest |= top;
            return _up ? top : _highest && bounce < 0.1 * MoodBody.BounceM;
        }
    }

    /// <summary>
    /// The views of the picture mode (<c>--shots=</c>, T-421), so that they can be laid next to version 3's. The same in both, with
    /// version 3's file name after <c>--screenshot=x.png</c>: <c>start</c> (<c>x</c>), <c>station-1-*</c> (<c>x-station</c>), and with
    /// <c>--look-views</c> <c>gate-out</c>, <c>portal</c> and <c>surroundings-station</c>. Pure.
    /// </summary>
    public static class ShotPlan
    {
        /// <summary>Size of every picture, pixels.</summary>
        public const int Width = 1920, Height = 1080;

        /// <summary>Size of the pictures with panels, pixels: version 3's.</summary>
        public const int PanelWidth = 1280, PanelHeight = 720;

        /// <summary>Opening angle of a camera of the picture's own, degrees (version 3's look views).</summary>
        public const float FreeFovDeg = 50;

        /// <summary>The pictures of a run, in order.</summary>
        public static List<Shot> Of(RunPlan plan)
        {
            var run = plan.Scene ?? throw new ArgumentException("the picture mode needs a run on the scene data", nameof(plan));
            var (spawn, layout) = (plan.Spawn, run.File.Layout);
            var half = layout.AreaM / 2;
            var shots = new List<Shot>
            {
                new Shot("start", spawn.X, spawn.Z, spawn.Yaw, 0),
                new Shot("start-first", spawn.X, spawn.Z, spawn.Yaw, 0, true),
            };
            var number = 0;
            foreach (var station in run.Stations)
            {
                var name = $"station-{++number}-{station.Case.Id.ToLowerInvariant()}";
                shots.Add(AtStation(name, station, false));
                shots.Add(AtStation($"{name}-first", station, true));
            }
            // The player waits at the first station, as in version 3.
            void Free(string name, Point3 from, Point3 to, bool heat = false, bool alarm = false)
            {
                var first = AtStation(name, run.Stations[0], false);
                shots.Add(new Shot(name, first.X, first.Z, first.Yaw, first.LookDown, free: (from, to), heat: heat, alarm: alarm));
            }
            Free("transformer", new Point3(3.4, 1.7, 4.6), new Point3(0, 1.7, 0.4));
            Free("transformer-back", new Point3(-3.2, 1.7, -3.6), new Point3(0, 2.0, 0.4));
            Free("gate-out", new Point3(spawn.X - 1.5, 1.7, half - 3), new Point3(spawn.X - 8, 4, half + 30));
            Free("volcano", new Point3(0, 1.7, half - 1.5), new Point3(0 - 100 * Math.Sin(Volcano.WestDeg * Math.PI / 180), 12, half - 1.5 - 100 * Math.Cos(Volcano.WestDeg * Math.PI / 180)));
            Free("portal", new Point3(-2.2, 1.7, 6), new Point3(0.8, 5.2, -8));
            var last = layout.Slots.Last().At;
            Free("surroundings-station", new Point3(last.X - 4, 1.7, last.Z - 3.2), new Point3(last.X + 1.5, 1.3, last.Z - 0.8));
            Free("overview", new Point3(half - 0.8, 4.5, half - 0.8), new Point3(-1.5, 0.8, -1.5));
            // T-445: the same places in the thermographic camera's picture.
            number = 0;
            foreach (var station in run.Stations)
            {
                var there = AtStation($"heat-{++number}-{station.Case.Id.ToLowerInvariant()}", station, true);
                shots.Add(new Shot(there.Name, there.X, there.Z, there.Yaw, there.LookDown, true, heat: true));
            }
            foreach (var shot in shots.Where(s => s.Free != null).ToList())
            {
                Free($"heat-{shot.Name}", shot.Free!.Value.From, shot.Free.Value.To, true);
            }
            var tank = shots.First(s => s.Name == "transformer").Free!.Value;
            Free("heat-alarm", tank.From, tank.To, true, true);
            shots.AddRange(Workers(plan));
            shots.AddRange(Moods(plan));
            shots.AddRange(Walks(plan));
            if (plan.Game.StormPhase is { } phase && phase != "passed")
            {
                // T-450, last: the storm moves on from picture to picture. Version 3's views of the same names (-storm-*).
                var (eye, north, away) = (new Point3(spawn.X, 1.7, spawn.Z), new Point3(spawn.X + 4, 3.8, spawn.Z - 10), new Point3(spawn.X, 3.8, spawn.Z - 10));
                var middle = new Point3((plan.Game.Shelter!.Box.Min.X + plan.Game.Shelter.Box.Max.X) / 2, 0.9, (plan.Game.Shelter.Box.Min.Z + plan.Game.Shelter.Box.Max.Z) / 2);
                foreach (var (name, from, to) in new[]
                {
                    ("far", eye, north), ("near", eye, north), ("glow", eye, away), ("van", new Point3(0.8, 1.7, 5.8), middle),
                    ("van-front", new Point3(-9.2, 1.7, 5.2), new Point3(middle.X - 0.8, middle.Y, middle.Z)), ("passed", eye, north),
                })
                {
                    var first = AtStation(name, run.Stations[0], false);
                    shots.Add(new Shot($"storm-{name}", first.X, first.Z, first.Yaw, first.LookDown, free: (from, to), fov: 65, storm: name));
                }
            }
            if (plan.Game.Weather?.Id == Atmosphere.AshId)
            {
                shots.AddRange(InAsh(plan));
            }
            if (plan.Game.Weather?.Id == Atmosphere.HeatId)
            {
                // T-471: over the length of the site, low; the next one without it. Version 3's views of the same names.
                var first = AtStation("", run.Stations[0], false);
                foreach (var on in new[] { true, false })
                {
                    shots.Add(new Shot(on ? "shimmer" : "shimmer-off", first.X, first.Z, first.Yaw, first.LookDown, free: (new Point3(spawn.X, 1.7, spawn.Z - 1), new Point3(-6, 0.3, -14)), fov: 30, shimmer: on));
                }
            }
            if (plan.Game.Weather?.Id == Atmosphere.SnowId)
            {
                shots.AddRange(InSnow(plan));
            }
            return shots;
        }

        // T-457, last: the eruption, the film on ground and equipment, the mask, and a station before and after its question. Version 3's views of the same names.
        private static IEnumerable<Shot> InAsh(RunPlan plan)
        {
            var (x, z) = (plan.Spawn.X, plan.Spawn.Z);
            var eye = new Point3(x, 1.7, z);
            // The worker waits at the first station: at the gate the camera would stand in the helmet.
            var first = AtStation("", plan.Scene!.Stations[0], false);
            Shot From(string name, Point3 from, Point3 to, float fov, string moment = "") =>
                new Shot($"ash-{name}", first.X, first.Z, first.Yaw, first.LookDown, free: (from, to), fov: fov, fall: moment);
            Point3 There(double right, double up)
            {
                var (vx, vy, vz) = Volcano.At(right, up);
                return new Point3(vx, vy, vz);
            }
            yield return From("volcano", eye, There(10, 38), 60, "volcano");
            yield return From("volcano-near", eye, There(8, 55), 24, "volcano");
            yield return From("ground", new Point3(-3.2, 1.7, 5.5), new Point3(-5.2, 0, 3.6), 60);
            yield return From("tops", new Point3(-2.6, 3.4, 4.2), new Point3(0, 1.6, 0), 60);
            yield return new Shot("ash-worker", x, z, PlayerMotion.YawTowards(0, -1), 0, free: (new Point3(x + 0.35, 1.72, z - 0.95), new Point3(x, 1.65, z)), fov: 40, fall: "");
            foreach (var shot in AtTheQuestion(plan, "ash"))
            {
                yield return shot;
            }
        }

        // T-471, last: tops, beams, rails and signs are white, the warm transformer and all insulators and live parts bare. Version 3's views of the same names.
        private static IEnumerable<Shot> InSnow(RunPlan plan)
        {
            var (x, z) = (plan.Spawn.X, plan.Spawn.Z);
            var first = AtStation("", plan.Scene!.Stations[0], false);
            Shot From(string name, Point3 from, Point3 to, float fov) =>
                new Shot($"snow-{name}", first.X, first.Z, first.Yaw, first.LookDown, free: (from, to), fov: fov, fall: "");
            yield return From("ground", new Point3(-3.2, 1.7, 5.5), new Point3(-5.2, 0, 3.6), 60);
            yield return From("tops", new Point3(-2.6, 3.4, 4.2), new Point3(0, 1.6, 0), 60);
            yield return From("portal", new Point3(3.6, 6.4, -5.2), new Point3(0, 4.4, -1.4), 50);
            yield return From("gate", new Point3(x + 1.6, 2.3, z - 3.2), new Point3(x - 0.6, 1.7, z + 1.2), 55);
            foreach (var kiosk in plan.Scene.Stations.Where(s => s.Case.Station == "control_room"))
            {
                yield return From("kiosk", kiosk.Pose.Point(new Point3(1.9, 3.1, 2.6)), kiosk.Pose.Point(new Point3(0, 1.7, 0)), 60); // dry under the canopy
            }
            foreach (var shot in AtTheQuestion(plan, "snow"))
            {
                yield return shot;
            }
        }

        // The first station with a question about the weather, while ash or snow falls and after the station was cleaned.
        private static IEnumerable<Shot> AtTheQuestion(RunPlan plan, string what)
        {
            var first = AtStation("", plan.Scene!.Stations[0], false);
            if (AshPlan.FirstAsked(plan.Game) is { } asked)
            {
                var (at, approach) = (plan.Scene.Stations[asked].Slot.At, plan.Scene.Stations[asked].Slot.Approach);
                var (dx, dz) = (approach.A - at.X, approach.B - at.Z);
                var away = Math.Sqrt(dx * dx + dz * dz);
                (dx, dz) = (dx / away, dz / away);
                foreach (var moment in new[] { "falls", "stopped" })
                {
                    yield return new Shot($"{what}-{moment}", first.X, first.Z, first.Yaw, first.LookDown, free: (new Point3(approach.A - 1.2 * dx, 1.9, approach.B - 1.2 * dz), new Point3(approach.A + 3 * dx, 1.1, approach.B + 3 * dz)), fov: 65, fall: moment);
                }
            }
        }

        // The worker at the start, facing the site: the equipment for 24 kV and for low voltage, and one tool of every kind (T-422). The last
        // picture shows the hands over the face while burning clothes are rolled out; no flash, one moment.
        private static IEnumerable<Shot> Workers(RunPlan plan)
        {
            var levels = plan.Game.Pool.Voltages.Values.OrderByDescending(v => v.DlM).ToList();
            var (hv, lv) = (levels.First().RequiredPpe, levels.Last().RequiredPpe);
            var (x, z) = (plan.Spawn.X, plan.Spawn.Z);
            var yaw = PlayerMotion.YawTowards(0, -1);
            var chest = new Point3(x, 1.15, z);
            var (front, side) = (new Point3(x, 1.4, z - 2.9), new Point3(x + 2.9, 1.4, z));
            Shot From(string name, Point3 from, ShotWorker worker) => new Shot($"worker-{name}", x, z, yaw, 0, free: (from, chest), worker: worker);
            foreach (var (name, tool, worn) in new[]
            {
                ("stick", "hv_detector", hv), ("tester", "lv_tester", lv), ("extinguisher", "co2_extinguisher", new List<string>()),
                ("camera", "thermal_camera", new List<string> { "leather_gloves" }),
            })
            {
                var worker = new ShotWorker(worn, tool);
                yield return From($"{name}-front", front, worker);
                yield return From($"{name}-side", side, worker);
                yield return new Shot($"worker-{name}-first", x, z, yaw, 0, true, worker: worker);
            }
            yield return new Shot("worker-burning", x, z, yaw, 0, free: (new Point3(x + 1.7, 2.1, z - 1.7), new Point3(x, 0.2, z + 0.4)),
                worker: new ShotWorker(Array.Empty<string>(), null, 1.2));
        }

        // T-471: the gestures of the weather from the front and, for the elbows, from his right. Version 3's views of the same names; in the heat also two moments of the cheerful walk.
        private static IEnumerable<Shot> Moods(RunPlan plan)
        {
            var (x, z) = (plan.Spawn.X, plan.Spawn.Z);
            var moments = plan.Game.Weather?.Id switch
            {
                "heavy_rain" => new[]
                {
                    ("grumpy-shoulders", new ShotMood(WorkerMood.Grumpy)), ("grumpy-head", new ShotMood(WorkerMood.Grumpy, MoodGesture.ShakeHead, 0.3)),
                    ("grumpy-wave", new ShotMood(WorkerMood.Grumpy, MoodGesture.Dismiss, 0.5)),
                },
                Atmosphere.SnowId => new[] { ("cheerful-hands", new ShotMood(WorkerMood.Cheerful, MoodGesture.RubHands, 0.5)), ("cheerful-thumb", new ShotMood(WorkerMood.Cheerful, thumb: true)) },
                Atmosphere.HeatId => new[]
                {
                    ("quiet-forehead", new ShotMood(WorkerMood.Quiet, MoodGesture.WipeForehead, 0.5)), ("quiet-drink", new ShotMood(WorkerMood.Quiet, MoodGesture.Drink, 0.5)),
                },
                Atmosphere.AshId => new[] { ("quiet-sleeve", new ShotMood(WorkerMood.Quiet, MoodGesture.BrushSleeve, 0.5)) },
                _ => Array.Empty<(string, ShotMood)>(),
            };
            foreach (var (name, mood) in moments)
            {
                Shot From(string end, Point3 from, Point3 to) => new Shot($"mood-{name}{end}", x, z, PlayerMotion.YawTowards(0, -1), 0, free: (from, to), fov: 45, mood: mood);
                yield return From("", new Point3(x + 0.35, 1.4, z - 1.55), new Point3(x, 1.25, z));
                yield return From("-side", new Point3(x + 1.55, 1.4, z - 0.5), new Point3(x, 1.25, z - 0.1));
            }
            if (plan.Game.Weather?.Id == Atmosphere.HeatId)
            {
                foreach (var up in new[] { true, false }) // beside him all the way
                {
                    yield return new Shot($"mood-cheerful-walk-{(up ? "up" : "down")}", x, z, PlayerMotion.YawTowards(0, -1), 0,
                        free: (new Point3(x + 2.4, 1.1, z), new Point3(x, 0.95, z)), fov: 45, mood: new ShotMood(WorkerMood.Cheerful, up: up));
                }
            }
        }

        /// <summary>
        /// The runs of <c>--pool-views</c> (T-499), all drawn from the whole pool: together they have every case and every emergency, and each begins at
        /// a station that version 3's pictures of the same seed show too (<c>pool-9-station.png</c> is <c>pool-9-c03.png</c> here), except 6, the only one with C07.
        /// </summary>
        public static readonly IReadOnlyList<long> PoolSeeds = new long[] { 1, 2, 4, 6, 9, 12, 20 };

        private const long HeatScreenSeed = 4;

        // Where version 3 stands for its last heat picture and then for the dark section (MainViews.cs, HeatViews).
        private static (double X, double Z) BeforeTransformer => (2.4, SiteDimensions.TankZ + SiteDimensions.TankD / 2 + 3.6);

        /// <summary>
        /// The pictures of one of the runs of <see cref="PoolSeeds"/>: its first station and those that are not in <paramref name="seen"/> yet, each from the approach, from
        /// the working place of its first step, and as the thermographic camera shows it; switches and casualty as in version 3's <c>--connection-views</c> and
        /// <c>--look-views</c>, and the emergency with its lamp and its effect; at the very end the dark section after an outage.
        /// </summary>
        public static List<Shot> OfPool(RunPlan plan, ISet<string> seen)
        {
            var run = plan.Scene ?? throw new ArgumentException("the picture mode needs a run on the scene data", nameof(plan));
            var (shots, last) = (new List<Shot>(), new List<Shot>());
            for (var i = 0; i < run.Stations.Count; i++)
            {
                var station = run.Stations[i];
                var id = station.Case.Id;
                if (!seen.Add(id) && i > 0)
                {
                    continue;
                }
                var (index, name) = (i, FormattableString.Invariant($"pool-{plan.Game.Seed}-{id.ToLowerInvariant()}"));
                var here = new ShotScene(index);
                var there = AtStation(name, station, false);
                Shot From(string end, Point3 from, Point3 to, float fov, ShotScene scene, bool heat = false) => new Shot($"{(heat ? "heat-" : "")}{name}{end}",
                    there.X, there.Z, there.Yaw, there.LookDown, free: (station.Pose.Point(from), station.Pose.Point(to)), fov: fov, heat: heat, scene: scene);
                shots.Add(new Shot(name, there.X, there.Z, there.Yaw, there.LookDown, scene: here));
                if (AtWork(plan, index, $"{name}-work") is { } work)
                {
                    shots.Add(work);
                }
                shots.Add(From("", new Point3(0.7, 1.7, 3.4), new Point3(0, 1.4, 0), 70, here, true));
                var side = new Point3(1.6, 1.7, 3.4);
                switch (id)
                {
                    case "C02":
                        shots.Add(From("-connect", side, new Point3(0, 2.2, 0), 55, here));
                        last.Add(From("-open", side, new Point3(0, 2.2, 0), 55, new ShotScene(index, "handle")));
                        break;
                    case "C07":
                        shots.Add(From("-connect", side, new Point3(0, 2.2, 0), 55, here));
                        break;
                    case "C10":
                        shots.Add(From("-connect", new Point3(-0.8, 1.7, 4), new Point3(-1, 1.4, 0), 55, here));
                        shots.Add(From("-stuck", new Point3(2.0, 1.7, 1.6), new Point3(0, 1.1, 0.3), FreeFovDeg, here));
                        shots.Add(From("-fist", new Point3(0.9, 1.75, 0.6), new Point3(0.15, 1.5, -0.1), FreeFovDeg, here));
                        foreach (var (target, end) in new[] { ("isolator", "-down"), ("victim", "-airway"), ("victim", "-recovery") })
                        {
                            last.Add(From(end, new Point3(1.9, 1.5, 2.4), new Point3(0, 0.2, 0.9), FreeFovDeg, new ShotScene(index, target)));
                        }
                        break;
                    case "C12":
                        shots.Add(From("-connect", side, new Point3(0, 2.2, 0), 55, here));
                        shots.Add(From("-back", new Point3(-1.9, 1.7, -2.1), new Point3(0.2, 2.9, -0.4), 55, here));
                        break;
                }
                if (station.Case is HvGame.Rules.Emergency emergency)
                {
                    var alarm = new ShotScene(index, alarm: true);
                    last.Add(From("-alarm", new Point3(0.2, 1.7, 2.2), new Point3(0.2, 1.5, -0.2), FreeFovDeg, alarm));
                    last.Add(new Shot($"{name}-effect", there.X, there.Z, there.Yaw, there.LookDown, scene: alarm,
                        free: emergency.Effect == "overheat" ? (new Point3(3.4, 1.7, 4.6), new Point3(0, 1.7, 0.4)) : ((Point3, Point3)?)null));
                }
            }
            if (plan.Game.Seed == HeatScreenSeed)
            {
                // T-463: the thermographic camera's picture in its panel, in the hand at the first station (C12) and before the transformer.
                var camera = new ShotWorker(Array.Empty<string>(), "thermal_camera");
                var c12 = AtStation("pool-4-heat-screen", run.Stations[0], false);
                shots.Add(new Shot(c12.Name, c12.X, c12.Z, c12.Yaw, c12.LookDown, worker: camera, scene: new ShotScene(0), panels: true));
                var (x, z) = BeforeTransformer;
                shots.Add(new Shot("pool-4-heat-screen-transformer", x, z, PlayerMotion.YawTowards(-x, SiteDimensions.TankZ - z), c12.LookDown, true, worker: camera, scene: new ShotScene(0), panels: true));
            }
            if (plan.Game.Seed == PoolSeeds.Last())
            {
                var (x, z) = BeforeTransformer;
                last.Add(new Shot(FormattableString.Invariant($"pool-{plan.Game.Seed}-outage"), x, z, PlayerMotion.YawTowards(-x, SiteDimensions.TankZ - z), 0, scene: new ShotScene(0, outage: true)));
            }
            return shots.Concat(last).ToList();
        }

        // Where the first step with a target is done, in the equipment for this voltage and with the tool in hand, looking at the target; null if every step is a
        // question or needs a ladder.
        private static Shot? AtWork(RunPlan plan, int index, string name)
        {
            const double eye = 1.7;
            var (game, now) = (plan.Game, plan.Game.CaseIndex);
            game.CaseIndex = index;
            var kit = game.Pool.Voltages[plan.Scene!.Stations[index].Case.Voltage].RequiredPpe;
            var added = kit.Where(item => !game.Equipped.Contains(item)).ToList();
            try
            {
                added.ForEach(item => game.Equipped.Add(item)); // without it no place in a vicinity zone is allowed
                foreach (var step in plan.Scene.Stations[index].Case.Steps)
                {
                    var (target, lo, hi, tool, worn) = step switch
                    {
                        HvGame.Rules.InteractStep s when s.ClimbToM == null => (s.Target, s.MinM, s.MaxM, null, s.Requires),
                        HvGame.Rules.UseStep s => (s.Target, s.MinM, s.MaxM, s.Tool, s.Requires),
                        _ => ("", 0.0, 0.0, (string?)null, new List<string>()),
                    };
                    if (target.Length > 0 && Spots.Candidates(game, target, lo, hi).FirstOrDefault() is { } place)
                    {
                        var goal = plan.Scene.Stations[index].TargetPoint(target);
                        var (dx, dz) = (goal.X - place.X, goal.Z - place.Z);
                        return new Shot(name, place.X, place.Z, PlayerMotion.YawTowards(dx, dz), Math.Atan2(eye - goal.Y, Math.Sqrt(dx * dx + dz * dz)), true,
                            worker: new ShotWorker(kit.Union(worn).ToList(), tool), scene: new ShotScene(index));
                    }
                }
                return null;
            }
            finally
            {
                added.ForEach(item => game.Equipped.Remove(item));
                game.CaseIndex = now;
            }
        }

        /// <summary>Walks before the first of the walking pictures, metres: he walks evenly, and the legs have been seen to move.</summary>
        public const double WalkFromM = 1.6;

        // T-483: four moments of one left and one right step from the side, and in normal weather one from behind and two just after he stopped (T-495). All other pictures show him standing.
        private static IEnumerable<Shot> Walks(RunPlan plan)
        {
            var ash = plan.Game.Weather?.Id == Atmosphere.AshId;
            if (!ash && plan.Game.Weather is { Id: not "normal" })
            {
                yield break;
            }
            var (x, z) = (plan.Spawn.X, plan.Spawn.Z);
            var middle = new Point3(x, 0.9, z);
            Shot At(string name, Point3 from, double walked, double stood = 0) => new Shot(name, x, z, PlayerMotion.YawTowards(0, -1), 0, free: (from, middle), fov: 45,
                mood: ash ? new ShotMood(WorkerMood.Grumpy) : null, walked: walked, stood: stood);
            var cycle = 1.333 * WorkerBlend.WalkClipMps; // the clip has both steps
            for (var i = 0; i < 4; i++)
            {
                yield return At($"walk-side-{i + 1}", new Point3(x + 2.6, 1.1, z), WalkFromM + i * cycle / 4);
            }
            if (!ash)
            {
                var behind = new Point3(x + 0.5, 1.6, z + 2.6);
                yield return At("walk-behind", behind, WalkFromM);
                yield return At("stop-behind-1", behind, WalkFromM, 0.2);
                yield return At("stop-behind-2", behind, WalkFromM, 1);
            }
        }

        // At the approach, looking at the station (version 3's GameActions.PlaceAt).
        private static Shot AtStation(string name, StationScene station, bool first)
        {
            var (at, approach) = (station.Slot.At, station.Slot.Approach);
            return new Shot(name, approach.A, approach.B, PlayerMotion.YawTowards(at.X - approach.A, at.Z - approach.B), 0.15, first);
        }
    }
}

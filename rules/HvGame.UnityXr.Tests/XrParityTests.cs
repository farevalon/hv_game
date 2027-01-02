#nullable enable

using System.Numerics;
using System.Reflection;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Xr;
using NUnit.Framework;
using Godot = HvGame.Player;

namespace HvGame.UnityXr.Tests
{
    /// <summary>
    /// The pure half of the headset (T-551) against version 3's, part by part, with the same input in the same run. A seed fixes the input.
    /// </summary>
    public class XrParityTests
    {
        private const double Frame = 1 / 72.0;

        private Random _random = new(1);

        [SetUp]
        public void TheSameInputEveryTime() => _random = new Random(551);

        private double Between(double from, double to) => from + (to - from) * _random.NextDouble();

        private bool Now(double share) => _random.NextDouble() < share;

        private Vector3 Near(float x, float y, float z, double by) => new((float)Between(x - by, x + by), (float)Between(y - by, y + by), (float)Between(z - by, z + by));

        /// <summary>A frame's length as a headset has it: mostly even, sometimes late, now and then a hitch.</summary>
        private double Dt() => Now(0.02) ? Between(0.05, 0.4) : Now(0.1) ? 2 * Frame : Frame;

        // What only one of the two has, and why.
        private static readonly Dictionary<string, string> OnlyInVersion3 = new()
        {
            ["AimWatch"] = "Unity's rig aims with the desktop's AimPanel, which describes what it hits by itself",
            ["XrTurns"] = "version 3 draws each board by itself; Unity's boards share one picture (XrPictureTurns)",
            ["XrSettings.Keys"] = "version 3's start screen also stores the choice of cases and its last resolution (TheChoicesInAHeadsetAreStoredAlike)",
        };

        private static IEnumerable<Type> Parts => typeof(HeadPose).Assembly.GetTypes().Where(t => t.IsPublic && t.Namespace == "HvGame.Xr");

        [Test]
        public void EveryPartHasATwinWithTheSameMembersAndValues()
        {
            const BindingFlags shown = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            Assert.That(Parts.Count(), Is.GreaterThan(20));
            foreach (var type in Parts.Append(typeof(Godot.ActionFrame)).Where(t => !OnlyInVersion3.ContainsKey(t.Name)))
            {
                var ours = Twin.TypeOf(type);
                foreach (var member in type.GetMembers(shown).Where(m => m is FieldInfo or PropertyInfo or MethodInfo { IsSpecialName: false }))
                {
                    var name = $"{type.Name}.{member.Name}";
                    if (OnlyInVersion3.ContainsKey(name) || member.DeclaringType!.IsValueType && member.Name is "ToString" or "Equals" or "GetHashCode" or "Deconstruct")
                    {
                        continue;
                    }
                    Assert.That(ours.GetMember(member.Name, shown), Is.Not.Empty, name);
                    if (member is FieldInfo { IsStatic: true } field)
                    {
                        Twin.Same(ours.GetField(field.Name)!.GetValue(null), field.GetValue(null), name);
                    }
                    else if (member is PropertyInfo { GetMethod.IsStatic: true } property)
                    {
                        Twin.Same(ours.GetProperty(property.Name)!.GetValue(null), property.GetValue(null), name);
                    }
                }
            }
        }

        [Test]
        public void TheHeadAndItsStepsAreEqual()
        {
            for (var i = 0; i < 2000; i++)
            {
                var face = Vector3.Normalize(Near(0, 0, 0, 1));
                var up = Vector3.Normalize(Near(0, 0, 0, 1));
                Twin.Static(typeof(HeadPose), "Yaw", (double)face.X, (double)face.Y, (double)face.Z, (double)up.X, (double)up.Z);
                Twin.Static(typeof(HeadPose), "Turn", Between(-3, 3), Between(-3, 3), Between(-7, 7));
                Twin.Static(typeof(HeadPose), "Origin", Between(-2, 2), Between(-2, 2), Between(-4, 4), Between(-9, 9), Between(-9, 9), Between(-4, 4));
                Twin.Static(typeof(HeadPose), "Step", Between(-0.2, 0.2), Between(-0.2, 0.2));
            }
        }

        [Test]
        public void AJumpOfTheTrackingIsSeenInTheSameFrame()
        {
            var track = Twin.Of<HeadTrack>();
            var (x, z, jumps) = (0.0, 0.0, 0);
            for (var i = 0; i < 20000; i++)
            {
                var dt = Dt();
                if (Now(0.005))
                {
                    track.Do("Settle");
                }
                var far = Now(0.01) ? 2 : Now(0.05) ? 0.25 : Now(0.1) ? 4.5 * dt : 1.5 * dt;
                (x, z) = (x + Between(-far, far), z + Between(-far, far));
                jumps += (bool)track.Do("Jumped", x, z, dt)! ? 1 : 0;
            }
            Assert.That(jumps, Is.InRange(100, 10000));
        }

        [Test]
        public void TheTeleportLandsOnTheSameSpot()
        {
            var (landed, points, ours) = (0, new List<(double, double, double)>(), new List<(double, double, double)>());
            for (var i = 0; i < 2000; i++)
            {
                var way = Vector3.Normalize(Near(0, 0.2f, -0.3f, 1));
                var (x, y, z) = (Between(-9, 9), Between(-0.1, 6), Between(-9, 9));
                Twin.Static(typeof(TeleportArc), "RingBandM", Between(0, 9), Between(-0.5, 2));
                var down = TeleportArc.Fill(points, x, y, z, way.X, way.Y, way.Z);
                Assert.That(HvGame.Game.TeleportArc.Fill(ours, x, y, z, way.X, way.Y, way.Z), Is.EqualTo(down));
                Twin.Same(ours, points, "the arc");
                landed += down ? 1 : 0;
            }
            Assert.That(landed, Is.InRange(500, 1999));
        }

        private XrInput Hands(XrInput last)
        {
            double Axis(double was) => Now(0.9) ? was : Now(0.4) ? 0 : Between(-1, 1);
            double Pull(double was) => Now(0.9) ? was : Now(0.4) ? 0 : Between(0, 1);
            bool Button(bool was) => Now(0.95) ? was : !was;
            return new XrInput
            {
                LeftStick = (Axis(last.LeftStick.X), Axis(last.LeftStick.Y)),
                RightStick = (Axis(last.RightStick.X), Axis(last.RightStick.Y)),
                LeftLost = Now(0.01),
                Trigger = Pull(last.Trigger),
                Grip = Pull(last.Grip),
                A = Button(last.A),
                B = Button(last.B),
                X = Button(last.X),
                Y = Button(last.Y),
                Menu = Button(last.Menu),
                LeftClick = Button(last.LeftClick),
                RightClick = Button(last.RightClick),
            };
        }

        [Test]
        public void TheSameHandsGiveTheSameCommands()
        {
            var (controls, latch) = (Twin.Of<XrControls>(), Twin.Of<XrLatch>());
            var (input, open, page) = (new XrInput(), false, 0);
            var (acted, clicked, thrown, turned, scrolled, settings) = (0, 0, 0, 0, 0, 0);
            for (var i = 0; i < 40000; i++)
            {
                input = Hands(input);
                open = Now(0.01) ? !open : open;
                page = Now(0.01) ? _random.Next(5) : page;
                var commands = (XrCommands)controls.Do("Read", input, open, Dt(), page)!;
                latch.Do("Add", commands);
                acted += commands.Frame.Interact || commands.Frame.UseTool || commands.Frame.ClimbDown ? 1 : 0;
                thrown += commands.TeleportGo ? 1 : 0;
                turned += commands.Snap != 0 ? 1 : 0;
                scrolled += commands.Scroll != 0 ? 1 : 0;
                settings += commands.ChangeAngle || commands.ChangeVignette ? 1 : 0;
                if (Now(0.7))
                {
                    clicked += (((bool Press, int))latch.Do("Take")!).Press ? 1 : 0;
                }
            }
            Assert.That(new[] { acted, clicked, thrown, turned, scrolled, settings }, Has.All.GreaterThan(50), "all of it happened");
        }

        [Test]
        public void TheLengthOfAFrameIsTheSameWithoutOne()
        {
            var controls = Twin.Of<XrControls>();
            controls.Do("Read", new XrInput(), true);
            for (var i = 0; i < 60; i++)
            {
                controls.Do("Read", new XrInput { Trigger = i % 2 }, i < 3);
            }
        }

        [Test]
        public void TheHandsRayMeetsThePanelAtTheSamePixel()
        {
            var hits = 0;
            for (var i = 0; i < 4000; i++)
            {
                var (from, to) = (Near(0, 0, 1, 1.2), Near(0, 0, 0, 1.2) with { Z = 0 });
                var way = Vector3.Normalize(to - from) * (Now(0.1) ? -1 : 1);
                hits += Twin.Static(typeof(PanelRay), "Hit", ((double)from.X, (double)from.Y, (double)from.Z), ((double)way.X, (double)way.Y, (double)way.Z), 2.0, 1.6, 1960, 1540) != null ? 1 : 0;
            }
            Assert.That(hits, Is.InRange(500, 3900));
        }

        [Test]
        public void TheCoverOverTheEyesIsEqual()
        {
            var (comfort, dark, flashes, waits, lit) = (Twin.Of<XrComfort>(), 0, 0, 0, 0);
            var (black, flash, glow, away, still, edges, sky, boards) = (0.0, 0.0, 0.0, 0.0, false, true, 0.0, 0);
            for (var i = 0; i < 8000; i++)
            {
                if (Now(0.01))
                {
                    comfort.Do("Blink");
                }
                if (Now(0.02))
                {
                    comfort.Do("Turned");
                }
                black = Now(0.01) ? Between(0, 1) : Now(0.02) ? 0 : black;
                flash = Now(0.15) ? 0.6 : Now(0.3) ? 0 : flash;
                glow = Now(0.02) ? Between(0, 0.8) : glow;
                away = Now(0.02) ? Between(0, 0.8) : away;
                (still, edges) = (Now(0.01) ? !still : still, Now(0.01) ? !edges : edges);
                sky = Now(0.01) ? Between(0, 1) : Now(0.03) ? 0 : sky; // a lightning (T-563, T-565): SkyWaits and SkyCounts are compared too
                boards = Now(0.01) ? 1 : Now(0.02) ? 0 : boards; // one of them came and went (T-572)
                var cover = (XrCover)comfort.Do("Tick", Dt(), away, edges, black, flash, glow, still, sky, boards)!;
                waits += comfort.Theirs<bool>("SkyWaits") ? 1 : 0;
                lit += comfort.Theirs<bool>("SkyCounts") ? 1 : 0;
                Twin.Static(typeof(XrComfort), "Light", cover, Between(0, 1), Between(0, 1));
                dark += cover.Dark > 0.5 ? 1 : 0;
                flashes += cover.Flash > 0.5 ? 1 : 0;
            }
            Assert.That((dark > 100, flashes > 100, waits is > 100 and < 7900, lit is > 100 and < 7900), Is.EqualTo((true, true, true, true)));
        }

        [Test]
        public void TheArcAndTheConeAreEqual()
        {
            var cone = Twin.Of<XrCone>();
            for (var i = 0; i < 4000; i++)
            {
                Twin.Static(typeof(XrArc), "At", Between(-0.1, 1), Now(0.5), Between(-0.1, 1));
                Twin.Static<XrCone>("Fit", Between(-0.1, 4), 0.24);
                cone.Do("Tick", Dt(), Between(0, 4), 0.24, i % 300 > 150);
            }
        }

        private static readonly (string Name, object? Argument)[] Heard =
        {
            ("sound", "violation"), ("sound", "warning"), ("sound", "success"), ("sound", "click"), ("sound", null), ("held", "hv_detector"),
            ("climb", null), ("electrocuted", null), ("burned", null), ("say", "x"), ("respawn", null),
        };

        private GameEvent Event()
        {
            var (name, argument) = Heard[_random.Next(Heard.Length)];
            return new GameEvent(name, argument == null ? Array.Empty<object?>() : new[] { argument });
        }

        [Test]
        public void TheHandsFeelTheSame()
        {
            var (haptics, felt) = (Twin.Of<XrHaptics>(), 0);
            for (var i = 0; i < 20000; i++)
            {
                if (Now(0.02))
                {
                    haptics.Do("Hear", Event());
                }
                felt += haptics.Do("Tick", Dt(), i % 1000 > 800) != null ? 1 : 0;
            }
            Assert.That(felt, Is.GreaterThan(200));
        }

        [Test]
        public void TheHeadsetsValuesAreEqualOnEveryQuality()
        {
            foreach (var level in Enum.GetValues<World.QualityLevel>())
            {
                foreach (var value in new[] { "PictureScale", "LiveShadows", "GroundShadow" })
                {
                    Twin.Static(typeof(XrHeadset), value, level);
                }
            }
            foreach (var rates in new[] { Array.Empty<double>(), new[] { 0.0 }, new[] { 120.0, 72, 90 }, new[] { 60.0 }, new[] { 90.0, 80, 60 }, new[] { 71.9 } })
            {
                Twin.Static(typeof(XrHeadset), "Rate", rates);
                Twin.Static(typeof(XrHeadset), "PhysicsTicks", rates.Append(0).First());
            }
        }

        /// <summary>A store that both games' settings can use.</summary>
        private sealed class Store : Ui.ISettingsStore, Game.ISettingsStore
        {
            public Dictionary<string, string> All { get; } = new();

            public string? Get(string key) => All.GetValueOrDefault(key);

            public void Set(string key, string value) => All[key] = value;
        }

        [Test]
        public void TheChoicesInAHeadsetAreStoredAlike()
        {
            var (ours, theirs) = (new Store(), new Store());
            var (mine, original) = (new Game.XrSettings(ours), new XrSettings(theirs));
            var known = Game.XrSettings.Keys;
            Assert.That(XrSettings.Keys.Except(known), Is.EquivalentTo(new[] { Ui.UserSettings.ReleaseKey, Ui.UserSettings.AutomaticLinesKey }), "only version 3 has these choices");
            Assert.That(known, Is.SupersetOf(new[] { XrSettings.SnapKey, XrSettings.VignetteKey, XrSettings.VibrationKey, Ui.UserSettings.QualityKey }));
            var words = new[] { "on", "off", "30", "45", "60", "", "low", "high", "third", "first", "grumpy" };
            for (var i = 0; i < 3000; i++)
            {
                switch (_random.Next(5))
                {
                    case 0:
                        mine.Vignette = original.Vignette = Now(0.5);
                        break;
                    case 1:
                        mine.Vibration = original.Vibration = Now(0.5);
                        break;
                    case 2:
                        Assert.That(mine.NextAngle(), Is.EqualTo(original.NextAngle()));
                        break;
                    default:
                        var (key, word) = (known[_random.Next(known.Count)], words[_random.Next(words.Length)]);
                        mine.Set(key, word);
                        original.Set(key, word);
                        break;
                }
                Assert.That((mine.SnapDegrees, mine.Vignette, mine.Vibration), Is.EqualTo((original.SnapDegrees, original.Vignette, original.Vibration)));
                foreach (var key in known)
                {
                    Assert.That(mine.Get(key), Is.EqualTo(original.Get(key)), key);
                }
                Assert.That(ours.All, Is.EquivalentTo(theirs.All));
            }
        }

        /// <summary>docs/desktop-guidelines.md, "Only in VR": who chose nothing gets the gentle way.</summary>
        [Test]
        public void AHeadsetBeginsGently()
        {
            var comfort = new Game.XrSettings(new Store());
            var settings = new Game.UserSettings(comfort);
            Assert.That((settings.ReduceFlash, comfort.Vignette, comfort.Vibration), Is.EqualTo((true, true, true)));
            Assert.That(settings.Quality, Is.EqualTo(Game.QualityLevel.Medium));
            Assert.That(Game.XrHeadset.GroundShadow(settings.Quality), Is.True, "the shadows are drawn once");
            Assert.That(Game.XrHeadset.LiveShadows(settings.Quality), Is.False);
        }

        [Test]
        public void TheToolsLieInTheHandAlike()
        {
            var tools = RepoData.Pool.Items.Select(i => i.Id).ToList();
            Assert.That(tools, Has.Count.GreaterThan(10));
            foreach (var id in tools.Append("nothing"))
            {
                Twin.Static(typeof(XrTools), "Pose", id);
            }
        }

        private static Area[] Boxes => new[] { new Area(60, 20, 640, 120), new Area(160, 240, 540, 300) };

        private Sight Look(BoardPlan plan)
        {
            var eye = Near(0, 1.6f, 0, 0.3);
            var ahead = Vector3.Normalize(Near(0, -0.2f, -1, 0.4));
            var right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY));
            return new Sight(Pane.Facing(plan, eye + Near(0, -0.4f, -1.2f, 0.4), eye), eye, right, Vector3.Cross(right, ahead), ahead);
        }

        [Test]
        public void TheBoardsStandAndHideAlike()
        {
            for (var i = 0; i < 1500; i++)
            {
                var sight = Look(XrBoards.View);
                var plan = i % 2 == 0 ? XrBoards.Hand : XrBoards.Finder;
                var (hand, eyes) = (Near(-0.2f, 1.2f, -0.3f, 0.3), sight.Eye);
                var near = Pane.Facing(plan, hand, eyes);
                var part = new Area(Between(0, 200), Between(0, 200), Between(200, 480), Between(200, 360));
                Twin.Same(Game.Pane.Facing(Mine<Game.BoardPlan>(plan), hand, eyes), near, "facing");
                var (ours, our) = (Mine<Game.Sight>(sight), Mine<Game.Pane>(near));
                Twin.Same(our.At(part.Left, part.Top), near.At(part.Left, part.Top), "a point");
                Twin.Same(our.Behind(eyes, eyes + sight.Ahead), near.Behind(eyes, eyes + sight.Ahead), "behind a point");
                var aside = sight.Right * 0.03f;
                Twin.Same(ours.Board.Hidden(eyes - aside, eyes + aside, our, Mine<Game.Area>(part)), sight.Board.Hidden(eyes - aside, eyes + aside, near, part), "hidden");
                Twin.Same(ours.Out(Mine<Game.Area>(part)), sight.Out(part), "out of view");
                Twin.Same(ours.Gaze, sight.Gaze, "gaze");
                Twin.Static(typeof(XrPlaces), "OverHand", plan, hand, eyes, Between(-0.2, 0.3));
                Twin.Static<XrAside>("DegreesLeft", near, part, eyes, sight.Right, sight.Ahead);
                Twin.Static<Sight>("OutOf", Between(0, 50));
                Twin.Same(Mine<Game.Area>(part).Moved(3, -4), part.Moved(3, -4), "moved");
                Twin.Same(Mine<Game.Area>(part).Grown(7), part.Grown(7), "grown");
                Assert.That(Mine<Game.Area>(part).Meets(Mine<Game.Area>(Boxes[0])), Is.EqualTo(part.Meets(Boxes[0])));
                Twin.Same(Mine<Game.BoardPlan>(plan).Degrees(14), plan.Degrees(14), "degrees");
            }
        }

        private static T Mine<T>(object theirs) => (T)Twin.Ours(theirs, typeof(T))!;

        [Test]
        public void TheMessageFindsTheSameFreePlace()
        {
            var (mine, original) = (new Game.FreePlace(), new FreePlace());
            var (ours, moves, lost) = (Boxes.Select(b => Mine<Game.Area>(b)).ToArray(), 0, 0);
            var shown = typeof(FreePlace).GetProperties().Where(p => p.GetMethod!.IsPublic).ToList();
            Assert.That(shown, Is.Not.Empty);
            var (sight, blocked, at) = (Look(XrBoards.View), Array.Empty<Area>(), "");
            for (var i = 0; i < 4000; i++)
            {
                if (Now(0.03))
                {
                    sight = Look(XrBoards.View);
                }
                if (Now(0.03))
                {
                    blocked = Enumerable.Range(0, _random.Next(4)).Select(_ => new Area(0, 0, Between(100, 500), Between(60, 300)).Moved(Between(-200, 600), Between(-200, 300))).ToArray();
                }
                var boxes = i % 500 > 450 ? 0 : i % 500 > 250 ? 1 : 2;
                var dt = Dt();
                var may = !Now(0.3);
                original.Tick(dt, Boxes.AsSpan(0, boxes), blocked, sight, may);
                mine.Tick(dt, ours.AsSpan(0, boxes), blocked.Select(b => Mine<Game.Area>(b)).ToArray(), Mine<Game.Sight>(sight), may);
                foreach (var property in shown)
                {
                    Twin.Same(typeof(Game.FreePlace).GetProperty(property.Name)!.GetValue(mine), property.GetValue(original), $"{property.Name}, frame {i}");
                }
                var now = string.Join(" ", shown.Select(p => p.GetValue(original)));
                moves += now != at ? 1 : 0;
                lost += FreePlace.Clear(Boxes, blocked, (0, 0), FreePlace.Air) ? 0 : 1;
                Assert.That(Game.FreePlace.Clear(ours, blocked.Select(b => Mine<Game.Area>(b)).ToArray(), (0, 0), Game.FreePlace.Air), Is.EqualTo(FreePlace.Clear(Boxes, blocked, (0, 0), FreePlace.Air)));
                at = now;
            }
            Assert.That((moves > 100, lost > 100), Is.EqualTo((true, true)), "it had to move");
        }

        [Test]
        public void TheBoardsFollowTheHeadAndTheHandAlike()
        {
            var (follow, aside) = (Twin.Of<LazyFollow>(), Twin.Of<XrAside>());
            var (yaw, pitch, x) = (0.0, 0.0, 0.0);
            for (var i = 0; i < 6000; i++)
            {
                if (Now(0.005))
                {
                    follow.Do("Reset");
                }
                (yaw, pitch, x) = (yaw + Between(-0.1, 0.11), Math.Clamp(pitch + Between(-0.1, 0.1), -1.5, 1.5), Now(0.01) ? Between(-9, 9) : x + Between(-0.02, 0.02));
                var dt = Dt();
                follow.Do("Tick", dt, yaw, pitch, (x, Between(1.55, 1.65), 2 * x));
                aside.Do("Tick", dt, i % 120 > 60, !Now(0.1));
                var sight = Look(XrBoards.View);
                aside.Do("LeftOf", sight.Eye + Near(-0.25f, -0.4f, -0.3f, 0.15), sight.Eye, sight.Right, sight.Ahead, new Area(0, 0, 320, 200));
            }
        }

        /// <summary>T-572: what comes, goes and moves before a dark view, with a trembling aim, quick throws and hands that the headset loses. What it must hold, version 3's SteadyBoardsTests say.</summary>
        [Test]
        public void TheBoardsKeepStillAlike()
        {
            var (mine, original, moved, flashes) = (new Game.SteadyBoards(), new SteadyBoards(), 0, 0);
            var (ours, theirs) = (new[] { mine.Hand, mine.Finder, mine.Message, mine.Prompt, mine.Outline }, new[] { original.Hand, original.Finder, original.Message, original.Prompt, original.Outline });
            var (wanted, sizes, sight, blocked, throwing) = (new bool[theirs.Length], new double[4], Look(XrBoards.View), Array.Empty<Area>(), false);
            for (var i = 0; i < 6000; i++)
            {
                var (dt, waits, black, fades) = (Dt(), Now(0.3), Now(0.03), Now(0.2));
                original.Begin(dt, waits, black, fades);
                mine.Begin(dt, waits, black, fades);
                for (var n = 0; n < theirs.Length; n++)
                {
                    var busy = i % 600 < 400; // then they rest
                    wanted[n] ^= busy && Now(0.06);
                    var another = busy && Now(0.05);
                    Assert.That(mine.Show(ours[n], wanted[n], another), Is.EqualTo(original.Show(theirs[n], wanted[n], another)), $"box {n}, frame {i}");
                }
                throwing = i % 600 < 400 && throwing ^ Now(0.05);
                original.Throw(throwing);
                mine.Throw(throwing);
                sizes = sizes.Select(s => i % 600 < 400 && Now(0.05) ? _random.Next(1, 5) * 100.0 : s).ToArray();
                original.MessageSize.Tick(dt, sizes[0], sizes[1], original.Message);
                mine.MessageSize.Tick(dt, sizes[0], sizes[1], mine.Message);
                original.PromptSize.Tick(dt, sizes[2], sizes[3], original.Prompt);
                mine.PromptSize.Tick(dt, sizes[2], sizes[3], mine.Prompt);
                sight = Now(0.02) ? Look(XrBoards.View) : sight;
                blocked = Now(0.03) ? Enumerable.Range(0, _random.Next(4)).Select(_ => new Area(0, 0, Between(100, 500), Between(60, 300)).Moved(Between(-200, 600), Between(-200, 300))).ToArray() : blocked;
                var boxes = Boxes.Where((_, n) => theirs[n + 2].Shown).ToArray();
                original.Move(boxes, blocked, sight);
                mine.Move(boxes.Select(b => Mine<Game.Area>(b)).ToArray(), blocked.Select(b => Mine<Game.Area>(b)).ToArray(), Mine<Game.Sight>(sight));
                Twin.Same(mine, original, $"frame {i}");
                (moved, flashes) = (moved + (original.Place.Changed ? 1 : 0), flashes + original.Flashes);
            }
            Assert.That((moved > 20, flashes is > 100 and < 5900), Is.EqualTo((true, true)), $"{moved} moves, {flashes} frames with a flash");
        }

        [Test]
        public void TheSpeedHasTheSameLines()
        {
            var (speed, lines) = (Twin.Of<XrSpeed>(), new List<string>());
            var (bytes, small, full, tool, quality, playing) = (0L, 0, 0, (string?)null, World.QualityLevel.Medium, true);
            for (var i = 0; i < 60000; i++)
            {
                if (Now(0.005))
                {
                    speed.Do("Hear", Event());
                }
                (bytes, small, full) = (bytes + _random.Next(2000), small + (Now(0.01) ? 1 : 0), full + (Now(0.001) ? 1 : 0));
                tool = Now(0.002) ? null : Now(0.002) ? "hv_detector" : tool;
                quality = Now(0.0002) ? Enum.GetValues<World.QualityLevel>()[_random.Next(3)] : quality;
                playing = Now(0.002) ? !playing : playing || Now(0.02);
                lines.AddRange(new[] { speed.Do("Add", new XrFrame(1000 * Dt(), playing, Now(0.01), Now(0.005), tool, quality, 1000 * Frame, bytes, small, full)) }.OfType<string>());
                speed.Do("Drawn", (long)_random.Next(200, 700), (long)_random.Next(50000, 200000), 2016, Now(0.1) ? 1900 : 2112);
                if (i % 7000 == 6999)
                {
                    lines.AddRange(new[] { speed.Do("SoFar"), speed.Do("SoFar"), i % 14000 == 13999 ? speed.Do("End") : null }.OfType<string>());
                }
            }
            Assert.That(lines, Has.Count.GreaterThan(20));
            Assert.That(speed.Do("End"), Is.Not.Null);
            Assert.That(speed.Do("End"), Is.Null);
        }

        private static (Rules.Game Game, HvGame.Run.RunPlan Plan) Run()
        {
            var plan = HvGame.Run.RunPlan.ForSeed(RepoData.Pool, 42, "v2.0");
            return (plan.Game, plan);
        }

        [Test]
        public void WhatIsCarriedIsLookedAtWhenItChanges()
        {
            var ((game, _), watch) = (Run(), Twin.Of<CarriedWatch>());
            var (items, changes) = (game.Pool.Items.Select(i => i.Id).ToList(), 0);
            for (var i = 0; i < 600; i++)
            {
                if (Now(0.4))
                {
                    game.ToggleItem(items[_random.Next(items.Count)]);
                }
                if (Now(0.1))
                {
                    game.NextTool();
                }
                changes += (bool)watch.Do("Changed", game.Equipped, game.Held)! ? 1 : 0;
            }
            Assert.That(changes, Is.InRange(50, 550));
        }
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-511: nothing in the headset's own code makes garbage in every frame, and the log tells how fast the game was.</summary>
    public class XrSpeedTests
    {
        private const double Ms = 1000 / 72.0;

        private static RunPlan Run() => RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");

        private static XrFrame Picture(double ms = Ms, bool playing = true, string? tool = null, QualityLevel quality = QualityLevel.Medium, long bytes = 0, int collections = 0,
            int full = 0, bool dying = false, bool moved = false) => new(ms, playing, dying, moved, tool, quality, Ms, bytes, collections, full);

        /// <summary>Bytes this thread allocates in <paramref name="frames"/> calls, after a second of warming up.</summary>
        private static long Allocated(Action<int> frame, int frames = 5000)
        {
            for (var i = 0; i < 400; i++)
            {
                frame(i);
            }
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 400; i < 400 + frames; i++)
            {
                frame(i);
            }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        [Test]
        public void TheViewsCoverAllocatesNothing()
        {
            var (comfort, seen) = (new XrComfort(), 0.0);
            Assert.That(Allocated(i =>
            {
                if (i % 23 == 0)
                {
                    comfort.Turned();
                }
                if (i % 41 == 0)
                {
                    comfort.Blink();
                }
                var t = i % 300 * Ms / 1000;
                var cover = comfort.Tick(Ms / 1000, i % 97 * 0.01, true, FlashSchedule.DeathFade(t, HvGame.Rules.Game.DeathSeconds), XrComfort.FlashShare * FlashSchedule.Opacity(t, false),
                    HeatGlow.Burning * BurnLook.Level(t), i % 600 < 300);
                var (light, bolts) = XrArc.At(t, false, cover.Flash);
                seen += cover.Dark + light + bolts;
            }), Is.Zero);
            Assert.That(seen, Is.GreaterThan(0));
        }

        [Test]
        public void HandsHeadAndBoardsAllocateNothing()
        {
            var (controls, latch, track, follow, haptics) = (new XrControls(), new XrLatch(), new HeadTrack(), new LazyFollow(), new XrHaptics());
            var points = new List<(double X, double Y, double Z)>(TeleportArc.MaxPoints);
            var settings = new UserSettings(new XrSettings(new NewTexts()));
            var own = new XrSettings(new NewTexts());
            var events = new[] { new GameEvent("electrocuted", Array.Empty<object?>()), new GameEvent("sound", new object?[] { "violation" }), new GameEvent("held", new object?[] { "x" }) };
            var seen = 0.0;
            Assert.That(Allocated(i =>
            {
                var stick = Math.Sin(i * 0.05);
                latch.Add(controls.Read(new XrInput { LeftStick = (0, stick), RightStick = (stick, 0), Trigger = stick, A = i % 9 == 0 }, i % 500 > 400));
                seen += latch.Take().Scroll + (track.Jumped(stick, 0, Ms / 1000) ? 1 : 0);
                follow.Tick(Ms / 1000, stick * 3, stick, (stick, 1.6, 0));
                if (i % 150 == 0)
                {
                    haptics.Hear(events[i / 150 % events.Length]);
                }
                seen += haptics.Tick(Ms / 1000)?.Strength ?? 0;
                TeleportArc.Fill(points, 0, 1.2, 0, 0.7, stick, 0.7);
                seen += PanelRay.Hit((0, 0, 1), (stick, 0, -1), 2, 1, 100, 50)?.X ?? 0;
                seen += HeadPose.Origin(stick, 0, stick, 1, 1, 0).X + HeadPose.Step(stick, 0).X + HeadPose.Yaw(stick, 0, 1, 0, 0);
                seen += (own.Vignette ? 1 : 0) + (own.Vibration ? 1 : 0) + (settings.ReduceFlash ? 1 : 0) + (int)settings.Quality;
            }), Is.Zero);
            Assert.That(seen, Is.Not.Zero);
        }

        /// <summary>A store that makes a new text for every question, as the settings file does.</summary>
        private sealed class NewTexts : ISettingsStore
        {
            private readonly MemorySettingsStore _store = new();

            public string? Get(string key) => _store.Get(key) is { } text ? new string(text.AsSpan()) : new string("on".AsSpan());

            public void Set(string key, string value) => _store.Set(key, value);
        }

        [Test]
        public void AChangedChoiceIsReadAgain()
        {
            var settings = new XrSettings(new NewTexts());
            Assert.That(settings.Vignette, Is.True);
            settings.Vignette = false;
            Assert.That(settings.Vignette, Is.False);
            var shared = new UserSettings(settings);
            Assert.That(shared.Quality, Is.EqualTo(QualityLevel.Medium));
            shared.Quality = QualityLevel.High;
            Assert.That((shared.Quality, settings.Get(UserSettings.QualityKey)), Is.EqualTo((QualityLevel.High, "high")));
        }

        [Test]
        public void EquipmentAndAimAreLookedUpOnlyWhenTheyChange()
        {
            var game = Run().Game;
            var (carried, aim) = (new CarriedWatch(), new AimWatch());
            var hits = Enumerable.Range(0, game.Stations.Count).SelectMany(s => game.Stations[s].Targets.Keys.Select(t => new Hit(s, t, "x"))
                .Concat(game.Stations[s].Live.Select((_, i) => new Hit(s, null, "x") { Live = i })))
                .Append(new Hit(null, null, SitePlan.TankLabel)).Append(new Hit(null, null, SitePlan.FenceLabel)).ToList();
            void Same(Hit? hit, bool screen)
            {
                var (now, fresh) = (aim.Describe(game, hit, screen), Aiming.Describe(game, hit, screen));
                Assert.That((now?.Station, now?.Target, now?.Label, now?.Info, now?.Live), Is.EqualTo((fresh?.Station, fresh?.Target, fresh?.Label, fresh?.Info, fresh?.Live)));
                Assert.That(aim.Describe(game, hit, screen), Is.SameAs(now));
            }
            void All()
            {
                foreach (var hit in hits)
                {
                    Same(hit, false);
                }
                Same(hits[0], true);
                Same(null, false);
            }
            All();
            Assert.That(carried.Changed(game.Equipped, game.Held), Is.True, "the first time");
            foreach (var id in new[] { "hv_detector", "gloves_class0", "hv_detector" }) // taken, taken, laid down
            {
                Assert.That(carried.Changed(game.Equipped, game.Held), Is.False);
                game.ToggleItem(id);
                Assert.That(carried.Changed(game.Equipped, game.Held), Is.True, id);
            }
            var same = game.Equipped.Count;
            game.ToggleItem("gloves_class0");
            game.ToggleItem("leather_gloves");
            Assert.That((game.Equipped.Count, carried.Changed(game.Equipped, game.Held)), Is.EqualTo((same, true)), "as many, but another one");
            Assert.That(Allocated(i =>
            {
                carried.Changed(game.Equipped, game.Held);
                aim.Describe(game, hits[1], false);
            }), Is.Zero);
        }

        [Test]
        public void ThePicturesAreCountedWithoutGarbage()
        {
            var speed = new XrSpeed();
            var happened = new GameEvent("climb", Array.Empty<object?>());
            Assert.That(Allocated(i =>
            {
                if (i % 400 == 0)
                {
                    speed.Hear(happened);
                }
                speed.Add(Picture(i % 50 == 0 ? 30 : 1, tool: i % 300 > 150 ? "a" : null, moved: i % 90 == 0)); // short ones: no line is due in this test
                if (speed.WantsDrawn)
                {
                    speed.Drawn(500, 100000, 2016, 2112);
                }
            }), Is.Zero);
        }

        [Test]
        public void EveryHalfMinuteOfPlayGivesALine()
        {
            var speed = new XrSpeed();
            var lines = new List<string>();
            void Go(int n, Func<int, XrFrame> picture)
            {
                for (var i = 0; i < n; i++)
                {
                    if (speed.Add(picture(i)) is { } line)
                    {
                        lines.Add(line);
                    }
                    if (speed.WantsDrawn)
                    {
                        speed.Drawn(i < 720 ? 700 : 900, 250000, 2016, 2112);
                    }
                }
            }
            Go(500, i => Picture(playing: false)); // the start screen
            Go(72 * 2 + 2, i => Picture(500 > i ? Ms : 0)); // the first two seconds do not count
            speed.Hear(new GameEvent("caseDone", new object?[] { "secret" }));
            Go(1, _ => Picture(48.2, bytes: 1_000_000, collections: 1, full: 1));
            Go(72 * 20, i => Picture(bytes: 2_500_000, collections: 3, full: 1));
            Go(1000, i => Picture(playing: false, bytes: 99_000_000, collections: 50, full: 9)); // a dialog: neither its time nor its garbage
            Assert.That(lines, Is.Empty);
            Go(72 * 10 + 3, i => Picture(bytes: 99_000_000, collections: 50, full: 9));
            Assert.That(lines, Has.Count.EqualTo(1));
            Assert.That(lines[0], Does.StartWith("[Speed] 30 s of play, quality medium: 71.9 pictures a second, 1 late (0.0 %), worst 48.2 ms 44 s ago (first seconds, garbage collection, event caseDone); ")
                .And.Contain(" draw calls (most 900), 250000 triangles (most 250000), 2016 x 2112 pixels for each eye; garbage 2.5 MB, collected 3 small, 1 full"));
            Assert.That(lines[0], Does.Not.Contain("secret"));
            Go(72 * 20, i => Picture(i % 10 == 0 ? 2 * Ms : Ms, bytes: 99_000_000, collections: 50, full: 9));
            Assert.That(lines, Has.Count.EqualTo(1));
            Go(1, i => Picture(quality: QualityLevel.Low, bytes: 99_000_000, collections: 50, full: 9)); // another quality: what was measured so far is told
            Assert.That(lines[1], Does.StartWith("[Speed] 22 s of play, quality medium: 65.5 pictures a second, 144 late (10.0 %), worst 27.8 ms "));
            var run = speed.SoFar();
            Assert.That(run, Does.StartWith("[Speed] run so far, 52 s of play, quality low and medium: "));
            Assert.That(speed.SoFar(), Is.Null, "nothing new");
            Assert.That(speed.End(), Does.StartWith("[Speed] run, 52 s of play, "));
            Assert.That((speed.End(), speed.SoFar()), Is.EqualTo(((string?)null, (string?)null)));
        }

        [TestCase("tool changed")]
        [TestCase("death sequence")]
        [TestCase("the view jumped or turned")]
        [TestCase("dialog closed")]
        [TestCase("garbage collection")]
        [TestCase("nothing special")]
        public void TheWorstPictureNamesWhatHappened(string why)
        {
            var speed = new XrSpeed();
            void Go(int n, string? tool = null, bool dying = false, bool moved = false, bool playing = true, double ms = Ms, int full = 0)
            {
                for (var i = 0; i < n; i++)
                {
                    speed.Add(Picture(ms, playing, tool, dying: dying, moved: moved, full: full));
                }
            }
            Go(72 * 8);
            Go(why == "dialog closed" ? 20 : 0, playing: false);
            Go(2);
            Go(1, why == "tool changed" ? "hv_detector" : null, why == "death sequence", why == "the view jumped or turned", ms: 40, full: why == "garbage collection" ? 1 : 0); // Mono counts a full one only there
            Go(100, why == "tool changed" ? "hv_detector" : null, full: why == "garbage collection" ? 1 : 0);
            Assert.That(speed.End(), Does.Contain($"worst 40.0 ms 1 s ago ({why}); 0 draw calls (most 0), 0 triangles (most 0), picture size not known; "));
        }

        /// <summary>
        /// What the rest of a frame allocates belongs to the rules, which all versions share. At the start it is 240 bytes: the
        /// walks through the live parts (136), the key of the one fire (72) and the result (32); near a live part its name and
        /// distance come on top. The limit leaves room for that, not for a name of every live part or a list in every frame.
        /// </summary>
        [TestCase("v2.0")]
        [TestCase(null)] // the headset's draw, here with a step that asks for equipment
        public void WhatAStepOfTheRulesAllocatesIsKnown(string? release)
        {
            var run = RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, release);
            var actions = new GameActions(run);
            var bytes = Allocated(_ => actions.Step(default, Ms / 1000, null), 2000) / 2000;
            TestContext.Out.WriteLine($"a step of the rules allocates {bytes} bytes, {bytes * 72 / 1e6:0.000} MB a second");
            Assert.That(bytes, Is.LessThan(400));
            Assert.That(Allocated(i => actions.CanTeleport(i % 9 - 4, i % 7 - 3), 2000) / 2000, Is.Zero, "the teleport's ring asks this in every frame");
        }
    }
}

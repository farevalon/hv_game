#nullable enable

using HvGame.Audio;
using HvGame.Rules;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-300: the electrocution sequence's overlays follow the rules' clock (<c>Game.DeathSeconds</c>, never a copy),
    /// the flash is flash.js's schedule (strobe or the one steady fade), the thud plays once at 1.15 s, the view fades
    /// to black and back in after the respawn and stays black after a game over; and the sound cues of the events.
    /// </summary>
    public class ElectrocutionTests
    {
        private const double Dt = 1.0 / 60;

        private static List<OverlayFrame> Sequence(ElectrocutionOverlay overlay, bool gameOver = false)
        {
            var frames = new List<OverlayFrame>();
            var left = HvGame.Rules.Game.DeathSeconds;
            while (left > 0)
            {
                frames.Add(overlay.Tick(Dt, true, left, gameOver));
                left = Math.Max(0, left - Dt);
            }
            for (var i = 0; i < 60; i++)
            {
                frames.Add(overlay.Tick(Dt, false, 0, gameOver));
            }
            return frames;
        }

        [Test]
        public void TheFlashIsFlashJsScheduleOnTheRulesClock()
        {
            var overlay = new ElectrocutionOverlay();
            var frames = Sequence(overlay);
            foreach (var f in frames.Where(f => f.Elapsed >= 0))
            {
                Assert.That(f.Flash, Is.EqualTo(FlashSchedule.Opacity(f.Elapsed)).Within(1e-12));
                Assert.That(f.FlashColour, Is.EqualTo(Palette.FlashStrobe));
            }
            Assert.That(frames.First().Flash, Is.EqualTo(1), "the strobe starts bright");
            Assert.That(frames.Count(f => f.Thud), Is.EqualTo(1), "one thud");
            var thud = frames.First(f => f.Thud);
            Assert.That(thud.Elapsed, Is.GreaterThanOrEqualTo(SoundBank.ThudAtSeconds).And.LessThan(SoundBank.ThudAtSeconds + 2 * Dt));
            var dying = frames.Where(f => f.Elapsed >= 0).ToList();
            Assert.That(dying.Last().Black, Is.GreaterThan(0.9), "black at the end");
            Assert.That(dying.First().Black, Is.EqualTo(0));
            var after = frames.Where(f => f.Elapsed < 0).ToList();
            Assert.That(after.First().Black, Is.EqualTo(1).Within(1e-9), "the respawn starts black");
            Assert.That(after.Last().Black, Is.EqualTo(0), "and fades back in");
            Assert.That(after.All(f => f.Flash == 0), Is.True);
        }

        [Test]
        public void ReduceFlashingIsOneSteadyRedFade()
        {
            var overlay = new ElectrocutionOverlay { Reduced = true };
            var frames = Sequence(overlay).Where(f => f.Elapsed >= 0).ToList();
            var peak = frames.FindIndex(f => f.Flash == frames.Max(g => g.Flash));
            for (var i = 1; i < frames.Count; i++)
            {
                if (i <= peak)
                {
                    Assert.That(frames[i].Flash, Is.GreaterThanOrEqualTo(frames[i - 1].Flash - 1e-12));
                }
                else
                {
                    Assert.That(frames[i].Flash, Is.LessThanOrEqualTo(frames[i - 1].Flash + 1e-12));
                }
            }
            Assert.That(frames[0].FlashColour, Is.EqualTo(Palette.Token("fill-danger")));
            Assert.That(frames.Max(f => f.Flash), Is.LessThanOrEqualTo(FlashSchedule.ReducedPeak + 1e-12));
        }

        [Test]
        public void StrobeFramesStayAtOrUnderThreeFlashesASecond()
        {
            // Rising edges (opacity up by at least 0.1 after a fall) in any 1 s window of the sampled sequence.
            var frames = Sequence(new ElectrocutionOverlay()).Where(f => f.Elapsed >= 0).ToList();
            var rises = new List<double>();
            for (var i = 1; i < frames.Count; i++)
            {
                if (frames[i].Flash - frames[i - 1].Flash >= 0.1)
                {
                    rises.Add(frames[i].Elapsed);
                }
            }
            Assert.That(rises, Is.Not.Empty);
            foreach (var t in rises)
            {
                Assert.That(rises.Count(r => r >= t && r < t + 1), Is.LessThanOrEqualTo(3));
            }
        }

        [Test]
        public void AfterAGameOverTheViewStaysBlack()
        {
            var frames = Sequence(new ElectrocutionOverlay(), gameOver: true);
            Assert.That(frames.Where(f => f.Elapsed < 0).All(f => f.Black == 1), Is.True);
        }

        [Test]
        public void ARealElectrocutionDrivesTheOverlay()
        {
            var game = TestRuns.Pair();
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], 0, 0);
            Assert.That(game.Dying, Is.True);
            var overlay = new ElectrocutionOverlay();
            var thuds = 0;
            var respawned = false;
            game.Emitted += e => respawned |= e.Name == "respawn";
            for (var i = 0; i < 400 && !respawned; i++)
            {
                var f = overlay.Tick(Dt, game.Dying, game.DeathTime, game.GameOver);
                thuds += f.Thud ? 1 : 0;
                game.Update(Dt, 0, 0);
            }
            Assert.That(respawned, Is.True, "the rules respawn after DeathSeconds");
            Assert.That(thuds, Is.EqualTo(1));
        }

        [Test]
        public void AfterTheLastLifeTheOverlayRunsOnItsOwnClock()
        {
            // The world's dt rule (#87 GameActions.Step): Game.Update gets dt only while running, i.e. no dialog open
            // and the run not finished. After the last electrocution the rules' DeathTime therefore stands still; the
            // overlay must still play the flash, fade to black and stay black (main.js death.t after a game over).
            var game = TestRuns.Pair();
            using var flow = new UiFlow(game, game.Seed, "v2.0", new UserSettings(new MemorySettingsStore()));
            flow.Start();
            game.Lives = 1;
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], 0, 0);
            Assert.That(game.GameOver && game.Finished && game.Dying, Is.True);
            var overlay = new ElectrocutionOverlay();
            var frames = new List<OverlayFrame>();
            var seconds = HvGame.Rules.Game.DeathSeconds + 1;
            for (var t = 0.0; t < seconds; t += Dt)
            {
                var running = !flow.BlocksPlay && !game.Finished;
                game.Update(running ? Dt : 0, 0, 0);
                flow.Tick(Dt);
                // UiRoot.Refresh: the overlay gets the frame's dt behind a dialog only after a game over.
                frames.Add(overlay.Tick(flow.BlocksPlay && !game.Finished ? 0 : Dt, game.Dying, game.DeathTime, game.GameOver));
            }
            Assert.That(game.DeathTime, Is.EqualTo(HvGame.Rules.Game.DeathSeconds), "the rules' clock stood still");
            var dying = frames.Where(f => f.Elapsed >= 0).ToList();
            foreach (var f in dying)
            {
                Assert.That(f.Flash, Is.EqualTo(FlashSchedule.Opacity(f.Elapsed)).Within(1e-12));
            }
            Assert.That(dying.Last().Elapsed, Is.EqualTo(HvGame.Rules.Game.DeathSeconds).Within(1e-9), "the sequence ran to its end");
            Assert.That(dying.Any(f => f.Flash > 0 && f.Flash < 1), Is.True, "the strobe moves, not frozen at 1");
            Assert.That(frames.Count(f => f.Thud), Is.EqualTo(1), "one thud");
            Assert.That(frames.Last().Flash, Is.EqualTo(0), "the flash is over");
            Assert.That(frames.Last().Black, Is.EqualTo(1), "and the view stays black");
        }

        [Test]
        public void TheOverlayLiesUnderEveryPanel()
        {
            // F1: after a game over the black layer stays at 1; it must never cover the report or another panel.
            var overlay = UiLayers.Depth(UiLayer.ElectrocutionOverlay);
            Assert.That(overlay, Is.EqualTo(0), "backmost, over the world only (hud.js fader: under message and legend)");
            foreach (var dialog in Enum.GetValues<Dialog>())
            {
                Assert.That(UiLayers.Depth(UiLayers.Of(dialog)), Is.GreaterThan(overlay), dialog.ToString());
            }
            Assert.That(UiLayers.Depth(UiLayer.Report), Is.GreaterThan(UiLayers.Depth(UiLayer.Hud)), "the report covers the HUD");
            Assert.That(UiLayers.Order.Distinct().Count(), Is.EqualTo(Enum.GetValues<UiLayer>().Length), "every layer once");
        }

        [Test]
        public void ReduceFlashingWorksAtOnceWhenSwitchedOnAndLaterWhenSwitchedOff()
        {
            // T-370: a player who pauses because of the strobe and switches it off must not see another flash of it.
            var overlay = new ElectrocutionOverlay();
            var total = HvGame.Rules.Game.DeathSeconds;
            overlay.Choose(false, true);
            Assert.That(overlay.Tick(0, true, total - 0.1, false).Reduced, Is.False);
            overlay.Choose(true, true);
            var after = overlay.Tick(0, true, total - 0.1, false);
            Assert.That(after.Reduced, Is.True);
            Assert.That(after.Flash, Is.EqualTo(FlashSchedule.Opacity(after.Elapsed, true)).Within(1e-9));
            overlay.Choose(false, true);
            Assert.That(overlay.Reduced, Is.True, "never back to the strobe in the middle of a sequence");
            overlay.Choose(false, false);
            Assert.That(overlay.Reduced, Is.False, "from the next sequence");
        }

        [Test]
        public void ResetForgetsAGameOver()
        {
            var overlay = new ElectrocutionOverlay();
            for (var i = 0; i < 300; i++) // a game over with the rules' clock frozen (world dt 0 once finished)
            {
                overlay.Tick(Dt, true, HvGame.Rules.Game.DeathSeconds, true);
            }
            overlay.Reset();
            var f = overlay.Tick(Dt, false, 0, false);
            Assert.That(f.Black, Is.EqualTo(0), "a new run starts without black");
        }

        [Test]
        public void SoundCuesFollowMainJs()
        {
            GameEvent E(string name, params object?[] args) => new GameEvent(name, args);
            Assert.That(SoundCues.For(E("sound", "zap")).Play, Is.EqualTo(new[] { "zap" }));
            Assert.That(SoundCues.For(E("held", "lv_tester")).Play, Is.EqualTo(new[] { "click" }));
            Assert.That(SoundCues.For(E("effect", 0, "isolator")).Play, Is.EqualTo(new[] { "switching" }));
            Assert.That(SoundCues.For(E("effect", 0, "barrier")).Play, Is.Empty);
            var e04 = TestRuns.Pool.Emergencies.Single(e => e.Id == "E04");
            var e01 = TestRuns.Pool.Emergencies.Single(e => e.Id == "E01");
            Assert.That(SoundCues.For(E("emergency", e04, 60.0)).Siren, Is.True);
            Assert.That(SoundCues.For(E("emergency", e01, 60.0)).Strain, Is.EqualTo(e01.Effect == "overheat" ? true : null));
            var outage = SoundCues.For(E("outage", e04));
            Assert.That(outage.Play, Is.EqualTo(new[] { "outage" }));
            Assert.That(outage.Siren, Is.False);
            Assert.That(outage.Silence, Is.True);
            Assert.That(SoundCues.For(E("caseDone", e04, new CaseResult())).Siren, Is.False);
            Assert.That(SoundCues.For(E("caseDone", TestRuns.Pool.Cases[0], new CaseResult())).Siren, Is.Null);
            Assert.That(SoundCues.For(E("lives", 2)).Play, Is.Empty);
            foreach (var name in SoundBank.Names)
            {
                Assert.That(SoundBank.Render(name), Is.Not.Empty, name);
            }
        }

        [Test]
        public void AmbientGainFollowsHumLevelAndStrain()
        {
            var hv = TestRuns.Pool.Voltages["hv24"];
            Assert.That(SoundCues.AmbientGain("transformer", 20, hv, true, false), Is.EqualTo(0));
            Assert.That(SoundCues.AmbientGain("buzz", 1, hv, false, false), Is.EqualTo(0), "dead or silenced");
            var near = SoundCues.AmbientGain("transformer", 2, hv, true, false);
            Assert.That(near, Is.EqualTo(SoundBank.HumLevel(2, Zone.Safe, 8)).Within(1e-12));
            Assert.That(SoundCues.AmbientGain("transformer", 2, hv, true, true), Is.EqualTo(near * 1.8).Within(1e-12));
            Assert.That(SoundCues.AmbientGain("transformer", 0, hv, true, true), Is.EqualTo(1.8).Within(1e-12),
                "at the tank the alarm is louder than the normal hum's maximum");
            Assert.That(SoundCues.AmbientGain("buzz", 0.1, hv, true, true), Is.LessThanOrEqualTo(1), "only transformers strain");
            Assert.That(SoundCues.AmbientGain("buzz", 0.1, hv, true, false), Is.LessThanOrEqualTo(1));
        }
    }
}

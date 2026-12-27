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
            Assert.That(SoundCues.AmbientGain("transformer", 2, hv, true, true), Is.EqualTo(Math.Min(1, near * 1.8)).Within(1e-12));
            Assert.That(SoundCues.AmbientGain("buzz", 0.1, hv, true, false), Is.LessThanOrEqualTo(1));
        }
    }
}

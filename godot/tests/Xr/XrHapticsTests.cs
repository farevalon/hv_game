#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-307: what the hands feel.</summary>
    public class XrHapticsTests
    {
        private const double Frame = 1 / 72.0;

        private static GameEvent E(string name, params object?[] args) => new(name, args);

        private static List<(double At, XrPulse Pulse)> Felt(XrHaptics haptics, double seconds = 3, double frame = Frame)
        {
            var felt = new List<(double, XrPulse)>();
            for (var i = 0; i * frame < seconds; i++)
            {
                if (haptics.Tick(i == 0 ? 0 : frame) is { } pulse)
                {
                    felt.Add((i * frame, pulse));
                }
            }
            return felt;
        }

        private static List<(double At, XrPulse Pulse)> Felt(params GameEvent[] events)
        {
            var haptics = new XrHaptics();
            foreach (var e in events)
            {
                haptics.Hear(e);
            }
            return Felt(haptics);
        }

        [Test]
        public void AWarningIsOnePulseAndAMistakeTwo()
        {
            Assert.That(Felt(E("sound", "warning")).Select(f => f.Pulse.Both), Is.EqualTo(new[] { true }));
            var mistake = Felt(E("sound", "violation"));
            Assert.That(mistake.Select(f => f.Pulse.Both), Is.EqualTo(new[] { true, true }));
            Assert.That(mistake[1].At, Is.GreaterThan(mistake[0].At + mistake[0].Pulse.Seconds + 0.05), "two, not one long one");
        }

        [Test]
        public void ToolsRungsAndFinishedStepsAreALightTouchInTheRightHand()
        {
            foreach (var e in new[] { E("held", "voltage_detector"), E("climb", new object()), E("sound", "success") })
            {
                var pulse = Felt(e).Single().Pulse;
                Assert.That(pulse.Both, Is.False, e.Name);
                Assert.That(pulse.Strength, Is.LessThan(0.4), e.Name);
                Assert.That(pulse.Seconds, Is.LessThanOrEqualTo(0.05), e.Name);
            }
            Assert.That(Felt(E("say", "x", "info", 1.0), E("sound", "zap"), E("sound"), E("lives", 2)), Is.Empty);
        }

        [TestCase("electrocuted", XrHaptics.Shock, FlashSchedule.FlashSeconds)]
        [TestCase("burned", XrHaptics.Burn, BurnLook.OutAt)]
        public void ATremorFadesAndIsOverBeforeTheViewIsBlack(string name, double most, double seconds)
        {
            var felt = Felt(E(name, new object()));
            Assert.That(felt.Max(f => f.Pulse.Strength), Is.EqualTo(most).Within(1e-9));
            Assert.That(felt[^1].Pulse.Strength, Is.LessThan(most / 4));
            Assert.That(felt[^1].At + felt[^1].Pulse.Seconds, Is.LessThan(seconds + 0.05).And.LessThan(HvGame.Rules.Game.DeathSeconds - FlashSchedule.DeathFadeSeconds + 0.05));
            var peak = felt.FindIndex(f => f.Pulse.Strength >= most - 1e-9);
            Assert.That(felt.Skip(peak).Select(f => f.Pulse.Strength), Is.Ordered.Descending, "no strobe in the hands");
            for (var i = 1; i < felt.Count; i++)
            {
                Assert.That(felt[i].At - felt[i - 1].At, Is.LessThanOrEqualTo(felt[i - 1].Pulse.Seconds + 1e-9), "without a gap");
            }
        }

        [Test]
        public void AWeakerMessageNeverCutsAStrongerOneOff()
        {
            var struck = Felt(E("electrocuted", new object()));
            Assert.That(Felt(E("electrocuted", new object()), E("sound", "violation"), E("held", "x")), Is.EqualTo(struck));
            Assert.That(Felt(E("sound", "violation"), E("electrocuted", new object())), Is.EqualTo(struck), "the other order too");
            var haptics = new XrHaptics();
            haptics.Hear(E("electrocuted", new object()));
            Assert.That(haptics.Trembling, Is.True);
            Felt(haptics);
            Assert.That(haptics.Trembling, Is.False);
            haptics.Hear(E("held", "x"));
            Assert.That(Felt(haptics), Has.Count.EqualTo(1), "and afterwards everything is felt again");
        }

        [Test]
        public void ALongFrameOrAPauseSendsNoBurst()
        {
            var haptics = new XrHaptics();
            haptics.Hear(E("electrocuted", new object()));
            Assert.That(Felt(haptics, frame: 0.35).Count, Is.LessThanOrEqualTo(3));
            haptics.Hear(E("electrocuted", new object()));
            Assert.That(haptics.Tick(0), Is.Not.Null);
            Assert.That(Enumerable.Range(0, 200).Select(_ => haptics.Tick(Frame, paused: true)), Is.All.Null, "held");
            Assert.That(haptics.Trembling, Is.True);
            Assert.That(Felt(haptics), Has.Count.EqualTo(7), "and the rest after the pause");
        }

        [Test]
        public void AWrongAnswerInADialogIsFeltAtOnce()
        {
            var haptics = new XrHaptics();
            haptics.Hear(E("sound", "violation"));
            Assert.That(Enumerable.Range(0, 72).Count(_ => haptics.Tick(Frame, paused: true) != null), Is.EqualTo(2));
        }

        [Test]
        public void EveryPulseIsWithinWhatOpenXrTakes()
        {
            foreach (var e in new[] { E("electrocuted", 0), E("burned", 0), E("sound", "warning"), E("sound", "violation"), E("sound", "success"), E("held", "x") })
            {
                Assert.That(Felt(e).Select(f => f.Pulse.Strength), Is.All.InRange(0.01, 1), e.ToString());
                Assert.That(Felt(e).Select(f => f.Pulse.Seconds), Is.All.InRange(0.01, 0.2), e.ToString());
            }
        }
    }
}

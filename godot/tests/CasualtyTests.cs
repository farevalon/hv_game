#nullable enable

using System.Numerics;
using HvGame.Stations;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-297: C10's casualty figure. The joints equal stations.js' box figure (values recorded from <c>casualty()</c> in
    /// Node), it blends into each pose, trembles and sparks only while the current flows, and never sinks into the floor.
    /// </summary>
    public class CasualtyTests
    {
        private const double Dt = 1.0 / 60;

        private static void Near(Vector3 actual, double x, double y, double z, string what)
        {
            Assert.That(Vector3.Distance(actual, new Vector3((float)x, (float)y, (float)z)), Is.LessThan(2e-4), $"{what}: {actual}");
        }

        private static CasualtyMotion Moved(params CasualtyState[] states)
        {
            var motion = new CasualtyMotion(new Random(1));
            foreach (var state in states)
            {
                motion.Go(state);
                for (var i = 0; i < 60; i++)
                {
                    motion.Update(Dt, 0);
                }
            }
            return motion;
        }

        private static Vector3 Along(CasualtyFigure f, CasualtyJoint j) => Vector3.Transform(Vector3.UnitZ, f.Turn(j));

        [Test]
        public void TheJointsEqualStationsJs()
        {
            var stuck = Moved().Figure;
            Near(stuck.At(CasualtyJoint.Head), 0, 1.4793, -0.0275, "stuck head");
            Near(stuck.At(CasualtyJoint.ForeR), 0.17, 1.4507, -0.3228, "stuck right forearm");
            Near(Along(stuck, CasualtyJoint.ForeR), 0, 0.1044, -0.9945, "the right arm points at the busbar");
            Near(Along(stuck, CasualtyJoint.ForeL), 0.2519, 0.6046, -0.7557, "stuck left forearm");
            Near(stuck.At(CasualtyJoint.ShinL), -0.1125, 0.4806, 0, "stuck left shin");

            var down = Moved(CasualtyState.Down).Figure;
            Near(down.At(CasualtyJoint.ForeR), 0.4367, 0.0767, 1.0733, "down right forearm");
            Near(Along(down, CasualtyJoint.Head), 0.2414, 0.0966, 0.9656, "down head");
            Near(down.At(CasualtyJoint.ShinL), -0.1568, 0.377, 0.094, "down left shin");

            var airway = Moved(CasualtyState.Down, CasualtyState.Airway).Figure;
            Near(Along(airway, CasualtyJoint.Head), 0, -0.0499, 0.9988, "the head is tilted back");
            Near(airway.At(CasualtyJoint.ForeR), 0.4367, 0.0767, 1.0733, "the rest stays");

            var recovery = Moved(CasualtyState.Down, CasualtyState.Airway, CasualtyState.Recovery).Figure;
            Near(Vector3.Transform(Vector3.UnitX, recovery.Turn(CasualtyJoint.Torso)), 0, 1, 0, "on the side: the right shoulder up");
            Near(recovery.At(CasualtyJoint.ForeR), -0.1388, 0.2009, 0.8601, "recovery right forearm");
            Near(Along(recovery, CasualtyJoint.Head), 0.2387, -0.5569, 0.7956, "recovery head");
            Near(recovery.At(CasualtyJoint.ShinR), -0.2361, 0.0042, 0.4448, "recovery right shin");
        }

        [Test]
        public void TheFallAcceleratesAsInStationsJs()
        {
            var motion = new CasualtyMotion(new Random(1));
            motion.Go(CasualtyState.Down);
            motion.Update(0.45, 1); // half of the 0.9 s: a quarter of the way
            Near(motion.Figure.At(CasualtyJoint.Torso), 0, 0.725, 0.1125, "hips");
            Near(Along(motion.Figure, CasualtyJoint.Torso), 0, 0.9376, 0.3478, "spine");
            Near(motion.Figure.At(CasualtyJoint.ForeR), 0.2024, 1.0301, 0.0277, "right forearm");
            Near(motion.Figure.At(CasualtyJoint.ShinL), -0.0716, 0.3423, -0.1234, "left shin");
        }

        [Test]
        public void NoPoseSinksIntoTheFloor()
        {
            var motion = new CasualtyMotion(new Random(1));
            foreach (var state in new[] { CasualtyState.Stuck, CasualtyState.Down, CasualtyState.Airway, CasualtyState.Recovery })
            {
                var before = motion.Figure.Lift;
                motion.Go(state);
                motion.Update(0.3, 0);
                var during = motion.Figure.Lift;
                motion.Update(1, 0);
                var f = motion.Figure;
                Assert.That(CasualtyFigure.Boxes.Min(f.Lowest) + f.Lift, Is.GreaterThan(-1e-5), $"{state}");
                Assert.That(f.Lift, Is.LessThan(0.2), $"{state}");
                Assert.That(during, Is.InRange(Math.Min(before, f.Lift), Math.Max(before, f.Lift)), $"{state}: no hop on the way");
            }
        }

        [Test]
        public void TheTremorStopsWithTheCurrent()
        {
            var motion = new CasualtyMotion(new Random(1));
            motion.Update(0.1, 0.37);
            Assert.That(motion.ShakeX, Is.EqualTo(0.00072455).Within(1e-7), "stations.js at t = 0.37 s");
            Assert.That(motion.ShakeRoll, Is.EqualTo(-0.00355612).Within(1e-7));
            motion.Go(CasualtyState.Down);
            motion.Update(Dt, 0.4);
            Assert.That((motion.ShakeX, motion.ShakeRoll), Is.EqualTo((0.0, 0.0)));
        }

        [Test]
        public void WithReduceFlashingTheSparksAreSteadyAndFaint()
        {
            var motion = new CasualtyMotion(new Random(7));
            var sparks = motion.Sparks;
            for (var i = 0; i < 600; i++)
            {
                motion.Update(Dt, i * Dt, reduced: true);
                Assert.That((sparks.Visible, sparks.Flash, sparks.Opacity, sparks.Count), Is.EqualTo((true, false, SparkBursts.SteadyOpacity, 4)));
            }
            var before = sparks.Positions.ToArray();
            motion.Update(Dt, 10, reduced: true);
            Assert.That(sparks.Positions, Is.EqualTo(before), "they stand still");
            motion.Go(CasualtyState.Down);
            motion.Update(Dt, 11, reduced: true);
            Assert.That(sparks.Visible, Is.False, "no sparks once the supply is off");
        }

        [Test]
        public void TheSparksAreShortSmallAndIntermittentAndStopForGood()
        {
            var motion = new CasualtyMotion(new Random(7));
            var sparks = motion.Sparks;
            var bursts = 0;
            var shown = 0;
            var was = false;
            const int frames = 60 * 60;
            for (var i = 0; i < frames; i++)
            {
                motion.Update(Dt, i * Dt);
                bursts += sparks.Visible && !was ? 1 : 0;
                was = sparks.Visible;
                if (!sparks.Visible)
                {
                    Assert.That(sparks.Flash, Is.False);
                    continue;
                }
                shown++;
                Assert.That(sparks.Count, Is.InRange(4, SparkBursts.Max));
                for (var k = 0; k < sparks.Count; k++)
                {
                    Assert.That(sparks.Positions[k].Length(), Is.LessThan(0.35), "0.8 m/s for 0.15 s and the fall");
                }
            }
            Assert.That(bursts, Is.InRange(60 / 4 - 1, 60 / 1.5 + 1), "one every 1.5-4 s");
            Assert.That(shown * Dt / bursts, Is.LessThanOrEqualTo(0.15 + Dt), "at most 0.15 s each");

            motion.Go(CasualtyState.Down);
            for (var i = 0; i < 600; i++)
            {
                motion.Update(Dt, i * Dt);
                Assert.That(sparks.Visible || sparks.Flash, Is.False, "no sparks once the supply is off");
            }
        }
    }
}

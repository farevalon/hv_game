#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.Audio;
using HvGame.Rules;
using NUnit.Framework;
using RulesGame = HvGame.Rules.Game;
using Theirs = HvGame.World;
using Three = HvGame.Player;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-457: the eruption with ash fall, next to version 3's (its own tests are <c>godot/tests/AshTests.cs</c>).</summary>
    public class AshTests
    {
        private static readonly Atmosphere Air = Atmosphere.Of("volcanic_ash", SceneFixtures.Scene.Light);

        private static double Linear(double seen) => seen <= 0.04045 ? seen / 12.92 : Math.Pow((seen + 0.055) / 1.055, 2.4);

        private static double Seen255(double linear) => 255 * (linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055);

        private static readonly Lazy<Point3> Overhead = new(() => new SkyPicture(Air).Ambient(new Point3(0, 1, 0)));

        /// <summary>The colour on the screen of level ground of this colour, near enough to have no haze.</summary>
        private static double[] Shown(Point3 albedo)
        {
            var shown = ToneMap.Shown(new Point3(albedo.X * Falling.X, albedo.Y * Falling.Y, albedo.Z * Falling.Z));
            return new[] { Seen255(shown.X), Seen255(shown.Y), Seen255(shown.Z) };
        }

        // The light on level ground, from the sky and the sun.
        private static Point3 Falling
        {
            get
            {
                var (sky, sun) = (Overhead.Value, Air.SunStrength * Air.ToSun.Y);
                return new Point3(sky.X + sun * Linear(Air.Sun.X), sky.Y + sun * Linear(Air.Sun.Y), sky.Z + sun * Linear(Air.Sun.Z));
            }
        }

        // The gravel that version 3's picture shows beside the ash as 99 86 62.
        private static Point3 Gravel
        {
            get
            {
                var light = ToneMap.Light(new Point3(Linear(99 / 255.0), Linear(86 / 255.0), Linear(62 / 255.0)));
                return new Point3(light.X / Falling.X, light.Y / Falling.Y, light.Z / Falling.Z);
            }
        }

        [Test]
        public void TheFilmHasGodotsSharesAndLeavesTheWaysFree()
        {
            foreach (var kind in (GroundKind[])Enum.GetValues(typeof(GroundKind)))
            {
                var theirs = Theirs.GroundCover.On(Theirs.WeatherLook.Of("volcanic_ash"), Enum.Parse<Theirs.GroundKind>($"{kind}"));
                Assert.That(GroundLook.On(Air, kind), Is.EqualTo((theirs.Wet, theirs.Puddles, theirs.Snow, theirs.Ash)), $"{kind}");
            }
            Assert.That(GroundLook.AshHides, Is.EqualTo(Theirs.GroundCover.AshHides));
            Assert.That(GroundLook.On(Air, GroundKind.Walkway).Ash, Is.LessThan(0.12));
            Assert.That(Atmosphere.Ids.Where(id => Atmosphere.Of(id, SceneFixtures.Scene.Light).Ash > 0), Is.EqualTo(new[] { "volcanic_ash" }));

            var clear = new[] { new Point2(3, -4) };
            var places = Enumerable.Range(0, 6400).Select(i => (X: i % 80 * 0.2 - 8, Z: i / 80 * 0.2 - 8)).ToList();
            static double Away(double x, double z) => Math.Sqrt((x - 3) * (x - 3) + (z + 4) * (z + 4));
            double Mean(Func<double, bool> where) => places.Where(p => where(Away(p.X, p.Z))).Average(p => GroundLook.AshAt(p.X, p.Z, 1, clear, null));
            Assert.That(Mean(m => m < 1.2), Is.LessThan(0.02), "where people stand");
            Assert.That(Mean(m => m > 2.4), Is.InRange(0.66, 0.78), "the ground shows through");
            Assert.That(places.Where(p => Away(p.X, p.Z) > 2.4).Min(p => GroundLook.AshAt(p.X, p.Z, 1, clear, null)), Is.GreaterThan(0.4), "no holes");
        }

        /// <summary>Measured in version 3's picture <c>ash-ground</c>: ash on the ground 155 146 130, the bare gravel beside it 99 86 62.</summary>
        [Test]
        public void TheAshIsLighterThanTheGravelAsInGodot()
        {
            var gravel = Gravel;
            Assert.That(Shown(gravel), Is.EqualTo(new double[] { 99, 86, 62 }).Within(3), "the gravel of the comparison");
            const double film = 0.75;
            double Under(double own, double ash) => own + (ash - own) * film;
            var ash = GroundLook.AshColour;
            var shown = Shown(new Point3(Under(gravel.X, ash.X), Under(gravel.Y, ash.Y), Under(gravel.Z, ash.Z)));
            TestContext.Out.WriteLine(string.Join(" ", shown.Select(v => $"{v:0}")));
            Assert.That(shown, Is.EqualTo(new double[] { 155, 146, 130 }).Within(5));
            Assert.That(Math.Max(ash.X, ash.Z) / Math.Min(ash.X, ash.Z), Is.LessThan(1.05), "gray");
        }

        /// <summary>
        /// The film is patchy as version 3's: measured in its picture <c>ash-ground</c> without the grain (blurred by 6 pixels), 96 of 100 places lie between 134 and
        /// 169 of 255 with a median of 150. The first version here had 150 to 156, one even area.
        /// </summary>
        [Test]
        public void TheAshLiesInPatchesAsInGodot()
        {
            var (gravel, ash, seen) = (Gravel, GroundLook.AshColour, new List<double>());
            for (var i = 0; i < 6400; i++)
            {
                var (x, z) = (i % 80 * 0.1 - 4, i / 80 * 0.1 - 4);
                var (film, shade) = (GroundLook.AshAt(x, z, 1, Array.Empty<Point2>(), null), GroundLook.AshShade(x, z));
                double Under(double own, double cover) => own + (shade * cover - own) * film;
                var shown = Shown(new Point3(Under(gravel.X, ash.X), Under(gravel.Y, ash.Y), Under(gravel.Z, ash.Z)));
                seen.Add(0.2126 * shown[0] + 0.7152 * shown[1] + 0.0722 * shown[2]);
                Assert.That(shade, Is.InRange(0.8, GroundLook.AshLightest));
            }
            seen.Sort();
            double Of(double share) => seen[(int)(share * (seen.Count - 1))];
            TestContext.Out.WriteLine($"{Of(0.02):0} {Of(0.5):0} {Of(0.98):0}");
            Assert.That(new[] { Of(0.02), Of(0.5), Of(0.98) }, Is.EqualTo(new double[] { 134, 150, 169 }).Within(6));
        }

        /// <summary>The meadow is wide and seen flat: patches that repeat every 1.2 m would show there as tiles.</summary>
        [Test]
        public void TheFilmOutsideShowsNoTiles()
        {
            var (most, sum) = (0.0, 0.0);
            for (var i = 0; i < 1600; i++)
            {
                var (x, z) = (i % 40 * 0.4, i / 40 * 0.4);
                var near = Enumerable.Range(0, 7).Select(k => GroundLook.AshOutside(x + 0.2 * k, z, 0.7)).ToList();
                most = Math.Max(most, near.Max() - near.Min());
                sum += near[0];
            }
            Assert.That(most, Is.LessThan(0.25), "within one repeat of the small patches (the patches of the site: more than 0.35)");
            Assert.That(sum / 1600, Is.EqualTo(0.7 * GroundLook.AshHides * 0.93).Within(0.03), "as thick as in version 3");
            // Both patches repeat after 16 m. Far out the next 16 m look different, for ash and snow (T-471).
            double Changes(Func<double, double, double> cover) => Enumerable.Range(0, 900).Average(i => Math.Abs(cover(20 + i % 30 * 0.5, i / 30 * 0.5) - cover(36 + i % 30 * 0.5, i / 30 * 0.5)));
            Assert.That(Changes((x, z) => GroundLook.AshOutside(x, z, 0.7)), Is.GreaterThan(0.02));
            Assert.That(Changes((x, z) => GroundLook.SnowOutside(x, z, 0.6)), Is.GreaterThan(0.1));
        }

        [Test]
        public void EquipmentIsCleanWhereGodotsIs()
        {
            Assert.That((AshPlan.EquipmentHides, AshPlan.LowestM, AshPlan.WipeS),
                Is.EqualTo((Theirs.AshPlan.EquipmentHides, Theirs.AshPlan.LowestM, Theirs.AshPlan.WipeS)));
            var pool = SceneFixtures.GamePool;
            foreach (var free in new[] { false, true })
            {
                for (var seed = 1; seed <= 12; seed++)
                {
                    var game = HvGame.Run.RunPlan.ForSeed(pool, seed, null, Selection.RunWeather(pool, seed, "volcanic_ash"), free).Game;
                    void Same() => Assert.That(Enumerable.Range(0, game.Cases.Count).Select(i => AshPlan.Clean(game, i)),
                        Is.EqualTo(Enumerable.Range(0, game.Cases.Count).Select(i => Theirs.AshPlan.Clean(game, i))), $"seed {seed}");
                    Assert.That(AshPlan.FirstAsked(game), Is.EqualTo(Theirs.AshPlan.FirstAsked(game)));
                    Same();
                    game.WeatherStoppedAt.Add(0);
                    Same();
                    Assert.That((AshPlan.Clean(game, 0), AshPlan.Clean(game, game.Cases.Count - 1)), Is.EqualTo((true, false)), "cleaned at one station only");
                }
            }
        }

        /// <summary>The pictures <c>ash-falls</c> and <c>ash-stopped</c> need a station with a question in their run.</summary>
        [Test]
        public void TheRunOfThePicturesHasAStationWithAQuestion()
        {
            var pool = SceneFixtures.GamePool;
            var game = HvGame.Run.RunPlan.ForSeed(pool, 42, "v2.0", Selection.RunWeather(pool, 42, "volcanic_ash")).Game;
            Assert.That(game.Cases[AshPlan.FirstAsked(game)!.Value].Id, Is.EqualTo("C05"));
        }

        [Test]
        public void TheMaskIsGodotsAndHiddenUnderTheFaceShield()
        {
            var head = new Vector3(0.01f, 1.5f, 0.02f);
            var (ours, theirs) = (DustMask.Of(head), Three.DustMask.Of(head));
            Assert.That(ours.Points, Is.EqualTo(theirs.Points));
            Assert.That(ours.Normals, Is.EqualTo(theirs.Normals));
            Assert.That(ours.Colours, Is.EqualTo(theirs.Colours));
            Assert.That(ours.Triangles, Is.EqualTo(theirs.Triangles));
            foreach (var colour in ours.Colours.Distinct())
            {
                Assert.That($"{HandTools.Finish(colour)}", Is.EqualTo($"{Three.HandTools.Finish(colour)}"), $"{colour:x}");
            }
            foreach (var worn in new[] { new string[0], new[] { "helmet" }, new[] { "face_shield", "arc_suit" } })
            {
                foreach (var ash in new[] { false, true })
                {
                    Assert.That(WorkerLook.Of(worn.Contains, null, ash).DustMask, Is.EqualTo(Three.WorkerLook.Of(worn.Contains, null, ash).DustMask));
                }
            }
            Assert.That(WorkerLook.Of(_ => false, null, true).DustMask, Is.True);
            Assert.That(WorkerLook.Of(i => i == "face_shield", null, true).DustMask, Is.False);
        }

        [Test]
        public void ItIsGodotsQuiet()
        {
            Assert.That(HvGame.Game.AshSounds.Air(), Is.EqualTo(AshSounds.Air()).Within(1e-6));
            Assert.That((HvGame.Game.AshSounds.FallGain, HvGame.Game.AshSounds.StillGain), Is.EqualTo((AshSounds.FallGain, AshSounds.StillGain)));
            foreach (var (ash, falls) in new[] { (true, true), (true, false), (false, true) })
            {
                Assert.That(HvGame.Game.AshSounds.Gain(0.1, ash, falls, 0.3), Is.EqualTo(AshSounds.Gain(0.1, ash, falls, 0.3)));
            }
        }

        [Test]
        public void TheEruptionIsGodotsAndStaysFarAway()
        {
            Assert.That(Volcano.Solid, Is.EqualTo(Theirs.Volcano.Solid));
            var plume = Air.Plume!;
            for (var right = -12 - plume.WideM / 2; right <= plume.DriftM + 1.4 * plume.WideM; right += 2)
            {
                var (x, _, z) = Volcano.At(right, Volcano.RimM);
                Assert.That(Math.Sqrt(x * x + z * z), Is.GreaterThan(100), $"{right:0} m to the right");
            }
            for (var t = 0.0; t < 120; t += 0.1)
            {
                Assert.That(Math.Abs(Volcano.Glow(t + 0.1, false) - Volcano.Glow(t, false)), Is.LessThan(0.012), "never a flash");
                Assert.That(Volcano.Glow(t, true), Is.EqualTo(Volcano.Glow(0, true)));
            }
        }
    }
}

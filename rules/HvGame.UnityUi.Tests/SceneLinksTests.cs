#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using RulesGame = HvGame.Rules.Game;

    /// <summary>What the panels take from the scene data (T-418).</summary>
    public class SceneLinksTests
    {
        private static readonly SceneFile Scene = SceneLoader.Load(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "scene.json")));

        private static SceneRun Run(params string[] cases)
        {
            var pool = TestRuns.Pool;
            return SceneRun.For(Scene, pool, cases.Select(id => pool.Cases.Single(c => c.Id == id)).ToList(),
                pool.Emergencies.Single(e => e.Id == "E04"), 7);
        }

        [Test]
        public void TheKioskHasAScreenAndALampWhoseLensShines()
        {
            var links = new SceneLinks(Run("C01", "C06", "C12", "C02", "C03"));
            Assert.That(links.Screen!.Id, Is.EqualTo("SCADA screen"));
            Assert.That((links.Screen.Size!.X, links.Screen.Size.Y), Is.EqualTo((1.4, 0.6)));
            Assert.That(links.LampLit, Is.EqualTo("#ff1744"));
            var lens = links.Lens();
            Assert.That(lens.Keys, Is.EquivalentTo(new[] { "plain 7a1420", "plain 4d0d15" }), "the red pieces, not the housing");
            Assert.That(lens["plain 7a1420"].Light, Is.EqualTo(1));
            Assert.That(lens["plain 4d0d15"].Light, Is.InRange(0.5, 0.8));
            var corners = lens.Values.SelectMany(l => l.Mesh.Corners).ToList();
            Assert.That(corners.Average(c => c.At.X), Is.EqualTo(0).Within(0.02), "around the lamp's middle");
            Assert.That(corners.Average(c => c.At.Y), Is.EqualTo(0).Within(0.02));
        }

        [Test]
        public void TheHeatPictureAppearsWithItsStep()
        {
            var run = Run("C01", "C06", "C12", "C02", "C03");
            var links = new SceneLinks(run);
            Assert.That(links.Thermogram!.Shown, Is.False);
            run.ApplyEffect(1, "ir_window");
            Assert.That(links.Thermogram.Shown, Is.True);
            Assert.That(new SceneLinks(Run("C01", "C02", "C03", "C04", "C05")).Thermogram, Is.Null);
        }

        [Test]
        public void APictureIsBeforeItsPart()
        {
            var links = new SceneLinks(Run("C06", "C01"));
            var picture = links.Thermogram!;
            var (at, before) = (SceneAxes.Pose(picture.World), SceneLinks.Before(picture, 0.5));
            var front = before.Point(new Point3(0, 0, -1)); // the way a picture looks in Unity
            double Away(Point3 p) => Math.Sqrt(Math.Pow(p.X - at.At.X, 2) + Math.Pow(p.Y - at.At.Y, 2) + Math.Pow(p.Z - at.At.Z, 2));
            Assert.That(Away(before.At), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(Away(front), Is.EqualTo(1.5).Within(1e-9), "it looks away from the part");
        }

        [Test]
        public void TheJointsAreWhereTheRulesHaveThemAndKeepTheReading()
        {
            var run = Run("C01", "C12");
            var links = new SceneLinks(run);
            var source = links.Thermal.Single();
            Assert.That(source.Saved, Is.False);
            var hot = source.Joints.Single(j => j.Label == "L2");
            var target = run.Game.Stations[1].Targets["hot_joint"];
            var place = SceneLinks.At(target.X, target.Y, target.Z);
            Assert.That(Math.Sqrt(Math.Pow(hot.At.X - place.X, 2) + Math.Pow(hot.At.Z - place.Z, 2)), Is.LessThan(0.5), "z is turned round");
            links.OnEffect(0, "barrier_spot");
            Assert.That(links.Thermal.Single().Saved, Is.False);
            links.OnEffect(1, "hot_joint");
            Assert.That(links.Thermal.Single().Saved, Is.True);
        }

        [Test]
        public void ADirectionHeldThroughADialogMustBeLetGoOnce()
        {
            var held = new HeldMove();
            Assert.That(held.Allow(true, 0, 1), Is.EqualTo((0f, 1f)));
            Assert.That(held.Allow(false, 0, 1), Is.EqualTo((0f, 0f)), "a dialog is open");
            Assert.That(held.Allow(true, 0, 1), Is.EqualTo((0f, 0f)), "still held");
            Assert.That(held.Allow(true, 1, 1), Is.EqualTo((1f, 0f)), "the other direction counts");
            Assert.That(held.Allow(true, 0, 0), Is.EqualTo((0f, 0f)));
            Assert.That(held.Allow(true, 0, 1), Is.EqualTo((0f, 1f)));
        }

        [Test]
        public void EveryStationFillsASpaceAtItsApproach()
        {
            var pool = TestRuns.Pool;
            foreach (var kase in pool.Cases)
            {
                var run = Run("C01", kase.Id);
                var (box, approach) = (new SceneLinks(run).Bounds(1), run.Game.Stations[1].Approach);
                var place = SceneLinks.At(approach.X, 0, approach.Z);
                var (x, z) = ((box.Low.X + box.High.X) / 2, (box.Low.Z + box.High.Z) / 2);
                Assert.That(Math.Sqrt(Math.Pow(x - place.X, 2) + Math.Pow(z - place.Z, 2)), Is.LessThan(4), kase.Id);
                Assert.That(box.High.Y, Is.InRange(0.5, 6), kase.Id);
            }
        }

        // C12 in the last slot of the round, seen with the camera in the hand from `eye` (Unity's axes) straight at L2's joint.
        private static (SceneRun Run, SceneLinks Links, RulesGame Game) AtC12(string? weather = null, bool freeOrder = false)
        {
            var pool = TestRuns.Pool;
            var cases = new[] { "C01", "C02", "C06", "C05", "C12" }.Select(id => pool.Cases.Single(c => c.Id == id)).ToList();
            var run = SceneRun.For(Scene, pool, cases, pool.Emergencies.Single(e => e.Id == "E04"), 7, pool.Weather.SingleOrDefault(w => w.Id == weather), freeOrder);
            run.Game.Held = ViewfinderModel.Tool;
            return (run, new SceneLinks(run), run.Game);
        }

        private static ViewfinderView Look(SceneLinks links, RulesGame game, (double X, double Y, double Z) eye)
        {
            var at = links.Thermal.Single(t => t.Joints.Count == 3).Joints.Single(j => j.Label == "L2").At;
            var (dx, dy, dz) = (at.X - eye.X, at.Y - eye.Y, at.Z - eye.Z);
            var (length, flat) = (Math.Sqrt(dx * dx + dy * dy + dz * dz), Math.Sqrt(dx * dx + dz * dz));
            (double X, double Y, double Z) f = (dx / length, dy / length, dz / length), r = (dz / flat, 0, -dx / flat);
            var up = (f.Y * r.Z, f.Z * r.X - f.X * r.Z, -f.Y * r.X); // forward x right, left-handed
            return ViewfinderModel.Of(game, links.Thermal, new ViewfinderCamera(eye, r, up, f, 70, 16.0 / 9))!;
        }

        private static (double, double, double) Eye(RulesGame game)
        {
            var at = SceneLinks.At(game.Station!.Approach.X, 1.65, game.Station.Approach.Z);
            return (at.X, at.Y, at.Z);
        }

        /// <summary>T-444, T-445: infrared does not get through heavy rain, so there is no reading until it has stopped at C12's question.</summary>
        [Test]
        public void InHeavyRainC12HasNoReadingBeforeTheRainHasStopped()
        {
            var (_, links, game) = AtC12("heavy_rain");
            while (game.Kase!.Id != "C12")
            {
                game.NextCase();
            }
            var view = Look(links, game, Eye(game));
            Assert.That((view.Spots.Count, view.Saved, ViewfinderModel.OwnScale(view)), Is.EqualTo((0, false, ((double, double)?)null)));
            Assert.That(ViewfinderModel.SiteLines(view, veiled: true).Select(l => l.Text),
                Is.EqualTo(new[] { "Shows heat, not voltage", "Heavy rain: no clear picture", "hot", "cold" }));
            var (x, z) = (game.Station!.Approach.X, game.Station.Approach.Z);
            Assert.That(game.UseAction(null, x, z).Kind, Is.Not.EqualTo("use"), "X takes no reading while it rains");
            game.InteractWith(null, x, z);
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            Assert.That(game.WeatherStopped, Is.True);
            view = Look(links, game, Eye(game));
            Assert.That(view.Spots.Select(s => s.Label), Is.EqualTo(new[] { "L1", "L2", "L3" }));
            Assert.That(ViewfinderModel.Lines(view).Select(l => l.Text), Has.Some.EqualTo("L2 95.0 °C").And.Some.Contains("X saves"));
        }

        [Test]
        public void OnlyRainTakesTheReadingAway()
        {
            foreach (var weather in TestRuns.Pool.Weather)
            {
                Assert.That(ViewfinderModel.Rains(AtC12(weather.Id).Game), Is.EqualTo(weather.Id == "heavy_rain"), weather.Id); // a storm is still far away
            }
            var storm = AtC12("thunderstorm", freeOrder: true).Game;
            foreach (var (phase, rains) in new[] { ("near", true), ("sheltered", true), ("passed", false) })
            {
                typeof(RulesGame).GetProperty(nameof(RulesGame.StormPhase))!.SetValue(storm, phase);
                Assert.That(ViewfinderModel.Rains(storm), Is.EqualTo(rains), phase);
            }
        }

        [Test]
        public void AJointBehindTheTransformerHasNoReading()
        {
            var (run, links, game) = AtC12();
            while (game.Kase!.Id != "C12")
            {
                game.NextCase();
            }
            Assert.That(Look(links, game, Eye(game)).Spots, Has.Count.EqualTo(3), "its own structure hides nothing");
            var tank = SceneAxes.Extent(run.Site.Parts.Single(p => p.Id == Scene.Site.Overheat.Part).Body()!.Bounds());
            var joint = links.Thermal.Single(t => t.Joints.Count == 3).Joints.Single(j => j.Label == "L2").At;
            var (tx, tz) = ((tank.Low.X + tank.High.X) / 2, (tank.Low.Z + tank.High.Z) / 2);
            var (dx, dz) = (tx - joint.X, tz - joint.Z);
            var length = Math.Sqrt(dx * dx + dz * dz);
            // From the other side of the tank, low enough that it is in the way.
            var eye = (tx + 1.5 * dx / length, 1.2, tz + 1.5 * dz / length);
            Assert.That(Look(links, game, eye).Spots.Select(s => s.Label), Does.Not.Contain("L2"));
            Assert.That(links.Covers(4, (joint.X, joint.Y, joint.Z), (joint.X + 0.1, joint.Y, joint.Z)), Is.False);
        }
    }
}

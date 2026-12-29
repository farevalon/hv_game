#nullable enable

using System.Numerics;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-294: the site plan from the pool layout. Its background live parts equal what /play/ hands to game.js (the
    /// traces' <c>background</c>), the fence closes the section except the gate at the start, the route runs from
    /// the start to each approach and back, and the documented exception (bushings at 2.3 m) is the only low live part.
    /// </summary>
    public class SiteTests
    {
        private static Pool Pool => PoolLoader.LoadFile(RepoData.CasesJson);

        private static Layout Layout => Pool.Layout;

        [Test]
        public void BackgroundLivePartsEqualTheTraces()
        {
            var live = SitePlan.For(Layout, Layout.Slots.Take(5)).BackgroundLive();
            foreach (var file in Directory.GetFiles(Path.Combine(RepoData.Root, "tests", "parity", "traces"), "*.json"))
            {
                var trace = JObject.Parse(File.ReadAllText(file));
                var expected = (JArray)trace["background"]!;
                var name = Path.GetFileName(file);
                Assert.That(live, Has.Count.EqualTo(expected.Count), name);
                for (var i = 0; i < live.Count; i++)
                {
                    var e = expected[i];
                    Assert.That(live[i].Label, Is.EqualTo((string?)e["label"]), $"{name} part {i}");
                    Assert.That(live[i].Voltage, Is.EqualTo((string?)e["voltage"]), $"{name} part {i}");
                    AssertBox(e["box"]!, live[i].Box, $"{name} part {i}");
                }
                Assert.That((double)trace["start"]!["x"]!, Is.EqualTo(Layout.Start.X).Within(1e-9));
                Assert.That((double)trace["start"]!["z"]!, Is.EqualTo(Layout.Start.Z).Within(1e-9));
            }
        }

        /// <summary>T-374: scene.js's signs, recorded from its built scene (<c>node scripts/traces.mjs</c>).</summary>
        [Test]
        public void SignsEqualVersion1s()
        {
            var plan = SitePlan.For(Layout, Layout.Slots);
            var expected = JArray.Parse(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "signs.json")));
            Assert.That(expected, Has.Count.EqualTo(15), "tank 3, gate leaf 2, entrance 2 x 2, the other sides 3 x 2");
            Assert.That(plan.Signs, Has.Count.EqualTo(expected.Count));
            var moved = 0;
            for (var i = 0; i < expected.Count; i++)
            {
                var (e, sign) = (expected[i], plan.Signs[i]);
                var what = $"sign {i} {sign.Mount} ({sign.X:F2}, {sign.Z:F2})";
                Assert.That(sign.Text, Is.EqualTo((string?)e["text"]), what);
                Assert.That(sign.Warning, Is.EqualTo((bool)e["warning"]!), what);
                Assert.That(sign.W, Is.EqualTo((double)e["w"]!), what);
                Assert.That(sign.H, Is.EqualTo((double)e["h"]!), what);
                Assert.That(sign.Y, Is.EqualTo((double)e["y"]!).Within(1e-9), what);
                double fx = (double)e["front"]![0]!, fz = (double)e["front"]![2]!;
                Assert.That(sign.Front.X, Is.EqualTo(fx).Within(1e-9), what);
                Assert.That(sign.Front.Z, Is.EqualTo(fz).Within(1e-9), what);
                // The one difference: 2 cm further out where v1's fence post shows through the text.
                double dx = sign.X - (double)e["x"]!, dz = sign.Z - (double)e["z"]!;
                var out2 = Math.Abs(dx) > 1e-6 || Math.Abs(dz) > 1e-6 ? 0.02 : 0;
                moved += out2 > 0 ? 1 : 0;
                Assert.That(dx, Is.EqualTo(out2 * fx).Within(1e-9), what);
                Assert.That(dz, Is.EqualTo(out2 * fz).Within(1e-9), what);
                // v1's text size: 26 of 256 canvas pixels of the board's width.
                Assert.That(SignArt.TextHeight(sign.Text, sign.W, sign.H, sign.Warning), Is.EqualTo(26.0 / 256 * sign.W).Within(1e-9), what);
            }
            Assert.That(moved, Is.EqualTo(6), "only the signs in the middle of the three plain sides have a post behind them");
        }

        [Test]
        public void NothingSolidCoversASign()
        {
            var plan = SitePlan.For(Layout, Layout.Slots);
            foreach (var sign in plan.Signs)
            {
                var (fx, fz) = sign.Front;
                // From the face (the board is 1 cm thick) 1 m outwards, over the board's width.
                double w = Math.Abs(fz) * sign.W / 2, d = Math.Abs(fx) * sign.W / 2;
                double x0 = sign.X + 0.005 * fx, z0 = sign.Z + 0.005 * fz, x1 = x0 + fx, z1 = z0 + fz;
                foreach (var part in plan.Parts.Where(p => p.YawDeg == 0 && p.Kind is not (SitePartKind.Ground or SitePartKind.Paving)))
                {
                    var b = part.Bounds;
                    var covers = b.Min.X < Math.Max(x0, x1) + w - 1e-9 && b.Max.X > Math.Min(x0, x1) - w + 1e-9
                        && b.Min.Z < Math.Max(z0, z1) + d - 1e-9 && b.Max.Z > Math.Min(z0, z1) - d + 1e-9
                        && b.Min.Y < sign.Y + sign.H / 2 && b.Max.Y > sign.Y - sign.H / 2;
                    Assert.That(covers, Is.False, $"{part.Name} covers {sign.Text} at ({sign.X:F2}, {sign.Z:F2})");
                }
            }
        }

        /// <summary>three.js keeps geometry in float32: boxes agree to 1e-6 m.</summary>
        internal static void AssertBox(JToken expected, Box actual, string what)
        {
            foreach (var corner in new[] { "min", "max" })
            {
                var v = corner == "min" ? actual.Min : actual.Max;
                Assert.That(v.X, Is.EqualTo((double)expected[corner]!["x"]!).Within(1e-6), $"{what} {corner}.x");
                Assert.That(v.Y, Is.EqualTo((double)expected[corner]!["y"]!).Within(1e-6), $"{what} {corner}.y");
                Assert.That(v.Z, Is.EqualTo((double)expected[corner]!["z"]!).Within(1e-6), $"{what} {corner}.z");
            }
        }

        [Test]
        public void OnlyTheDocumentedBushingsAndDroppersAreLow()
        {
            var live = SitePlan.For(Layout, Layout.Slots.Take(1)).BackgroundLive();
            Assert.That(live, Has.Count.EqualTo(9), "3 terminals, 3 droppers, 3 conductors");
            foreach (var part in live.Where(p => p.Label is not ("transformer bushing" or "24 kV dropper")))
            {
                Assert.That(part.Box.Min.Y, Is.GreaterThanOrEqualTo(Layout.LivePartMinHeightM), part.Label);
            }
            foreach (var t in live.Where(p => p.Label == "transformer bushing"))
            {
                Assert.That(t.Box.Min.Y, Is.EqualTo(2.3).Within(1e-9), "documented exception: terminals at 2.3 m");
            }
        }

        /// <summary>
        /// T-430: a run of the game walks to the unfenced transformer. Directly behind the tank coming too close electrocutes
        /// without a touch, after the warning; in front of it, up to the tank, it does not.
        /// </summary>
        [Test]
        public void BehindTheTransformerComingTooCloseElectrocutesAndInFrontItDoesNot([Range(-0.9, 0.91, 0.15)] double x)
        {
            foreach (var behind in new[] { true, false })
            {
                var plan = RunPlan.ForSeed(TestRuns.Pool, 42, "v2.0");
                var (game, events) = (plan.Game, new List<string>());
                ElectrocutionInfo? info = null;
                game.Emitted += e =>
                {
                    events.Add(e.Name);
                    info ??= e.Name == "electrocuted" ? (ElectrocutionInfo)e.Args[0]! : null;
                };
                var mover = new FootprintMover(plan.Site.Half - 0.3) { Obstacles = plan.Site.Obstacles().ToList(), X = x, Z = behind ? -2.4 : 3.4 };
                for (var i = 0; i < 300 && !game.Dying; i++)
                {
                    mover.Move(0, behind ? 0.01 : -0.01); // behind: from outside the portal, under its beam (T-436)
                    game.Update(0.02, mover.X, mover.Z, mover.Bumped);
                }
                Assert.That(events, Does.Contain("vicinity"), "the warning");
                Assert.That(game.Dying, Is.EqualTo(behind));
                if (behind)
                {
                    Assert.That(events.IndexOf("vicinity"), Is.LessThan(events.IndexOf("electrocuted")));
                    Assert.That(mover.Bumped, Is.False, "nothing was touched");
                    Assert.That(mover.Z, Is.InRange(-0.55, -0.4));
                    Assert.That(info!.Text, Does.StartWith("you came within 0.22 m of the").And.EndWith("A flashover needs no contact."));
                }
                else
                {
                    Assert.That(mover.Z, Is.EqualTo(1.55).Within(0.02), "walked up to the tank");
                }
            }
        }

        /// <summary>T-436: only what hangs above a raised hand lets people pass; it still stops the camera and the aim.</summary>
        [Test]
        public void OnlyTheBeamOfThePortalIsWalkedUnder()
        {
            var plan = SitePlan.For(Layout, Layout.Slots);
            Assert.That(plan.Parts.Where(p => p.Solid && !p.IsObstacle).Select(p => p.Name), Is.EqualTo(new[] { "Portal beam" }));
            Assert.That(plan.Parts.Where(p => p.Name == "Portal beam").All(p => p.HasCollider));
            Assert.That(plan.Obstacles().Count(), Is.EqualTo(plan.Parts.Count(p => p.Solid) - 1));
            var mover = new FootprintMover(plan.Half - 0.3) { Obstacles = plan.Obstacles().ToList() };
            foreach (var x in new[] { -2.6, 2.6 })
            {
                (mover.X, mover.Z) = (x, -2.4);
                mover.Move(0, 0.8);
                Assert.That((mover.Bumped, mover.Z), Is.EqualTo((true, -1.775)).Within(0.001), $"the mast at {x}");
            }
            foreach (var kase in TestRuns.Pool.Cases.Cast<Case>().Concat(TestRuns.Pool.Emergencies))
            {
                var slot = kase is Emergency ? Layout.EmergencySlot : Layout.Slots[0];
                Assert.That(StationPlan.For(kase, slot).Obstacles().Select(b => b.Min.Y), Is.All.LessThan(Zones.ReachHeightM), kase.Id);
            }
        }

        /// <summary>
        /// Every leg of a run in its real order, walked straight with the obstacles in the way: the painted ones are outside both zones of the
        /// transformer, those to and from the kiosk (wherever it comes in the route) never live.
        /// </summary>
        [Test]
        public void TheRouteIsOutsideTheTransformersZonesAndTheKiosksWaysAreNeverLive([Range(0, 29)] int seed)
        {
            var plan = RunPlan.ForSeed(TestRuns.Pool, seed, seed % 2 == 0 ? null : "v2.0");
            var (game, hv) = (plan.Game, TestRuns.Pool.Voltages["hv24"]);
            var live = plan.Site.BackgroundLive();
            var gate = new FloorPoint(Layout.Start.X, Layout.Start.Z);
            var kiosk = game.Stations[game.EmergencyIndex].Approach;
            var painted = game.Stations.Select(s => s.Approach).Where(p => p != kiosk).Prepend(gate).Append(gate).ToList();
            var legs = painted.Zip(painted.Skip(1)).Concat(painted.SelectMany(p => new[] { (p, kiosk), (kiosk, p) }));
            foreach (var (a, b) in legs)
            {
                var mover = new FootprintMover(plan.Site.Half - 0.3) { Obstacles = plan.Obstacles(), X = a.X, Z = a.Z };
                var closest = double.PositiveInfinity;
                double Left() => Math.Sqrt(Math.Pow(b.X - mover.X, 2) + Math.Pow(b.Z - mover.Z, 2));
                for (var i = 0; i < 2000 && Left() > 0.1; i++)
                {
                    var step = 0.05 / Left();
                    mover.Move((b.X - mover.X) * step, (b.Z - mover.Z) * step);
                    closest = Math.Min(closest, live.Min(p => game.DistanceTo(mover.X, mover.Z, p)));
                }
                var where = $"from ({a.X}, {a.Z}) to ({b.X}, {b.Z})";
                Assert.That(Left(), Is.LessThanOrEqualTo(0.1), $"{where}: arrived");
                Assert.That(closest, Is.GreaterThan(a == kiosk || b == kiosk ? hv.DlM : hv.DvM), where);
            }
        }

        /// <summary>T-403: fence, gate, signs, transformer, portal, their cables and the tank's details all reach the ground through what they touch.</summary>
        [Test]
        public void NothingOfTheSiteFloats()
        {
            var plan = SitePlan.For(Layout, Layout.Slots);
            // Signs are boards of 1 cm (Shapes.Sign), on the gate with a back plate behind (SiteBuilder).
            static Solid Box(string name, double x, double y, double z, double w, double h, double d, double yawDeg = 0) => new(name,
                new Vector3((float)x, (float)(y + h / 2), (float)z), Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yawDeg * Math.PI / 180)),
                new Vector3((float)w, (float)h, (float)d) / 2);
            var solids = plan.Parts.Select(p => Box(p.Name, p.X, p.Y, p.Z, p.W, p.H, p.D, p.YawDeg))
                .Concat(plan.Signs.Select(s => Box("sign " + s.Text, s.X, s.Y - s.H / 2, s.Z, s.W, s.H, s.Mount == SignMount.GateLeaf ? 0.018 : 0.01, s.YawDeg)))
                .Concat(CableRoutes.For(plan, Array.Empty<StationPlan?>()).Pieces.Select(p => Box(p.Name, p.X, p.Y, p.Z, p.W, p.H, p.D)))
                .Concat(EquipmentDetails.Tank(new Look(plan.Tank.Surface, plan.Tank.Colour), plan.Tank.X, plan.Tank.Y, plan.Tank.Z, plan.Tank.W, plan.Tank.H, plan.Tank.D, plan.OnTank())
                    .Select(d => Box($"detail {d.Form}", d.X, d.Y, d.Z, d.W, d.H, d.D)));
            var floating = Solid.Floating(solids, 0.012);
            Assert.That(floating, Is.Empty, string.Join("\n", floating));
        }

        [Test]
        public void FenceIsTwoMetresAndOpenOnlyAtTheGate()
        {
            var plan = SitePlan.For(Layout, Layout.Slots);
            var half = Layout.AreaM / 2;
            Assert.That(plan.Half, Is.EqualTo(half));
            var fence = plan.Parts.Where(p => p.Kind == SitePartKind.Fence).ToList();
            Assert.That(fence.Max(p => p.Top), Is.EqualTo(SiteDimensions.FenceHeightM).Within(1e-9));
            Assert.That(SiteDimensions.FenceHeightM, Is.EqualTo(2.0), "scene.js:283 FENCE_HEIGHT_M");
            // The gate is on the entrance side at the start's x, and its leaf closes the opening.
            Assert.That(plan.Gate.X, Is.EqualTo(Layout.Start.X).Within(1e-9));
            Assert.That(plan.Gate.Z, Is.EqualTo(half));
            var leaf = plan.Parts.Single(p => p.Name == "Gate leaf");
            Assert.That(leaf.W, Is.EqualTo(SiteDimensions.GateWidthM));
            // Every point of the fence line is covered by a panel, the gate leaf, or is a post.
            var closing = plan.Parts.Where(p => p.Name.EndsWith(" panel") || p.Name == "Gate leaf").ToList();
            for (var t = -half + 0.05; t < half - 0.05; t += 0.1)
            {
                foreach (var (x, z) in new[] { (t, -half), (t, half), (-half, t), (half, t) })
                {
                    Assert.That(closing.Any(p => Math.Abs(p.X - x) <= p.W / 2 + 0.06 && Math.Abs(p.Z - z) <= p.D / 2 + 0.06),
                        Is.True, $"fence closed at ({x:F2}, {z:F2})");
                }
            }
            Assert.That(fence.All(p => p.Solid), Is.True, "fence parts are obstacles");
        }

        [Test]
        public void RouteRunsFromTheStartToEachApproachAndBack()
        {
            var slots = Layout.Slots.Take(3).ToList();
            var plan = SitePlan.For(Layout, slots);
            Assert.That(plan.Route.First(), Is.EqualTo((Layout.Start.X, Layout.Start.Z)));
            Assert.That(plan.Route.Last(), Is.EqualTo((Layout.Start.X, Layout.Start.Z)));
            for (var i = 0; i < slots.Count; i++)
            {
                var a = slots[i].FacingDeg * Math.PI / 180;
                var expected = (slots[i].X + Math.Sin(a) * 2.2, slots[i].Z + Math.Cos(a) * 2.2);
                Assert.That(plan.Route[i + 1].X, Is.EqualTo(expected.Item1).Within(1e-9));
                Assert.That(plan.Route[i + 1].Z, Is.EqualTo(expected.Item2).Within(1e-9));
            }
            var legs = plan.Parts.Count(p => p.Kind == SitePartKind.Route);
            Assert.That(legs, Is.EqualTo(slots.Count + 1), "one line per leg");
            Assert.That(plan.Parts.Count(p => p.Kind == SitePartKind.Paving && p.Name.StartsWith("Walkway")),
                Is.EqualTo(legs), "a walkway under every leg");
        }

        [Test]
        public void TransformerStandsUnfencedWithItsPortalBelowTheStructureLimit()
        {
            var plan = SitePlan.For(Layout, Layout.Slots);
            Assert.That(plan.Tank.Solid, Is.True);
            Assert.That(plan.Parts.Max(p => p.Top), Is.LessThanOrEqualTo(Layout.MaxStructureHeightM + 1e-9));
            Assert.That(plan.Parts.Count(p => p.Kind == SitePartKind.Insulator), Is.EqualTo(6));
            // No fence part stands near the transformer: it is unfenced (expert-only site).
            Assert.That(plan.Parts.Where(p => p.Kind == SitePartKind.Fence).All(p => Math.Abs(p.X) > 5 || Math.Abs(p.Z) > 5),
                Is.True);
            var obstacles = plan.Obstacles().ToList();
            Assert.That(obstacles, Has.Some.Matches<Box>(b => b.Min.X < 0 && b.Max.X > 0 && b.Max.Y <= 1.8 + 1e-9),
                "the tank is an obstacle");
        }

        [Test]
        public void PropsStandInsideTheFenceAwayFromTheSlots()
        {
            var plan = SitePlan.For(Layout, Layout.Slots);
            Assert.That(plan.Props, Has.Count.EqualTo(6));
            foreach (var prop in plan.Props)
            {
                Assert.That(Math.Abs(prop.X), Is.LessThan(plan.Half), prop.File);
                Assert.That(Math.Abs(prop.Z), Is.LessThan(plan.Half), prop.File);
                foreach (var slot in Layout.Slots)
                {
                    Assert.That(Math.Sqrt(Math.Pow(prop.X - slot.X, 2) + Math.Pow(prop.Z - slot.Z, 2)),
                        Is.GreaterThan(3.0), $"{prop.File} near slot ({slot.X}, {slot.Z})");
                }
                Assert.That(prop.File, Does.StartWith("props/").And.EndWith(".glb"));
                Assert.That(File.Exists(Path.Combine(RepoData.Root, "web", "assets", prop.File)), Is.True,
                    $"{prop.File} is one of v1's assets");
            }
        }

        [Test]
        public void TheTextureFilesExist()
        {
            foreach (var surface in Enum.GetValues<Surface>())
            {
                var set = Surfaces.TextureSet(surface);
                if (set == null)
                {
                    continue;
                }
                foreach (var file in new[] { Surfaces.AlbedoFile(set), Surfaces.NormalFile(set), Surfaces.RoughnessFile(set) })
                {
                    if (file == null)
                    {
                        continue;
                    }
                    var v1 = file.StartsWith("assets/", StringComparison.Ordinal); // copied from web/assets before the import
                    Assert.That(File.Exists(Path.Combine(RepoData.Root, v1 ? "web" : "godot", file)), Is.True, $"{surface}: {file}");
                    Assert.That(v1 || File.Exists(Path.Combine(RepoData.Root, "godot", file + ".import")), Is.True, $"{file}: import settings");
                }
            }
        }
    }
}

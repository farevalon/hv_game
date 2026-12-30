#nullable enable

using System.Numerics;
using HvGame.SceneData;
using NUnit.Framework;
using Three = HvGame.World;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-417: the land outside the fence.</summary>
    public class LandTests
    {
        private static readonly Lazy<Land> TheLand = new(() => new Land(SceneFixtures.Scene));

        private static SceneSurroundings File => SceneFixtures.Scene.Surroundings;

        private static IEnumerable<(string Name, LandMesh Mesh)> Meshes =>
            TheLand.Value.Plants.Select((m, i) => ($"plants {i}", m)).Concat(new[] { ("grass", TheLand.Value.Grass), ("edges", TheLand.Value.Edges), ("solid", TheLand.Value.Solid), ("walls", TheLand.Value.Walls), ("line", TheLand.Value.Line) });

        [Test]
        public void ThePlantsHaveVersion3sPicture() => Assert.That(PlantPictures.Paint().AsSpan().SequenceEqual(Three.PlantPictures.Paint()), Is.True);

        [Test]
        public void ACardIsVersion3sSeenFromUnity()
        {
            var (ours, theirs) = (new LandMesh(), new Three.SceneryMesh());
            var (foot, front) = (new Vector3(3, 0, 40), Vector3.Normalize(new Vector3(-3, 0, -40)));
            ours.Card(foot, front, 5, 8, PlantPictures.Trees[1]);
            theirs.Card(foot, front, 5, 8, Three.PlantPictures.Trees[1], Vector3.One);
            Assert.That(ours.Points, Is.EqualTo(theirs.Vertices.Select(p => p with { Z = -p.Z })));
            Assert.That(ours.Normals, Is.EqualTo(theirs.Normals.Select(p => p with { Z = -p.Z })));
            Assert.That(ours.Uvs, Is.EqualTo(theirs.Uvs));
        }

        [Test]
        public void EveryTriangleShowsItsFrontAndNothingStandsOnTheSite()
        {
            var half = SceneFixtures.Scene.Layout.AreaM / 2;
            foreach (var (name, mesh) in Meshes)
            {
                Assert.That(mesh.Triangles, Is.Not.Empty, name);
                Assert.That(mesh.Uvs, Has.Count.EqualTo(mesh.Points.Count));
                for (var i = 0; i < mesh.Triangles.Count; i += 3)
                {
                    var (a, b, c) = (mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
                    var face = Vector3.Cross(mesh.Points[b] - mesh.Points[a], mesh.Points[c] - mesh.Points[a]);
                    Assert.That(Vector3.Dot(face, mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c]), Is.GreaterThanOrEqualTo(0), name);
                }
                Assert.That(mesh.Normals.All(n => Math.Abs(n.Length() - 1) < 1e-3), Is.True, name);
                // Only the feeder's last span comes over the fence, above everything.
                Assert.That(mesh.Points.Where(p => Math.Abs(p.X) < half && Math.Abs(p.Z) < half).All(p => p.Y > 4), Is.True, name);
            }
        }

        [Test]
        public void EveryPlantHasItsCards()
        {
            var corners = TheLand.Value.Plants.Sum(p => p.Points.Count);
            Assert.That(corners, Is.EqualTo(6 * (File.Trees.Count + File.Conifers.Count + File.Hedge.Count + 6 * File.Bushes.Count + 4 * File.TallGrass.Count)));
            Assert.That(TheLand.Value.Plants.Min(p => p.Points.Count), Is.GreaterThan(corners / 8), "all tones are used");
            var highest = File.Trees.Max(t => t.Height * 1.06);
            Assert.That(TheLand.Value.Plants.Max(p => p.Points.Max(c => c.Y)), Is.EqualTo(Math.Max(highest, File.Conifers.Max(t => t.Height))).Within(0.05));
        }

        [Test]
        public void TheWiresHangFromTheirEnds()
        {
            foreach (var wire in File.Lines.Feeder24kv.Wires.Concat(File.Lines.Background110kv.Wires))
            {
                Assert.That(Vector3.Distance(Land.Hanging(wire, 0), LandMesh.Of(wire.From)), Is.LessThan(1e-4));
                Assert.That(Vector3.Distance(Land.Hanging(wire, 1), LandMesh.Of(wire.To)), Is.LessThan(1e-4));
                Assert.That(Land.Hanging(wire, 0.5f).Y, Is.EqualTo((wire.From.Y + wire.To.Y) / 2 - wire.SagM).Within(1e-3));
            }
        }

        [Test]
        public void ColoursBetweenTwoOfTheFileAreMixed()
        {
            var sheet = new ColourSheet();
            var (dark, light) = (new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0.5f, 0.6f, 0.7f));
            var uvs = sheet.Of(dark, light, dark);
            Assert.That(uvs[0], Is.EqualTo(uvs[2]));
            Assert.That((uvs[1].X, uvs[1].Y), Is.EqualTo((1 - uvs[0].X, uvs[0].Y)));
            Assert.That(sheet.Of(light), Is.Not.EqualTo(sheet.Of(dark)));
            Assert.Throws<ArgumentException>(() => sheet.Of(dark, light, Vector3.One));
            var pixels = sheet.Paint();
            Assert.That(pixels[0], Is.EqualTo(LandMesh.Byte(0.1)));
            Assert.That(pixels[4 * (ColourSheet.Width - 1)], Is.EqualTo(LandMesh.Byte(0.5)));
        }

        /// <summary>T-471: Godot's renderer made the linear colour of the roof outside linear once more, so it was black. Here it is written as sRGB once.</summary>
        [Test]
        public void TheRoofOutsideIsGrayAndNotBlack()
        {
            var pixels = TheLand.Value.Colours.Paint();
            var seen = Enumerable.Range(0, pixels.Length / 4).Select(i => (pixels[4 * i] << 16) | (pixels[4 * i + 1] << 8) | pixels[4 * i + 2]).ToHashSet();
            Assert.That(seen, Is.SupersetOf(new[] { 0x9a9c9b, 0x7d8182 }));
        }

        /// <summary>Version 3 corrects some colours for its renderer, which makes every colour of a mesh linear once more; what it then shows is what is drawn here.</summary>
        [Test]
        public void TheBuildingAndTheLineAreAsDarkAsInGodot()
        {
            static void Same(Vector3 ours, Vector3 given, string what) =>
                Assert.That(Vector3.Distance(ours, LandMesh.Written(Three.Surroundings.ForTheRenderer(given))), Is.LessThan(2e-3f), what);
            foreach (var colour in File.Building.TrimAndFarHouses.Palette.Select(LandMesh.Of))
            {
                Same(Land.Trim(colour), colour, $"{colour}");
            }
            var line = File.Lines.Feeder24kv;
            Same(LandMesh.Linear(line.Live) * Land.LiveGain, Three.SceneryMesh.Colour(Three.SitePlan.LiveColour), "live");
            Same(LandMesh.Linear(line.Insulator) * Land.InsulatorGain, Three.SceneryMesh.Colour(Three.SitePlan.InsulatorColour), "insulators");
            Same(LandMesh.Linear(line.Steel), Three.SceneryMesh.Colour(Three.PowerLines.SteelColour), "towers");
        }

        /// <summary>The plaster (T-476): its places in the picture are metres, its colour and its shade from the foot to the roof are version 3's.</summary>
        [Test]
        public void TheWallsHaveGodotsPlaster()
        {
            var (land, building) = (TheLand.Value, File.Building);
            Assert.That(land.Walls.Triangles, Has.Count.EqualTo(building.Walls.Triangles.Count));
            for (var i = 0; i < land.Walls.Triangles.Count; i += 3)
            {
                var (a, b) = (land.Walls.Triangles[i], land.Walls.Triangles[i + 1]);
                Assert.That(Vector2.Distance(land.Walls.Uvs[a], land.Walls.Uvs[b]), Is.EqualTo(Vector3.Distance(land.Walls.Points[a], land.Walls.Points[b])).Within(1e-4), "metres");
                Assert.That(land.Walls.Uvs[a].Y, Is.EqualTo(land.Walls.Points[a].Y), "from the ground");
            }
            const int rows = 64;
            var shade = land.WallShade(rows);
            Assert.That(land.WallTopM, Is.EqualTo(building.Max.Y).Within(1e-3));
            foreach (var (height, light) in new[] { (0.36, 0.72), (0.75, 0.94), (2.5, 1.0), (building.Max.Y - 0.25, 0.92), (building.Max.Y - 0.03, 0.62) })
            {
                var plaster = LandMesh.Written(LandMesh.Linear(0xf2eee4) * (float)light) * Three.Surroundings.WallGain;
                var ours = land.WallColour / (float)Land.WallLight * (2 * shade[(int)(height / land.WallTopM * rows)] / 255f);
                Assert.That(ours.Y, Is.EqualTo(plaster.Y).Within(0.09 * plaster.Y + 0.02), $"at {height:0.00} m");
            }
        }

        [Test]
        public void TheGrassHasTheFilesColours()
        {
            static double Linear(byte b) => LandMesh.Linear(b).Z;
            var grass = LandPictures.Grass();
            for (var channel = 0; channel < 3; channel++)
            {
                Assert.That(Enumerable.Range(0, grass.Length / 4).Average(i => Linear(grass[4 * i + channel])), Is.EqualTo(Land.GrassMean).Within(0.02));
            }
            var patches = LandPictures.Patches(File.Grass.Colours, 120);
            var own = LandMesh.Linear(File.Grass.Colours[0]);
            var mean = Enumerable.Range(0, patches.Length / 4).Average(i => Linear(patches[4 * i + 1]));
            var meadow = Land.Meadow(own).Y; // as version 3 shows it
            Assert.That(meadow, Is.LessThan(own.Y));
            Assert.That(meadow * (1 - LandPictures.PatchShare) + mean * LandPictures.PatchShare, Is.EqualTo(meadow).Within(0.02));
        }
    }
}

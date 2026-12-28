#nullable enable

using System.Numerics;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-380: the land outside the fence stays outside, leaves road, lines and signs free, and is cheap to draw.</summary>
public class SurroundingsTests
{
    private static readonly Layout Layout = PoolLoader.LoadFile(RepoData.CasesJson).Layout;
    private static readonly SitePlan Site = SitePlan.For(Layout, Layout.Slots);
    private static readonly Surroundings Land = new(Site.Half, Site.Gate.X);

    [Test]
    public void NothingGrowsOrStandsOnTheSite()
    {
        var clear = Site.Half + Surroundings.GravelRimM;
        foreach (var f in Land.Fields)
        {
            Assert.That(f.X1 <= -clear || f.X0 >= clear || f.Z1 <= -clear || f.Z0 >= clear, $"{f}");
        }
        foreach (var p in Land.Trees.Concat(Land.Bushes))
        {
            Assert.That(Math.Max(Math.Abs(p.X), Math.Abs(p.Z)) - 1.2 * p.RadiusM, Is.GreaterThan(clear - 0.5), $"{p}");
        }
        Assert.That(Land.Building.Min.X, Is.GreaterThan(clear));
        Assert.That(Land.Trees, Has.Count.GreaterThan(100));
        Assert.That(Land.Bushes, Has.Count.GreaterThan(40));
    }

    [Test]
    public void RoadAndLinesAreFree()
    {
        var road = (X0: Site.Gate.X - SiteDimensions.GateWidthM / 2, X1: Site.Gate.X + SiteDimensions.GateWidthM / 2);
        Assert.That(Land.Fields.Where(f => f.Z0 >= Site.Half && f.X1 > road.X0 && f.X0 < road.X1), Is.Empty, "gravel from the gate on");
        foreach (var line in new[] { PowerLines.Feeder(), PowerLines.Background() })
        {
            foreach (var wire in line.Wires.SelectMany(w => w.Points))
            {
                foreach (var p in Land.Trees)
                {
                    var flat = Math.Sqrt((wire.X - p.X) * (wire.X - p.X) + (wire.Z - p.Z) * (wire.Z - p.Z));
                    Assert.That(flat > p.RadiusM + 2 || wire.Y > p.HeightM + 2, $"{p} below {wire}");
                }
            }
            foreach (var tower in line.Towers)
            {
                Assert.That(Land.Trees.Concat(Land.Bushes).Min(p => Math.Sqrt((tower.X - p.X) * (tower.X - p.X) + (tower.Z - p.Z) * (tower.Z - p.Z)) - p.RadiusM), Is.GreaterThan(tower.FootM));
                Assert.That(Math.Abs(tower.X - Site.Gate.X), Is.GreaterThan(Surroundings.RoadW / 2 + tower.FootM).Or.Matches<double>(_ => tower.Z < 0));
            }
        }
    }

    /// <summary>The main trench runs under the grass in front of the building.</summary>
    [Test]
    public void TheMainTrenchLeadsToTheBuilding()
    {
        var trench = CableRoutes.For(Site, Array.Empty<StationPlan?>()).Covers[0];
        Assert.That(trench.X1, Is.InRange(Site.Half + Surroundings.GravelRimM, (double)Land.Building.Min.X));
        Assert.That(trench.Z0 > Land.Building.Min.Z && trench.Z1 < Land.Building.Max.Z);
        Assert.That(CableRoutes.CoverM, Is.LessThan(Surroundings.GrassY));
    }

    [Test]
    public void ItCostsFewTrianglesAndEveryFaceLooksOutwards()
    {
        var (grass, near, bushes) = (new SceneryMesh(), new SceneryMesh(), new SceneryMesh());
        Land.DrawGrass(grass);
        Land.Draw(near);
        Land.DrawBushes(bushes);
        var all = (grass.Triangles.Count + near.Triangles.Count + bushes.Triangles.Count) / 3;
        TestContext.Out.WriteLine($"{grass.Triangles.Count / 3} + {near.Triangles.Count / 3} + {bushes.Triangles.Count / 3} triangles");
        Assert.That(all, Is.LessThan(8000));
        foreach (var mesh in new[] { grass, near, bushes })
        {
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
            {
                var (a, b, c) = (mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
                var face = Vector3.Cross(mesh.Vertices[b] - mesh.Vertices[a], mesh.Vertices[c] - mesh.Vertices[a]);
                Assert.That(Vector3.Dot(face, mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c]), Is.LessThan(0)); // clockwise: Godot's front
            }
        }
    }

    [Test]
    public void TheGrassTextureIsGreyAndNotTooDark()
    {
        var pixels = Surroundings.PaintGrass();
        Assert.That(pixels, Has.Length.EqualTo(3 * Surroundings.GrassSize * Surroundings.GrassSize));
        Assert.That(pixels.Average(p => (double)p), Is.InRange(150, 220));
    }
}

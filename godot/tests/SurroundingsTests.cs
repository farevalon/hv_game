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
        foreach (var p in Land.Trees.Concat(Land.Bushes).Concat(Land.Hedge))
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
                Assert.That(Land.Trees.Concat(Land.Bushes).Concat(Land.Hedge).Min(p => Math.Sqrt((tower.X - p.X) * (tower.X - p.X) + (tower.Z - p.Z) * (tower.Z - p.Z)) - p.RadiusM), Is.GreaterThan(tower.FootM));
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
        var (grass, near, trees, bushes) = (new SceneryMesh(), new SceneryMesh(), new SceneryMesh(), new SceneryMesh());
        Land.DrawGrass(grass);
        Land.Draw(near);
        Land.DrawTrees(trees);
        Land.DrawEdges(trees);
        Land.DrawWalls(near);
        Land.DrawBushes(bushes);
        var all = (grass.Triangles.Count + near.Triangles.Count + trees.Triangles.Count + bushes.Triangles.Count) / 3;
        TestContext.Out.WriteLine($"{grass.Triangles.Count / 3} + {near.Triangles.Count / 3} + {trees.Triangles.Count / 3} + {bushes.Triangles.Count / 3} triangles");
        Assert.That(all, Is.LessThan(13000));
        foreach (var mesh in new[] { grass, near, trees, bushes })
        {
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
            {
                var (a, b, c) = (mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
                var face = Vector3.Cross(mesh.Vertices[b] - mesh.Vertices[a], mesh.Vertices[c] - mesh.Vertices[a]);
                Assert.That(Vector3.Dot(face, mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c]), Is.LessThan(0)); // clockwise: Godot's front
            }
        }
    }

    /// <summary>T-385: the texture made the grass almost black, because nobody divided its own darkness out.</summary>
    [Test]
    public void TheGrassTexturesHaveTheMeanTheColoursCountOn()
    {
        foreach (var (pixels, size, mean) in new[]
                 {
                     (Surroundings.PaintGrass(), Surroundings.GrassSize, Surroundings.GrassMean),
                 })
        {
            Assert.That(pixels, Has.Length.EqualTo(3 * size * size));
            for (var channel = 0; channel < 3; channel++)
            {
                Assert.That(pixels.Where((_, i) => i % 3 == channel).Average(p => SceneLight.Linear((uint)p).B), Is.EqualTo(mean).Within(0.02));
            }
        }
        var grass = new SceneryMesh();
        Land.DrawGrass(grass);
        Assert.That(grass.Colours.Max(c => Math.Max(c.X, Math.Max(c.Y, c.Z))), Is.LessThan(1), "a vertex colour above 1 is cut off");
    }

    /// <summary>T-395: the grass has patches, but is as bright as before on average, and close to the section its mesh is fine enough for them.</summary>
    [Test]
    public void TheGrassHasPatchesAroundItsColour()
    {
        var places = Enumerable.Range(0, 80 * 80).Select(i => Surroundings.GrassAt(i % 80 - 40.3, i / 80 - 40.7).Y).ToArray();
        Assert.That(places.Average() / SceneLight.Linear(Surroundings.Grass).G, Is.EqualTo(1).Within(0.08));
        Assert.That(places.Max() / places.Min(), Is.GreaterThan(1.5));
        var grass = new SceneryMesh();
        Land.DrawGrass(grass);
        TestContext.Out.WriteLine($"grass: {grass.Vertices.Count} corners, {grass.Triangles.Count / 3} triangles");
        Assert.That(grass.Triangles.Count / 3, Is.LessThan(12000));
        var area = 0f;
        for (var i = 0; i < grass.Triangles.Count; i += 3)
        {
            var (a, b, c) = (grass.Vertices[grass.Triangles[i]], grass.Vertices[grass.Triangles[i + 1]], grass.Vertices[grass.Triangles[i + 2]]);
            var cross = System.Numerics.Vector3.Cross(b - a, c - a);
            Assert.That(cross.Y, Is.LessThan(0), "all look up");
            area += cross.Length() / 2;
        }
        Assert.That(area, Is.EqualTo(Land.Fields.Sum(f => (f.X1 - f.X0) * (f.Z1 - f.Z0))).Within(5), "no gap and no overlap");
    }

    /// <summary>
    /// T-385: seen from some metres away, no part of the tile is much darker or lighter than the rest, else the tiles show as a
    /// pattern of dots. The same for the fence, whose photo had a hole.
    /// </summary>
    [Test]
    public void NothingRepeatsAsADot()
    {
        static double Spread(double[] texels, int size, int block)
        {
            var means = new List<double>();
            for (var y = 0; y < size; y += block)
            {
                for (var x = 0; x < size; x += block)
                {
                    means.Add(Enumerable.Range(0, block * block).Average(i => texels[(y + i / block) * size + x + i % block]));
                }
            }
            return Math.Max(means.Max() / means.Average() - 1, 1 - means.Min() / means.Average());
        }
        var grass = Surroundings.PaintGrass().Where((_, i) => i % 3 == 1).Select(p => SceneLight.Linear((uint)p).B).ToArray();
        Assert.That(Spread(grass, Surroundings.GrassSize, 64), Is.LessThan(0.15)); // 0.4 m
        var wire = WireMesh.Paint().Select(p => p / 255.0).ToArray();
        Assert.That(wire.Average(), Is.EqualTo(WireMesh.Cover).Within(0.004), "as light a veil as v1's");
        Assert.That(Spread(wire, WireMesh.Size, WireMesh.Size / WireMesh.Meshes), Is.LessThan(0.3), "every mesh is whole");
    }

    /// <summary>The ragged edge lies on the gravel beside the grass (never in one plane with it), outside the fence, and leaves the road's tracks free.</summary>
    [Test]
    public void TheEdgeOfTheGrassLiesOnTheGravel()
    {
        var edges = new SceneryMesh();
        Land.DrawEdges(edges);
        foreach (var p in edges.Vertices)
        {
            Assert.That(p.Y, Is.InRange(0.005f, (float)Surroundings.GrassY - 0.005f));
            Assert.That(Math.Max(Math.Abs(p.X), Math.Abs(p.Z)), Is.GreaterThan(Site.Half + 0.5));
        }
        Assert.That(edges.Colours.Max(c => Math.Max(c.X, Math.Max(c.Y, c.Z))), Is.LessThan(1));
    }

    /// <summary>The door and the grille are on the building, not on the site, and nothing on it has the colour of a sign or a live part.</summary>
    [Test]
    public void TheBuildingLooksLikeNothingToUse()
    {
        var near = new SceneryMesh();
        Land.Draw(near);
        for (var i = 0; i < near.Vertices.Count; i++)
        {
            Assert.That(Math.Max(Math.Abs(near.Vertices[i].X), Math.Abs(near.Vertices[i].Z)), Is.GreaterThan(Site.Half + Surroundings.GravelRimM));
            if (near.Vertices[i].Length() < 40)
            {
                var c = near.Colours[i];
                Assert.That(Math.Max(c.X, Math.Max(c.Y, c.Z)) / Math.Min(c.X, Math.Min(c.Y, c.Z)), Is.LessThan(1.4), "grey");
            }
        }
    }

    /// <summary>Trees keep their leaves in the distance: every mip level draws as much of the pictures as the full size.</summary>
    [Test]
    public void ThePlantsKeepTheirLeavesInTheDistance()
    {
        var pixels = PlantPictures.Paint();
        var (at, w, h, full) = (0, PlantPictures.Width, PlantPictures.Height, 0.0);
        while (at < pixels.Length)
        {
            var drawn = Enumerable.Range(0, w * h).Count(i => pixels[at + 4 * i + 3] >= 255 * PlantPictures.Threshold) / (double)(w * h);
            full = at == 0 ? drawn : full;
            if (h >= 16)
            {
                Assert.That(drawn, Is.EqualTo(full).Within(0.03), $"{w} x {h}");
            }
            (at, w, h) = (at + 4 * w * h, Math.Max(w / 2, 1), Math.Max(h / 2, 1));
        }
        Assert.That(full, Is.InRange(0.3, 0.7));
        Assert.That((w, h, at), Is.EqualTo((1, 1, pixels.Length)));
    }

    /// <summary>The hedge hides the line where the land ends in the haze: no gap but the road, the towers and their feet.</summary>
    [Test]
    public void TheHedgeClosesTheHorizon()
    {
        var open = Enumerable.Range(0, 720).Count(i =>
        {
            var a = Math.PI * i / 360;
            return !Land.Hedge.Any(p => Math.Abs(Math.IEEERemainder(Math.Atan2(p.X, p.Z) - a, 2 * Math.PI)) * Surroundings.HedgeM < p.RadiusM);
        });
        TestContext.Out.WriteLine($"{Land.Hedge.Count} pieces, {open / 2.0} degrees open, {Land.Tufts.Count} tufts");
        Assert.That(open / 2.0, Is.LessThan(35));
        Assert.That(Land.Hedge.Min(p => p.HeightM), Is.GreaterThan(2.2));
    }
}

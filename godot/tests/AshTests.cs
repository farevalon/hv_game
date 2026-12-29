using System.Numerics;
using HvGame.Audio;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-456: the look and sound of the volcanic eruption with ash fall.</summary>
public class AshTests
{
    private static readonly WeatherLook Ash = WeatherLook.Of(WeatherLook.AshId);

    private static double Grey((double R, double G, double B) c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;

    [Test]
    public void ADryGrayFilmLiesOnTheGroundAndLeavesTheWaysFree()
    {
        double On(GroundKind kind) => GroundCover.On(Ash, kind).Ash;
        Assert.That((Ash.Wet, Ash.Puddles, Ash.Snow), Is.EqualTo((0.0, 0.0, 0.0)), "dry: never with water or snow");
        Assert.That(On(GroundKind.Gravel), Is.GreaterThan(0.9));
        Assert.That(On(GroundKind.Walkway), Is.LessThan(0.12));
        Assert.That(GroundCover.AshHides, Is.InRange(0.5, 0.85), "under 1 mm: the ground shows through");
        Assert.That(AshPlan.EquipmentHides, Is.InRange(0.5, 0.85));
        var (r, g, b) = GroundCover.AshColour;
        Assert.That(new[] { r, g, b }.Max() / new[] { r, g, b }.Min(), Is.LessThan(1.05), "gray");
        Assert.That(WeatherLook.Ids.Where(id => WeatherLook.Of(id).Ash > 0), Is.EqualTo(new[] { WeatherLook.AshId }));
    }

    [Test]
    public void TheSkyIsPaleAndTheColumnDriftsDarkOverTheSite()
    {
        static (double, double, double) At(double x, double y, double z)
        {
            var l = Math.Sqrt(x * x + y * y + z * z);
            return (x / l, y / l, z / l);
        }
        var (tx, tz) = Volcano.Towards;
        double Seen(double up, double turn)
        {
            var (s, c) = Math.SinCos(turn * Math.PI / 180);
            var (sum, n) = (0.0, 0);
            for (var d = -6.0; d <= 6; d += 3, n++)
            {
                sum += Grey(SkyImage.Light(At(tx * c - tz * s, Math.Tan((up + d) * Math.PI / 180), tx * s + tz * c), Ash));
            }
            return sum / n;
        }
        var above = Enumerable.Range(0, 12).Average(i => Seen(76, 30 * i));
        Assert.That(above, Is.LessThan(0.75 * Seen(40, 110)), "darker overhead than beside it");
        Assert.That(Seen(50, 20), Is.LessThan(0.75 * Seen(50, 110)), "over the volcano");
        var (r, g, b) = SkyImage.Light(At(1, 0.15, 1), Ash);
        Assert.That(b, Is.LessThan(0.9 * r), "no blue");
        Assert.That(Grey((r, g, b)), Is.LessThan(Grey(SkyImage.Light(At(1, 0.15, 1)))), "dimmer than a clear day");
    }

    [Test]
    public void TheGlowIsSlowAndSteadyWhenAsked()
    {
        for (var t = 0.0; t < 120; t += 0.1)
        {
            Assert.That(Math.Abs(Volcano.Glow(t + 0.1, false) - Volcano.Glow(t, false)), Is.LessThan(0.012), "never a flash");
            Assert.That(Volcano.Glow(t, true), Is.EqualTo(Volcano.Glow(0, true)));
        }
    }

    [Test]
    public void EquipmentIsCleanWherePeopleWork()
    {
        var pool = TestRuns.Pool;
        Game Run(long seed, bool free = false) => RunPlan.ForSeed(pool, seed, null, Selection.RunWeather(pool, seed, WeatherLook.AshId), free).Game;
        var game = Run(3); // C09 first: a question
        Assert.That(game.WeatherAsked, Does.Contain(0));
        Assert.That(Enumerable.Range(0, game.Cases.Count).Select(i => AshPlan.Clean(game, i)), Is.All.False);
        game.WeatherStoppedAt.Add(0); // what the rules do on weatherStopped
        Assert.That(AshPlan.Clean(game, 0), Is.True);
        Assert.That(AshPlan.Clean(game, 1), Is.False, "the film stays on the rest of the site");

        game = Run(9);
        var first = Enumerable.Range(0, game.Cases.Count).First(i => Game.WeatherQuestion(game.Cases[i], game.Weather) == null);
        Assert.That(AshPlan.Clean(game, first), Is.False, "not reached");
        game.CaseIndex = first;
        Assert.That(AshPlan.Clean(game, first), Is.True, "no question: clean when the work begins");
        Assert.That(Enumerable.Range(0, first).Select(i => AshPlan.Clean(game, i)), Is.All.True, "and stays clean");

        var free = Run(9, true);
        Assert.That(Enumerable.Range(0, free.Cases.Count).Select(i => AshPlan.Clean(free, i)), Is.All.False, "free choice: nothing begun");
    }

    /// <summary>The CI pictures of a station in the ash need one with a question in their run (.github/workflows/godot.yml).</summary>
    [Test]
    public void TheRunOfThePicturesHasAStationWithAQuestion()
    {
        var pool = TestRuns.Pool;
        var game = RunPlan.ForSeed(pool, 42, "v2.0", Selection.RunWeather(pool, 42, WeatherLook.AshId)).Game;
        Assert.That(game.WeatherAsked, Is.Empty, "nobody is there yet");
        Assert.That(game.Cases[AshPlan.FirstAsked(game)!.Value].Id, Is.EqualTo("C05"));
        Assert.That(AshPlan.FirstAsked(RunPlan.ForSeed(pool, 42, "v2.0", null).Game), Is.Null);
        var snow = RunPlan.ForSeed(pool, 42, "v2.0", Selection.RunWeather(pool, 42, "snow")).Game; // T-459
        Assert.That(AshPlan.FirstAsked(snow), Is.Not.Null);
    }

    /// <summary>Glow, column and fountain stay on the horizon: nothing bright of the eruption is ever near the player.</summary>
    [Test]
    public void TheEruptionStaysFarAway()
    {
        var plume = Ash.Plume!;
        for (var right = -12 - plume.WideM / 2; right <= plume.DriftM + 1.4 * plume.WideM; right += 2)
        {
            foreach (var y in new[] { 0, Volcano.RimM, Volcano.RimM + 1.15 * plume.HighM })
            {
                var (x, _, z) = Volcano.At(right, y);
                Assert.That(Math.Sqrt(x * x + z * z), Is.GreaterThan(100), $"{right:0} m to the right");
            }
        }
    }

    [Test]
    public void TheMaskFitsUnderTheHelmetAndIsNotShownUnderTheFaceShield()
    {
        var head = new Vector3(0.01f, 1.5f, 0.02f);
        var mesh = DustMask.Of(head);
        var points = mesh.Points.Select(p => p + head).ToList();
        Assert.That(points.Max(p => p.Y), Is.LessThan(1.685), "below the helmet's brim");
        List<Vector3> Of(uint colour) => points.Where((_, i) => mesh.Colours[i] == colour).ToList();
        Assert.That((Of(DustMask.Glass).Min(p => p.Y) < 1.63, Of(DustMask.Glass).Max(p => p.Y) > 1.67), Is.EqualTo((true, true)), "the goggles cover eyes and brows");
        Assert.That(Of(DustMask.Cup).Max(p => MathF.Abs(p.X)), Is.LessThan(0.055), "a cup over nose and mouth, no beard");
        Assert.That(Of(DustMask.Cup).Max(p => p.Y), Is.InRange(1.595, 1.62), "over the nose, below the goggles");
        Assert.That(points.Min(p => p.Y), Is.InRange(1.49, 1.53), "to the chin");
        Assert.That(-points.Min(p => p.Z), Is.InRange(0.17, DustMask.FrontM), "in front of the nose, behind a face shield");
        Assert.That(points.Max(p => MathF.Abs(p.X)), Is.LessThan(0.115));
        Assert.That(mesh.Normals, Has.All.Matches<Vector3>(n => MathF.Abs(n.Length() - 1) < 1e-4f));
        for (var t = 0; t < mesh.Triangles.Count; t += 3)
        {
            var (a, b, c) = (mesh.Triangles[t], mesh.Triangles[t + 1], mesh.Triangles[t + 2]);
            var face = Vector3.Cross(mesh.Points[b] - mesh.Points[a], mesh.Points[c] - mesh.Points[a]);
            Assert.That(Vector3.Dot(face, mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c]), Is.LessThanOrEqualTo(1e-9f), "clockwise from outside");
        }
        static WorkerLook Look(bool ash, params string[] worn) => WorkerLook.Of(worn.Contains, null, ash);
        Assert.That(Look(true).DustMask, Is.True);
        Assert.That(Look(false).DustMask, Is.False);
        Assert.That(Look(true, "face_shield").DustMask, Is.False);
    }

    [Test]
    public void ItIsQuietAndNothingRumbles()
    {
        var air = AshSounds.Air();
        Assert.That(air, Has.All.InRange(-1f, 1f));
        static double Rms(float[] d, int from, int n) => Math.Sqrt(Enumerable.Range(from, n).Average(i => (double)d[i] * d[i]));
        static double Deep(float[] d) // the share below about 80 Hz, where thunder rolls
        {
            var low = SoundSynth.Biquad.LowPass(80, Math.Sqrt(0.5), SoundSynth.SampleRate);
            var part = d.Select(s => (float)low.Process(s)).ToArray();
            return Rms(part, 0, part.Length) / Rms(d, 0, d.Length);
        }
        Assert.That(Deep(air), Is.LessThan(0.45 * Deep(StormSounds.Thunder(0.5))));
        var part = air.Length / 28; // quarter seconds
        var loud = Enumerable.Range(0, 28).Select(i => Rms(air, i * part, part)).ToArray();
        Assert.That(loud.Max(), Is.LessThan(2 * loud.Min()), "even: no swell, no crack");
        Assert.That(AshSounds.FallGain, Is.LessThan(0.4 * StormSounds.WindGain));
        Assert.That(AshSounds.StillGain, Is.LessThan(AshSounds.FallGain));
        Assert.That(AshSounds.Gain(0, true, true, 100), Is.EqualTo(AshSounds.FallGain).Within(1e-9));
        Assert.That(AshSounds.Gain(0.1, false, true, 100), Is.Zero.Within(1e-9));
    }
}

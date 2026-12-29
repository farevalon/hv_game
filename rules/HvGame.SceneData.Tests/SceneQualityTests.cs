#nullable enable

using System;
using System.Linq;
using HvGame.Game;
using NUnit.Framework;
using GodotQuality = HvGame.World.GraphicsQuality;

namespace HvGame.Game
{
    /// <summary>What <see cref="GraphicsChoice"/> reads of the panels' settings, whose own file needs the panels.</summary>
    public sealed class UserSettings
    {
        public QualityLevel Quality { get; set; }

        public PictureResolution Resolution { get; set; }
    }
}

namespace HvGame.SceneData.Tests
{
    /// <summary>The desktop's table of costly features (T-421) has Godot's levels, and a higher level never shows less.</summary>
    public class SceneQualityTests
    {
        private static readonly QualityLevel[] Levels = { QualityLevel.Low, QualityLevel.Medium, QualityLevel.High };

        [TearDown]
        public void Reset() => SceneQuality.Use(HvGame.Game.GraphicsQuality.Default);

        [TestCaseSource(nameof(Levels))]
        public void ALevelTurnsOnWhatItDoesInGodot(QualityLevel level)
        {
            var (ours, godot) = (SceneQuality.Of(level), GodotQuality.Of(Enum.Parse<HvGame.World.QualityLevel>(level.ToString())));
            Assert.That((ours.Scale, ours.Msaa, ours.Shadows, ours.ShadowSplits, ours.ShadowDistanceM, ours.NormalMaps, ours.RoughnessMaps, ours.AmbientOcclusion, ours.HeatRows),
                Is.EqualTo((godot.Scale, godot.Msaa, godot.Shadows, godot.ShadowSplits, godot.ShadowDistanceM, godot.NormalMaps, godot.RoughnessMaps, godot.Ssao, godot.HeatRows)));
            Assert.That(ours.ShadowMap, godot.Shadows ? Is.EqualTo(godot.ShadowMap) : Is.LessThanOrEqualTo(godot.ShadowMap));
        }

        [Test]
        public void AHigherLevelNeverShowsLess()
        {
            static double[] Costs(SceneQuality q) => new[]
            {
                q.Scale, q.Msaa, q.Shadows ? 1 : 0, q.ShadowMap, q.SoftShadows, q.ShadowSplits, q.ShadowDistanceM,
                q.AmbientOcclusion ? 1 : 0, q.NormalMaps ? 1 : 0, q.RoughnessMaps ? 1 : 0, q.Reflections,
            };
            foreach (var (lower, higher) in Levels.Zip(Levels.Skip(1)))
            {
                Assert.That(Costs(SceneQuality.Of(lower)).Zip(Costs(SceneQuality.Of(higher))).All(p => p.First <= p.Second), $"{lower} to {higher}");
            }
        }

        [Test]
        public void TheSceneHearsOfAnotherLevelOnce()
        {
            var changes = 0;
            void Count() => changes++;
            SceneQuality.Changed += Count;
            SceneQuality.Use(QualityLevel.High);
            SceneQuality.Use(QualityLevel.High);
            SceneQuality.Changed -= Count;
            Assert.That((changes, SceneQuality.Current), Is.EqualTo((1, SceneQuality.Of(QualityLevel.High))));
        }
    }
}

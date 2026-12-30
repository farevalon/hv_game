#nullable enable

using System.Linq;
using HvGame.Game;
using HvGame.SceneData;
using NUnit.Framework;
using Godots = HvGame.World.HeatShimmer;

namespace HvGame.SceneData.Tests
{
    /// <summary>Shimmering air in extreme heat (T-471) is version 3's: far away and low only, and it can be off.</summary>
    public class HeatShimmerTests
    {
        [Test]
        public void ItIsGodots()
        {
            Assert.That(new[] { HeatShimmer.Most, HeatShimmer.SideShare, HeatShimmer.RiseA, HeatShimmer.RiseB, HeatShimmer.GroundM },
                Is.EqualTo(new[] { Godots.Most, Godots.SideShare, Godots.RiseA, Godots.RiseB, Godots.GroundM }));
            for (var distance = 1.0; distance < 90; distance += 1.7)
            {
                foreach (var y in new[] { 0, 0.05, 0.3, 0.69, 0.7, 1.7, 5 })
                {
                    foreach (var inside in new[] { true, false })
                    {
                        Assert.That(HeatShimmer.Amount(distance, y, 1.7, inside), Is.EqualTo(Godots.Amount(distance, y, 1.7, inside)), $"{distance} m, {y} m high");
                    }
                }
            }
        }

        [Test]
        public void ItCanBeOff()
        {
            var light = SceneFixtures.Scene.Light;
            Assert.That(Atmosphere.Ids.Where(id => Atmosphere.Of(id, light).Shimmer > 0), Is.EqualTo(new[] { Atmosphere.HeatId }));
            var hot = Atmosphere.Of(Atmosphere.HeatId, light);
            Assert.That(HeatShimmer.On(hot, true, false), Is.True);
            Assert.That(HeatShimmer.On(hot, true, true), Is.False, "Reduce flashing");
            Assert.That(HeatShimmer.On(hot, false, false), Is.False, "low quality");
            Assert.That(new[] { QualityLevel.Low, QualityLevel.Medium, QualityLevel.High }.Select(l => SceneQuality.Of(l).Shimmer), Is.EqualTo(new[] { false, true, true }));
            Assert.That(HeatShimmer.On(Atmosphere.Of(null, light), true, false), Is.False);
        }
    }
}

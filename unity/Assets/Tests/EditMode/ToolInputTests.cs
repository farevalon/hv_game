using HvGame.Game;
using NUnit.Framework;

namespace HvGame.Tests
{
    /// <summary>T-274: the wheel's tool step (controls.js <c>wheelStep</c>: down = next tool) and its cooldown.</summary>
    public class ToolInputTests
    {
        [Test]
        public void WheelDownIsTheNextToolAndUpThePrevious()
        {
            Assert.AreEqual(1, ToolInput.WheelStep(-1f, -1f), "wheel down (Unity scroll y < 0) = next tool");
            Assert.AreEqual(-1, ToolInput.WheelStep(1f, -1f), "wheel up = previous tool");
            Assert.AreEqual(0, ToolInput.WheelStep(0f, -1f), "no scroll, no step");
        }

        [Test]
        public void ABurstOfScrollsWithinTheCooldownIsOneStep()
        {
            Assert.AreEqual(0, ToolInput.WheelStep(-1f, ToolInput.WheelCooldownSeconds / 2), "within the cooldown");
            Assert.AreEqual(1, ToolInput.WheelStep(-1f, ToolInput.WheelCooldownSeconds), "after the cooldown");
        }
    }
}

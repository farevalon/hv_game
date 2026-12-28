using System.Linq;
using HvGame.Game;
using NUnit.Framework;
using UnityEngine.Rendering;

namespace HvGame.Tests
{
    /// <summary>T-418: which panels each version has. The panels' decisions are tested by `dotnet test rules`.</summary>
    public class DesktopPanelTests
    {
        [TearDown]
        public void Reset() => DesktopApp.IsDesktopOverride = null;

        [Test]
        public void TheDesktopVersionHasItsOwnPanelsAndVersion2KeepsIts()
        {
            DesktopApp.IsDesktopOverride = false;
            Assert.AreSame(GamePanelRegistry.Panels, GamePanelRegistry.Current);
            DesktopApp.IsDesktopOverride = true;
            Assert.AreSame(GamePanelRegistry.Desktop, GamePanelRegistry.Current);
            CollectionAssert.IsSubsetOf(GamePanelRegistry.Desktop.Select(p => p.Slot).Distinct().ToList(), GamePanelSlots.All);
            CollectionAssert.AreEqual(new[] { typeof(AimPanel), typeof(ElectrocutionPanel), typeof(DesktopUi) },
                GamePanelRegistry.Desktop.Select(p => p.Create().GetType()).ToArray(), "DesktopUi takes over AimPanel's prompt");
            Assert.IsFalse(GamePanelRegistry.Panels.Any(p => p.Create() is DesktopUi));
        }

        /// <summary>The smoke test starts the player without a graphics device, where UI Toolkit cannot draw the kiosk's picture.</summary>
        [Test]
        public void TheKiosksPictureNeedsAGraphicsDevice()
        {
            Assert.IsFalse(KioskScreen.Draws(GraphicsDeviceType.Null));
            Assert.IsTrue(KioskScreen.Draws(GraphicsDeviceType.OpenGLCore));
            Assert.IsTrue(KioskScreen.Draws(GraphicsDeviceType.Direct3D11));
        }
    }
}

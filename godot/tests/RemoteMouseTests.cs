#nullable enable

using HvGame.Player;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-377: mouse look over remote desktop, and the pointer taken without a click.</summary>
    public class RemoteMouseTests
    {
        [TestCase(640, 0)]
        [TestCase(192, 0)] // 15 % of 1280
        [TestCase(96, -0.5)]
        [TestCase(0, -1)]
        [TestCase(-20, -1)]
        [TestCase(1184, 0.5)]
        [TestCase(1280, 1)]
        [TestCase(1400, 1)]
        public void NearAnEdgeTheViewKeepsTurning(double at, double expected) =>
            Assert.That(RemoteMouse.Edge(at, 1280), Is.EqualTo(expected).Within(1e-9));

        [Test]
        public void AWindowWithoutASizeTurnsNothing() => Assert.That(RemoteMouse.Edge(0, 0), Is.Zero);

        [TestCase("N: Name=\"Power Button\"\nH: Handlers=kbd event0\n", null, true)]
        [TestCase("N: Name=\"USB Mouse\"\nH: Handlers=kbd event0\nH: Handlers=mouse0 event5\n", null, false)]
        [TestCase("N: Name=\"A mouse-like name\"\nH: Handlers=event5\n", null, true)]
        [TestCase("", null, false)]
        [TestCase(null, "", false)]
        [TestCase(null, "Console", false)]
        [TestCase(null, "RDP-Tcp#3", true)]
        public void RemoteDesktopIsRecognised(string? devices, string? session, bool expected) =>
            Assert.That(RemoteMouse.Likely(devices, session), Is.EqualTo(expected));

        [Test]
        public void ThePlayersChoiceWinsOverTheGuess()
        {
            var store = new MemorySettingsStore();
            var settings = new UserSettings(store) { RemoteLikely = true };
            Assert.That(settings.RemoteMouse, Is.True);
            Assert.That(store.Get(UserSettings.RemoteMouseKey), Is.Null, "a guess is not stored");
            settings.RemoteMouse = false;
            Assert.That(new UserSettings(store) { RemoteLikely = true }.RemoteMouse, Is.False);
        }

        [TestCase(true, false, false, true)] // Start, or a dialog closed
        [TestCase(false, false, false, false)] // in play: the player may have freed it
        [TestCase(true, true, false, false)]
        [TestCase(true, false, true, false)] // remote desktop: never
        public void PlayTakesThePointerWithoutAClick(bool wasPaused, bool paused, bool remote, bool expected) =>
            Assert.That(InputBindings.TakesPointer(wasPaused, paused, remote), Is.EqualTo(expected));

        [Test]
        public void TheFreePointersMovementTurnsTheView()
        {
            var pointer = new FreePointer();
            Assert.That(pointer.Move(600, 300, 0, false), Is.EqualTo((0.0, 0.0)), "the first position is no movement");
            Assert.That(pointer.Move(610, 295, 0.02, false), Is.EqualTo((10.0, -5.0)));
        }

        [Test]
        public void AfterADialogTheViewNeitherTurnsNorJumps()
        {
            var pointer = new FreePointer();
            pointer.Move(1270, 300, 0, false);
            Assert.That(pointer.Edge(1280, 720, 0.1).X, Is.GreaterThan(0.9));
            pointer.Forget(); // a dialog opened; its panel keeps the events
            Assert.That(pointer.Edge(1280, 720, 0.5), Is.EqualTo((0.0, 0.0)));
            Assert.That(pointer.Move(640, 500, 0.6, false), Is.EqualTo((0.0, 0.0)));
            Assert.That(pointer.Move(641, 500, 0.62, false), Is.EqualTo((1.0, 0.0)));
        }

        [Test]
        public void MovementInADialogIsForgotten()
        {
            var pointer = new FreePointer();
            Assert.That(pointer.Move(1270, 300, 0, true), Is.EqualTo((0.0, 0.0)));
            Assert.That(pointer.Edge(1280, 720, 0.1), Is.EqualTo((0.0, 0.0)));
        }

        [Test]
        public void APointerThatRestsAtAnEdgeStopsTurning()
        {
            var pointer = new FreePointer();
            pointer.Move(1279, 360, 0, false);
            Assert.That(pointer.Edge(1280, 720, FreePointer.EdgeSeconds).X, Is.GreaterThan(0.9));
            Assert.That(pointer.Edge(1280, 720, FreePointer.EdgeSeconds + 0.1), Is.EqualTo((0.0, 0.0)));
            pointer.Move(1278, 360, 3, false);
            Assert.That(pointer.Edge(1280, 720, 3.1).X, Is.GreaterThan(0.9), "a small movement goes on");
        }

        [Test]
        public void APointerThatComesBackElsewhereDoesNotJump()
        {
            var pointer = new FreePointer();
            pointer.Move(1270, 360, 0, false);
            Assert.That(pointer.Move(200, 360, 1, false), Is.EqualTo((0.0, 0.0)));
            Assert.That(pointer.Move(500, 360, 1.05, false), Is.EqualTo((300.0, 0.0)), "a fast movement still counts");
        }
    }
}

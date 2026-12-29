#nullable enable

using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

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

        private const string Mouse = "N: Name=\"USB Mouse\"\nH: Handlers=kbd event0\nH: Handlers=mouse0 event5\n";

        [TestCase("N: Name=\"Power Button\"\nH: Handlers=kbd event0\n", false, null, "", true)]
        [TestCase("N: Name=\"A mouse-like name\"\nH: Handlers=event5\n", false, null, "", true)]
        [TestCase(Mouse, false, null, "systemd bash", false)]
        [TestCase(Mouse, false, null, "systemd x11vnc bash", true)] // a mouse is plugged in, and the player sits elsewhere
        [TestCase(Mouse, false, null, "Xtigervnc", true)]
        [TestCase(Mouse, false, "1", "", true)]
        [TestCase(Mouse, false, "", "", false)]
        [TestCase(Mouse, false, null, "anydesk xrdp xrdp-sesman gnome-remote-de teamviewerd vncviewer", false)] // they always run, or show another PC
        [TestCase("", false, null, "", false)]
        [TestCase(null, false, null, "", false)]
        [TestCase(null, true, null, "", true)]
        public void RemoteDesktopIsRecognised(string? devices, bool windows, string? xrdp, string processes, bool expected) =>
            Assert.That(RemoteMouse.Likely(devices, windows, xrdp, processes.Split(' ').Select(p => p + "\n")), Is.EqualTo(expected));

        [Test]
        public void TheServersAreNamedAsTheSystemShowsThem() // /proc/<pid>/comm has 15 letters at most
        {
            foreach (var name in new[] { "x0tigervncserver", "vino-server", "wayvnc", "krfb", "Xvnc" })
            {
                Assert.That(RemoteMouse.Likely(Mouse, false, null, new[] { name.Substring(0, Math.Min(15, name.Length)) }), name);
            }
        }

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

        [Test]
        public void TheViewTurnsOnlyWhileTheLeftButtonIsHeld() // T-392
        {
            var pointer = new FreePointer();
            Assert.That(pointer.Move(600, 300, 0, false, false), Is.EqualTo((0.0, 0.0)));
            Assert.That(pointer.Move(1279, 300, 0.1, false, false), Is.EqualTo((0.0, 0.0)), "a free pointer turns nothing");
            Assert.That(pointer.Edge(1280, 720, 0.1), Is.EqualTo((0.0, 0.0)), "nor does the edge");
            pointer.Press(600, 300, 1, false);
            Assert.That(pointer.Move(610, 295, 1.02, false, true), Is.EqualTo((10.0, -5.0)));
            pointer.Release();
            Assert.That(pointer.Move(700, 300, 1.1, false, false), Is.EqualTo((0.0, 0.0)));
            pointer.Press(200, 500, 2, false);
            Assert.That(pointer.Move(203, 500, 2.02, false, true), Is.EqualTo((3.0, 0.0)), "a new press starts where it is");
        }

        [Test]
        public void ADialogEndsTheHold()
        {
            var pointer = new FreePointer();
            pointer.Press(1270, 300, 0, false);
            Assert.That(pointer.Edge(1280, 720, 0.1).X, Is.GreaterThan(0.9));
            pointer.Release(); // a dialog opened
            Assert.That(pointer.Edge(1280, 720, 0.5), Is.EqualTo((0.0, 0.0)));
            Assert.That(pointer.Move(640, 500, 0.6, false, true), Is.EqualTo((0.0, 0.0)), "still held: press again");
            pointer.Press(640, 500, 1, true);
            Assert.That(pointer.Held, Is.False, "a click in a dialog holds nothing");
        }

        [Test]
        public void AMissedReleaseEndsTheHold()
        {
            var pointer = new FreePointer();
            pointer.Press(640, 300, 0, false);
            Assert.That(pointer.Move(900, 300, 1, false, false), Is.EqualTo((0.0, 0.0)));
            Assert.That(pointer.Held, Is.False);
        }

        [Test]
        public void AHeldPointerAtAnEdgeStopsTurningAfterAWhile()
        {
            var pointer = new FreePointer();
            pointer.Press(1279, 360, 0, false);
            Assert.That(pointer.Edge(1280, 720, FreePointer.EdgeSeconds).X, Is.GreaterThan(0.9));
            Assert.That(pointer.Edge(1280, 720, FreePointer.EdgeSeconds + 0.1), Is.EqualTo((0.0, 0.0)));
            pointer.Move(1278, 360, 9, false, true);
            Assert.That(pointer.Edge(1280, 720, 9.1).X, Is.GreaterThan(0.9), "a small movement goes on");
        }
    }
}

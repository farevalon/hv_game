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

        private const string Plugged = "N: Name=\"USB Mouse\"\nH: Handlers=mouse0 event5\n";

        /// <summary>T-431: a VNC server or an xrdp session shows the game's desktop, and a mouse is plugged in all the same.</summary>
        [TestCase("x11vnc -display :0 -auth guess -forever -shared -rfbport 5900", ":0", true)] // the maintainer's, 2026-12-29
        [TestCase("/usr/bin/x11vnc -display :0", ":0.0", true)]
        [TestCase("x11vnc -forever", ":0", true)]
        [TestCase("x11vnc -display :1", ":0", false)]
        [TestCase("x11vnc -display :1", null, true)] // a Wayland session names no display
        [TestCase("x11vnc -display", ":0", true)]
        [TestCase("x0vncserver -display :10", ":1", false)]
        [TestCase("x0vncserver -display=:1 -rfbport 5901", ":0", false)]
        [TestCase("x0vncserver --display=:1.0", ":1", true)]
        [TestCase("x0vncserver -displayless=1", ":0", true)] // another option
        [TestCase("krfb", ":0", true)]
        [TestCase("wayvnc 127.0.0.1", null, true)]
        [TestCase("/usr/bin/Xtigervnc :1 -desktop pc:1 (me) -geometry 1920x1080", ":1", true)]
        [TestCase("/usr/bin/Xtigervnc :1 -desktop pc:1 (me) -geometry 1920x1080", ":0", false)] // another desktop
        [TestCase("Xvnc :77 -rfbport -1", ":7", false)]
        [TestCase("Xvnc", ":0", false)]
        [TestCase("/usr/lib/xorg/Xorg :10 -auth .Xauthority -config xrdp/xorg.conf -noreset", ":10.0", true)]
        [TestCase("/usr/lib/xorg/Xorg :10 -auth .Xauthority -config xrdp/xorg.conf -noreset", ":0", false)]
        [TestCase("/usr/lib/xorg/Xorg :0 -seat seat0 vt2", ":0", false)]
        [TestCase("/usr/sbin/xrdp", ":0", false)] // the service waits
        [TestCase("/usr/sbin/xrdp-sesman", ":0", false)]
        [TestCase("nano x11vnc", ":0", false)]
        [TestCase("vncviewer pc:1", ":0", false)] // this computer looks at another one
        [TestCase("", ":0", false)]
        public void ARemoteDesktopIsRecognisedWithAMousePluggedIn(string process, string? display, bool expected)
        {
            var running = new[] { "/sbin/init splash", process, "bash" }.Select(p => p.Replace(' ', '\0') + "\0");
            Assert.That(RemoteMouse.Likely(Plugged, null, running, display), Is.EqualTo(expected));
        }

        [TestCase("1", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void AnXrdpSessionIsRecognised(string? variable, bool expected) =>
            Assert.That(RemoteMouse.Likely(Plugged, null, null, ":10", variable), Is.EqualTo(expected));

        [Test]
        public void TheRunningProgramsAreRead()
        {
            var found = LinuxDesktop.Processes();
            Assert.That(found.Any(p => p.Contains("dotnet", StringComparison.Ordinal)), Is.EqualTo(OperatingSystem.IsLinux()));
            Assert.DoesNotThrow(() => LinuxDesktop.IsRemote());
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

        [TestCase(true, false, false, true)] // Start, or a dialog closed
        [TestCase(false, false, false, false)] // in play: the player may have freed it
        [TestCase(true, true, false, false)]
        [TestCase(true, false, true, false)] // remote desktop: never
        public void PlayTakesThePointerWithoutAClick(bool wasPaused, bool paused, bool remote, bool expected) =>
            Assert.That(InputBindings.TakesPointer(wasPaused, paused, remote), Is.EqualTo(expected));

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

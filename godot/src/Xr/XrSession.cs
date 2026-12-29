#nullable enable

using System;
using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Xr
{
    /// <summary>
    /// The OpenXR session of the headset (T-304): there only if the engine has started OpenXR, which the project settings
    /// of the Quest build ask for and the desktop's do not. It draws the main viewport into the headset, asks for the
    /// display rate, lets the physics run at it, and tells when the player is away.
    /// </summary>
    public partial class XrSession : Node
    {
        private OpenXRInterface _xr = null!;

        /// <summary>The headset.</summary>
        public static XrHeadset Headset => XrHeadset.Of(OS.GetModelName());

        /// <summary>The headset was taken off, or the system's menu or another app is in front: the game pauses.</summary>
        public event Action? Away;

        /// <summary>The player sees the game and the controllers work (again).</summary>
        public event Action? Back;

        /// <summary>The player set a new middle of the room with the system button.</summary>
        public event Action? Recentred;

        /// <summary>The session of a started OpenXR, below <paramref name="parent"/>, or null: the desktop.</summary>
        public static XrSession? Start(Node parent)
        {
            if (XRServer.FindInterface("OpenXR") is not OpenXRInterface xr || !xr.IsInitialized())
            {
                return null;
            }
            var session = Of(xr);
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // the headset sets the pace
            Engine.PhysicsTicksPerSecond = XrHeadset.PhysicsTicks(0);
            parent.GetViewport().UseXR = true;
            Graphics.ScaleOf = () => 1; // less than all pixels would need another pass over the picture
            parent.AddChild(session);
            GD.Print($"[XR] OpenXR on {OS.GetModelName()}, quality {Headset.Quality}");
            return session;
        }

        /// <summary>The session that listens to <paramref name="xr"/>; the tests send its signals themselves.</summary>
        public static XrSession Of(OpenXRInterface xr) => new() { Name = "XrSession", _xr = xr };

        public override void _Ready()
        {
            _xr.SessionBegun += OnBegun;
            _xr.SessionFocussed += OnBack;
            _xr.SessionVisible += OnAway;
            _xr.SessionSynchronized += OnAway;
            _xr.SessionStopping += OnAway;
            _xr.SessionLossPending += OnAway;
            _xr.UserPresenceChanged += OnPresence;
            _xr.PoseRecentered += OnRecentred;
            _xr.RefreshRateChanged += OnRate;
        }

        public override void _ExitTree()
        {
            _xr.SessionBegun -= OnBegun;
            _xr.SessionFocussed -= OnBack;
            _xr.SessionVisible -= OnAway;
            _xr.SessionSynchronized -= OnAway;
            _xr.SessionStopping -= OnAway;
            _xr.SessionLossPending -= OnAway;
            _xr.UserPresenceChanged -= OnPresence;
            _xr.PoseRecentered -= OnRecentred;
            _xr.RefreshRateChanged -= OnRate;
            Graphics.ScaleOf = null;
        }

        /// <summary>
        /// The parts of a graphics quality that differ in a headset: smooth edges on every level, and without live shadows no
        /// pass over the finished picture (<see cref="WorldRoot"/> needs it only for the sum of several lights).
        /// </summary>
        public static void Apply(QualityLevel level, Viewport viewport, Godot.Environment environment)
        {
            viewport.Msaa3D = Headset.Msaa >= 4 ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Msaa2X;
            environment.AdjustmentEnabled = GraphicsQuality.Of(level).Shadows;
        }

        private void OnBegun()
        {
            var rates = _xr.GetAvailableDisplayRefreshRates().Select(r => r.AsDouble());
            if (XrHeadset.Rate(rates) is { } rate)
            {
                _xr.DisplayRefreshRate = (float)rate;
                OnRate(rate);
            }
        }

        private static void OnRate(double rate)
        {
            Engine.PhysicsTicksPerSecond = XrHeadset.PhysicsTicks(rate);
            GD.Print($"[XR] {rate:0.#} pictures a second");
        }

        private void OnPresence(bool here)
        {
            if (!here)
            {
                OnAway();
            }
        }

        private void OnAway() => Away?.Invoke();

        private void OnBack() => Back?.Invoke();

        private void OnRecentred() => Recentred?.Invoke();
    }
}

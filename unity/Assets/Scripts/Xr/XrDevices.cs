#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace HvGame.Game
{
    /// <summary>
    /// The headset and its two controllers, as <see cref="XrRoom"/> and <see cref="XrRig"/> need them. <see cref="XrDevices"/> asks the real ones; tests and
    /// the stand-in headset of the pictures (<see cref="StandIn"/>) give what they like. All poses lie in the play space: metres, the floor at 0.
    /// </summary>
    public interface IXrDevices : IDisposable
    {
        /// <summary>The headset is on a head and the game is in front.</summary>
        bool Worn { get; }

        /// <summary>The middle between the eyes, or null before the first pose.</summary>
        Pose? Head { get; }

        /// <summary>The controllers: where the fist is, and where it points; null while one is not tracked.</summary>
        (Pose Grip, Pose Aim)? Left { get; }

        /// <summary>The right controller.</summary>
        (Pose Grip, Pose Aim)? Right { get; }

        /// <summary>The sticks and buttons now.</summary>
        XrInput Read();

        /// <summary>True once after the player has set a new middle of the room.</summary>
        bool TakeRecentred();

        /// <summary>Lets one hand vibrate.</summary>
        void Vibrate(bool left, double strength, double seconds);
    }

    /// <summary>
    /// The real devices through the Input System. The controls are named by text, so that nothing here needs the headset's package: without it the names match no
    /// device, and nothing is tracked.
    /// </summary>
    public sealed class XrDevices : IXrDevices
    {
        private sealed class Hand
        {
            public readonly InputAction Tracked, GripAt, GripTurn, AimAt, AimTurn, Stick, Click, Trigger, Grip, First, Second, Menu;

            public Hand(Func<string, InputAction> on, string side)
            {
                var device = $"<XRController>{{{side}}}/";
                (Tracked, GripAt, GripTurn) = (on(device + "isTracked"), on(device + "devicePosition"), on(device + "deviceRotation"));
                (AimAt, AimTurn) = (on(device + "pointerPosition"), on(device + "pointerRotation"));
                (Stick, Click) = (on(device + "thumbstick"), on(device + "thumbstickClicked"));
                (Trigger, Grip) = (on(device + "trigger"), on(device + "grip"));
                (First, Second, Menu) = (on(device + "primaryButton"), on(device + "secondaryButton"), on(device + "menu"));
            }

            public (Pose, Pose)? Now => Pressed(Tracked) && At(GripAt, GripTurn) is { } grip ? (grip, At(AimAt, AimTurn) ?? grip) : ((Pose, Pose)?)null;
        }

        private readonly List<InputAction> _all = new List<InputAction>();
        private readonly List<XRInputSubsystem> _systems = new List<XRInputSubsystem>();
        private readonly InputAction _headAt, _headTurn, _worn;
        private readonly Hand _left, _right;
        private XRInputSubsystem? _system;
        private bool _recentred, _told;

        /// <summary>Starts to listen.</summary>
        public XrDevices()
        {
            InputAction On(string path)
            {
                var action = new InputAction(path, InputActionType.PassThrough, path);
                action.Enable();
                _all.Add(action);
                return action;
            }
            (_headAt, _headTurn, _worn) = (On("<XRHMD>/centerEyePosition"), On("<XRHMD>/centerEyeRotation"), On("<XRHMD>/userPresence"));
            (_left, _right) = (new Hand(On, "LeftHand"), new Hand(On, "RightHand"));
        }

        private static bool Pressed(InputAction button) => button.ReadValue<float>() > 0.5f;

        private static Pose? At(InputAction place, InputAction turn)
        {
            var q = turn.ReadValue<Quaternion>();
            return q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f ? new Pose(place.ReadValue<Vector3>(), q) : (Pose?)null; // all zero: no device
        }

        // A headset that has never told that it is worn cannot tell, and counts as worn: else the game would wait for ever.
        /// <inheritdoc/>
        public bool Worn => Application.isFocused && (Pressed(_worn) ? _told = true : !_told);

        /// <inheritdoc/>
        public Pose? Head => At(_headAt, _headTurn);

        /// <inheritdoc/>
        public (Pose Grip, Pose Aim)? Left => _left.Now;

        /// <inheritdoc/>
        public (Pose Grip, Pose Aim)? Right => _right.Now;

        /// <inheritdoc/>
        public XrInput Read()
        {
            var (left, right) = (_left.Stick.ReadValue<Vector2>(), _right.Stick.ReadValue<Vector2>());
            return new XrInput
            {
                LeftStick = (left.x, left.y),
                LeftLost = !Pressed(_left.Tracked),
                RightStick = (right.x, right.y),
                Trigger = _right.Trigger.ReadValue<float>(),
                Grip = _right.Grip.ReadValue<float>(),
                A = Pressed(_right.First),
                B = Pressed(_right.Second),
                X = Pressed(_left.First),
                Y = Pressed(_left.Second),
                Menu = Pressed(_left.Menu),
                LeftClick = Pressed(_left.Click),
                RightClick = Pressed(_right.Click),
            };
        }

        /// <inheritdoc/>
        public bool TakeRecentred()
        {
            if (_system == null || !_system.running)
            {
                Find();
            }
            var was = _recentred;
            _recentred = false;
            return was;
        }

        // The headset's input starts some frames after the program. The floor is the floor of the room, so that the eyes are as high as the player's own.
        private void Find()
        {
            SubsystemManager.GetSubsystems(_systems);
            foreach (var system in _systems)
            {
                if (!system.running || system == _system)
                {
                    continue;
                }
                Forget();
                _system = system;
                var floor = system.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                system.trackingOriginUpdated += OnRecentred;
                _recentred = true;
                Debug.Log($"[XR] {XRSettings.loadedDeviceName} on {SystemInfo.deviceModel}, {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight} per eye, "
                    + $"{XRSettings.stereoRenderingMode}, {(floor ? "heights from the floor" : "no heights from the floor: " + system.GetTrackingOriginMode())}");
                return;
            }
        }

        private void OnRecentred(XRInputSubsystem _) => _recentred = true;

        private void Forget()
        {
            if (_system != null)
            {
                _system.trackingOriginUpdated -= OnRecentred;
                _system = null;
            }
        }

        /// <inheritdoc/>
        public void Vibrate(bool left, double strength, double seconds)
        {
            var hand = InputDevices.GetDeviceAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand);
            if (hand.isValid)
            {
                hand.SendHapticImpulse(0, (float)strength, (float)seconds);
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Forget();
            foreach (var action in _all)
            {
                action.Disable();
                action.Dispose();
            }
            _all.Clear();
        }
    }

    /// <summary>Devices whose state is set by hand: for the tests and for the pictures without a headset.</summary>
    public sealed class StandIn : IXrDevices
    {
        /// <inheritdoc/>
        public bool Worn { get; set; } = true;

        /// <inheritdoc/>
        public Pose? Head { get; set; } = new Pose(new Vector3(0, 1.65f, 0), Quaternion.identity);

        /// <inheritdoc/>
        public (Pose Grip, Pose Aim)? Left { get; set; }

        /// <inheritdoc/>
        public (Pose Grip, Pose Aim)? Right { get; set; }

        /// <summary>The sticks and buttons.</summary>
        public XrInput Input { get; set; }

        /// <summary>How far before the eyes the hands are, metres.</summary>
        public float ReachM { get; set; } = 0.35f;

        /// <summary>How far left of the eyes the left hand is, metres; 0 to read its board.</summary>
        public float LeftM { get; set; } = 0.2f;

        /// <summary>The player sets a new middle of the room.</summary>
        public bool Recentred { get; set; }

        /// <summary>The vibrations asked for.</summary>
        public List<(bool Left, double Strength, double Seconds)> Pulses { get; } = new List<(bool, double, double)>();

        /// <inheritdoc/>
        public XrInput Read() => Input;

        /// <inheritdoc/>
        public bool TakeRecentred()
        {
            var was = Recentred;
            Recentred = false;
            return was;
        }

        /// <inheritdoc/>
        public void Vibrate(bool left, double strength, double seconds) => Pulses.Add((left, strength, seconds));

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        /// <summary>
        /// Both hands as a person holds them: 0.3 m below and <see cref="ReachM"/> before the eyes; the right one points at <paramref name="at"/>, the left one at
        /// <paramref name="leftAt"/>, both in the play space, or both straight ahead.
        /// </summary>
        public void Hold(Vector3? at = null, Vector3? leftAt = null)
        {
            var head = Head ?? Pose.identity;
            var ahead = Vector3.ProjectOnPlane(head.rotation * Vector3.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, ahead);
            (Pose, Pose) Hand(float side, Vector3? to)
            {
                var place = head.position + ahead * ReachM + right * side + Vector3.down * 0.3f;
                var turn = Quaternion.LookRotation(to is { } goal ? goal - place : ahead);
                // The fist is turned up from the way it points, as OpenXR has the two poses of a Touch controller.
                return (new Pose(place, turn * Quaternion.Euler(-60, 0, 0)), new Pose(place, turn));
            }
            (Left, Right) = (Hand(-LeftM, leftAt), Hand(0.2f, at));
        }
    }
}

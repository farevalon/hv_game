#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using InputDevice = UnityEngine.InputSystem.InputDevice;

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

        /// <summary>The headset knows where the floor is; else the eyes are put at a usual height, and the player should be told.</summary>
        bool FloorKnown { get; }

        /// <summary>Lets one hand vibrate.</summary>
        void Vibrate(bool left, double strength, double seconds);
    }

    /// <summary>
    /// The real devices through the Input System. The controls are named by text, so that nothing here needs the headset's package: without it the names match no
    /// device, and nothing is tracked. The state of the controls is read, not the value of the actions: those tell only what changes after they were made, and the
    /// devices of a new scene come when the controllers have long been tracked (T-550). The actions find the controls, whenever a device comes or goes.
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

            /// <summary>The controller that is tracked, else the first, else none.</summary>
            public InputDevice? Device
            {
                get
                {
                    InputDevice? first = null;
                    foreach (var control in Tracked.controls)
                    {
                        if (Pressed(control))
                        {
                            return control.device;
                        }
                        first ??= control.device;
                    }
                    return first;
                }
            }

            public bool Lost => Device is not { } device || Of<float>(Tracked, device) <= 0.5f;

            public (Pose, Pose)? Now => !Lost && At(GripAt, GripTurn, Device) is { } grip ? (grip, At(AimAt, AimTurn, Device) ?? grip) : ((Pose, Pose)?)null;
        }

        private readonly List<InputAction> _all = new List<InputAction>();
        private readonly List<XRInputSubsystem> _systems = new List<XRInputSubsystem>();
        private readonly InputAction _headAt, _headTurn, _worn;
        private readonly Hand _left, _right;
        private XRInputSubsystem? _system;
        private readonly Func<bool> _inFront;
        private readonly HashSet<InputAction> _old = new HashSet<InputAction>(); // held since before the first reading
        private bool _recentred, _told, _read;
        private float _liftM, _askAgain;

        /// <summary>The height of the eyes of a standing person, for a headset that does not know the floor, metres.</summary>
        public const float UsualEyesM = 1.65f;

        /// <summary>Starts to listen. <paramref name="inFront"/>: the game has the focus; only scripted runs and tests, which have no window, say it themselves.</summary>
        public XrDevices(Func<bool>? inFront = null)
        {
            _inFront = inFront ?? (() => Application.isFocused);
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

        private static bool Pressed(InputControl control) => control is InputControl<float> button && button.ReadValue() > 0.5f;

        // What a control of this device reads now; nothing if the device has none.
        private static T Of<T>(InputAction action, InputDevice? device) where T : struct
        {
            foreach (var control in action.controls)
            {
                if (control.device == device && control is InputControl<T> read)
                {
                    return read.ReadValue();
                }
            }
            return default;
        }

        private Pose? Lifted(Pose? pose) => pose is { } at ? new Pose(at.position + Vector3.up * _liftM, at.rotation) : pose;

        private (Pose Grip, Pose Aim)? Lifted((Pose Grip, Pose Aim)? hand) => hand is { } at ? (Lifted(at.Grip)!.Value, Lifted(at.Aim)!.Value) : hand;

        private static Pose? At(InputAction place, InputAction turn, InputDevice? device)
        {
            var q = Of<Quaternion>(turn, device);
            return q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f ? new Pose(Of<Vector3>(place, device), q) : (Pose?)null; // all zero: no pose yet
        }

        // A headset that has never told that it is worn cannot tell, and counts as worn: else the game would wait for ever.
        /// <inheritdoc/>
        public bool Worn
        {
            get
            {
                var on = false;
                foreach (var control in _worn.controls)
                {
                    on |= Pressed(control);
                }
                _told |= on;
                return _inFront() && (on || !_told);
            }
        }

        /// <inheritdoc/>
        public Pose? Head
        {
            get
            {
                foreach (var control in _headTurn.controls)
                {
                    if (At(_headAt, _headTurn, control.device) is { } head)
                    {
                        return Lifted(head);
                    }
                }
                return null;
            }
        }

        /// <inheritdoc/>
        public (Pose Grip, Pose Aim)? Left => Lifted(_left.Now);

        /// <inheritdoc/>
        public (Pose Grip, Pose Aim)? Right => Lifted(_right.Now);

        /// <inheritdoc/>
        public XrInput Read()
        {
            var (left, right) = (_left.Device, _right.Device);
            var (leftStick, rightStick) = (Stick(_left.Stick, left), Stick(_right.Stick, right));
            var input = new XrInput
            {
                LeftStick = (leftStick.x, leftStick.y),
                LeftLost = _left.Lost,
                RightStick = (rightStick.x, rightStick.y),
                Trigger = Button(_right.Trigger, right),
                Grip = Button(_right.Grip, right),
                A = Button(_right.First, right) > 0.5f,
                B = Button(_right.Second, right) > 0.5f,
                X = Button(_left.First, left) > 0.5f,
                Y = Button(_left.Second, left) > 0.5f,
                Menu = Button(_left.Menu, left) > 0.5f,
                LeftClick = Button(_left.Click, left) > 0.5f,
                RightClick = Button(_right.Click, right) > 0.5f,
            };
            _read = true;
            return input;
        }

        private float Button(InputAction action, InputDevice? device)
        {
            var value = Of<float>(action, device);
            return Old(action, value) ? 0 : value;
        }

        private Vector2 Stick(InputAction action, InputDevice? device)
        {
            var value = Of<Vector2>(action, device);
            return Old(action, value.magnitude) ? Vector2.zero : value;
        }

        // What is held when a scene begins was pressed for the one before: it counts again when it was let go.
        private bool Old(InputAction action, float value)
        {
            if (value < XrControls.Off)
            {
                _old.Remove(action);
                return false;
            }
            return !_read ? _old.Add(action) : _old.Contains(action);
        }

        /// <inheritdoc/>
        public bool TakeRecentred()
        {
            if (_system == null || !_system.running)
            {
                Find();
            }
            else if (!FloorKnown && Time.unscaledTime > _askAgain)
            {
                AskForTheFloor(_system);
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
                AskForTheFloor(system);
                system.trackingOriginUpdated += OnRecentred;
                _recentred = true;
                Debug.Log($"[XR] {XRSettings.loadedDeviceName} on {SystemInfo.deviceModel}, {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight} per eye, "
                    + $"{XRSettings.stereoRenderingMode}, {(FloorKnown ? "heights from the floor" : "no heights from the floor: " + system.GetTrackingOriginMode())}");
                return;
            }
        }

        /// <inheritdoc/>
        public bool FloorKnown { get; private set; } = true;

        // Without a floor the heights count from where the head was at the start. Then a standing person's are taken, and the headset is asked again every other second.
        private void AskForTheFloor(XRInputSubsystem system)
        {
            Floor(system.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor));
            _askAgain = Time.unscaledTime + 2;
        }

        /// <summary>The headset's answer (also tests).</summary>
        internal void Floor(bool known)
        {
            _recentred |= known && !FloorKnown; // the play space has moved
            (FloorKnown, _liftM) = (known, known ? 0 : UsualEyesM);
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

        /// <inheritdoc/>
        public bool FloorKnown { get; set; } = true;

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

#nullable enable

using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HvGame.Game
{
    /// <summary>
    /// A headset and its two controllers as devices of the Input System (T-550), with the controls that the headset's package gives them. They say what a
    /// <see cref="StandIn"/> says, and <see cref="XrDevices"/> reads them as it reads the real ones. Only for scripted runs and tests.
    /// </summary>
    public sealed class VirtualHeadset : IDisposable
    {
        private const string Headset = @"{""name"": ""HvVirtualHeadset"", ""extend"": ""XRHMD"", ""controls"": [{""name"": ""userPresence"", ""layout"": ""Button""}]}";

        private const string Controller = @"{""name"": ""HvVirtualController"", ""extend"": ""XRController"", ""controls"": [
            {""name"": ""pointerPosition"", ""layout"": ""Vector3""}, {""name"": ""pointerRotation"", ""layout"": ""Quaternion""},
            {""name"": ""thumbstick"", ""layout"": ""Vector2""}, {""name"": ""thumbstickClicked"", ""layout"": ""Button""},
            {""name"": ""trigger"", ""layout"": ""Axis""}, {""name"": ""grip"", ""layout"": ""Axis""},
            {""name"": ""primaryButton"", ""layout"": ""Button""}, {""name"": ""secondaryButton"", ""layout"": ""Button""}, {""name"": ""menu"", ""layout"": ""Button""}]}";

        private readonly InputDevice _head, _left, _right;

        /// <summary>Adds the three devices.</summary>
        public VirtualHeadset()
        {
            InputSystem.RegisterLayout(Headset);
            InputSystem.RegisterLayout(Controller);
            _head = InputSystem.AddDevice("HvVirtualHeadset");
            (_left, _right) = (InputSystem.AddDevice("HvVirtualController"), InputSystem.AddDevice("HvVirtualController"));
            InputSystem.SetDeviceUsage(_left, CommonUsages.LeftHand);
            InputSystem.SetDeviceUsage(_right, CommonUsages.RightHand);
        }

        /// <summary>The devices say this from the Input System's next update on.</summary>
        public void Say(StandIn now)
        {
            var input = now.Input;
            using (StateEvent.From(_head, out var to))
            {
                Write(_head, to, "centerEyePosition", now.Head?.position ?? Vector3.zero);
                Write(_head, to, "centerEyeRotation", now.Head?.rotation ?? default);
                Write(_head, to, "userPresence", now.Worn ? 1f : 0f);
                InputSystem.QueueEvent(to);
            }
            Hand(_left, now.Left, input.LeftStick, input.LeftClick, 0, 0, input.X, input.Y, input.Menu);
            Hand(_right, now.Right, input.RightStick, input.RightClick, input.Trigger, input.Grip, input.A, input.B, false);
        }

        private static void Hand(InputDevice device, (Pose Grip, Pose Aim)? at, (double X, double Y) stick, bool click, double trigger, double grip, bool first, bool second, bool menu)
        {
            using (StateEvent.From(device, out var to))
            {
                Write(device, to, "isTracked", at != null ? 1f : 0f);
                if (at is { } pose) // a lost controller keeps its last pose
                {
                    Write(device, to, "devicePosition", pose.Grip.position);
                    Write(device, to, "deviceRotation", pose.Grip.rotation);
                    Write(device, to, "pointerPosition", pose.Aim.position);
                    Write(device, to, "pointerRotation", pose.Aim.rotation);
                }
                Write(device, to, "thumbstick", new Vector2((float)stick.X, (float)stick.Y));
                Write(device, to, "thumbstickClicked", click ? 1f : 0f);
                Write(device, to, "trigger", (float)trigger);
                Write(device, to, "grip", (float)grip);
                Write(device, to, "primaryButton", first ? 1f : 0f);
                Write(device, to, "secondaryButton", second ? 1f : 0f);
                Write(device, to, "menu", menu ? 1f : 0f);
                InputSystem.QueueEvent(to);
            }
        }

        private static void Write<T>(InputDevice device, InputEventPtr to, string control, T value) where T : struct =>
            device.GetChildControl<InputControl<T>>(control).WriteValueIntoEvent(value, to);

        /// <inheritdoc/>
        public void Dispose()
        {
            InputSystem.RemoveDevice(_head);
            InputSystem.RemoveDevice(_left);
            InputSystem.RemoveDevice(_right);
        }
    }
}

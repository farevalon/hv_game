#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR;

namespace HvGame.Game
{
    /// <summary>
    /// A scripted run of the desktop player as if it were the headset's app (T-550): with <c>--headset</c> next to <c>--playthrough=</c> the game has the headset's rig, boards
    /// and texts, and <see cref="StandIn"/> is the headset and its controllers. So every station can be looked at before anybody puts a headset on. Nobody
    /// else gets there: without a scripted run the option does nothing.
    /// </summary>
    internal static class HeadsetRun
    {
        /// <summary>The option.</summary>
        public const string Option = "--headset";

        /// <summary>What the script moves, or null in every other run.</summary>
        public static StandIn? Devices { get; private set; }

        // After the statics were reset and before the first scene asks which game this is.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Create()
        {
            var args = Environment.GetCommandLineArgs();
            Devices = DesktopApp.IsDesktop && ScriptedRun.ValueOf(args, ScriptedRun.PlaythroughOption) != null && args.Contains(Option) ? new StandIn() : null;
            if (Devices is { } devices)
            {
                XrRoom.StandInDevices = () => devices;
                Headset.Override = true;
            }
        }
    }

    public sealed partial class DesktopPlaythrough
    {
        /// <summary>The same limit for a run in the headset, which waits before every press of a button, as a person does, and draws more.</summary>
        public const float HeadsetLimitSeconds = 1500f;

        /// <summary>One eye's picture, pixels, and its angle: more than the headset shows, less sharp.</summary>
        public const int EyePixels = 1024, EyeFov = 96;

        /// <summary>The middle of the view as sharp as in the headset, about 25 pixels a degree: what can be read here can be read there.</summary>
        public const int NearPixels = 1280, NearFov = 50;

        /// <summary>The bot's head and hands in the headset without one.</summary>
        private sealed class HeadsetDriver : Driver
        {
            private const float EyeHeightM = 1.65f, HalfEyesM = 0.032f, NearReachM = 0.12f;

            private readonly DesktopPlaythrough _play;
            private readonly StandIn _devices;
            private readonly HashSet<string> _seen = new HashSet<string>();
            private float _yaw, _pitch; // where the head looks, in the scene, degrees
            private Vector3? _at; // what the right hand points at, in the scene; null: where the head looks
            private Vector2 _body; // where the person stands in the play space
            private bool _walks, _turned;

            public HeadsetDriver(DesktopPlaythrough play, StandIn devices) : base(play) => (_play, _devices) = (play, devices);

            public override bool InHeadset => true;

            public override double? Stride => null;

            private static XrRig? Rig => GameRunner.Current != null ? GameRunner.Current.Rig as XrRig : null;

            private static XrRoom? Room => Rig is { } rig ? rig.Room : FindAnyObjectByType<XrLobby>() is { } lobby ? lobby.Room : null;

            private static XrScreen? Boards => Rig is { } rig ? rig.Screen : FindAnyObjectByType<XrLobby>() is { } lobby ? lobby.Screen : null;

            // The player of unity-mock-hmd.yml: a device draws both eyes in one pass, as the headset's app does.
            private static bool Device => XRSettings.isDeviceActive;

            /// <summary>The head and the hands for this frame. The room may have turned or moved since the last one; what is looked at has not.</summary>
            public override void Tick()
            {
                if (Room is not { } room || room == null)
                {
                    return;
                }
                var space = Quaternion.Inverse(room.transform.rotation);
                var look = _turned ? space * Quaternion.Euler(_pitch, _yaw, 0) : Quaternion.identity; // on the start screen: straight ahead
                if (_walks)
                {
                    var ahead = Vector3.ProjectOnPlane(look * Vector3.forward, Vector3.up).normalized;
                    _body += new Vector2(ahead.x, ahead.z) * (PlayerMotion.WalkSpeed / FramesPerSecond);
                }
                var head = new Vector3(_body.x, EyeHeightM, _body.y);
                _devices.Head = new Pose(head, look);
                _devices.Hold(_at is { } at ? room.transform.InverseTransformPoint(at) : head + look * Vector3.forward * 2);
                room.Follow();
            }

            public override void Look(double yaw, double pitch)
            {
                (_yaw, _pitch, _at, _turned) = (Player.Axes.Heading((float)yaw) * Mathf.Rad2Deg, (float)pitch * Mathf.Rad2Deg, null, true);
            }

            public override void Hold(PlayKey key, bool down)
            {
                if (key == PlayKey.Forward)
                {
                    _walks = down; // the person walks: there is no walking by the stick
                }
            }

            public override async Task Press(PlayKey key)
            {
                if (key >= PlayKey.Digit1)
                {
                    await PressDigit(key - PlayKey.Digit1 + 1);
                    return;
                }
                var open = Flow is { Dialog: not Dialog.None };
                await Press(key switch
                {
                    PlayKey.Interact when open => new XrInput { B = true },
                    PlayKey.Interact => new XrInput { Trigger = 1 },
                    PlayKey.UseTool => new XrInput { Grip = 1 },
                    PlayKey.Inventory => new XrInput { X = true },
                    _ => throw new PlaythroughFailed($"the controllers have no {key}"),
                });
            }

            // Not at once: right after a panel has come or gone the trigger does nothing (XrControls).
            private async Task Press(XrInput buttons)
            {
                await Frames(Mathf.CeilToInt((float)XrControls.QuietSeconds * FramesPerSecond) + 3);
                _devices.Input = buttons;
                await Frames(3);
                _devices.Input = default;
                await Frames(3);
            }

            // An answer has a button on the board; the tools come to the hand one after the other.
            private async Task PressDigit(int number)
            {
                if (Flow is not { } flow)
                {
                    throw new PlaythroughFailed("no run to press a button in");
                }
                if (flow.Dialog == Dialog.Question)
                {
                    var answer = Ui?.PanelOf(Dialog.Question)?.Q<Button>($"answer-{number}") ?? throw new PlaythroughFailed($"the question has no answer {number}");
                    await ClickOn(answer);
                    return;
                }
                var want = flow.Game.ToolSlots.ElementAtOrDefault(number - 1);
                for (var i = 0; i < 10 && flow.Game.Held != want; i++)
                {
                    await Press(new XrInput { A = true });
                }
            }

            protected override async Task Point(Vector2 at, Rect all)
            {
                if (Boards is not { } boards || !boards.Dialogs.Visible)
                {
                    throw new PlaythroughFailed("no board stands before the player");
                }
                var area = XrPicture.AreaOf(XrPart.Dialog);
                _at = boards.Dialogs.At(at - area.position);
                await Press(new XrInput { Trigger = 1 });
                _at = null;
            }

            protected override async Task<bool> LookAtOne(Func<AimMarker, bool> of, Func<bool> found)
            {
                await Frames(2); // the feet may just have been placed: the room follows them in the next frame
                foreach (var body in Bodies(of))
                {
                    Towards(body.bounds.center);
                    _at = body.bounds.center;
                    foreach (var reach in new[] { 0.35f, NearReachM }) // close to a housing the arm is bent: a hand in a wall reaches nothing
                    {
                        _devices.ReachM = reach;
                        await Frames(4);
                        if (found())
                        {
                            await ShotOnceAt();
                            return true;
                        }
                    }
                }
                _devices.ReachM = 0.35f;
                _at = null;
                return false;
            }

            // Every station once, with the hand at its first target.
            private async Task ShotOnceAt()
            {
                if (Flow?.Game.Kase?.Id is { } id && _seen.Add(id))
                {
                    await Shot("at-" + id);
                }
            }

            /// <summary>Both eyes side by side, and the middle of the view as sharp as in the headset.</summary>
            public override async Task Shot(string name)
            {
                if (!CameraPicture.CanDraw)
                {
                    return;
                }
                var looked = (_yaw, _pitch, _turned);
                await Settle();
                if (Boards is { Dialogs: { Visible: true } board }) // who opens a board reads it
                {
                    Towards(board.At(XrPicture.AreaOf(XrPart.Dialog).size / 2));
                }
                else if (name.Contains("task-panel"))
                {
                    (_devices.LeftM, _pitch) = (0, 10);
                }
                await Settle();
                await Draw(name);
                (_yaw, _pitch, _turned) = looked;
                _devices.LeftM = 0.2f;
            }

            // The head turns to a place in the scene.
            private void Towards(Vector3 place)
            {
                var way = place - Room!.Head.transform.position;
                _turned = true;
                _yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                _pitch = Mathf.Atan2(-way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            }

            private static async Task Settle()
            {
                for (var i = 0; i < 90 && (i < 3 || Rig?.Screen is { Settled: false }); i++) // the boards glide
                {
                    await Frames(1);
                }
            }

            private async Task Draw(string name)
            {
                if (Room is not { } room || room == null)
                {
                    Debug.Log($"[Play] picture {name}.png: nobody is there");
                    return;
                }
                if (Device)
                {
                    await BothEyes(name);
                    return;
                }
                var heat = GameRunner.Current != null && GameRunner.Current.Scene != null ? GameRunner.Current.Scene.Heat : null;
                var problem = heat != null && !heat.DrawPanelNow() ? "the renderer cannot draw the thermographic camera's picture" : null;
                await Frames(1); // the panels' picture with it
                await Count(room.Head, name);
                problem ??= Save(room.Head, new[] { -HalfEyesM, HalfEyesM }, EyePixels, EyeFov, $"{name}.png");
                problem ??= Save(room.Head, new[] { 0f }, NearPixels, NearFov, $"{name}-near.png");
                if (problem != null)
                {
                    Debug.Log($"[Play] picture {name}.png: {problem}");
                }
            }

            // What the device drew, side by side in the window. A shader that forgets the second eye leaves its half of the picture without something.
            private async Task BothEyes(string name)
            {
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                foreach (var display in displays)
                {
                    display.SetPreferredMirrorBlitMode(XRMirrorViewBlitMode.SideBySide);
                }
                await Frames(3);
                var drawn = new TaskCompletionSource<Texture2D>();
                _play.StartCoroutine(AtTheEnd(drawn));
                while (!drawn.Task.IsCompleted)
                {
                    await Frames(1);
                }
                var picture = drawn.Task.Result;
                var (pixels, width, height) = (picture.GetPixels32(), picture.width, picture.height);
                var apart = EyesApart.Most(width, height, (x, y) => pixels[y * width + x].g / 255.0);
                var problem = CameraPicture.Save(picture, Path.Combine(_play._folder, $"{name}.png"));
                Debug.Log(problem ?? FormattableString.Invariant(
                    $"[Play] eyes {name}.png {width}x{height} {XRSettings.stereoRenderingMode}: {apart.Difference:0.000} apart at ({apart.X}, {apart.Y}), mean {apart.Mean:0.000}"));
            }

            private static System.Collections.IEnumerator AtTheEnd(TaskCompletionSource<Texture2D> drawn)
            {
                yield return new WaitForEndOfFrame();
                drawn.SetResult(ScreenCapture.CaptureScreenshotAsTexture());
            }

            // What the headset would have to draw for this view: one eye's picture, as both are drawn at once there. Without a window nothing else of the world is drawn.
            private async Task Count(Camera head, string name)
            {
                using var count = new DrawCount();
                await Frames(3);
                var (otherDraws, otherTriangles) = count.Last; // the panels
                var angle = head.fieldOfView;
                var one = CameraPicture.New(EyePixels, EyePixels);
                (head.fieldOfView, head.aspect) = (EyeFov, 1);
                CameraPicture.Draw(head, one);
                head.fieldOfView = angle;
                head.ResetAspect();
                CameraPicture.Free(one);
                await Frames(1);
                var (draws, triangles) = count.Last;
                Debug.Log($"[Play] drawn {name}: {draws - otherDraws} draw calls, {triangles - otherTriangles} triangles, panels {otherDraws} and {otherTriangles}");
            }

            private string? Save(Camera head, IReadOnlyList<float> eyes, int size, float fov, string name)
            {
                var (place, angle) = (head.transform.localPosition, head.fieldOfView);
                var all = new Texture2D(size * eyes.Count, size, TextureFormat.RGB24, false);
                var one = CameraPicture.New(size, size);
                var drawn = true;
                (head.fieldOfView, head.aspect) = (fov, 1);
                for (var i = 0; i < eyes.Count && drawn; i++)
                {
                    head.transform.localPosition = place + head.transform.localRotation * (Vector3.right * eyes[i]);
                    drawn = CameraPicture.Draw(head, one);
                    CameraPicture.Copy(one, all, i * size);
                }
                head.transform.localPosition = place;
                head.fieldOfView = angle;
                head.ResetAspect();
                CameraPicture.Free(one);
                var problem = CameraPicture.Save(all, Path.Combine(_play._folder, name));
                problem = drawn ? problem : "the renderer cannot draw into a picture";
                if (problem == null)
                {
                    Debug.Log($"[Play] picture {name}");
                }
                return problem;
            }
        }
    }
}

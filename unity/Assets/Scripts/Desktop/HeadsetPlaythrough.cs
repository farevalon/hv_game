#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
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

        private static VirtualHeadset? _virtual;

        /// <summary>
        /// What the script set goes through the Input System to the game's own <see cref="XrDevices"/>, which every scene makes anew, as in the headset. Only a mock
        /// headset, which has devices of its own, gets the values directly.
        /// </summary>
        public static void Say()
        {
            if (Devices is { } devices && !XRSettings.isDeviceActive)
            {
                (_virtual ??= new VirtualHeadset()).Say(devices);
            }
        }

        // After the statics were reset and before the first scene asks which game this is.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Create()
        {
            var args = Environment.GetCommandLineArgs();
            Devices = DesktopApp.IsDesktop && ScriptedRun.ValueOf(args, ScriptedRun.PlaythroughOption) != null && args.Contains(Option) ? new StandIn() : null;
            if (Devices is { } devices)
            {
                _virtual = null;
                Application.runInBackground = true; // nobody gives a scripted run the focus
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                XrRoom.StandInDevices = () => XRSettings.isDeviceActive ? devices : (IXrDevices)new XrDevices(() => true);
                Headset.Override = true;
            }
        }
    }

    public sealed partial class DesktopPlaythrough
    {
        /// <summary>The same limit for a run in the headset, which waits before every press of a button, as a person does, and draws more.</summary>
        public static float HeadsetLimitSeconds => XRSettings.isDeviceActive ? 2700f : 1500f; // a mock headset on a processor takes longest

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
            private bool _walks, _turned, _draws, _asleep;
            private Camera? _masked; // the camera whose own layers are in _mask
            private int _mask;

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
                if (Device && !_draws) // a device draws every frame, and on a processor that takes long: only the pictures need the world
                {
                    if (_masked != room.Head)
                    {
                        (_masked, _mask) = (room.Head, room.Head.cullingMask);
                    }
                    room.Head.cullingMask = 0;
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
                if (_asleep)
                {
                    (_devices.Left, _devices.Right) = (null, null);
                }
                HeadsetRun.Say();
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
                await Frames(4); // the Input System gives it to the game in the next frame
                _devices.Input = default;
                await Frames(4);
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
                    await Cost(id, new[] { Room!.Head.transform.position });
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
                if (name == "01-start" && !Device) // the board asks for controllers that sleep
                {
                    _asleep = true;
                    await Frames(12); // the panels are drawn in one of four frames
                    await Draw("01-start-no-hands");
                    _asleep = false;
                    await Frames(4);
                }
                (_yaw, _pitch, _turned) = looked;
                _devices.LeftM = 0.2f;
                if (name == "02-walk" && CameraPicture.CanDraw && FindAnyObjectByType<GroundShadow>() is { } shadow && shadow != null)
                {
                    Debug.Log(FormattableString.Invariant($"[Play] shadows: {100 * shadow.Covered():0.0} % of the ground, {shadow.Drawn} draw calls, once"));
                }
                if (name == "02-walk" && !Device)
                {
                    Sleeves("sleeves-work.png", new WorkerLook(WorkerSuit.Work, false, false, WorkerGloves.Bare, false, null),
                        new WorkerLook(WorkerSuit.Work, false, false, WorkerGloves.Insulating, false, null));
                    Sleeves("sleeves-suit.png", new WorkerLook(WorkerSuit.Arc, false, false, WorkerGloves.Insulating, false, null),
                        new WorkerLook(WorkerSuit.Fleece, false, false, WorkerGloves.Leather, false, null));
                }
                if (name.Contains("report") || name.Contains("emergency")) // most signs, covers and earth leads are there; or the emergency's effects
                {
                    await Cost(name.Contains("report") ? "grid-end" : "grid-emergency", Grid());
                }
            }

            // Both hands from above, where one sees into an open cuff: two ways to be dressed side by side.
            private void Sleeves(string name, params WorkerLook[] looks)
            {
                if (Rig is not { Screen: { } screen } rig)
                {
                    return;
                }
                var (left, right, _) = rig.Hands;
                var head = rig.Room.Head;
                var (place, turn, board) = (head.transform.position, head.transform.rotation, screen.Hand.Visible);
                var between = (rig.Room.Left.Grip.position + rig.Room.Right.Grip.position) / 2;
                var ahead = Vector3.ProjectOnPlane(turn * Vector3.forward, Vector3.up).normalized;
                head.transform.position = between + Vector3.up * 0.3f - ahead * 0.28f;
                head.transform.LookAt(between - ahead * 0.06f);
                screen.Hand.Show(false); // it would cover the left hand
                var all = new Texture2D(EyePixels * looks.Length, EyePixels, TextureFormat.RGB24, false);
                var one = CameraPicture.New(EyePixels, EyePixels);
                for (var i = 0; i < looks.Length; i++)
                {
                    left.Dress(looks[i]);
                    right.Dress(looks[i]);
                    Sized(head, () => CameraPicture.Draw(head, one));
                    CameraPicture.Copy(one, all, i * EyePixels);
                }
                CameraPicture.Free(one);
                var worn = WorkerLook.Of(GameRunner.Current.Game!.Equipped.Contains, null, false);
                left.Dress(worn);
                right.Dress(worn);
                screen.Hand.Show(board);
                head.transform.SetPositionAndRotation(place, turn);
                Debug.Log(CameraPicture.Save(all, Path.Combine(_play._folder, name)) ?? $"[Play] picture {name}");
            }

            // The head turns to a place in the scene.
            private void Towards(Vector3 place)
            {
                var way = place - Room!.Head.transform.position;
                _turned = true;
                _yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                _pitch = Mathf.Atan2(-way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            }

            private async Task Settle()
            {
                while (Rig is { } rig ? !rig.Opened : FindAnyObjectByType<XrLobby>() is { } lobby && lobby != null && !lobby.Opened)
                {
                    await Frames(1); // it opens after some seconds in any case (XrOpening)
                }
                for (var i = 0; i < 150 && (i < 3 || Rig?.Screen is { Settled: false }); i++) // the boards go back to their places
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
                    await BothEyes(name, room.Head);
                    return;
                }
                var heat = GameRunner.Current != null && GameRunner.Current.Scene != null ? GameRunner.Current.Scene.Heat : null;
                var problem = heat != null && !heat.DrawPanelNow() ? "the renderer cannot draw the thermographic camera's picture" : null;
                await Frames(1); // the panels' picture with it
                Covered(name, room.Head.transform);
                await Count(room.Head, name);
                problem ??= Save(room.Head, new[] { -HalfEyesM, HalfEyesM }, EyePixels, EyeFov, $"{name}.png");
                problem ??= Save(room.Head, new[] { 0f }, NearPixels, Wide(room.Head.transform), $"{name}-near.png");
                if (problem != null)
                {
                    Debug.Log($"[Play] picture {name}.png: {problem}");
                }
            }

            // The sharp picture's angle: wider for a dialog that would not fit into it.
            private static float Wide(Transform head)
            {
                var half = NearFov / 2f;
                if (Boards is { Dialogs: { Visible: true } board })
                {
                    var size = XrPicture.AreaOf(XrPart.Dialog).size;
                    foreach (var corner in new[] { Vector2.zero, new Vector2(size.x, 0), new Vector2(0, size.y), size })
                    {
                        var at = head.InverseTransformPoint(board.At(corner));
                        half = Mathf.Max(half, Mathf.Atan2(Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.y)), at.z) * Mathf.Rad2Deg + 1);
                    }
                }
                return Mathf.Min(2 * half, EyeFov);
            }

            // What the device drew for each eye, side by side. A shader that forgets the second eye leaves its half of the picture without something.
            private async Task BothEyes(string name, Camera head)
            {
                (_draws, head.cullingMask) = (true, _mask);
                HeatView.Leave(head); // the mask may be older than that
                await Frames(3);
                var drawn = new TaskCompletionSource<Texture2D?>();
                _play.StartCoroutine(AtTheEnd(drawn));
                while (!drawn.Task.IsCompleted)
                {
                    await Frames(1);
                }
                _draws = false;
                if (!(drawn.Task.Result is { } picture))
                {
                    Debug.Log($"[Play] picture {name}.png: the device has no picture with a layer for each eye");
                    return;
                }
                var (pixels, width, height) = (picture.GetPixels32(), picture.width, picture.height);
                var apart = EyesApart.Most(width, height, (x, y) => pixels[y * width + x].g / 255.0);
                var problem = CameraPicture.Save(picture, Path.Combine(_play._folder, $"{name}.png"));
                Debug.Log(problem ?? FormattableString.Invariant(
                    $"[Play] eyes {name}.png {width}x{height} {XRSettings.stereoRenderingMode}: {apart.Difference:0.000} apart at ({apart.X}, {apart.Y}), mean {apart.Mean:0.000}"));
            }

            private static System.Collections.IEnumerator AtTheEnd(TaskCompletionSource<Texture2D?> drawn)
            {
                yield return new WaitForEndOfFrame();
                drawn.SetResult(Layers());
            }

            // The device's picture has one layer for each eye; the window shows only one of them.
            private static Texture2D? Layers()
            {
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                var eyes = displays.Count > 0 && displays[0].GetRenderPassCount() > 0 ? displays[0].GetRenderTextureForRenderPass(0) : null;
                if (eyes == null || eyes.dimension != TextureDimension.Tex2DArray || eyes.volumeDepth < 2)
                {
                    return null;
                }
                var all = new Texture2D(EyePixels * 2, EyePixels, TextureFormat.RGB24, false);
                var layer = eyes.descriptor;
                (layer.dimension, layer.volumeDepth, layer.vrUsage, layer.msaaSamples, layer.depthBufferBits) = (TextureDimension.Tex2D, 1, VRTextureUsage.None, 1, 0);
                var flat = RenderTexture.GetTemporary(layer);
                var one = CameraPicture.New(EyePixels, EyePixels);
                for (var eye = 0; eye < 2; eye++)
                {
                    Graphics.CopyTexture(eyes, eye, 0, flat, 0, 0);
                    Graphics.Blit(flat, one, new Vector2(1, -1), new Vector2(0, 1)); // it stands on its head there
                    CameraPicture.Copy(one, all, eye * EyePixels);
                }
                RenderTexture.ReleaseTemporary(flat);
                CameraPicture.Free(one);
                return all;
            }

            // What the headset would have to draw for this view: one eye's picture, as both are drawn at once there. Without a window nothing else of the world is drawn.
            private async Task Count(Camera head, string name)
            {
                using var count = new DrawCount();
                var panels = await Panels(count);
                var seen = Sized(head, () => HeadsetCost.Seen(head));
                var drawn = await Drawn(count, head, head.transform.position, head.transform.rotation);
                Debug.Log($"[Play] drawn {name}: {drawn.Draws} draw calls, {drawn.Triangles} triangles; counted {seen.Draws} and {seen.Triangles}; panels {panels.Draws} and {panels.Triangles}");
            }

            // The panels' picture and what else belongs to no eye: the most of some frames, as it is not drawn in each.
            private async Task<(long Draws, long Triangles)> Panels(DrawCount count)
            {
                await Frames(2);
                var most = (Draws: 0L, Triangles: 0L);
                for (var i = 0; i < 5; i++)
                {
                    await Frames(1);
                    most = (Math.Max(most.Draws, count.Last.Draws), Math.Max(most.Triangles, count.Last.Triangles));
                }
                return most;
            }

            private static T Sized<T>(Camera head, Func<T> with)
            {
                var angle = head.fieldOfView;
                (head.fieldOfView, head.aspect) = (EyeFov, 1);
                try
                {
                    return with();
                }
                finally
                {
                    head.fieldOfView = angle;
                    head.ResetAspect();
                }
            }

            // All directions at this place, or at a grid of places inside the fence: the worst of each, counted and drawn.
            private async Task Cost(string name, IReadOnlyList<Vector3> places)
            {
                if (!CameraPicture.CanDraw || Device || Room is not { } room)
                {
                    return;
                }
                using var count = new DrawCount();
                var panels = await Panels(count);
                var head = room.Head;
                var (place, turn) = (head.transform.position, head.transform.rotation);
                var (most, seen) = ((Draws: 0, Triangles: 0L), (At: place, Turn: turn));
                var triangles = 0L;
                foreach (var at in places)
                {
                    for (var i = 0; i < HeadsetCost.Directions; i++)
                    {
                        var way = Quaternion.Euler(0, 360f * i / HeadsetCost.Directions, 0);
                        head.transform.SetPositionAndRotation(at, way);
                        var one = Sized(head, () => HeadsetCost.Seen(head));
                        triangles = Math.Max(triangles, one.Triangles);
                        if (one.Draws > most.Draws)
                        {
                            (most, seen) = (one, (at, way));
                        }
                    }
                }
                var drawn = await Drawn(count, head, seen.At, seen.Turn);
                head.transform.SetPositionAndRotation(place, turn);
                Debug.Log(FormattableString.Invariant(
                    $"[Play] cost {name}: {drawn.Draws} draw calls, {drawn.Triangles} triangles; counted {most.Draws} and {triangles}; panels {panels.Draws} and {panels.Triangles}; the worst of {places.Count * HeadsetCost.Directions} views, at ({seen.At.x:0.0}, {seen.At.z:0.0}) turned {seen.Turn.eulerAngles.y:0}, {SceneQuality.Current.Name}"));
            }

            // The renderer's number for one eye's picture: some frames with it less as many without it. The panels' picture and the thermographic camera's are drawn once in
            // PlayFrames (XrPictureTurns), so each of both groups has them once; with one frame each, either was counted with the view or taken off it (T-550).
            private async Task<(long Draws, long Triangles)> Drawn(DrawCount count, Camera head, Vector3 at, Quaternion turn)
            {
                var (draws, triangles) = (0L, 0L);
                var one = CameraPicture.New(EyePixels, EyePixels);
                for (var i = 0; i < 2 * XrBoards.PlayFrames; i++)
                {
                    var with = i < XrBoards.PlayFrames;
                    if (with)
                    {
                        head.transform.SetPositionAndRotation(at, turn);
                        Sized(head, () => CameraPicture.Draw(head, one));
                    }
                    await Frames(1);
                    (draws, triangles) = (draws + (with ? 1 : -1) * count.Last.Draws, triangles + (with ? 1 : -1) * count.Last.Triangles);
                }
                CameraPicture.Free(one);
                return (draws / XrBoards.PlayFrames, triangles / XrBoards.PlayFrames);
            }

            // Every 4 m inside the fence, at the height of the eyes.
            private static List<Vector3> Grid()
            {
                var places = new List<Vector3>();
                for (var x = -8; x <= 8; x += 4)
                {
                    for (var z = -8; z <= 8; z += 4)
                    {
                        places.Add(new Vector3(x, EyeHeightM, z));
                    }
                }
                return places;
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
                var pixels = all.GetPixels32();
                (byte R, byte G, byte B) Colour(int x, int y)
                {
                    var c = pixels[y * size * eyes.Count + x];
                    return (c.r, c.g, c.b);
                }
                var (look, unready) = (PictureLook.Of(all.width, all.height, eyes.Count, Colour), PictureLook.Unready(all.width, all.height, Colour));
                var problem = CameraPicture.Save(all, Path.Combine(_play._folder, name));
                problem = drawn ? problem : "the renderer cannot draw into a picture";
                if (problem == null)
                {
                    Debug.Log($"[Play] picture {name}");
                    Debug.Log(FormattableString.Invariant($"[Play] look {name}: {eyes.Count} eyes, {look.Colours} colours, most common {look.Most:0.0} %, the eyes differ in {look.Differ:0.0} %, {unready:0.0} % not ready"));
                }
                return problem;
            }

            // The boards at the hands must leave the message and the prompt free, and these the target: seen from both eyes.
            private void Covered(string name, Transform head)
            {
                if (Boards is not { View: { Visible: true } view } boards || Ui is not { } ui)
                {
                    return;
                }
                static bool Shown(VisualElement? part) => part != null && part.style.display != DisplayStyle.None && part.resolvedStyle.opacity > 0.5f;
                var texts = new (string, VisualElement?)[] { ("message", Shown(ui.Message) ? ui.Message!.Box : null), ("prompt", Shown(ui.Prompt) ? ui.Prompt : null) }.Where(t => t.Item2 != null).ToList();
                var hand = new VisualElement?[] { ui.Hud, ui.Tasks, boards.Belt }.Where(Shown).ToList();
                var covers = new List<string>();
                foreach (var side in new[] { -HalfEyesM, HalfEyesM })
                {
                    var eye = head.position + head.right * side;
                    foreach (var (what, part) in texts)
                    {
                        var (box, origin) = (part!.worldBound, XrPicture.AreaOf(XrPart.View).position);
                        for (var i = 0; i < 9; i++)
                        {
                            var at = view.At(new Vector2(Mathf.Lerp(box.xMin, box.xMax, 0.05f + 0.45f * (i % 3)), Mathf.Lerp(box.yMin, box.yMax, 0.05f + 0.45f * (i / 3))) - origin);
                            var (ray, far) = (new Ray(eye, at - eye), Vector3.Distance(at, eye));
                            if (boards.Hand.On(ray) is { } hit && hit.Distance < far && hand.Any(h => h!.worldBound.Contains(hit.InPicture)))
                            {
                                covers.Add($"{what} by the left hand's board");
                            }
                            if (boards.Finder.On(ray) is { } finder && finder.Distance < far)
                            {
                                covers.Add($"{what} by the camera's picture");
                            }
                        }
                    }
                    if (_at is { } target && view.On(new Ray(eye, target - eye)) is { } before && before.Distance < Vector3.Distance(target, eye))
                    {
                        covers.AddRange(texts.Where(t => t.Item2!.worldBound.Contains(before.InPicture)).Select(t => $"target by the {t.Item1}"));
                    }
                }
                Debug.Log(covers.Count > 0 ? $"[Play] covered: {string.Join(", ", covers.Distinct())} in {name}" : $"[Play] free: {string.Join(" and ", texts.Select(t => t.Item1))} in {name}");
            }
        }
    }
}

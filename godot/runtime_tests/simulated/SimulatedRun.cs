#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.RuntimeTests;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;

namespace HvGame.Simulated
{
    /// <summary>The run cannot go on.</summary>
    public sealed class SimulationFailed(string message) : Exception(message);

    /// <summary>
    /// The Quest app in a simulated headset (T-425, docs/godot-v3-vr.md): the root of a scene that only the CI job
    /// godot-quest-simulated writes and starts (<c>scripts/godot_quest.py prepare --simulated</c>), around the unchanged main scene. OpenXR runs on
    /// Monado, whose remote driver takes the head and the hands from here over TCP, so every pose, trigger and stick reaches
    /// the game through OpenXR and Godot's action map, as from a headset. The hands press Start, teleport to the first station,
    /// answer its question and do the step after it. Prints <c>[Sim]</c> lines, saves what the left eye sees into
    /// <c>--views=&lt;folder&gt;</c> and quits: 0, or 1 with <c>[Sim] FAILED</c>. <c>scripts/godot_quest.py check-simulated</c> checks log and pictures.
    /// With <c>--tour=</c> it takes the pictures of the stations instead (<c>SimulatedRun.Tour.cs</c>).
    /// This folder is compiled in the Debug configuration only: no exported game holds it.
    /// </summary>
    public partial class SimulatedRun : Node3D
    {
        /// <summary>The port of Monado's remote driver.</summary>
        private const int Port = 4242;

        /// <summary>The whole run at most, seconds of real time.</summary>
        private const double LimitSeconds = 540;

        /// <summary>The picture relative to the null compositor's 320 x 240 pixels per eye.</summary>
        private const double PictureScale = 4.5;

        /// <summary>The longest single teleport, metres.</summary>
        private const double HopM = 4.5;

        // The hands from the head, in the direction it faces: right, up, back.
        private static readonly Vector3 RightAt = new(0.2f, -0.32f, -0.4f), LeftAt = new(-0.24f, -0.42f, -0.38f), Rest = new(0, -0.4f, -1);

        // The right hand drawn back to the body, where an arm stretched out would be in the cabinet.
        private static readonly Vector3 RightNear = new(0.2f, -0.32f, -0.12f);

        private readonly RemoteState _state = new();
        private readonly StreamPeerTcp _monado = new();
        private string _folder = "";
        private Main _main = null!;
        private Transform3D _room = Transform3D.Identity; // from Monado's room to the game's play space
        private Vector3? _look, _point; // what the head and the right hand point at; null: ahead
        private Vector3? _throw; // the left hand's direction
        private Vector3? _both; // the direction of both hands, seen from the body
        private bool _found, _done;
        private int _shots;

        private XrRig Rig => _main.World?.Headset ?? throw new SimulationFailed("the game has no headset rig");

        private UiFlow Flow => _main.Ui.Flow ?? throw new SimulationFailed("the UI has no run");

        private GameActions Actions => _main.World!.Actions;

        public override void _Ready()
        {
            _folder = Argument("views") ?? "";
            GetTree().CreateTimer(LimitSeconds, processAlways: true, processInPhysics: false, ignoreTimeScale: true).Timeout +=
                () => Finish($"not done within {LimitSeconds:0} s");
            _main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
            if (Argument("tour") != null)
            {
                _main.Settings = new UserSettings(new XrSettings(new MemorySettingsStore())) { ReduceFlash = true };
            }
            AddChild(_main);
            _ = Run();
        }

        private static string? Argument(string name) =>
            OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..];

        private async Task Run()
        {
            try
            {
                if (_folder.Length == 0)
                {
                    throw new SimulationFailed("no --views=<folder>");
                }
                System.IO.Directory.CreateDirectory(_folder);
                await (Argument("tour") is { } tour ? Tour(tour == "weather") : Play());
                Finish(null);
            }
            catch (Exception error) // the run's boundary: any failure is a FAILED line and exit code 1
            {
                Finish(error is SimulationFailed ? error.Message : error.ToString());
            }
        }

        private void Finish(string? problem)
        {
            if (_done)
            {
                return;
            }
            _done = true;
            if (problem == null)
            {
                GD.Print("[Sim] passed");
            }
            else
            {
                GD.PrintErr($"[Sim] FAILED: {problem}");
                TrySave("zz-failed");
            }
            _ = Shutdown.Quit(_main, problem == null ? 0 : 1);
        }

        private async Task Play()
        {
            await WearHeadset();
            var game = Flow.Game;

            Require(Flow.Dialog == Dialog.Start, $"the start screen is not open ({Flow.Dialog})");
            Require(await Until(() => Rig.Screen!.Dialogs.Visible), "the start board does not show");
            await NoHands();
            await Point(ButtonOf(Dialog.Start, b => b.Text.Contains("Start")), "Start");
            await Shot("start-board", bothEyes: true);
            await Pull();
            Require(await Until(() => Flow.Dialog == Dialog.None && Actions.Running), "the trigger on Start did not start the game");
            Say("Start pressed with the right hand's ray");
            (_look, _point) = (null, null);
            await Frames(10);
            await Shot("play-space");

            var station = game.Station!;
            var slot = _main.World!.Run.RouteStations[game.CaseIndex]!.Slot;
            var middle = new Vector3((float)slot.X, 1.2f, (float)slot.Z);
            await Teleport(new Vector2((float)station.Approach.X, (float)station.Approach.Z), middle, "teleport");
            Require(game.AtStation(Actions.X, Actions.Z), "the teleport did not lead to the station");
            _look = middle;
            await Frames(15);
            await Shot("station", bothEyes: true);

            if (game.Step is ChooseStep choose)
            {
                await Answer(choose);
            }
            var step = game.Step as InteractStep ?? throw new SimulationFailed($"{game.Kase!.Id} has no step for the hand here");
            await Act(step);
            await LeftHand();
            await Menu();
        }

        /// <summary>The proof that OpenXR runs, then Monado's hands, and where its room lies in the game's play space.</summary>
        private async Task WearHeadset()
        {
            Require(_main.World != null, "no world (the pool did not load)");
            Require(_main.World!.Headset != null && GetViewport().UseXR, "OpenXR did not start: the game fell back to the desktop rig");
            var xr = (OpenXRInterface)XRServer.FindInterface("OpenXR");
            var system = xr.GetSystemInfo();
            Say($"rig {_main.World.Player.GetType().Name}, OpenXR runtime {system["XRRuntimeName"]} {system["XRRuntimeVersion"]}, " +
                $"{RenderingServer.GetVideoAdapterName()}, {xr.GetViewCount()} views");
            xr.RenderTargetSizeMultiplier = PictureScale; // the null compositor recommends a tiny one
            Require(await Until(() => Connected()), $"no connection to Monado's remote driver on port {Port}");
            Require(await Until(() => Hand("right_hand") && Hand("left_hand")), "the simulated controllers are not tracked");
            Say($"controllers {ProfileOf("left_hand")} and {ProfileOf("right_hand")}");
            Rig.Recentre();
            await Frames(HeadTrack.SettleFrames + 12); // the head stands still now
            _room = Rig.Camera.Transform * ToGodot(_state.Head).AffineInverse();
            _found = true;
            Say(Text($"head at {Rig.Camera.GlobalPosition}, {_main.GetViewport().GetVisibleRect().Size} window, picture {xr.GetRenderTargetSize()}"));
            await Frames(5);
        }

        /// <summary>Both controllers sleep: the start board asks for them, and is silent again once they are there.</summary>
        private async Task NoHands()
        {
            bool Asks() => _main.Ui.PanelOf(Dialog.Start).FindChildren("*", "", true, false).OfType<Label>().Any(l => l.Text == HeadsetText.NoHands && l.IsVisibleInTree());
            Require(!Asks(), "the start board asks for controllers that are there");
            _look = Rig.Screen!.Dialogs.GlobalPosition;
            (_state.Left.Active, _state.Right.Active) = (false, false);
            Require(await Until(Asks), "the start board does not ask for the sleeping controllers");
            await Frames(6);
            await Shot("no-hands");
            (_state.Left.Active, _state.Right.Active) = (true, true);
            Require(await Until(() => !Asks()), "the start board still asks for the controllers");
        }

        private bool Connected()
        {
            if (_monado.GetStatus() is StreamPeerSocket.Status.None or StreamPeerSocket.Status.Error)
            {
                _monado.DisconnectFromHost();
                _monado.ConnectToHost("127.0.0.1", Port);
            }
            _monado.Poll();
            return _monado.GetStatus() == StreamPeerSocket.Status.Connected;
        }

        private static XRPositionalTracker? Tracker(string name) => XRServer.GetTracker(name) as XRPositionalTracker;

        private static bool Hand(string name) => Tracker(name)?.GetPose("aim")?.HasTrackingData ?? false;

        private static string ProfileOf(string name) => Tracker(name)?.Profile ?? "none";

        /// <summary>Holds the head and the hands towards their goals on every frame: teleports move the play space under them.</summary>
        public override void _Process(double delta)
        {
            if (_done || _monado.GetStatus() != StreamPeerSocket.Status.Connected)
            {
                return;
            }
            if (_found && _main.World?.Headset is { } rig)
            {
                var back = (rig.Origin.GlobalTransform * _room).AffineInverse(); // from the world to Monado's room
                var eyes = back.AffineInverse() * ToGodot(_state.Head).Origin;
                var ahead = _look is { } goal ? goal - eyes : -rig.Camera.GlobalBasis.Z with { Y = 0 };
                var body = Basis.LookingAt(ahead with { Y = 0 }, Vector3.Up);
                _state.Head = Pose(back * new Transform3D(Basis.LookingAt(ahead, Vector3.Up), eyes));
                Transform3D Held(Vector3 at, Vector3? way) =>
                    back * new Transform3D(Basis.LookingAt(way ?? body * Rest, Vector3.Up), eyes + body * at);
                _state.Right.Pose = Pose(Held(_rightAt, body * _both ?? _point - (eyes + body * _rightAt)));
                _state.Left.Pose = Pose(Held(_leftAt, body * _both ?? _throw));
            }
            _monado.PutData(_state.ToBytes());
        }

        private Vector3 _leftAt = LeftAt, _rightAt = RightAt;

        private static Transform3D ToGodot(RemotePose p) =>
            new(new Basis(new Quaternion(p.Turn.X, p.Turn.Y, p.Turn.Z, p.Turn.W)), new Vector3(p.At.X, p.At.Y, p.At.Z));

        private static RemotePose Pose(Transform3D t)
        {
            var q = t.Basis.GetRotationQuaternion();
            return new(new System.Numerics.Vector3(t.Origin.X, t.Origin.Y, t.Origin.Z), new System.Numerics.Quaternion(q.X, q.Y, q.Z, q.W));
        }

        /// <summary>The ray of the right hand on the middle of <paramref name="button"/>, the head to the board.</summary>
        private async Task Point(Button button, string what)
        {
            var board = Rig.Screen!.Dialogs;
            var unit = button.GetGlobalRect().GetCenter();
            _look = board.GlobalPosition;
            _point = board.At(unit);
            Require(await Until(() =>
            {
                _point = board.At(unit);
                return board.On(Rig.Pointer.GlobalTransform) is { } hit && button.GetGlobalRect().HasPoint(hit.Unit);
            }), $"the right hand's ray does not reach {what}");
            await Frames(4); // the panel draws the button as pointed at
        }

        private Button ButtonOf(Dialog dialog, Func<Button, bool> find) =>
            _main.Ui.PanelOf(dialog).FindChildren("*", "", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && find(b))
            ?? throw new SimulationFailed($"no such button on the {dialog} panel");

        /// <summary>
        /// The right trigger down and up again, each time until the game's own controller shows it. A pull that a player means does not come right
        /// after a dialog has opened or closed (T-546).
        /// </summary>
        private async Task Pull()
        {
            var (from, wait) = (Engine.GetPhysicsFrames(), (ulong)Math.Ceiling(XrControls.QuietSeconds * Engine.PhysicsTicksPerSecond) + 1);
            await Until(() => Engine.GetPhysicsFrames() - from > wait);
            var hand = (XRController3D)Rig.Pointer;
            _state.Right.Trigger = 1;
            Require(await Until(() => hand.GetFloat("trigger") > 0.9), "the trigger does not reach the game");
            await Frames(3);
            _state.Right.Trigger = 0;
            Require(await Until(() => hand.GetFloat("trigger") < 0.1), "the trigger does not come up again");
            await Frames(3);
        }

        private async Task Answer(ChooseStep choose)
        {
            var before = Flow.Game.StepIndex;
            _point = new Vector3((float)Actions.X, 0, (float)Actions.Z) + Ahead() * 0.9f; // the floor: the trigger means the station's question
            await Frames(6);
            await Pull();
            Require(await Until(() => Flow.Dialog == Dialog.Question && Rig.Screen!.Dialogs.Visible), "the trigger did not open the question");
            await Frames(4);
            var row = 0;
            await Point(ButtonOf(Dialog.Question, b => b is AnswerRow && row++ == choose.Answer), "the answer");
            await Shot("question");
            await Pull();
            Require(await Until(() => Flow.Question?.Answered == true), "the trigger on the answer did not answer");
            await Frames(4);
            await Point(ButtonOf(Dialog.Question, b => b.Text == "Continue"), "Continue");
            await Pull();
            Require(await Until(() => Flow.Dialog == Dialog.None && Flow.Game.StepIndex > before), "Continue did not close the question");
            Say($"step done: {Flow.Game.Kase!.Id} {choose.Id}, answered on the board");
            _point = null;
        }

        private async Task Act(InteractStep step)
        {
            var game = Flow.Game;
            var before = game.StepIndex;
            var spots = new[] { new Vector2((float)Actions.X, (float)Actions.Z) }
                .Concat(Spots.Candidates(game, step.Target, step.MinM, step.MaxM).Where(p => Actions.CanTeleport(p.X, p.Z)).Select(p => new Vector2((float)p.X, (float)p.Z)).Take(6));
            var goal = _main.World!.FindChildren("*", "", true, false).OfType<AimArea>().Where(a => a.Hit?.Station == game.CaseIndex && a.Hit?.Target == step.Target)
                .Select(a => a.GetChildren().OfType<CollisionShape3D>().First().GlobalPosition).Cast<Vector3?>().FirstOrDefault()
                ?? throw new SimulationFailed($"nothing to aim at for {step.Target}");
            var aimed = false;
            foreach (var spot in spots)
            {
                await Teleport(spot, goal, null);
                (_look, _point) = (goal, goal);
                if (aimed = await Until(() => Rig.AimedHit is { } hit && game.ActionFor(hit, Actions.X, Actions.Z).Kind == "step", 40))
                {
                    break;
                }
            }
            Require(aimed, $"the right hand's ray does not find {step.Target}");
            await Frames(6);
            await Shot("step-aimed");
            await Pull();
            Require(await Until(() => game.StepIndex > before), $"the trigger on {step.Target} did not do the step");
            Say($"step done: {game.Kase!.Id} {step.Id}, the right hand on {step.Target}");
            await Frames(10);
            await Shot("step-done");
            _point = null;
        }

        /// <summary>The board above the left hand, looked at from near.</summary>
        private async Task LeftHand()
        {
            _leftAt = new Vector3(-0.1f, -0.36f, -0.42f);
            var hand = Rig.Screen!.Hand;
            for (var i = 0; i < 20; i++)
            {
                _look = hand.GlobalPosition;
                await Frames(1);
            }
            Require(hand.Visible, "the board above the left hand does not show");
            await Shot("left-hand");
            (_leftAt, _look) = (LeftAt, null);
            await Frames(5);
        }

        private async Task Menu()
        {
            _state.Left.System = true;
            var open = await Until(() => Flow.Dialog == Dialog.Pause);
            _state.Left.System = false;
            Require(open, "the menu button did not open the pause screen");
            Require(await Until(() => Rig.Screen!.Dialogs.Visible), "the pause board does not show");
            _look = Rig.Screen!.Dialogs.GlobalPosition;
            await Frames(15);
            await Shot("pause-board");
            Say("pause opened with the menu button");
        }

        /// <summary>Throws the left hand's arc in as many hops as needed; <paramref name="picture"/>: of the first throw.</summary>
        private async Task Teleport(Vector2 to, Vector3 look, string? picture)
        {
            var hops = 0;
            for (var tries = 0; tries < 12; tries++)
            {
                var from = new Vector2((float)Actions.X, (float)Actions.Z);
                var left = to - from;
                if (left.Length() < 0.2f)
                {
                    if (hops > 0)
                    {
                        Say(Text($"teleported in {hops} throws to ({from.X:0.00}, {from.Y:0.00})"));
                    }
                    return;
                }
                var spot = from + left.Normalized() * Mathf.Min(left.Length(), (float)(tries % 2 == 0 ? HopM : HopM / 2));
                _look = left.Length() > 1.5f ? new Vector3(spot.X, 0.4f, spot.Y) : look;
                _state.Left.Stick = new System.Numerics.Vector2(0, 1);
                var there = await Until(() =>
                {
                    Aim(spot);
                    return Rig.Spot is { } s && new Vector2((float)s.X, (float)s.Z).DistanceTo(spot) < 0.12f;
                }, 60);
                if (there && picture != null)
                {
                    await Frames(4);
                    await Shot(picture);
                    picture = null;
                }
                if (!there)
                {
                    Say(Text($"no spot at ({spot.X:0.00}, {spot.Y:0.00})"));
                }
                _state.Left.Stick = System.Numerics.Vector2.Zero; // letting go is the teleport
                Require(await Until(() => ((XRController3D)Rig.Thrower).GetVector2("primary").Y < 0.1), "the stick does not come back");
                await Frames(6);
                if (there)
                {
                    Require(new Vector2((float)Actions.X, (float)Actions.Z).DistanceTo(spot) < 0.3f, Text($"the teleport did not go to ({spot.X:0.00}, {spot.Y:0.00})"));
                    hops++;
                    await Frames(10); // the short fade
                }
                _throw = null;
            }
            throw new SimulationFailed(Text($"no way to ({to.X:0.00}, {to.Y:0.00})"));
        }

        private void Aim(Vector2 spot)
        {
            var hand = Rig.Thrower.GlobalPosition;
            var way = new Vector3(spot.X - hand.X, 0, spot.Y - hand.Z);
            if (HvGame.Simulated.Throw.Slope(way.Length(), hand.Y, TeleportArc.Speed, TeleportArc.Gravity) is { } slope)
            {
                _throw = way.Normalized() + Vector3.Up * (float)slope;
            }
        }

        private Vector3 Ahead() => (-Rig.Camera.GlobalBasis.Z with { Y = 0 }).Normalized();

        /// <summary>
        /// What the left eye sees, read back from the picture that went to OpenXR, and how much the right eye's differs. The
        /// texture is sRGB, so the copy comes back linear, and it is not upside down as Godot's own are.
        /// </summary>
        private async Task Shot(string name, bool bothEyes = false)
        {
            await Settle();
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            name = $"{++_shots:00}-{name}";
            Save(name, bothEyes);
            Covered(name);
        }

        /// <summary>So long nothing may move before a picture, seconds: a place that the new gaze does not see is left after <see cref="FreePlace.LostAfter"/>, and looked for again after <see cref="FreePlace.Again"/>, and any other after <see cref="FreePlace.StaysS"/>.</summary>
        private const double StillSeconds = 1.5 * (FreePlace.LostAfter + FreePlace.Again) + FreePlace.StaysS;

        /// <summary>Waits until the message and the prompt have come to their free place and stay there (T-541).</summary>
        private async Task Settle()
        {
            await Frames(2); // a new text has its size, and the boards have seen it
            var (since, at) = (Time.GetTicksMsec(), Vector3.Inf);
            Require(await Until(() =>
            {
                var now = Rig.Screen!.View.GlobalPosition;
                if (!Rig.Screen!.Settled || now.DistanceTo(at) > 0.002f)
                {
                    (since, at) = (Time.GetTicksMsec(), now);
                }
                return Time.GetTicksMsec() - since > 1000 * StillSeconds;
            }, 600), "the message and the prompt do not come to rest");
        }

        /// <summary>
        /// Says whether the message and the prompt of the picture <paramref name="name"/> are free of the other boards and in view (T-530), and
        /// while the arc is thrown, whether the status is in view (T-519). The check of the log fails if not.
        /// </summary>
        private void Covered(string name)
        {
            var screen = Rig.Screen!;
            var head = Rig.Camera.GlobalTransform;
            if (screen.Throwing)
            {
                Seen("status", screen.Hand, screen.Status);
            }
            var shown = BoardCovers.Shown(screen);
            if (shown.Count == 0)
            {
                Say($"neither message nor prompt in {name}");
                return;
            }
            var covers = BoardCovers.Of(screen, head, Rig.AimedScreen ? Rig.AimedAt : null);
            Say(covers.Count == 0 ? $"free: {string.Join(" and ", shown.Select(b => b.Name))} in {name}" : $"covered: {string.Join(", ", covers)} in {name}");
            foreach (var (what, box) in shown)
            {
                Seen(what, screen.View, box);
            }

            void Seen(string what, XrBoard board, Control box)
            {
                var (beside, above) = BoardCovers.Farthest(board, box, head);
                var seen = beside <= BoardCovers.MostBeside && above <= BoardCovers.MostAbove;
                Say(Text($"{(seen ? "in view" : "out of view")}: {what} in {name}, its edges up to {beside:0} degrees beside and {above:0} above or below the gaze"));
            }
        }

        private void TrySave(string name)
        {
            try
            {
                Save(name, false);
            }
            catch (Exception error) // the run has failed already: its last picture is only a help
            {
                Say($"no picture of the failure: {error.Message}");
            }
        }

        private void Save(string name, bool bothEyes)
        {
            var texture = RenderingServer.ViewportGetTexture(GetViewport().GetViewportRid());
            var (left, right) = (Eye(texture, 0), Eye(texture, 1));
            var error = left.SavePng(System.IO.Path.Combine(_folder, name + ".png"));
            Require(error == Error.Ok, $"{name}.png: {error}");
            if (bothEyes)
            {
                right.SavePng(System.IO.Path.Combine(_folder, name + "-right-eye.png"));
            }
            var (a, b) = (left.GetData(), right.GetData());
            var differ = 0;
            for (var i = 0; i + 2 < a.Length; i += 3)
            {
                differ += Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 24 ? 1 : 0;
            }
            var ((ca, ma), (cb, mb)) = (Colours(a), Colours(b));
            Say(Text($"picture {name}: {left.GetWidth()} x {left.GetHeight()}, left {ca} colours, most common {ma:0.0} %, right {cb} colours, most common {mb:0.0} %, the eyes differ in {300.0 * differ / a.Length:0.0} %, at {Time.GetTicksMsec() / 1000.0:0} s"));
        }

        /// <summary>How many colours an RGB picture has, and the share of the most common one, percent.</summary>
        private static (int Count, double Most) Colours(byte[] rgb)
        {
            var seen = new Dictionary<int, int>();
            for (var i = 0; i + 2 < rgb.Length; i += 3)
            {
                var colour = rgb[i] << 16 | rgb[i + 1] << 8 | rgb[i + 2];
                seen[colour] = seen.GetValueOrDefault(colour) + 1;
            }
            return (seen.Count, 300.0 * seen.Values.Max() / rgb.Length);
        }

        private static Image Eye(Rid texture, int layer)
        {
            var image = RenderingServer.Texture2DLayerGet(texture, layer);
            image.LinearToSrgb();
            image.FlipY();
            image.Convert(Image.Format.Rgb8);
            return image;
        }

        /// <summary>Waits for drawn frames, each with at least one physics frame.</summary>
        private async Task Frames(int n)
        {
            for (var i = 0; i < n; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
        }

        private async Task<bool> Until(Func<bool> done, int limit = 200)
        {
            for (var i = 0; i < limit && !done(); i++)
            {
                await Frames(1);
            }
            return done();
        }

        private static void Require(bool condition, string problem)
        {
            if (!condition)
            {
                throw new SimulationFailed(problem);
            }
        }

        private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

        private static void Say(string line) => GD.Print($"[Sim] {line}");
    }
}

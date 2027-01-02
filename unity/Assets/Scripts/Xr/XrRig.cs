#nullable enable

using System;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.UIElements;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// The player in a headset (T-550), always first person, as version 3's class of the same name. Each frame the feet follow the head (<see cref="HeadPose"/>), the
    /// right hand aims, and the controllers' buttons (<see cref="XrControls"/>) do what the keys do on the desktop, through the same classes: <see cref="AimPanel"/>,
    /// <see cref="DesktopUi"/> and <see cref="FirstPersonPlayer"/>, which reads no device then. The origin of the play space moves only when the player jumps or turns, or
    /// when the rules put the player somewhere (ladder, respawn), each time behind a short fade; nothing else ever moves the view. It runs before
    /// <see cref="GameRunner"/>, which gives the rules the new feet; the boards follow after all of that. No rules here.
    /// </summary>
    [DefaultExecutionOrder(0)]
    public sealed class XrRig : MonoBehaviour, IPlayerRig
    {
        private const float HandReachM = 7f, ShortM = 0.6f, MenuM = 2f;

        private readonly XrControls _controls = new XrControls();
        private readonly XrComfort _comfort = new XrComfort();
        private readonly XrOpening _opening = new XrOpening();
        private readonly HeadTrack _track = new HeadTrack();
        private readonly XrHaptics _haptics = new XrHaptics();
        private readonly XrLatch _latch = new XrLatch();
        private readonly CarriedWatch _carried = new CarriedWatch();
        private GameRunner _runner = null!;
        private RulesGame _game = null!;
        private FirstPersonPlayer _player = null!;
        private XrRoom _room = null!;
        private XrShade _shade = null!;
        private XrThrow _throw = null!;
        private XrPicture _picture = null!;
        private WorkerMaterials _materials = null!;
        private XrGlove _left = null!, _right = null!;
        private MeshRenderer _tool = null!;
        private string? _held;
        private AimPanel? _aim;
        private ElectrocutionPanel? _shock;
        private DesktopUi? _ui;
        private VisualElement? _root;
        private bool _moved, _placed, _wasRunning;
        private (float Distance, int? Slot)? _onHand;
        private (double Light, double Bolts) _arc;

        /// <summary>The play space with the head and the hands.</summary>
        public XrRoom Room => _room;

        /// <summary>The boards with the panels, or null before the panels are loaded.</summary>
        internal XrScreen? Screen { get; private set; }

        /// <summary>The darkness, the edges, the flash and the glow.</summary>
        public XrShade Shade => _shade;

        /// <summary>The hands, and the tool in the right one (null: empty).</summary>
        internal (XrGlove Left, XrGlove Right, Mesh? Tool) Hands => (_left, _right, _tool.enabled ? _tool.GetComponent<MeshFilter>().sharedMesh : null);

        /// <summary>Where a jump would end now, in the pool's axes, or null.</summary>
        public (double X, double Z)? Spot => _throw.Spot;

        /// <inheritdoc/>
        public bool InHeadset => true;

        /// <inheritdoc/>
        public Camera Eye => _room.Head;

        /// <inheritdoc/>
        public Ray? Pointer { get; private set; }

        /// <summary>The thermographic camera is in the right hand and looks where it points.</summary>
        public (Transform At, float FovDeg, float Aspect) Looks => (_room.Right.Aim, 50, 16f / 9);

        /// <inheritdoc/>
        public Vector3? SprayFrom => HandTools.Nozzle(_held) != null ? _room.Right.Grip.position : (Vector3?)null;

        /// <inheritdoc/>
        public bool SkyWaits => _comfort.SkyWaits;

        /// <summary>The first pictures, which are black, are over.</summary>
        internal bool Opened => _opening.Open;

        /// <summary>A lightning is one of the pulses that the view may have in a second.</summary>
        internal bool SkyCounts => _comfort.SkyCounts;

        private static XrSettings Settings => DesktopSettings.Comfort;

        // Of this frame, also while the game's time stands still.
        private static float Seconds => Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        /// <summary>Puts the player of <paramref name="runner"/> into the headset.</summary>
        public static XrRig Attach(GameRunner runner)
        {
            var (player, view) = (runner.Player!, runner.View!);
            (view.AllowThirdPerson, view.MovesEye, player.Driven) = (false, false, true);
            view.SetView(ViewMode.First);
            var rig = runner.gameObject.AddComponent<XrRig>();
            (rig._runner, rig._game, rig._player) = (runner, runner.Game!, player);
            rig._room = XrRoom.Around(player.Eye);
            rig._shade = XrShade.On(player.Eye.transform);
            rig._shade.Close(); // before the first picture
            rig._throw = new XrThrow();
            rig._picture = XrPicture.Of(runner.GetComponent<PanelRenderer>()); // before the panels are loaded: their first layout already has the boards' size
            rig._materials = new WorkerMaterials(WorkerMaterials.OfModel());
            (rig._left, rig._right) = (new XrGlove(true, rig._room.Left.Grip, rig._materials), new XrGlove(false, rig._room.Right.Grip, rig._materials));
            rig._tool = XrRoom.Part("Tool", rig._room.Right.Aim, null, rig._materials.Tool);
            rig._tool.enabled = false;
            player.Placed += rig.OnPlaced;
            runner.Game!.Emitted += rig._haptics.Hear;
            if (runner.Scene != null)
            {
                runner.Scene.Effects.Fall.Seen = () => rig._arc;
            }
            rig.PutOrigin();
            return rig;
        }

        private void OnPlaced() => _moved = true;

        /// <summary>The player set a new middle of the room, or put the headset on: the head belongs over the feet again.</summary>
        public void Recentre()
        {
            _track.Settle();
            Screen?.Replace();
        }

        private void Update()
        {
            FindPanels();
            var dt = Mathf.Min(Time.deltaTime, PlayerMotion.MaxStepSeconds);
            var devices = _room.Devices;
            var anew = devices.TakeRecentred();
            if (anew || (!_placed && _room.Tracked))
            {
                _placed |= _room.Tracked; // the first tracked pose
                Recentre();
            }
            var head = _room.Head.transform.localPosition;
            if (_track.Jumped(head.x, -head.z, Seconds) || _moved)
            {
                PutOrigin(); // the feet stay where they are
            }
            _player.Active = devices.Worn;
            var flow = _ui?.Flow;
            var open = _runner.Panels.AnyOpen;
            var was = _runner.Running && !_game.Finished;
            var commands = _controls.Read(devices.Read(), open, dt, flow?.Page ?? 0);
            Comfort(commands, was);
            _player.Face((float)(XrRoom.YawOf(_room.Head.transform.rotation) + Math.PI)); // the pool's 0 looks along +z
            Pointer = Aim();
            // The trigger on the left hand's board takes a tool; it never reaches through the board.
            _onHand = open || !_room.Right.Tracked ? null : Screen?.OnHand(_room.Right.Ray);
            var frame = commands.Frame;
            var slot = frame.Slot;
            var interact = frame.Interact;
            if (_onHand is { } board)
            {
                Pointer = null;
                (slot, interact) = (interact ? board.Slot : null, false);
            }
            Keys(frame, open);
            var running = was && _runner.Running;
            if (running && !_game.Dying)
            {
                Act(frame, slot, interact);
            }
            Walk(running && !_game.Dying && !_game.Paused, dt, commands.TeleportGo ? _throw.Spot : null);
            if (running && !_wasRunning && Length(Away) > XrComfort.AwayFromM)
            {
                _moved = true; // the player walked while a panel was open: the body did not
            }
            _wasRunning = running;
            if (_moved)
            {
                PutOrigin();
            }
            if (commands.TeleportAim && running && !_game.Dying && _room.Left.Tracked)
            {
                _throw.Show(_room.Left.Ray, CanJump, _room.Head.transform.position);
            }
            else
            {
                _throw.Hide();
            }
            Dress();
            _latch.Add(commands);
            if (_haptics.Tick(dt, open) is { } pulse && Settings.Vibration)
            {
                devices.Vibrate(false, pulse.Strength, pulse.Seconds);
                if (pulse.Both)
                {
                    devices.Vibrate(true, pulse.Strength, pulse.Seconds);
                }
            }
        }

        // The panels come with the scene's UI, after this rig, and new ones after every reload of it.
        private void FindPanels()
        {
            var ui = _runner.Panels.Panels.OfType<DesktopUi>().FirstOrDefault();
            if (ui == _ui && ui?.Root == _root)
            {
                return;
            }
            Screen?.Dispose();
            (_ui, _root, Screen) = (ui, ui?.Root, null);
            (_aim, _shock) = (_runner.Panels.Panels.OfType<AimPanel>().FirstOrDefault(), _runner.Panels.Panels.OfType<ElectrocutionPanel>().FirstOrDefault());
            if (_root != null)
            {
                Screen = new XrScreen(_runner.GetComponent<PanelRenderer>(), _root, ui, null);
            }
        }

        // The same order as at the keyboard: the panels' keys first, and a key that closes one does nothing in the world.
        private void Keys(ActionFrame frame, bool open)
        {
            if (_ui is not { } ui)
            {
                return;
            }
            if (frame.Pause)
            {
                ui.Key(UiKey.Pause);
            }
            if (frame.Inventory)
            {
                ui.Key(UiKey.Inventory);
            }
            if (frame.TaskPanel)
            {
                ui.Key(UiKey.TaskPanel);
            }
            if (open && frame.Interact)
            {
                ui.Key(UiKey.Interact);
            }
        }

        private void Act(ActionFrame frame, int? slot, bool interact)
        {
            if (slot is { } number)
            {
                _game.SelectSlot(number);
            }
            if (frame.NextTool)
            {
                _game.NextTool();
            }
            if (_aim != null && (interact || frame.UseTool))
            {
                _aim.Refresh(); // where the hand points now, not in the last frame
                if (interact)
                {
                    _aim.PressInteract();
                }
                if (frame.UseTool)
                {
                    _aim.PressUse();
                }
            }
            if (frame.ClimbDown)
            {
                _game.ClimbDown(_player.FeetX, _player.FeetZ);
            }
        }

        private void Walk(bool may, float dt, (double X, double Z)? jump)
        {
            var (x, z) = Away;
            _player.Step(Vector2.zero, false, dt, may ? HeadPose.Step(x, z) : (0, 0)); // also without a way: it forgets the last bump
            if (may && jump is { } spot && CanJump(spot.X, spot.Z))
            {
                _player.Teleport((float)spot.X, (float)spot.Z, _player.Yaw);
            }
        }

        private bool CanJump(double x, double z) => !_player.Climbing && _player.Mover?.IsFree(x, z) == true;

        /// <summary>From the feet to under the head, metres, in the pool's axes.</summary>
        private (double X, double Z) Away
        {
            get
            {
                var head = _room.Head.transform.position;
                return (head.x - _player.FeetX, -head.z - _player.FeetZ);
            }
        }

        private static double Length((double X, double Z) v) => Math.Sqrt(v.X * v.X + v.Z * v.Z);

        /// <summary>The head over the feet, facing the rules' way, behind a short fade.</summary>
        private void PutOrigin()
        {
            _moved = false;
            var head = _room.Head.transform;
            var (x, z, yaw) = HeadPose.Origin(head.localPosition.x, -head.localPosition.z, XrRoom.YawOf(head.localRotation), _player.FeetX, _player.FeetZ,
                _player.Yaw - Math.PI);
            _room.transform.SetPositionAndRotation(new Vector3((float)x, _player.Elevation, -(float)z), Quaternion.Euler(0, -(float)yaw * Mathf.Rad2Deg, 0));
            _comfort.Blink();
            Screen?.Jumped();
        }

        /// <summary>The snap turn about the head, and the two comfort choices.</summary>
        private void Comfort(XrCommands commands, bool running)
        {
            if (commands.Snap != 0 && running && !_game.Dying)
            {
                _room.transform.RotateAround(_room.Head.transform.position, Vector3.up, commands.Snap * Settings.SnapDegrees); // Unity turns to the right
                _comfort.Turned();
                Screen?.Jumped();
            }
            if (commands.ChangeAngle)
            {
                _ui?.Flow?.Say($"Snap turn: {Settings.NextAngle()} degrees.");
            }
            if (commands.ChangeVignette)
            {
                Settings.Vignette = !Settings.Vignette;
                _ui?.Flow?.Say(Settings.Vignette ? "Dark edges while turning: on." : "Dark edges while turning: off.");
            }
        }

        // A hand put through a wall reaches nothing behind it, nor does a head in it: a ray that starts inside does not see it.
        private Ray? Aim()
        {
            if (!_room.Right.Tracked || Length(Away) > XrComfort.AwayFromM
                || Physics.Linecast(_room.Head.transform.position, _room.Right.Aim.position, SolidLayers, QueryTriggerInteraction.Ignore))
            {
                return null;
            }
            return _room.Right.Ray;
        }

        private const int SolidLayers = Physics.DefaultRaycastLayers & ~(1 << AimRay.CameraOnlyLayer);

        private void Dress()
        {
            if (!_carried.Changed(_game.Equipped, _game.Held))
            {
                return;
            }
            var look = WorkerLook.Of(_game.Equipped.Contains, _game.Held, false);
            _left.Dress(look);
            _right.Dress(look);
            _held = look.Tool;
            _tool.enabled = _held != null;
            if (_held is { } tool)
            {
                _tool.GetComponent<MeshFilter>().sharedMesh = WorkerMeshes.Tool(tool).Mesh;
                _tool.transform.localRotation = Quaternion.AngleAxis(-(float)XrTools.Pose(tool).RotX * Mathf.Rad2Deg, Vector3.right); // it points where the ray does
            }
        }

        private void LateUpdate()
        {
            FindPanels();
            var open = _runner.Panels.AnyOpen;
            if (Screen is { } screen)
            {
                (screen.Throwing, screen.Target) = (_throw.Shown, Target());
                screen.Place(Time.deltaTime, _room, open);
            }
            var (press, scroll) = _latch.Take();
            var ray = _room.Right.Tracked ? _room.Right.Ray : (Ray?)null;
            var board = Screen?.Point(open ? ray : null, press, scroll);
            var aimed = _aim?.Aimed is { } hit && Pointer != null ? Mathf.Min((float)hit.Distance, HandReachM) : ShortM;
            _room.Laser(board ?? _onHand?.Distance ?? (open ? MenuM : aimed), open);
            if (_held is { } tool)
            {
                _tool.transform.position = _room.Right.Grip.position + _room.Right.Aim.up * (float)XrTools.Pose(tool).Y;
            }
            Cover();
        }

        // What lies over the whole view. Every flash and every darkness goes through the one place that counts them.
        private void Cover()
        {
            var running = _runner.Running && !_game.Finished;
            var walks = running && !_game.Dying && !_game.Paused;
            var (violation, glow, dark) = _ui?.Wash ?? default;
            var flash = _shock?.Flash ?? Color.clear;
            if (flash.a <= 0 && violation > 0)
            {
                flash = PictogramView.InkOf(Palette.Token(ViolationFlash.Token), violation);
            }
            var black = Math.Max(_shock?.FadeOpacity ?? 0, dark);
            if (_opening.Covers(Seconds, _placed, !MaterialWarmUp.Runs && _runner.Scene?.Painted != false))
            {
                _comfort.Blink();
            }
            var cover = _comfort.Tick(Time.deltaTime, walks ? Length(Away) : 0, Settings.Vignette, black, XrComfort.FlashShare * flash.a, glow, _game.Dying, _runner.Scene?.Storm?.Show.Light ?? 0,
                _ui?.Boards?.Flashes ?? 0);
            if (_ui != null)
            {
                _ui.Comfort = (_comfort.SkyWaits, _comfort.Black, _comfort.Fades, _room.Right.Tracked);
            }
            _shade.Show(cover, flash);
            var elapsed = _game.Dying ? RulesGame.DeathSeconds - _game.DeathTime : -1;
            var full = ElectrocutionPanel.ReduceFlash ? ElectrocutionPanel.ReducedColour.a : ElectrocutionPanel.StrobeColour.a;
            _arc = XrArc.At(elapsed, ElectrocutionPanel.ReduceFlash, cover.Flash / (XrComfort.FlashShare * full));
        }

        /// <summary>What the message and the prompt leave free: where the hand aims at the current step's target or at the kiosk's screen, else that target's middle, at its
        /// station. Version 3's app forgets the screen (T-550): an alarm's message then stands before it.</summary>
        private Vector3? Target()
        {
            if (_aim?.Aimed is { } aimed && Pointer is { } ray && (aimed.Kind == AimKind.Screen || Aiming.IsStepTarget(_game, aimed)))
            {
                return ray.GetPoint((float)aimed.Distance);
            }
            return Aiming.StepTarget(_game.Step) is { } name && _game.AtStation(_player.FeetX, _player.FeetZ)
                && _game.Station is { } station && station.Targets.TryGetValue(name, out var at)
                ? new Vector3((float)at.X, (float)at.Y, -(float)at.Z) : (Vector3?)null;
        }

        private void OnDestroy()
        {
            if (_player != null)
            {
                _player.Placed -= OnPlaced;
            }
            _game.Emitted -= _haptics.Hear;
            Screen?.Dispose();
            _picture.Dispose();
            _throw.Free();
            _materials.Dispose();
        }
    }
}

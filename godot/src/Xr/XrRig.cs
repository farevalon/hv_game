#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.World;
using HvGame.Ui;

namespace HvGame.Xr
{
    /// <summary>
    /// The player in a headset (T-304, T-305): the origin of the play space with the tracked head and both controllers,
    /// always first person. Each physics frame the feet follow the head (<see cref="HeadPose"/>), the right hand aims, the
    /// controllers' buttons become an <see cref="ActionFrame"/> (<see cref="XrControls"/>) and <see cref="GameActions"/>
    /// calls the rules, as on the desktop. The origin moves only when the player teleports or turns, or when the rules put
    /// the player somewhere (ladder, respawn), each time behind a short fade; nothing else ever moves the view.
    /// </summary>
    public partial class XrRig : Node3D, IPlayerRig
    {
        private const float LaserM = 0.003f, HandReachM = 7f;
        private const uint Dim = 0xb0bec5;

        // Godot's own action map. As constants: a name written in place would be made anew for every question.
        private static readonly StringName Primary = "primary", Trigger = "trigger", Grip = "grip", AX = "ax_button", BY = "by_button",
            Menu = "menu_button", PrimaryClick = "primary_click";

        private readonly XrControls _controls = new();
        private readonly XrComfort _comfort = new();
        private readonly HeadTrack _track = new();
        private readonly XrHaptics _haptics = new();
        private readonly CarriedWatch _carried = new();
        private readonly AimWatch _described = new();
        private readonly List<(double X, double Y, double Z)> _arc = new(TeleportArc.MaxPoints);
        private GameActions _actions = null!;
        private XROrigin3D _origin = null!;
        private XRCamera3D _camera = null!;
        private XRController3D _left = null!, _leftAim = null!, _right = null!, _rightAim = null!;
        private WorkerModel _worker = null!;
        private MeshInstance3D _tool = null!, _laser = null!, _ring = null!;
        private XrGlove _leftGlove = null!, _rightGlove = null!;
        private string? _held;
        private MultiMesh _dots = null!;
        private MultiMeshInstance3D _dotsNode = null!;
        private readonly TorusMesh _band = new() { InnerRadius = (float)(Zones.BodyRadiusM - TeleportArc.WideBandM), OuterRadius = (float)Zones.BodyRadiusM, Rings = 24, RingSegments = 6 };
        private StandardMaterial3D _laserLook = null!, _canGo = null!, _cannot = null!;
        private XrShade _shade = null!;
        private XrRay _aimRay = null!, _arcRay = null!, _reachRay = null!;
        private (double X, double Z)? _spot; // where the arc ends, if the player can stand there
        private bool _moved, _placed, _wasRunning, _burning;

        /// <summary>The comfort settings (defaults until <c>Main</c> sets the stored ones).</summary>
        public XrSettings Settings { get; set; } = new(new MemorySettingsStore());

        /// <summary>The boards with the UI, or null (tests).</summary>
        public XrScreen? Screen { get; set; }

        /// <summary>Shows a message to the player.</summary>
        public Action<string>? Say { get; set; }

        /// <summary>The controllers' state; replaced in tests.</summary>
        public Func<XrInput>? Input { get; set; }

        /// <summary>Lets one hand vibrate; replaced in tests.</summary>
        public Action<XRController3D, XrPulse> Vibrate { get; set; } = (hand, pulse) =>
        {
            if (Tracked(hand))
            {
                hand.TriggerHapticPulse("haptic", 0, pulse.Strength, pulse.Seconds, 0); // Godot's own action map; 0 Hz: the controller's usual frequency
            }
        };

        /// <summary>The origin of the play space.</summary>
        public XROrigin3D Origin => _origin;

        /// <summary>The right hand's ray.</summary>
        public Node3D Pointer => _rightAim;

        /// <summary>The left hand's ray, which throws the teleport's arc.</summary>
        public Node3D Thrower => _leftAim;

        /// <summary>The hands, and the tool in the right one (null: empty).</summary>
        public (XrGlove Left, XrGlove Right, Mesh? Tool) Hands => (_leftGlove, _rightGlove, _held == null ? null : _tool.Mesh);

        /// <summary>Where a teleport would go now, or null.</summary>
        public (double X, double Z)? Spot => _spot;

        /// <inheritdoc/>
        public Camera3D Camera => _camera;

        /// <inheritdoc/>
        public WorkerModel Worker => _worker;

        /// <inheritdoc/>
        public CollisionObject3D? Aimed { get; private set; }

        /// <inheritdoc/>
        public Hit? AimedHit { get; private set; }

        /// <summary>The brightness of the lightning in the clouds, 0 without one (set by the world).</summary>
        public Func<double>? Sky { get; set; }

        /// <inheritdoc cref="XrComfort.SkyWaits"/>
        public bool SkyWaits => _comfort.SkyWaits;

        /// <inheritdoc cref="XrComfort.SkyCounts"/>
        public bool SkyCounts => _comfort.SkyCounts;

        /// <inheritdoc/>
        public bool AimedScreen => (Aimed as IAimTarget)?.Screen ?? false;

        /// <inheritdoc/>
        public Func<(double Elapsed, bool Reduced)>? Electrocution { get; set; }

        /// <inheritdoc/>
        public (double Elapsed, bool Reduced) Struck => Electrocution?.Invoke()
            ?? (_actions.Game.Dying ? Game.DeathSeconds - _actions.Game.DeathTime : -1, true);

        /// <summary>The electrocution's arc in the scene as the view may show it now (<see cref="XrArc"/>).</summary>
        public (double Light, double Bolts) Arc { get; private set; }

        /// <inheritdoc/>
        public bool Burning => _burning;

        /// <inheritdoc/>
        public Vector3 SprayFrom => _right.GlobalPosition;

        /// <summary>The thermographic camera is in the right hand and looks where it points.</summary>
        public (Transform3D Pose, double FovDeg, double Aspect) Looks => (_rightAim.GlobalTransform, 50, 16.0 / 9);

        /// <summary>Creates the rig's nodes for <paramref name="actions"/>; add it to the tree afterwards.</summary>
        public static XrRig Attach(GameActions actions)
        {
            actions.AllowThirdPerson = false;
            actions.View = ViewMode.First;
            var rig = new XrRig { Name = "XrRig", _actions = actions };
            rig.AddChild(rig._origin = new XROrigin3D { Name = "Origin", Current = true });
            rig._origin.AddChild(rig._camera = HvGame.World.HeatView.Leave(new XRCamera3D { Name = "Head", Current = true, Near = 0.05f, Far = 260 }));
            XRController3D Hand(string name, string tracker, string pose)
            {
                var hand = new XRController3D { Name = name, Tracker = tracker, Pose = pose };
                rig._origin.AddChild(hand);
                return hand;
            }
            rig._left = Hand("Left", "left_hand", "grip");
            rig._leftAim = Hand("LeftAim", "left_hand", "aim");
            rig._right = Hand("Right", "right_hand", "grip");
            rig._rightAim = Hand("RightAim", "right_hand", "aim");
            rig.AddChild(rig._worker = new WorkerModel { Name = "Worker", Visible = false });
            rig.AddChild(rig._aimRay = XrRay.Of("AimRay", PhysicsLayers.AimRay, areas: true));
            rig.AddChild(rig._arcRay = XrRay.Of("ArcRay", PhysicsLayers.CameraRay));
            rig.AddChild(rig._reachRay = XrRay.Of("ReachRay", PhysicsLayers.Solid));
            rig.AddLook();
            actions.Placed += () => rig._moved = true;
            actions.Game.On("electrocuted", _ => rig._burning = false);
            actions.Game.On("burned", _ => rig._burning = true);
            actions.Game.Emitted += rig._haptics.Hear;
            return rig;
        }

        private void AddLook()
        {
            static MeshInstance3D Shape(string name, Mesh mesh, Material material) => new()
            {
                Name = name, Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            StandardMaterial3D Glow(uint colour, int priority)
            {
                var m = Materials.Unshaded(colour, 0.9f);
                m.NoDepthTest = true;
                m.RenderPriority = priority;
                return m;
            }
            var accent = Convert.ToUInt32(Palette.Token("accent-held")[1..], 16);
            _left.AddChild(_leftGlove = XrGlove.Of(left: true));
            _right.AddChild(_rightGlove = XrGlove.Of(left: false));
            _right.AddChild(_tool = Shape("Tool", new ArrayMesh(), ToolNodes.Material));
            _rightAim.AddChild(_laser = Shape("Laser", new BoxMesh { Size = new Vector3(LaserM, LaserM, 1) }, _laserLook = Glow(accent, XrBoards.PlayLaserLayer)));
            _canGo = Materials.Unshaded(accent);
            _cannot = Materials.Unshaded(Dim, 0.6f);
            AddChild(_ring = Shape("Teleport", _band, _canGo));
            _dots = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new SphereMesh { Radius = 0.012f, Height = 0.024f, RadialSegments = 8, Rings = 4 },
                InstanceCount = TeleportArc.MaxPoints,
                VisibleInstanceCount = 0,
            };
            AddChild(_dotsNode = new MultiMeshInstance3D
            {
                Name = "Arc", Multimesh = _dots, MaterialOverride = _canGo, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-100, -10, -100), new Vector3(200, 40, 200)),
            });
            _ring.Visible = false;
            _camera.AddChild(_shade = new XrShade());
        }

        public override void _Ready()
        {
            PutOrigin();
            _camera.CallDeferred(Node.MethodName.AddChild, new ToolWarmUp()); // behind the start screen, as on the desktop
        }

        /// <summary>The player set a new middle of the room, or put the headset on: the head belongs over the feet again.</summary>
        public void Recentre()
        {
            _track.Settle();
            Screen?.Replace();
        }

        public override void _PhysicsProcess(double delta)
        {
            if (!_placed && _camera.Position != Vector3.Zero)
            {
                _placed = true; // the first tracked pose
                Recentre();
            }
            if (_track.Jumped(_camera.Position.X, _camera.Position.Z, delta) || _moved)
            {
                PutOrigin(); // the feet stay where they are
            }
            var commands = _controls.Read(Input?.Invoke() ?? Read(), _actions.Paused, delta, Screen?.Page ?? 0);
            Comfort(commands);
            _actions.Yaw = HeadYaw();
            Aimed = Aim();
            // The trigger on the left hand's board takes a tool; it never reaches through the board.
            _onHand = _actions.Paused ? null : Screen?.OnHand(_rightAim.GlobalTransform);
            if (_onHand is { } board)
            {
                Aimed = null;
                commands = commands with { Frame = commands.Frame with { Interact = false, Slot = commands.Frame.Interact ? board.Slot : null } };
            }
            AimedHit = _described.Describe(_actions.Game, (Aimed as IAimTarget)?.Hit, AimedScreen);
            _actions.Step(commands.Frame with { Body = HeadPose.Step(Away.X, Away.Z), Teleport = commands.TeleportGo ? _spot : null },
                delta, AimedHit, AimedScreen);
            if (_actions.Running && !_wasRunning && Length(Away) > XrComfort.AwayFromM)
            {
                _moved = true; // the player walked while a panel was open: the body did not
            }
            _wasRunning = _actions.Running;
            if (_moved)
            {
                PutOrigin();
            }
            Throw(commands.TeleportAim && _actions.Running);
            _worker.Position = new Vector3((float)_actions.X, (float)_actions.Elevation, (float)_actions.Z);
            _worker.Rotation = new Vector3(0, (float)_actions.Yaw, 0);
            if (_carried.Changed(_actions.Game.Equipped, _actions.Game.Held))
            {
                var look = WorkerLook.Of(_actions.Game.Equipped.Contains, _actions.Game.Held);
                _tool.Visible = look.Tool != null;
                _leftGlove.Dress(look);
                _rightGlove.Dress(look);
                if (look.Tool is { } tool && tool != _held)
                {
                    _tool.Mesh = ToolNodes.Tool(tool).Mesh;
                }
                _held = look.Tool;
            }
            _latch.Add(commands);
            if (_haptics.Tick(delta, _actions.Paused) is { } pulse && Settings.Vibration)
            {
                Vibrate(_right, pulse);
                if (pulse.Both)
                {
                    Vibrate(_left, pulse);
                }
            }
        }

        private readonly XrLatch _latch = new();
        private (float Distance, int? Slot)? _onHand;

        /// <summary>The board, the laser and the shade follow the head and the hands on every drawn frame.</summary>
        public override void _Process(double delta)
        {
            var open = _actions.Paused;
            if (Screen is { } screen)
            {
                screen.Throwing = _dotsNode.Visible;
                screen.Target = Target();
            }
            Screen?.Place(delta, _camera.GlobalTransform, Tracked(_left) ? _left.GlobalTransform : null,
                Tracked(_right) ? _right.GlobalTransform : null, open, _comfort.SkyWaits, _comfort.Black, _comfort.Fades);
            var (press, scroll) = _latch.Take();
            var board = Screen?.Point(_rightAim.GlobalTransform, press, scroll);
            var length = board ?? _onHand?.Distance ?? (open ? 2 : Aimed != null ? _aimedM : 0.6f);
            (_left.Visible, _right.Visible) = (Tracked(_left), Tracked(_right));
            // It points where the ray does.
            var (up, turn) = XrTools.Pose(_held ?? "");
            _tool.GlobalBasis = _rightAim.GlobalBasis * new Basis(Vector3.Right, (float)turn);
            _tool.GlobalPosition = _right.GlobalPosition + _rightAim.GlobalBasis.Y * (float)up;
            _laser.Visible = Tracked(_rightAim);
            _laserLook.RenderPriority = open ? XrBoards.DialogLaserLayer : XrBoards.PlayLaserLayer;
            _laser.Scale = new Vector3(1, 1, length);
            _laser.Position = new Vector3(0, 0, -length / 2);
            var game = _actions.Game;
            var walks = _actions.Running && !game.Dying && !game.Paused;
            var over = Screen?.Flash;
            var cover = _comfort.Tick(delta, walks ? Length(Away) : 0, Settings.Vignette, over?.Black ?? 0, XrComfort.FlashShare * (over?.Colour.A ?? 0), over?.Edge ?? 0, game.Dying, Sky?.Invoke() ?? 0, Screen?.Steady.Flashes ?? 0);
            _shade.Show(cover, over);
            var (elapsed, reduced) = Struck;
            // Without boards (tests) there is no flash to follow.
            Arc = XrArc.At(elapsed, reduced, over == null ? 1 : cover.Flash / (XrComfort.FlashShare * over.Last.FlashAlpha));
        }

        private float _aimedM;

        /// <summary>The point that the right hand aims at, on <see cref="Aimed"/>, or null.</summary>
        public Vector3? AimedAt => Aimed == null ? null : _rightAim.GlobalPosition - _rightAim.GlobalBasis.Z.Normalized() * _aimedM;

        /// <summary>
        /// What the message and the prompt leave free: where the hand aims at the current step's target or at the kiosk's SCADA screen (T-559), else
        /// that target's middle, at its station.
        /// </summary>
        private Vector3? Target()
        {
            var game = _actions.Game;
            if (AimedScreen || Aiming.IsStepTarget(game, AimedHit))
            {
                return AimedAt;
            }
            return Aiming.TargetOf(game.Step) is { } name && game.AtStation(_actions.X, _actions.Z)
                && game.Station is { } station && station.Targets.TryGetValue(name, out var at)
                ? new Vector3((float)at.X, (float)at.Y, (float)at.Z) : null;
        }

        private static double Length((double X, double Z) v) => Math.Sqrt(v.X * v.X + v.Z * v.Z);

        /// <summary>From the feet to under the head, metres.</summary>
        private (double X, double Z) Away
        {
            get
            {
                var head = _camera.GlobalPosition;
                return (head.X - _actions.X, head.Z - _actions.Z);
            }
        }

        private double HeadYaw()
        {
            var b = _camera.GlobalBasis;
            return HeadPose.Yaw(-b.Z.X, -b.Z.Y, -b.Z.Z, b.Y.X, b.Y.Z);
        }

        /// <summary>The head over the feet, facing the rules' way, behind a short fade.</summary>
        private void PutOrigin()
        {
            _moved = false;
            var b = _camera.Basis;
            var head = _camera.Position;
            var (x, z, yaw) = HeadPose.Origin(head.X, head.Z, HeadPose.Yaw(-b.Z.X, -b.Z.Y, -b.Z.Z, b.Y.X, b.Y.Z),
                _actions.X, _actions.Z, _actions.Yaw);
            _origin.Position = new Vector3((float)x, (float)_actions.Elevation, (float)z);
            _origin.Rotation = new Vector3(0, (float)yaw, 0);
            _comfort.Blink();
            Screen?.Jumped();
        }

        /// <summary>The snap turn about the head, and the two comfort choices.</summary>
        private void Comfort(XrCommands commands)
        {
            var game = _actions.Game;
            if (commands.Snap != 0 && _actions.Running && !game.Dying)
            {
                var head = _camera.Position;
                var at = _camera.GlobalPosition;
                var yaw = _origin.Rotation.Y - commands.Snap * Mathf.DegToRad(Settings.SnapDegrees);
                var (dx, dz) = HeadPose.Turn(head.X, head.Z, yaw);
                _origin.Rotation = new Vector3(0, yaw, 0);
                _origin.Position = new Vector3((float)(at.X - dx), _origin.Position.Y, (float)(at.Z - dz));
                _comfort.Turned();
                Screen?.Jumped();
            }
            if (commands.ChangeAngle)
            {
                Say?.Invoke($"Snap turn: {Settings.NextAngle()} degrees.");
            }
            if (commands.ChangeVignette)
            {
                Settings.Vignette = !Settings.Vignette;
                Say?.Invoke(Settings.Vignette ? "Dark edges while turning: on." : "Dark edges while turning: off.");
            }
        }

        private static bool Tracked(XRController3D hand) => hand.GetIsActive() && hand.GetHasTrackingData();

        private XrInput Read()
        {
            static (double, double) Stick(XRController3D hand)
            {
                var v = hand.GetVector2(Primary);
                return (v.X, v.Y);
            }
            return new XrInput
            {
                LeftStick = Stick(_left),
                LeftLost = !Tracked(_leftAim),
                RightStick = Stick(_right),
                Trigger = _right.GetFloat(Trigger),
                Grip = _right.GetFloat(Grip),
                A = _right.IsButtonPressed(AX),
                B = _right.IsButtonPressed(BY),
                X = _left.IsButtonPressed(AX),
                Y = _left.IsButtonPressed(BY),
                Menu = _left.IsButtonPressed(XrRig.Menu),
                LeftClick = _left.IsButtonPressed(PrimaryClick),
                RightClick = _right.IsButtonPressed(PrimaryClick),
            };
        }

        /// <summary>The first thing on the right hand's ray, within the rules' reach of the feet (as the desktop's aim).</summary>
        private CollisionObject3D? Aim()
        {
            var from = _rightAim.GlobalPosition;
            if (Length(Away) > XrComfort.AwayFromM || _reachRay.Hits(_camera.GlobalPosition, from)) // something solid between the head and the hand
            {
                return null; // a hand put through a wall reaches nothing behind it, nor does a head in it: a ray that starts inside does not see it
            }
            if (!_aimRay.Hits(from, from - _rightAim.GlobalBasis.Z.Normalized() * HandReachM) || _aimRay.GetCollider() is not CollisionObject3D first
                || (first as IAimTarget)?.Hit is not { } hit)
            {
                return null;
            }
            var at = _aimRay.GetCollisionPoint();
            _aimedM = from.DistanceTo(at);
            return Aiming.InReach(_actions.Game, hit, at.X, at.Z, _actions.X, _actions.Z) ? first : null;
        }

        /// <summary>Shows the teleport's arc up to the first solid thing and finds the spot where it lands.</summary>
        private void Throw(bool on)
        {
            _spot = null;
            _ring.Visible = _dotsNode.Visible = on;
            if (!on)
            {
                return;
            }
            var from = _leftAim.GlobalPosition;
            var way = -_leftAim.GlobalBasis.Z.Normalized();
            var lands = TeleportArc.Fill(_arc, from.X, from.Y, from.Z, way.X, way.Y, way.Z);
            var shown = _arc.Count;
            for (var i = 1; i < _arc.Count; i++)
            {
                if (_arcRay.Hits(At(_arc[i - 1]), At(_arc[i])))
                {
                    var hit = _arcRay.GetCollisionPoint();
                    _arc[i] = (hit.X, hit.Y, hit.Z);
                    lands = hit.Y < GroundM;
                    shown = i + 1;
                    break;
                }
            }
            var end = _arc[shown - 1];
            if (lands && _actions.CanTeleport(end.X, end.Z))
            {
                _spot = (end.X, end.Z);
            }
            for (var i = 0; i < shown; i++)
            {
                _dots.SetInstanceTransform(i, new Transform3D(Basis.Identity, At(_arc[i])));
            }
            _dots.VisibleInstanceCount = shown;
            _ring.Visible = lands;
            _ring.Position = new Vector3((float)end.X, 0.03f, (float)end.Z);
            var eyes = _camera.GlobalPosition;
            var inner = (float)(Zones.BodyRadiusM - TeleportArc.RingBandM(eyes.DistanceTo(_ring.Position), eyes.Y - _ring.Position.Y));
            if (Mathf.Abs(inner - _band.InnerRadius) > 0.001f) // each change makes the mesh anew
            {
                _band.InnerRadius = inner;
            }
            _ring.MaterialOverride = _dotsNode.MaterialOverride = _spot != null ? _canGo : _cannot;
        }

        /// <summary>A collider hit below this height is the ground or something to walk over, metres.</summary>
        private const float GroundM = 0.1f;

        private static Vector3 At((double X, double Y, double Z) p) => new((float)p.X, (float)p.Y, (float)p.Z);
    }
}

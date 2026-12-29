#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Rules;
using HvGame.Run;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>
    /// The desktop player (T-295): a <see cref="CharacterBody3D"/> at the feet with the worker model, a pivot 1.6 m up
    /// turned by the pitch and the camera on it, third person by default (pulled in by obstacles, controls.js
    /// <c>updateCamera</c>), V = first person. Each physics frame it reads <see cref="DesktopInput"/>, casts the aim
    /// ray and hands both to <see cref="GameActions"/>, which moves the feet among the run's footprints and calls the
    /// rules' <c>Game.Update</c>; the rig only shows the pose. The pointer is captured only while playing: any open
    /// dialog (<c>GameActions.Paused</c>) frees it, and closing the dialog, or a click with nothing blocking play, takes it
    /// back (T-346, T-338, T-377); over remote desktop it stays free (<see cref="RemoteMouse"/>). Camera data never reaches the rules.
    /// </summary>
    public partial class DesktopRig : CharacterBody3D, IPlayerRig
    {
        /// <summary>Physics layer of the player's body (nothing collides with it; rays exclude it).</summary>
        public const uint PlayerLayer = PhysicsLayers.Player;

        /// <summary>
        /// Longest aim ray, metres: C12's scan works to 6.5 m (main.js lets a step target's ray reach max_m + 0.3 m on
        /// the floor), and the joint is about 1.6 m above the eye.
        /// </summary>
        public const float AimRange = 7f;

        private GameActions _actions = null!;
        private DesktopInput _input = null!;
        private Node3D _pivot = null!;
        private Camera3D _camera = null!;
        private WorkerModel _worker = null!;
        private ViewModel _view = null!;
        private readonly ToolSwap _swap = new();

        /// <summary>The action layer the rig shows (set by <see cref="Attach"/>).</summary>
        public GameActions Actions => _actions;

        /// <summary>The camera.</summary>
        public Camera3D Camera => _camera;

        /// <summary>The player's body.</summary>
        public WorkerModel Worker => _worker;

        /// <summary>The change of the tool in the hand.</summary>
        public ToolSwap Swap => _swap;

        /// <summary>The arm and tool shown in first person.</summary>
        public ViewModel ViewModel => _view;

        /// <summary>
        /// The electrocution sequence: seconds since its start (below 0 = none) and "Reduce flashing". The UI's clock once
        /// it runs (<see cref="Ui.OverlayFrame"/>), so that everything flashes together; the rules' clock without a UI.
        /// </summary>
        public Func<(double Elapsed, bool Reduced)>? Electrocution { get; set; }

        /// <summary>The direction of the part that struck, in the rig's frame (radians).</summary>
        private FallPlan? _fall;
        private bool _wasPaused;
        private double _struck; // seconds into the last electrocution

        /// <summary>The sequence now (<see cref="Electrocution"/>).</summary>
        public (double Elapsed, bool Reduced) Struck
        {
            get
            {
                var (elapsed, reduced) = Electrocution?.Invoke()
                    ?? (_actions.Game.Dying ? Game.DeathSeconds - _actions.Game.DeathTime : -1, false);
                // After the last life the worker stays down, also when the sequence is over and the report is open.
                return (elapsed < 0 && _actions.Game.GameOver && _struck > 0 ? Game.DeathSeconds : elapsed, reduced);
            }
        }

        /// <summary>The last fall is that of burning clothes (T-378), not of an electrocution.</summary>
        public bool Burning { get; private set; }

        /// <inheritdoc/>
        public Vector3 SprayFrom => _worker.Tool is { } tool && _worker.Visible ? tool.GlobalPosition : ToGlobal(new Vector3(0.2f, 1.1f, -0.3f));

        /// <inheritdoc/>
        public (Transform3D Pose, double FovDeg, double Aspect) Looks
        {
            get
            {
                var size = _camera.GetViewport().GetVisibleRect().Size;
                return (_camera.GlobalTransform, _camera.Fov, size.X / Math.Max(1, size.Y));
            }
        }

        /// <summary>The last fall (where the body lies), or null before one.</summary>
        public FallPlan? Fall => _fall;

        /// <summary>What the player aims at within reach (last frame; an <see cref="IAimTarget"/>), or null.</summary>
        public CollisionObject3D? Aimed { get; private set; }

        /// <summary>The rules' hit for <see cref="Aimed"/>, with main.js's label and info (<see cref="Aiming.Describe"/>).</summary>
        public Hit? AimedHit { get; private set; }

        /// <summary>True if <see cref="Aimed"/> is the kiosk's SCADA screen.</summary>
        public bool AimedScreen => (Aimed as IAimTarget)?.Screen ?? false;

        /// <summary>Creates the rig's nodes for <paramref name="actions"/>; add it to the tree afterwards.</summary>
        public static DesktopRig Attach(GameActions actions)
        {
            var rig = new DesktopRig
            {
                Name = "DesktopRig",
                CollisionLayer = PlayerLayer,
                CollisionMask = 0,
                _actions = actions,
            };
            rig.AddChild(new CollisionShape3D
            {
                Shape = new CapsuleShape3D { Radius = (float)Zones.BodyRadiusM, Height = 1.8f },
                Position = new Vector3(0, 0.9f, 0),
            });
            rig._input = new DesktopInput { Name = "Input", IsPaused = () => actions.Paused };
            rig.AddChild(rig._input);
            rig._worker = new WorkerModel { Name = "Worker" };
            rig.AddChild(rig._worker);
            rig._pivot = new Node3D { Name = "Pivot", Position = new Vector3(0, (float)ThirdPersonCamera.PivotHeight, 0) };
            rig.AddChild(rig._pivot);
            rig._camera = HvGame.World.HeatView.Leave(new Camera3D { Name = "Camera", Current = true, Fov = 70, Near = 0.05f, Far = 260 });
            rig._pivot.AddChild(rig._camera);
            rig._view = new ViewModel();
            rig._camera.AddChild(rig._view);
            rig.Wire(actions.Game);
            return rig;
        }

        /// <summary>The window changed under the pointer (<see cref="DesktopInput.ReleasePointer"/>).</summary>
        public void ReleasePointer() => _input.ReleasePointer();

        public override void _Ready()
        {
            _stood = (_actions.X, _actions.Z);
            _place.Step(_actions.X, _actions.Elevation, _actions.Z);
            Place();
            if (!_actions.Paused && !_input.Remote)
            {
                Capture(); // in play from the start (no UI: tools and tests)
            }
        }

        private static void Capture()
        {
            if (DesktopInput.MouseLook && !OS.HasFeature("headless") && DisplayServer.GetName() != "headless")
            {
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
        }

        /// <summary>Remote desktop: mouse look without capturing the pointer (T-377). Acts at once.</summary>
        public void SetRemoteMouse(bool on)
        {
            _input.Remote = on;
            if (on && DesktopInput.Captured)
            {
                Input.MouseMode = Input.MouseModeEnum.Visible;
            }
        }

        /// <summary>The camera pivot from which the last aim was taken: exactly over the rules' feet.</summary>
        public Vector3 AimedFrom { get; private set; }

        private readonly SmoothPointer _pointer = new();
        private readonly SmoothPlace _place = new();

        /// <summary>The view and the body move on every drawn frame; the physics frames alone made it jerky (T-399).</summary>
        public override void _Process(double delta)
        {
            var moved = _input.TakePointer();
            if (_actions.Paused)
            {
                _pointer.Clear();
            }
            else
            {
                var (x, y) = _pointer.Take(moved.X, moved.Y, delta, _input.Remote ? SmoothPointer.RemoteSeconds : 0);
                _actions.Turn(x, y);
            }
            Place(Engine.GetPhysicsInterpolationFraction());
        }

        public override void _PhysicsProcess(double delta)
        {
            var frame = _input.Read();
            Place(); // the drawn frames left the camera on its way: the aim starts from the exact pose
            AimedFrom = _pivot.GlobalPosition;
            Aimed = Aim();
            AimedHit = Aiming.Describe(_actions.Game, HitOf(Aimed), AimedScreen);
            _actions.Step(frame, delta, AimedHit, AimedScreen);
            if (InputBindings.ReleasesPointer(DesktopInput.Captured, _actions.Paused))
            {
                Input.MouseMode = Input.MouseModeEnum.Visible; // a dialog is open: the panels need the mouse
            }
            if (InputBindings.TakesPointer(_wasPaused, _actions.Paused, _input.Remote))
            {
                Capture();
            }
            _wasPaused = _actions.Paused;
            var (dx, dz) = (_actions.X - _stood.X, _actions.Z - _stood.Z);
            _stood = (_actions.X, _actions.Z);
            _place.Step(_actions.X, _actions.Elevation, _actions.Z);
            Place();
            var game = _actions.Game;
            var look = WorkerLook.Of(game.Equipped.Contains, game.Held, game.Weather?.Id == WeatherLook.AshId);
            var shown = _swap.Update(look.Tool, delta); // also behind a dialog: the rules have the new tool already
            if (shown != look.Tool)
            {
                look = look with { Tool = shown };
            }
            _worker.Dress(look);
            _view.Dress(look);
            // The short animations stop behind a dialog, but the last ones still end once the run is finished.
            var moveDt = _actions.Paused && !game.Finished ? 0 : delta;
            var (struck, reduced) = Struck;
            _struck = struck;
            _worker.Struck = struck >= 0 && _fall is { } fall ? Burning ? BurnLook.Body(struck, fall) : ElectrocutionLook.Body(struck, fall, reduced) : null;
            var (cos, sin) = (Math.Cos(_actions.Yaw), Math.Sin(_actions.Yaw));
            var walks = _actions.Speed > 0.1;
            var mood = Mood?.Invoke();
            mood?.Move(_actions.X, _actions.Z, _actions.Paused, delta, walks, _worker.Stride,
                look.Tool == null && game.Held == null && _worker.Moves.Current == null, !look.Visor && !look.DustMask);
            _worker.Mood = mood?.Body;
            _worker.Animate(_actions.Speed, delta, moveDt, walks ? dx * cos - dz * sin : 0, walks ? -dx * sin - dz * cos : 0, _swap.Low);
            _view.Animate(_actions.View == ViewMode.First && !game.Dying && !Hidden, _actions.Speed, moveDt, _swap.Low);
        }

        /// <summary>Plays the worker's animations on the rules' events (main.js <c>player.play</c>).</summary>
        private void Wire(Game game)
        {
            game.On("vicinity", _ => _worker.Moves.Play(WorkerMove.Recoil));
            game.On("outage", _ => _worker.Moves.Play(WorkerMove.LookAround));
            game.On("respawn", _ => _worker.Moves.Reset());
            game.On("electrocuted", e =>
            {
                if (e.Args[0] is ElectrocutionInfo info)
                {
                    Fell(info.Point, false);
                }
            });
            game.On("burned", e =>
            {
                if (e.Args[0] is BurnInfo info)
                {
                    Fell(info.Point, true);
                }
            });
            game.On("heat", _ => _worker.Moves.Play(WorkerMove.Recoil));
            game.On("sound", e =>
            {
                if (e.Args[0] as string == "success")
                {
                    _worker.Moves.Play(WorkerMove.Nod);
                }
            });
            game.On("caseDone", e =>
            {
                if (e.Args[1] is CaseResult { Completed: true })
                {
                    _worker.Moves.Play(Mood?.Invoke()?.Body.AfterStation ?? WorkerMove.ThumbsUp);
                }
            });
            game.On("effect", e =>
            {
                var (index, target) = ((int)e.Args[0]!, e.Args[1] as string);
                var move = WorkerMoves.For(game, index, target);
                var at = target != null && index < game.Stations.Count && game.Stations[index]?.Targets.GetValueOrDefault(target) is { } p
                    ? WorkerMoves.AngleTo(_actions.X, _actions.Z, _actions.Yaw, p.X, p.Z)
                    : 0;
                _worker.Moves.Play(move, at);
                _view.Kick(move);
            });
        }

        /// <summary>The worker falls away from <paramref name="point"/> (the live part or the flames).</summary>
        private void Fell(Vec3 point, bool burning)
        {
            _worker.Moves.Reset(); // nothing runs over the collapse
            (_struck, Burning) = (0, burning);
            var facing = WorkerMoves.AngleTo(_actions.X, _actions.Z, _actions.Yaw, point.X, point.Z);
            _fall = FallPlan.For(_actions.Mover, _actions.Yaw, facing, _actions.Elevation);
        }

        /// <summary>The worker's mood in this run (T-470), or null.</summary>
        public Func<MoodRun?>? Mood { get; set; }

        private (double X, double Z) _stood; // the feet after the last physics frame

        /// <summary>The worker is out of sight: in the closed van during a thunderstorm (T-449).</summary>
        public bool Hidden { get; set; }

        /// <summary>
        /// Places the body, the pivot and the camera from the action layer's pose: exactly there for the aim in a physics
        /// frame, or at <paramref name="share"/> of the way through it for a drawn one.
        /// </summary>
        private void Place(double share = 1)
        {
            var (atX, atY, atZ) = share < 1 ? _place.At(share) : (_actions.X, _actions.Elevation, _actions.Z);
            var (turnedYaw, turnedPitch) = _actions.TurnedByStick;
            Position = new Vector3((float)atX, (float)atY, (float)atZ);
            Rotation = new Vector3(0, (float)(_actions.Yaw - turnedYaw * (1 - share)), 0);
            var view = _actions.View;
            var (struck, reduced) = Struck;
            var shock = struck < 0 || _fall is not { } fall ? default
                : Burning ? BurnLook.Camera(struck, fall, view == ViewMode.First, reduced)
                : ElectrocutionLook.Camera(struck, fall, view == ViewMode.First, reduced);
            var pitch = shock.Towards(_actions.Pitch - turnedPitch * (1 - share), shock.Pitch);
            var turn = (float)shock.Towards(0, shock.Yaw);
            _pivot.Rotation = new Vector3((float)pitch, turn, 0);
            _pivot.Position = new Vector3((float)shock.Towards(0, shock.Pivot.X),
                (float)shock.Towards(ThirdPersonCamera.PivotHeight, shock.Pivot.Y), (float)shock.Towards(0, shock.Pivot.Z));
            _worker.Visible = view == ViewMode.Third && !Hidden;
            double? hit = null;
            if (view == ViewMode.Third && IsInsideTree())
            {
                // Direction(pitch) is in the rig's frame and already pitched: turn it by the body's yaw-only basis
                // (the pivot's basis would pitch it twice).
                var (dx, dy, dz) = ThirdPersonCamera.Direction(pitch, shock.PullOut);
                var dir = (GlobalBasis * new Basis(Vector3.Up, turn) * new Vector3((float)dx, (float)dy, (float)dz)).Normalized();
                var from = _pivot.GlobalPosition;
                var to = from + dir * (float)ThirdPersonCamera.FullDistance(shock.PullOut);
                _cameraRay ??= PhysicsRayQueryParameters3D.Create(from, to, PhysicsLayers.CameraRay, new() { GetRid() });
                (_cameraRay.From, _cameraRay.To) = (from, to);
                using var result = GetWorld3D().DirectSpaceState.IntersectRay(_cameraRay);
                if (result.Count > 0)
                {
                    hit = from.DistanceTo((Vector3)result["position"]);
                }
            }
            var pivotY = atY + _pivot.Position.Y;
            var (x, y, z) = ThirdPersonCamera.LocalOffset(view, pitch, hit, pivotY, shock.PullOut);
            _camera.Position = new Vector3((float)(x + shock.ShakeX), (float)(y + shock.ShakeY), (float)z);
            _camera.Rotation = new Vector3(0, 0, (float)shock.Roll);
        }

        private PhysicsRayQueryParameters3D? _cameraRay, _aimRay; // used again: each frame's own would only make garbage

        private static Hit? HitOf(CollisionObject3D? aimed) => (aimed as IAimTarget)?.Hit;

        /// <summary>
        /// The aimed object (main.js <c>findAimed</c>): a ray from the camera centre, skipping the stretch behind the
        /// pivot in third person, and there a second ray from the pivot; <see cref="Aiming.PivotWins"/> chooses.
        /// </summary>
        private CollisionObject3D? Aim()
        {
            if (!IsInsideTree())
            {
                return null;
            }
            var forward = -_camera.GlobalBasis.Z.Normalized();
            var skip = (float)ThirdPersonCamera.AimSkip(_actions.View, _camera.GlobalPosition.DistanceTo(_pivot.GlobalPosition));
            var fromCamera = Cast(_camera.GlobalPosition + forward * skip, forward);
            if (_actions.View == ViewMode.First)
            {
                return fromCamera;
            }
            var fromPivot = Cast(_pivot.GlobalPosition, forward);
            return Aiming.PivotWins(_actions.Game, HitOf(fromCamera), HitOf(fromPivot)) ? fromPivot : fromCamera;
        }

        /// <summary>
        /// The first thing on a ray (main.js <c>firstInReach</c>): an aim area or visible solid part within reach of
        /// the body, else null. The nearest object blocks the ones behind it.
        /// </summary>
        private CollisionObject3D? Cast(Vector3 from, Vector3 forward)
        {
            if (_aimRay == null)
            {
                _aimRay = PhysicsRayQueryParameters3D.Create(from, from, PhysicsLayers.AimRay, new() { GetRid() });
                _aimRay.CollideWithAreas = true;
            }
            (_aimRay.From, _aimRay.To) = (from, from + forward * AimRange);
            using var result = GetWorld3D().DirectSpaceState.IntersectRay(_aimRay);
            if (result.Count == 0 || result["collider"].AsGodotObject() is not CollisionObject3D first
                || HitOf(first) is not { } hit)
            {
                return null;
            }
            var at = (Vector3)result["position"];
            return Aiming.InReach(_actions.Game, hit, at.X, at.Z, _actions.X, _actions.Z) ? first : null;
        }
    }
}

#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HvGame.Game
{
    /// <summary>
    /// The first-person player of the Game scene (T-89): a CharacterController capsule (radius 0.25 m, the zone
    /// rule's body radius) with the camera at <see cref="PlayerMotion.EyeHeight"/>. Input comes only from the
    /// <see cref="PlayerActions"/> of the one actions asset. It moves, looks, collides and stays inside the area limit,
    /// and reports <see cref="FeetX"/>, <see cref="FeetZ"/>, <see cref="Elevation"/> (always 0: no climbing in the
    /// v2.0 slice) and <see cref="Bumped"/> for <c>Game.Update(dt, x, z, bumped)</c>, which GameRunner calls (T-252).
    /// No game rules here. What it takes and reports (feet, <see cref="Yaw"/>, <see cref="Teleport"/>) is in the pool's axes;
    /// <see cref="Axes"/> puts it into the scene. In a run on the scene data the feet move among the footprints of <see cref="Mover"/>, as in
    /// version 3, not with the CharacterController.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonPlayer : MonoBehaviour
    {
        /// <summary>Capsule radius, metres (the zone rule's body radius).</summary>
        public const float BodyRadius = 0.25f;

        /// <summary>Capsule height, metres.</summary>
        public const float BodyHeight = 1.8f;

        private CharacterController _controller = null!;
        private float _yaw;
        private float _pitch;
        private bool _gamepad;
        private bool? _active;
        private readonly PointerLookSettle _lookSettle = new PointerLookSettle();
        private readonly PlayActivity _activity = new PlayActivity();

        /// <summary>The input actions (null until <see cref="Create"/> or <see cref="Bind"/>).</summary>
        public PlayerActions? Actions { get; private set; }

        /// <summary>The eye camera.</summary>
        public Camera Eye { get; private set; } = null!;

        /// <summary>Movement limit: |x|, |z| stay ≤ this (area/2 − 0.3, <see cref="PlayerMotion.Limit"/>).</summary>
        public float Limit { get; set; } = float.PositiveInfinity;

        /// <summary>False while a panel is open or input is frozen (death sequence): no move, no look.</summary>
        public bool InputEnabled { get; set; } = true;

        /// <summary>
        /// True while the player is in play (main.js <c>controls.enabled</c>, T-263): from the spawn on, with or
        /// without the pointer lock (<see cref="PlayActivity"/>; keyboard movement works unlocked, mouse look needs the
        /// lock), or while a gamepad is the input in use. Losing the lock during play (the browser's Esc) makes it
        /// false until a panel closes or a click: the player reads no move or look input, GameRunner passes dt = 0 to
        /// the rules and the pause screen opens. Setting it (play-mode tests) overrides this until
        /// <see cref="ClearActive"/>.
        /// </summary>
        public bool Active
        {
            get => _active ?? (_activity.InPlay || _gamepad);
            set => _active = value;
        }

        /// <summary>True while the pointer is locked to the game (<see cref="CursorLock.Locked"/>; mouse look).</summary>
        public bool PointerLocked => CursorLock.Locked;

        /// <summary>True while a gamepad is the input in use (a stick looks without the lock).</summary>
        public bool GamepadInUse => _gamepad;

        /// <summary>True if the "Click to look around" hint should show (<see cref="PlayActivity.ShowLookHint"/>).</summary>
        public bool LookHint => PlayActivity.ShowLookHint(Active, InputEnabled, PointerLocked, _gamepad);

        /// <summary>Drops a value set on <see cref="Active"/>: the cursor and gamepad state decide again.</summary>
        public void ClearActive() => _active = null;

        /// <summary>
        /// A headset's rig moves the feet and turns them (<see cref="XrRig"/>): this component then reads no device and leaves <see cref="Eye"/> alone.
        /// </summary>
        public bool Driven { get; set; }

        /// <summary>The feet were put somewhere without walking there (ladder, respawn, teleport, out of an obstacle).</summary>
        public event System.Action? Placed;

        /// <summary>True if an obstacle stopped the body in the last step (game.js contact rule input).</summary>
        public bool Bumped { get; private set; }

        /// <summary>How the scene lies to the pool's axes (set by <see cref="Create"/>).</summary>
        public WorldAxes Axes { get; private set; } = WorldAxes.Pool;

        /// <summary>Moves the feet among the run's footprints (scene data), or null: the CharacterController does (version 2).</summary>
        public FootprintMover? Mover { get; private set; }

        /// <summary>Feet position x in the pool's axes, metres.</summary>
        public float FeetX => Mover != null ? (float)Mover.X : (float)Axes.Ground(transform.position.x, transform.position.z).X;

        /// <summary>Feet position z in the pool's axes, metres.</summary>
        public float FeetZ => Mover != null ? (float)Mover.Z : (float)Axes.Ground(transform.position.x, transform.position.z).Z;

        /// <summary>Feet height above the ground, metres: above 0 only on a ladder (<see cref="Climb"/>), never in version 2's slice.</summary>
        public float Elevation { get; private set; }

        /// <summary>On a ladder: looking around works, walking does not (controls.js <c>climbing</c>).</summary>
        public bool Climbing => Elevation > 0f;

        /// <summary>Heading in the pool's axes, radians (0 = facing +z).</summary>
        public float Yaw => Axes.Heading(_yaw);

        /// <summary>Pitch, radians (positive looks down).</summary>
        public float Pitch => _pitch;

        /// <summary>
        /// Builds the player at feet (x, z) facing <paramref name="yaw"/> with the movement limit for an area of side
        /// <paramref name="areaM"/> (the pool's <c>layout.area_m</c>). Uses <paramref name="camera"/> as the eye if
        /// given (e.g. the scene's main camera), else creates one. <paramref name="actions"/> defaults to the
        /// project-wide actions. The position and heading are the pool's; <paramref name="axes"/> says how the scene lies to
        /// them. <paramref name="obstacles"/> are the footprints of a run on the scene data (<see cref="Mover"/>).
        /// </summary>
        public static FirstPersonPlayer Create(float x, float z, float yaw, double areaM, Camera? camera = null,
            PlayerActions? actions = null, WorldAxes? axes = null, IReadOnlyList<Box>? obstacles = null)
        {
            var go = new GameObject("Player");
            go.SetActive(false);
            var controller = go.AddComponent<CharacterController>();
            controller.radius = BodyRadius;
            controller.height = BodyHeight;
            controller.center = new Vector3(0f, BodyHeight / 2, 0f);
            controller.stepOffset = 0.1f;
            controller.skinWidth = 0.02f;
            controller.minMoveDistance = 0f;
            var player = go.AddComponent<FirstPersonPlayer>();
            player._controller = controller;
            if (camera == null)
            {
                var eyeGo = new GameObject("Eye", typeof(Camera));
                eyeGo.tag = "MainCamera";
                camera = eyeGo.GetComponent<Camera>();
                camera.nearClipPlane = 0.05f;
            }
            camera.transform.SetParent(go.transform, false);
            camera.transform.localPosition = new Vector3(0f, PlayerMotion.EyeHeight, 0f);
            camera.transform.localRotation = Quaternion.identity;
            player.Eye = camera;
            HeatView.Leave(camera);
            player.Limit = PlayerMotion.Limit(areaM);
            player.Axes = axes ?? WorldAxes.Pool;
            player.Mover = obstacles != null ? new FootprintMover(player.Limit) { Obstacles = obstacles } : null;
            player.Bind(actions ?? PlayerActions.FromProject());
            go.SetActive(true);
            player.Teleport(x, z, yaw);
            return player;
        }

        /// <summary>Uses <paramref name="actions"/> for input (enables the Player map).</summary>
        public void Bind(PlayerActions actions)
        {
            if (Actions != null)
            {
                Unsubscribe(Actions);
            }
            Actions = actions;
            if (isActiveAndEnabled)
            {
                Subscribe(actions);
            }
        }

        /// <summary>Puts the feet at (x, z), clamped to the limit, facing <paramref name="yaw"/> (respawn, start).</summary>
        public void Teleport(float x, float z, float yaw) => Teleport(x, z, yaw, 0f);

        internal void Teleport(float x, float z, float yaw, float pitch) => Put(x, z, yaw, pitch, 0f);

        private void Put(float x, float z, float yaw, float pitch, float elevation)
        {
            x = PlayerMotion.Clamp(x, Limit);
            z = PlayerMotion.Clamp(z, Limit);
            if (Mover != null)
            {
                (Mover.X, Mover.Z) = (x, z);
            }
            Elevation = elevation;
            PutFeet(x, z);
            _yaw = Axes.Heading(yaw);
            _pitch = pitch;
            ApplyRotation();
            Bumped = false;
            Placed?.Invoke();
        }

        /// <summary>Turns the body to <paramref name="yaw"/> in the pool's axes: where the head in a headset looks.</summary>
        public void Face(float yaw)
        {
            _yaw = Axes.Heading(yaw);
            ApplyRotation();
        }

        /// <summary>
        /// The rules' event <c>climb</c>: the feet at the ladder's (x, z), <paramref name="elevation"/> metres up, or back on the
        /// ground with 0. The view stays.
        /// </summary>
        public void Climb(float x, float z, float elevation) => Put(x, z, Yaw, _pitch, elevation);

        // The controller is off while the feet are put somewhere, else it would undo the move; with a Mover it stays off.
        private void PutFeet(double x, double z)
        {
            var (wx, wz) = Axes.Ground(x, z);
            _controller.enabled = false;
            transform.position = new Vector3((float)wx, transform.position.y, (float)wz);
            _controller.enabled = Mover == null;
        }

        /// <summary>
        /// One movement step for a move input (x strafe, y forward): moves with collision and the limit and sets
        /// <see cref="Bumped"/>. Called every frame from the Move action; tests call it directly.
        /// </summary>
        public void Step(Vector2 move, bool sprint, float dt) => Step(move, sprint, dt, (0, 0));

        /// <summary>The same with the way that the player's own steps took the head over the floor (a headset), metres in the pool's axes.</summary>
        internal void Step(Vector2 move, bool sprint, float dt, (double X, double Z) body)
        {
            Bumped = false;
            if (!InputEnabled || Climbing)
            {
                return;
            }
            var (dx, dz) = PlayerMotion.Step(move.x, move.y, _yaw, sprint, dt);
            if (Mover != null)
            {
                var (px, pz) = Axes.Ground(dx, dz);
                Mover.Move(px + body.X, pz + body.Z);
                Bumped = Mover.Bumped;
                PutFeet(Mover.X, Mover.Z);
                return;
            }
            var p = transform.position;
            (dx, dz) = PlayerMotion.ClampStep(p.x, p.z, dx, dz, Limit);
            if (dx == 0f && dz == 0f)
            {
                return;
            }
            var flags = _controller.Move(new Vector3(dx, 0f, dz));
            Bumped = (flags & CollisionFlags.Sides) != 0;
            // The controller may push the capsule back out of a collider, or step it onto a low plinth (stepOffset);
            // keep the limit and the feet on the ground (y 0): heights come only from the rules (Game.Elevation), as
            // on /play/, where the body never leaves the ground plane.
            p = transform.position;
            var cx = PlayerMotion.Clamp(p.x, Limit);
            var cz = PlayerMotion.Clamp(p.z, Limit);
            if (cx != p.x || cz != p.z || p.y != 0f)
            {
                _controller.enabled = false;
                transform.position = new Vector3(cx, 0f, cz);
                _controller.enabled = true;
            }
        }

        /// <summary>Turns the view by a look input (pointer pixels, or stick rate times <paramref name="dt"/>).</summary>
        public void Turn(Vector2 look, bool pointer, float dt)
        {
            if (!InputEnabled)
            {
                return;
            }
            (_yaw, _pitch) = PlayerMotion.Look(_yaw, _pitch, look.x, look.y, pointer, dt);
            ApplyRotation();
        }

        /// <summary>Releases the mouse (panels, pause). The next click locks it again.</summary>
        public static void ReleaseCursor() => CursorLock.Release();

        private readonly HeldMove _held = new HeldMove();

        private void Awake() => _controller = GetComponent<CharacterController>();

        private void OnEnable()
        {
            if (Actions != null)
            {
                Subscribe(Actions);
            }
        }

        private void OnDisable()
        {
            if (Actions != null)
            {
                Unsubscribe(Actions);
            }
        }

        private void Update()
        {
            if (Actions == null || Driven)
            {
                return;
            }
            // main.js clamps the clock's delta to 0.1 s: a long frame never makes one long step through a collider.
            var dt = Mathf.Min(Time.deltaTime, PlayerMotion.MaxStepSeconds);
            var look = Actions.Look;
            var pointer = look.activeControl?.device is Pointer;
            var device = look.activeControl?.device ?? Actions.Move.activeControl?.device;
            if (device != null)
            {
                _gamepad = device is Gamepad; // a stick looks without the pointer lock; the mouse needs it
            }
            // Every frame, so the settle and the activity see the frame the lock is taken or lost even while inactive.
            var locked = CursorLock.Locked;
            var pointerLook = _lookSettle.Allow(locked);
            _activity.Update(locked, InputEnabled, CursorLock.Free);
            // WebGL: a click on the canvas takes the lock inside the browser gesture while in play and no panel is open,
            // and a click that closed a panel (Resume) takes it in the frame this turns true (T-269).
            CursorLock.Want(PlayActivity.WantsLock(InputEnabled, Active));
            var move = Actions.Move.ReadValue<Vector2>();
            if (Mover != null)
            {
                (move.x, move.y) = _held.Allow(Active, move.x, move.y);
            }
            if (!Active)
            {
                Bumped = false;
                return;
            }
            // Mouse look only while the cursor is locked (an unlocked pointer moves over the page instead), and not on
            // the frames the lock settles: the lock click's own pointer move is not a turn (T-261). Keys move without
            // the lock, as on /play/ (T-263).
            if (!pointer || pointerLook)
            {
                Turn(look.ReadValue<Vector2>(), pointer, dt);
            }
            Step(move, Actions.Sprint.IsPressed(), dt);
        }

        private void Subscribe(PlayerActions actions)
        {
            actions.LockCursor.performed += OnLockCursor;
            actions.Pause.performed += OnPause;
            actions.Map.Enable();
        }

        private void Unsubscribe(PlayerActions actions)
        {
            actions.LockCursor.performed -= OnLockCursor;
            actions.Pause.performed -= OnPause;
        }

        private void OnLockCursor(InputAction.CallbackContext _) => RequestCursorLock();

        /// <summary>
        /// A click on the game view (the LockCursor action): back in play (main.js click on the view: <c>resume</c>)
        /// and asks for the pointer lock (<see cref="CursorLock.Request"/>; in WebGL the canvas's mousedown listener
        /// has already asked inside the browser gesture). Not while a panel is open. If the host refuses, the cursor
        /// stays free and the next click asks again; nothing is logged.
        /// </summary>
        public void RequestCursorLock()
        {
            if (!InputEnabled)
            {
                return;
            }
            _activity.Resume();
            if (!CursorLock.Locked)
            {
                CursorLock.Request();
            }
        }

        private void OnPause(InputAction.CallbackContext _)
        {
            _gamepad = false;
            ReleaseCursor();
        }

        private void ApplyRotation()
        {
            transform.rotation = Quaternion.Euler(0f, _yaw * Mathf.Rad2Deg, 0f);
            if (Eye != null && !Driven)
            {
                Eye.transform.localRotation = Quaternion.Euler(_pitch * Mathf.Rad2Deg, 0f, 0f);
            }
        }
    }
}

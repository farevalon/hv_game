#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace HvGame.Game
{
    /// <summary>
    /// The camera mode and the worker model of the player (T-265, web/js/controls.js and web/js/player.js): third
    /// person over the shoulder by default, as on /play/, V (the ToggleView action) switches to first person and back.
    /// In third person the camera is pulled in when a wall or the fence is between the pivot and the camera (a ray from
    /// the pivot; <see cref="ThirdPersonCamera.Distance"/> takes the hit distance). The worker is v1's model
    /// (<c>Resources/Models/Worker.glb</c>, CC0, imported by glTFast) with its idle / walk / run clips blended by speed
    /// (<see cref="WorkerBlend"/>, played through a PlayableGraph, so no Animator Controller asset is needed); if the
    /// model is not there, a primitive worker (capsule body, sphere head, v1's yellow hard hat) stands in. The model
    /// is hidden in first person. Display only: <c>Game</c> still gets the feet x/z and elevation from
    /// <see cref="FirstPersonPlayer"/>, never camera data.
    /// </summary>
    [RequireComponent(typeof(FirstPersonPlayer))]
    public sealed class PlayerView : MonoBehaviour
    {
        /// <summary>The worker model's path under <c>Assets/Resources</c> (the glb, without extension).</summary>
        public const string WorkerResource = "Models/Worker";

        /// <summary>The worker's height, metres (player.js:9 <c>WORKER_HEIGHT_M</c>).</summary>
        public const float WorkerHeight = 1.8f;

        /// <summary>The model's bind-pose height with the hard hat when its bounds are unusable, metres (player.js:239).</summary>
        public const float WorkerBindHeight = 1.86f;

        /// <summary>v1's hard hat colour (player.js:77 <c>COLOURS.helmet.hard_hat</c>), for the primitive worker.</summary>
        public static readonly Color32 HardHat = new Color32(0xf2, 0xc2, 0x00, 0xff);

        /// <summary>v1's work suit colour (player.js:76 <c>COLOURS.suit.work</c>), for the primitive worker.</summary>
        public static readonly Color32 Suit = new Color32(0x4a, 0x6f, 0xa5, 0xff);

        /// <summary>v1's skin colour (player.js:155), for the primitive worker.</summary>
        public static readonly Color32 Skin = new Color32(0xd9, 0xa0, 0x7a, 0xff);

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private readonly WorkerBlend _blend = new WorkerBlend();
        private readonly Dictionary<Color32, Material> _materials = new Dictionary<Color32, Material>();
        private readonly Dictionary<Color32, Material> _headMaterials = new Dictionary<Color32, Material>();
        // T-417: the fall of a run on the scene data, its materials that take soot, and what they show now.
        private readonly Dictionary<Material, (Color Own, bool Clothes)> _tinted = new Dictionary<Material, (Color, bool)>();
        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        private (double Soot, double Glow) _tint;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable?[] _clips = new AnimationClipPlayable?[3];
        // glTFast imports the glb's clips as legacy clips by default, which Playables reject: those play through the
        // legacy Animation component, one AnimationState per clip, with the same weights and speeds.
        private readonly AnimationState?[] _states = new AnimationState?[3];
        private Animation? _animation;
        // T-275: the electrocution (player.js animateModelElectrocution): seconds since it, null when alive.
        private double? _electrocuted;
        private AnimationState? _shock;
        private AnimationState? _death;
        private string? _poseClip;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private AnimationClip[] _allClips = Array.Empty<AnimationClip>();
        private readonly List<AnimationClip> _fullClips = new List<AnimationClip>(); // our copies (KeyEveryBone)
        // The skeleton's pose before any clip: the Death clip moves bones the idle/walk/run clips never key (the root),
        // and legacy animation leaves unkeyed bones where the last clip put them, so the respawn restores this pose.
        private (Transform Bone, Vector3 Position, Quaternion Rotation, Vector3 Scale)[] _restPose =
            Array.Empty<(Transform, Vector3, Quaternion, Vector3)>();

        /// <summary>
        /// The names of the clips playing now with a weight above zero (legacy path); only Idle/Walk/Run may appear, never
        /// the glb's Death or others (the worker fell over while its default clip played, T-273).
        /// </summary>
        public IReadOnlyList<string> PlayingClips
        {
            get
            {
                var names = new List<string>();
                if (_animation != null)
                {
                    foreach (AnimationState state in _animation)
                    {
                        if (state.enabled && state.weight > 0f)
                        {
                            names.Add(state.name);
                        }
                    }
                }
                return names;
            }
        }
        private PlayerActions? _actions;
        private Vector3 _lastFeet;
        private float _speed;

        /// <summary>The player this view belongs to.</summary>
        public FirstPersonPlayer Player { get; private set; } = null!;

        /// <summary>The current camera mode.</summary>
        public ViewMode View { get; private set; } = ViewMode.Third;

        /// <summary>False forces first person and V cannot switch back (VR, controls.js <c>allowThirdPerson</c>).</summary>
        public bool AllowThirdPerson { get; set; } = true;

        /// <summary>False in a headset: only the player moves the view there, also in a fall.</summary>
        public bool MovesEye { get; set; } = true;

        /// <summary>The worker model (the glb's instance, or the primitive stand-in).</summary>
        public GameObject? Model { get; private set; }

        /// <summary>True if <see cref="Model"/> is v1's worker from the glb, false for the primitive stand-in.</summary>
        public bool ModelFromGlb { get; private set; }

        /// <summary>The names of the clips found for idle, walk and run (null where the model has none).</summary>
        public IReadOnlyList<string?> ClipNames => _clipNames;

        private readonly string?[] _clipNames = new string?[3];

        private bool _hidden;

        /// <summary>The player is somewhere they cannot be seen: in the van during a storm (T-450). Neither the worker nor the hand shows.</summary>
        public bool Hidden
        {
            get => _hidden;
            set
            {
                if (_hidden != value)
                {
                    _hidden = value;
                    ShowModel();
                }
            }
        }

        private void ShowModel()
        {
            var show = View == ViewMode.Third && !_hidden;
            if (Model == null || Model.activeSelf == show)
            {
                return;
            }
            Model.SetActive(show);
            if (show)
            {
                WakeClips();
            }
        }

        // Unity stops the clips of an object that is switched off and leaves them off when it comes back (T-483): the worker glided in one pose
        // after first person or the van. The states are looked up again; SetWeight switches them on.
        private void WakeClips()
        {
            if (_animation == null)
            {
                return;
            }
            for (var i = 0; i < _states.Length; i++)
            {
                if (_clipNames[i] is { } name && _animation[name] is { } state)
                {
                    _states[i] = Loops(state);
                }
            }
            _shock = OneShotState(_animation, WorkerBlend.ShockClip, WrapMode.Loop);
            _death = OneShotState(_animation, WorkerBlend.DeathClip, WrapMode.ClampForever);
            _poseClip = null; // the slice's electrocution starts its clip again
        }

        /// <summary>
        /// Holds every bone in every clip (T-495, the desktop game). The file's idle clip does not name the feet, the hips and the hands' roots: version 3 blends
        /// them back to the model's rest, but Unity leaves them where the last step had them, so after a stop the shoes were drawn out to the legs, up
        /// to twice as long. Copies of the clips get the rest pose as constant curves for the bones that only the others move.
        /// </summary>
        internal void KeyEveryBone()
        {
            if (_animation == null)
            {
                return;
            }
            var names = new[] { WorkerBlend.IdleClip, WorkerBlend.WalkClip, WorkerBlend.RunClip, WorkerBlend.ShockClip, WorkerBlend.DeathClip };
            var clips = _allClips.Where(c => c.legacy && names.Any(n => WorkerBlend.IsClip(c.name, n))).ToArray();
            var moves = clips.Select(Moves).ToArray();
            for (var c = 0; c < clips.Length; c++)
            {
                var full = Instantiate(clips[c]);
                full.name = clips[c].name;
                for (var b = 0; b < _restPose.Length; b++)
                {
                    var (bone, at, turn, _) = _restPose[b];
                    if (!moves[c][b].Turns && moves.Any(m => m[b].Turns))
                    {
                        Hold(full, bone, "localRotation", (".x", turn.x), (".y", turn.y), (".z", turn.z), (".w", turn.w));
                    }
                    if (!moves[c][b].Goes && moves.Any(m => m[b].Goes))
                    {
                        Hold(full, bone, "localPosition", (".x", at.x), (".y", at.y), (".z", at.z));
                    }
                }
                _fullClips.Add(full);
                _allClips[Array.IndexOf(_allClips, clips[c])] = full;
                if (_animation.clip == clips[c])
                {
                    _animation.clip = full;
                }
                if (_animation.GetClip(full.name) != null)
                {
                    _animation.RemoveClip(full.name);
                }
                _animation.AddClip(full, full.name);
            }
            ToRest();
            WakeClips();
            SetWeight(0, 1f);

            // Which bones the clip turns and moves: those that do not stay where they are put.
            (bool Turns, bool Goes)[] Moves(AnimationClip clip)
            {
                var put = _restPose.Select(r =>
                {
                    (r.Bone.localPosition, r.Bone.localRotation) = (r.Position + Vector3.one, r.Rotation * Quaternion.Euler(40, 50, 60));
                    return (r.Bone.localPosition, r.Bone.localRotation);
                }).ToArray();
                clip.SampleAnimation(_animation!.gameObject, 0);
                return _restPose.Select((r, i) => (!r.Bone.localRotation.Equals(put[i].localRotation), !r.Bone.localPosition.Equals(put[i].localPosition))).ToArray();
            }

            void Hold(AnimationClip clip, Transform bone, string what, params (string Part, float Value)[] parts)
            {
                var path = bone.name;
                for (var up = bone.parent; up != _animation!.transform; up = up.parent)
                {
                    path = $"{up.name}/{path}";
                }
                foreach (var (part, value) in parts)
                {
                    clip.SetCurve(path, typeof(Transform), what + part, AnimationCurve.Constant(0, clip.length, value));
                }
            }
        }

        private void ToRest()
        {
            foreach (var (bone, position, rotation, scale) in _restPose)
            {
                if (bone != null)
                {
                    (bone.localPosition, bone.localRotation, bone.localScale) = (position, rotation, scale);
                }
            }
        }

        private static AnimationState Loops(AnimationState state)
        {
            state.wrapMode = WrapMode.Loop;
            state.blendMode = AnimationBlendMode.Blend;
            state.weight = 0f;
            state.enabled = true;
            return state;
        }

        /// <summary>True while the worker model is shown (third person).</summary>
        public bool ModelVisible => Model != null && Model.activeSelf;

        /// <summary>The distance from the pivot the third-person camera was put at in the last placement, metres.</summary>
        public float CameraDistance { get; private set; }

        /// <summary>The point the camera orbits (world): <see cref="ThirdPersonCamera.PivotHeight"/> above the feet.</summary>
        public Vector3 Pivot => transform.position + Vector3.up * (ThirdPersonCamera.PivotHeight + Player.Elevation);

        /// <summary>Called with the new mode after <see cref="SetView"/> or <see cref="Toggle"/>.</summary>
        public event Action<ViewMode>? Changed;

        /// <summary>The console line when the view changes (the CI play-through reads it for its "V" step).</summary>
        public static string ViewLine(ViewMode view) => view == ViewMode.First ? "[Player] view first" : "[Player] view third";

        /// <summary>Adds the view to <paramref name="player"/>: builds the worker, starts in third person.</summary>
        public static PlayerView Attach(FirstPersonPlayer player)
        {
            var view = player.gameObject.AddComponent<PlayerView>();
            view.Init(player);
            return view;
        }

        /// <summary>Sets the mode (third person only if allowed), shows or hides the model and places the camera.</summary>
        public ViewMode SetView(ViewMode view)
        {
            var next = view == ViewMode.Third && AllowThirdPerson ? ViewMode.Third : ViewMode.First;
            var changed = next != View;
            View = next;
            ShowModel();
            Place();
            if (changed)
            {
                Debug.Log(ViewLine(View));
                Changed?.Invoke(View);
            }
            return View;
        }

        /// <summary>V: the other mode (controls.js <c>toggleView</c>).</summary>
        public ViewMode Toggle() => SetView(ThirdPersonCamera.Next(View, AllowThirdPerson));

        /// <summary>
        /// Puts the camera for the mode: at the eye in first person; in third person at the shoulder offset, pulled in
        /// by the nearest obstacle on the ray from the pivot (triggers and the player's own colliders do not count).
        /// Called every LateUpdate, after the player moved and turned; tests call it directly.
        /// </summary>
        public void Place()
        {
            var eye = Player.Eye;
            if (eye == null)
            {
                return;
            }
            var elapsed = FallSeconds;
            if (elapsed >= 0 && Fall != null)
            {
                PlaceFallen(eye, Fall, elapsed);
                return;
            }
            if (!MovesEye)
            {
                CameraDistance = 0f;
                return;
            }
            var pitch = Player.Pitch;
            float? hit = null;
            if (View == ViewMode.Third)
            {
                var (dx, dy, dz) = ThirdPersonCamera.Direction(pitch);
                var direction = transform.TransformDirection(new Vector3(dx, dy, dz));
                hit = NearestObstacle(Pivot, direction, ThirdPersonCamera.MaxDistance);
            }
            var (x, y, z) = ThirdPersonCamera.LocalPosition(View, pitch, hit);
            eye.transform.localPosition = new Vector3(x, y + Player.Elevation, z);
            if (Model != null && Player.Mover != null)
            {
                Model.transform.localPosition = Vector3.up * Player.Elevation + Stand; // on a ladder
            }
            CameraDistance = View == ViewMode.Third ? ThirdPersonCamera.Distance(pitch, hit) : 0f;
        }

        private float? NearestObstacle(Vector3 origin, Vector3 direction, float max)
        {
            var count = Physics.RaycastNonAlloc(origin, direction, _hits, max, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float? nearest = null;
            for (var i = 0; i < count; i++)
            {
                var h = _hits[i];
                if (h.collider.transform.IsChildOf(transform))
                {
                    continue; // the player's own capsule (and any part of the model)
                }
                if (nearest == null || h.distance < nearest)
                {
                    nearest = h.distance;
                }
            }
            return nearest;
        }

        private void Init(FirstPersonPlayer player)
        {
            Player = player;
            _lastFeet = transform.position;
            Model = LoadWorker() ?? BuildPrimitiveWorker();
            Model.transform.SetParent(transform, false);
            _actions = player.Actions;
            if (_actions != null)
            {
                _actions.ToggleView.performed += OnToggleView;
            }
            ShowModel();
            Place();
            if (GameRunner.Current is { } runner)
            {
                _subscriptions.Add(runner.Events.On(GameEventNames.Electrocuted, e =>
                {
                    if (Player.Mover != null)
                    {
                        Fell(e.Arg<ElectrocutionInfo>(0).Point, false);
                        return;
                    }
                    Electrocute();
                }));
                if (Player.Mover != null)
                {
                    _subscriptions.Add(runner.Events.On(GameEventNames.Burned, e => Fell(e.Arg<BurnInfo>(0).Point, true)));
                    FallClock = () => runner.Game is { } game
                        ? game.Dying ? HvGame.Rules.Game.DeathSeconds - game.DeathTime : game.GameOver ? HvGame.Rules.Game.DeathSeconds : -1
                        : -1;
                }
                _subscriptions.Add(runner.Events.On(GameEventNames.Respawn, _ => Revive()));
            }
        }

        /// <summary>How the worker falls now (T-417, a run on the scene data only), or null while they stand.</summary>
        public FallPlan? Fall { get; private set; }

        /// <summary>The clothes burn: the fall is that of C11, not of an electrocution.</summary>
        public bool Burning { get; private set; }

        /// <summary>Seconds since the start of the rules' sequence, below 0 outside it. After the last life it stays at the end.</summary>
        public Func<double> FallClock { get; set; } = () => -1;

        /// <summary>Seconds into the fall, below 0 while the worker stands.</summary>
        public double FallSeconds => Fall != null ? FallClock() : -1;

        /// <summary>
        /// The worker falls away from <paramref name="point"/> (the live part or the flames, in the pool's axes) to where there is room among the
        /// run's footprints. The rules' position stays.
        /// </summary>
        public void Fell(Vec3 point, bool burning)
        {
            var yaw = Player.Yaw + Math.PI; // version 3's 0 looks along -z, the pool's heading along +z
            var facing = FallPlan.AngleTo(Player.FeetX, Player.FeetZ, yaw, point.X, point.Z);
            Fall = FallPlan.For(Player.Mover!, yaw, facing, Player.Elevation);
            Burning = burning;
        }

        /// <summary>
        /// Where a bone of the worker is. In first person the model is hidden and no clip moves its bones: then, and without the model, it is
        /// <paramref name="height"/> metres above the place where the body is.
        /// </summary>
        public Vector3 BoneAt(string bone, float height)
        {
            if (Model == null)
            {
                return transform.position + Vector3.up * (height + Player.Elevation);
            }
            if (!_bones.TryGetValue(bone, out var found))
            {
                var plain = SceneData.CasualtyRig.Plain(bone);
                found = _bones[bone] = Model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => SceneData.CasualtyRig.Plain(t.name) == plain) ?? Model.transform;
            }
            return Model.activeInHierarchy && found != Model.transform ? found.position : Model.transform.position + Vector3.up * height;
        }

        // Version 3's frame of the player looks along -z, Unity's along +z: z and the turns about up change their sign.
        private void PlaceFallen(Camera eye, FallPlan plan, double elapsed)
        {
            var reduced = ElectrocutionPanel.ReduceFlash;
            var first = View == ViewMode.First;
            var move = Burning ? BurnLook.Camera(elapsed, plan, first, reduced) : ElectrocutionLook.Camera(elapsed, plan, first, reduced);
            var pitch = (float)move.Towards(Player.Pitch, -move.Pitch);
            var turn = Quaternion.AngleAxis(-(float)move.Towards(0, move.Yaw) * Mathf.Rad2Deg, Vector3.up);
            var view = turn * Quaternion.AngleAxis(pitch * Mathf.Rad2Deg, Vector3.right);
            var pivot = new Vector3((float)move.Towards(0, move.Pivot.X),
                Player.Elevation + (float)move.Towards(ThirdPersonCamera.PivotHeight, move.Pivot.Y), -(float)move.Towards(0, move.Pivot.Z));
            var at = pivot + view * new Vector3((float)move.ShakeX, (float)move.ShakeY, 0f);
            if (first)
            {
                at += view * Vector3.up * (PlayerMotion.EyeHeight - ThirdPersonCamera.PivotHeight);
                CameraDistance = 0f;
            }
            else
            {
                var pullOut = (float)move.PullOut;
                var (dx, dy, dz) = ThirdPersonCamera.Direction(pitch, pullOut);
                var direction = turn * new Vector3(dx, dy, dz);
                var hit = NearestObstacle(transform.TransformPoint(pivot), transform.TransformDirection(direction), ThirdPersonCamera.FullDistance(pullOut));
                CameraDistance = ThirdPersonCamera.Distance(pitch, hit, pivot.y, pullOut);
                at += direction * CameraDistance;
            }
            if (MovesEye)
            {
                eye.transform.localPosition = at;
                eye.transform.localRotation = view * Quaternion.AngleAxis((float)move.Roll * Mathf.Rad2Deg, Vector3.forward);
            }

            var body = Burning ? BurnLook.Body(elapsed, plan) : ElectrocutionLook.Body(elapsed, plan, reduced);
            if (Model != null)
            {
                var lies = Quaternion.AngleAxis(-(float)body.Yaw * Mathf.Rad2Deg, Vector3.up)
                    * Quaternion.AngleAxis((float)body.Roll * Mathf.Rad2Deg, Vector3.forward);
                var axis = Vector3.up * (float)BurnLook.AxisM; // the lying body rolls around it
                Model.transform.localRotation = lies;
                Model.transform.localPosition = new Vector3((float)body.Offset.X, Player.Elevation + (float)body.Offset.Y, -(float)body.Offset.Z)
                    + axis - lies * (axis - Stand);
            }
            Tint(body.Soot, body.Glow);
        }

        // Shock and collapse at the rules' time, so that a pause holds them too.
        private void AnimateFall(FallPlan plan, double elapsed)
        {
            var body = Burning ? BurnLook.Body(elapsed, plan) : ElectrocutionLook.Body(elapsed, plan, ElectrocutionPanel.ReduceFlash);
            for (var i = 0; i < 3; i++)
            {
                SetWeight(i, 0f);
            }
            _poseClip = body.Collapse < 1 ? WorkerBlend.ShockClip : WorkerBlend.DeathClip;
            Hold(_shock, (float)(1 - body.Collapse), s => (float)(body.ShockSeconds % s.length));
            Hold(_death, (float)body.Collapse, s => (float)Math.Min(body.CollapseSeconds, s.length));
        }

        private static void Hold(AnimationState? state, float weight, Func<AnimationState, float> time)
        {
            if (state != null)
            {
                state.enabled = true;
                state.weight = weight;
                state.speed = 0f;
                state.time = time(state);
            }
        }

        // Soot on the clothes and the blue glow of the arc on everything, as the colours of the worker's own materials.
        private void Tint(double soot, double glow)
        {
            if (_tint == (soot, glow))
            {
                return;
            }
            _tint = (soot, glow);
            foreach (var pair in _tinted)
            {
                var (own, clothes) = pair.Value;
                var dirty = clothes ? Color.Lerp(own, Soot, 0.7f * (float)soot) : own;
                pair.Key.color = Color.Lerp(dirty, Glow, (float)(glow * ElectrocutionLook.BodyGlow));
            }
        }

        private static readonly Color Soot = new Color32(0x1c, 0x1a, 0x18, 0xff), Glow = new Color32(0x9f, 0xd0, 0xff, 0xff);

        /// <summary>The name of the electrocution clip playing now (shock, then death), or null while alive.</summary>
        public string? ElectrocutionPose => _poseClip;

        /// <summary>Starts the electrocution: the shock clip, then the death clip, held until the respawn.</summary>
        public void Electrocute()
        {
            _electrocuted = 0;
            _poseClip = null;
        }

        /// <summary>Back to the idle/walk/run blend (the respawn at the station approach).</summary>
        public void Revive()
        {
            _electrocuted = null;
            _poseClip = null;
            if (Fall != null)
            {
                Fall = null;
                Tint(0, 0);
                if (Model != null)
                {
                    Model.transform.localPosition = Stand;
                    Model.transform.localRotation = Quaternion.identity;
                }
                if (Player.Eye != null && MovesEye)
                {
                    Player.Eye.transform.localRotation = Quaternion.Euler(Player.Pitch * Mathf.Rad2Deg, 0f, 0f);
                }
            }
            foreach (var state in new[] { _shock, _death })
            {
                if (state != null)
                {
                    state.enabled = false;
                    state.weight = 0f;
                }
            }
            ToRest();
            _animation?.Sample(); // the idle/walk/run blend takes the restored skeleton from here
        }

        private bool AnimateElectrocution(float dt)
        {
            if (_electrocuted is not double seconds)
            {
                return false;
            }
            _electrocuted = seconds + dt;
            SetWeight(0, 0f);
            SetWeight(1, 0f);
            SetWeight(2, 0f);
            var clip = WorkerBlend.ElectrocutionClip(seconds);
            if (clip == _poseClip)
            {
                return true;
            }
            _poseClip = clip;
            var (on, off) = clip == WorkerBlend.ShockClip ? (_shock, _death) : (_death, _shock);
            if (off != null)
            {
                off.enabled = false;
                off.weight = 0f;
            }
            if (on != null)
            {
                on.time = 0f;
                on.speed = clip == WorkerBlend.ShockClip ? WorkerBlend.ShockTimeScale : WorkerBlend.DeathTimeScale;
                on.weight = 1f;
                on.enabled = true;
            }
            return true;
        }

        // main.js keydown KeyV: not while an overlay is open (InputEnabled is false then, and during the death sequence).
        private void OnToggleView(InputAction.CallbackContext _)
        {
            if (Player.InputEnabled)
            {
                Toggle();
            }
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            var feet = transform.position;
            if (dt > 0f)
            {
                var moved = new Vector2(feet.x - _lastFeet.x, feet.z - _lastFeet.z).magnitude;
                // A respawn teleports the feet: not a run. Eased so one long frame does not jerk the blend.
                var speed = moved / dt > PlayerMotion.RunSpeed * 2 ? 0f : moved / dt;
                _speed += (speed - _speed) * Mathf.Min(1f, dt * 12f);
            }
            _lastFeet = feet;
            Animate(dt);
            Place();
        }

        private void OnDestroy()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            if (_actions != null)
            {
                _actions.ToggleView.performed -= OnToggleView;
                _actions = null;
            }
            foreach (var clip in _fullClips)
            {
                SiteBuilder.DestroyNow(clip);
            }
            _fullClips.Clear();
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
            foreach (var material in _materials.Values.Concat(_headMaterials.Values))
            {
                SiteBuilder.DestroyNow(material);
            }
            _materials.Clear();
            _headMaterials.Clear();
        }

        private void Animate(float dt)
        {
            if (!_graph.IsValid() && _states[0] == null && _states[1] == null)
            {
                return;
            }
            var elapsed = FallSeconds;
            if (elapsed >= 0 && Fall != null)
            {
                AnimateFall(Fall, elapsed);
                return;
            }
            if (AnimateElectrocution(dt))
            {
                return;
            }
            _blend.Update(_speed, dt);
            var walk = _blend.Walk + (_clips[2] == null && _states[2] == null ? _blend.Run : 0f);
            SetWeight(0, _blend.Idle);
            SetWeight(1, walk);
            SetWeight(2, _blend.Run);
            SetSpeed(0, FirmFeet ? WorkerBlend.IdlePace : 1f);
            SetSpeed(1, FirmFeet ? WorkerBlend.WalkPace(_speed) : WorkerBlend.WalkTimeScale(_speed));
            SetSpeed(2, FirmFeet ? WorkerBlend.RunPace(_speed) : WorkerBlend.RunTimeScale(_speed));
        }

        /// <summary>
        /// Where the model's origin is in the player's frame (T-483): version 3 puts the middle of the body on the player's place, the file has it
        /// ahead of its origin. Zero in version 2.
        /// </summary>
        internal Vector3 Stand { get; set; }

        /// <summary>For the log: how fast the feet move and what the legs do; the clip's time shows whether it runs.</summary>
        public string LegsLine()
        {
            static string Of(AnimationState? s) => s == null ? "none" : FormattableString.Invariant($"{s.weight:0.00} at {s.time:0.00} s{(s.enabled ? "" : " OFF")}");
            return FormattableString.Invariant($"[Player] legs {_speed:0.0} m/s, idle {Of(_states[0])}, walk {Of(_states[1])}, run {Of(_states[2])}");
        }

        /// <summary>The clips play as fast as the feet move over the ground (T-481, the desktop game's <see cref="WorkerView"/>).</summary>
        internal bool FirmFeet { get; set; }

        private void SetSpeed(int input, float speed)
        {
            _clips[input]?.SetSpeed(speed);
            if (_states[input] != null)
            {
                _states[input]!.speed = speed;
            }
        }

        /// <summary>The legs walk or run backwards in this frame (T-422; <see cref="WorkerView"/> turns them there).</summary>
        internal void StepBackwards()
        {
            foreach (var state in new[] { _states[1], _states[2] })
            {
                if (state != null)
                {
                    state.speed = -Mathf.Abs(state.speed);
                }
            }
        }

        private void SetWeight(int input, float weight)
        {
            if (_clips[input] != null)
            {
                _mixer.SetInputWeight(input, weight);
            }
            if (_states[input] != null)
            {
                _states[input]!.enabled = true; // whatever has stopped it (T-483)
                _states[input]!.weight = weight;
            }
        }

        /// <summary>v1's worker from the glb (null if it is not imported, e.g. glTFast missing).</summary>
        private GameObject? LoadWorker()
        {
            var prefab = Resources.Load<GameObject>(WorkerResource);
            if (prefab == null)
            {
                Debug.LogWarning($"[Player] worker model Resources/{WorkerResource} not found; using the primitive worker");
                return null;
            }
            var model = Instantiate(prefab);
            model.name = "Worker";
            ModelFromGlb = true;
            // Scaled to 1.8 m, as player.js (the bind pose with the hard hat is about 1.86 m).
            var bounds = new Bounds();
            var first = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (first)
                {
                    bounds = r.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            var height = !first && bounds.size.y > 1f && bounds.size.y < 3f ? bounds.size.y : WorkerBindHeight;
            model.transform.localScale *= WorkerHeight / height;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer skinned)
                {
                    skinned.updateWhenOffscreen = true; // player.js: the bind-pose bounds do not follow the clips
                }
                Recolour(r);
            }
            foreach (var c in model.GetComponentsInChildren<Collider>(true))
            {
                SiteBuilder.DestroyNow(c); // display only: the CharacterController is the body
            }
            SetUpClips(model);
            return model;
        }

        // The glb's materials use glTFast's shader graphs; the worker is drawn with the project's URP greybox material
        // in each material's base colour instead (one shader for the whole scene, as the greybox site; T-260).
        private void Recolour(Renderer renderer)
        {
            var shared = renderer.sharedMaterials;
            var changed = false;
            var head = renderer.name.Contains("Head");
            for (var i = 0; i < shared.Length; i++)
            {
                var m = shared[i];
                if (m == null)
                {
                    continue;
                }
                if (SiteBuilder.BaseColourOf(m) is not { } c)
                {
                    continue;
                }
                var copy = SiteBuilder.MaterialFor(c, head ? _headMaterials : _materials);
                if (copy != null)
                {
                    _tinted[copy] = (c, !head && m.name != "Skin");
                    shared[i] = copy;
                    changed = true;
                }
            }
            if (changed)
            {
                renderer.sharedMaterials = shared;
            }
        }

        private void SetUpClips(GameObject model)
        {
            var clips = Resources.LoadAll<AnimationClip>(WorkerResource);
            _allClips = clips;
            var wanted = new[] { WorkerBlend.IdleClip, WorkerBlend.WalkClip, WorkerBlend.RunClip };
            var found = new AnimationClip?[3];
            foreach (var clip in clips)
            {
                for (var i = 0; i < wanted.Length; i++)
                {
                    if (found[i] == null && WorkerBlend.IsClip(clip.name, wanted[i]))
                    {
                        found[i] = clip;
                        _clipNames[i] = clip.name;
                    }
                }
            }
            if (found[0] == null && found[1] == null)
            {
                Debug.LogWarning("[Player] worker model has no Idle or Walk clip; it stands still");
                return;
            }
            if ((found[0] ?? found[1])!.legacy)
            {
                SetUpLegacyClips(model, found);
                return;
            }
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null)
            {
                animator = model.AddComponent<Animator>();
            }
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            _graph = PlayableGraph.Create("Worker");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, found.Length);
            for (var i = 0; i < found.Length; i++)
            {
                if (found[i] is { } clip)
                {
                    var playable = AnimationClipPlayable.Create(_graph, clip);
                    _graph.Connect(playable, 0, _mixer, i);
                    _clips[i] = playable;
                }
            }
            var output = AnimationPlayableOutput.Create(_graph, "Worker", animator);
            output.SetSourcePlayable(_mixer);
            SetWeight(0, 1f);
            _graph.Play();
        }

        /// <summary>A switched-off state for an electrocution clip of the glb (null if the clip is missing).</summary>
        private AnimationState? OneShotState(Animation animation, string name, WrapMode wrap)
        {
            var clip = _allClips.FirstOrDefault(c => c.legacy && WorkerBlend.IsClip(c.name, name));
            if (clip == null)
            {
                return null;
            }
            if (animation.GetClip(clip.name) == null)
            {
                animation.AddClip(clip, clip.name);
            }
            var state = animation[clip.name];
            state.wrapMode = wrap;
            state.blendMode = AnimationBlendMode.Blend;
            state.layer = 1; // above the idle/walk/run blend
            state.weight = 0f;
            state.enabled = false;
            return state;
        }

        /// <summary>Legacy clips (glTFast's default import): the Animation component blends them by weight.</summary>
        private void SetUpLegacyClips(GameObject model, AnimationClip?[] found)
        {
            var animation = model.GetComponentInChildren<Animation>();
            if (animation == null)
            {
                animation = model.AddComponent<Animation>();
            }
            // glTFast's import already plays its default clip, the glb's first (CharacterArmature|Death), in a loop, so
            // the worker kept falling over in the player: stop it and switch off every state but Idle/Walk/Run.
            animation.playAutomatically = false;
            animation.Stop();
            animation.clip = found[0] ?? found[1];
            foreach (AnimationState other in animation)
            {
                other.enabled = false;
                other.weight = 0f;
            }
            animation.cullingType = AnimationCullingType.AlwaysAnimate;
            _animation = animation;
            _restPose = model.GetComponentsInChildren<Transform>().Where(t => t != model.transform) // the root is placed by Place()
                .Select(t => (t, t.localPosition, t.localRotation, t.localScale)).ToArray();
            _shock = OneShotState(animation, WorkerBlend.ShockClip, WrapMode.Loop);
            _death = OneShotState(animation, WorkerBlend.DeathClip, WrapMode.ClampForever);
            for (var i = 0; i < found.Length; i++)
            {
                if (found[i] is { } clip && clip.legacy)
                {
                    if (animation.GetClip(clip.name) == null)
                    {
                        animation.AddClip(clip, clip.name);
                    }
                    _states[i] = Loops(animation[clip.name]);
                }
            }
            SetWeight(0, 1f);
        }

        /// <summary>The stand-in when the glb is missing: capsule body, sphere head, hard hat; no colliders.</summary>
        private GameObject BuildPrimitiveWorker()
        {
            ModelFromGlb = false;
            var root = new GameObject("Worker (primitive)");
            Part(root, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.8f, 0f), new Vector3(0.45f, 0.75f, 0.3f), Suit);
            Part(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.6f, 0f), Vector3.one * 0.24f, Skin);
            Part(root, PrimitiveType.Sphere, "Hard hat", new Vector3(0f, 1.68f, 0f), new Vector3(0.28f, 0.16f, 0.3f),
                HardHat);
            return root;
        }

        private void Part(GameObject root, PrimitiveType type, string name, Vector3 position, Vector3 scale,
            Color32 colour)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            SiteBuilder.DestroyNow(go.GetComponent<Collider>());
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var material = SiteBuilder.MaterialFor(colour, _materials);
            if (material != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = material;
            }
        }
    }
}

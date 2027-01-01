#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;
using Point = System.Numerics.Vector3;
using Turn = System.Numerics.Quaternion;

namespace HvGame.Game
{
    /// <summary>
    /// The worker of the desktop version (T-422), on top of <see cref="PlayerView"/>, which plays the clips: the rounded model in the clothes and
    /// equipment worn, the face shield, the tool in the closed right hand with its change, the short animations on the rules' events and
    /// the hands over the face while the clothes burn; <see cref="HandView"/> is the same hand in first person. Version 3's <c>WorkerModel</c>,
    /// <c>WorkerRig</c> and <c>WorkerLife</c>. Only a picture: no rules, no colliders. It runs after PlayerView and before
    /// <see cref="SceneEffects"/>, which asks where the bones are.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class WorkerView : MonoBehaviour
    {
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private IReadOnlyList<WorkerMeshes.Part> _parts = Array.Empty<WorkerMeshes.Part>();
        private readonly WorkerBlend _blend = new WorkerBlend();
        private readonly ToolSwap _swap = new ToolSwap();
        private readonly Dictionary<string, WorkerClip> _clips = new Dictionary<string, WorkerClip>();
        private PlayerView _view = null!;
        private HvGame.Rules.Game _game = null!;
        private Func<bool> _running = () => true;
        private Func<MoodRun?> _mood = () => null;
        private MeshRenderer? _bottle;
        private int _abdomen = -1;
        private WorkerMaterials _materials = null!;
        private WorkerPose? _pose;
        private WorkerLook? _look;
        private WorkerHold? _raised, _carried;
        private (double X, double Z)? _stood;
        private float _speed, _bounce;

        // The skeleton: what the clips gave each bone, and what this component made of it. A bone that no clip has touched since still has the
        // second: the next frame then starts from the first again, else a turn would add up.
        private (Transform Left, Transform Right)? _feet;
        private Transform[] _bones = Array.Empty<Transform>();
        private Quaternion[] _clean = Array.Empty<Quaternion>(), _wrote = Array.Empty<Quaternion>();
        private Vector3[] _cleanAt = Array.Empty<Vector3>(), _wroteAt = Array.Empty<Vector3>();
        private Turn[] _local = Array.Empty<Turn>();

        /// <summary>The short animation running.</summary>
        public WorkerMoves Moves { get; private set; } = new WorkerMoves();

        /// <summary>The turned legs, breathing and shifting weight.</summary>
        public WorkerMotion Motion { get; private set; } = new WorkerMotion();

        /// <summary>The first-person hand.</summary>
        public HandView Hand { get; private set; } = null!;

        /// <summary>The tool in the worker's hand (null without the model).</summary>
        public MeshRenderer? Tool { get; private set; }

        /// <summary>The face shield (null without the model).</summary>
        public MeshRenderer? Visor { get; private set; }

        /// <summary>Dust mask and goggles on the head, only in a run with volcanic ash (T-457).</summary>
        public MeshRenderer? Mask { get; private set; }

        /// <summary>
        /// Where the extinguisher in the hand sprays from, or null without one. In first person the drawn tool is small and near the eye: the place is
        /// where one of real size would be seen at the same point of the picture.
        /// </summary>
        public Vector3? Nozzle
        {
            get
            {
                if (HandTools.Nozzle(_look?.Tool) is not { } nozzle)
                {
                    return null;
                }
                if (Hand.Tool != null)
                {
                    var eye = _view.Player.Eye!.transform.position;
                    return eye + (Hand.OfTool(Unity(nozzle)) - eye) / (float)HandTools.ViewScale;
                }
                return Tool != null && Tool.gameObject.activeInHierarchy ? Tool.transform.TransformPoint(Unity(nozzle)) : (Vector3?)null;
            }
        }

        /// <summary>
        /// The heights of the drawn ankles over the feet's level, metres (T-471: a step sounds when one comes down), or null while the worker is not drawn
        /// (first person): Unity does not animate what is hidden.
        /// </summary>
        public (double Left, double Right)? Ankles => _feet is { } feet && _view.ModelVisible
            ? (transform.InverseTransformPoint(feet.Left.position).y, transform.InverseTransformPoint(feet.Right.position).y) : ((double, double)?)null;

        /// <summary>How far the drawn left foot is ahead of the right one, metres (T-471); null if he is not drawn walking.</summary>
        public double? Stride => _feet is { } feet && _view.ModelVisible && _blend.Idle < 0.5f && _blend.Run < 0.5f
            ? transform.InverseTransformPoint(feet.Left.position).z - transform.InverseTransformPoint(feet.Right.position).z : (double?)null;

        /// <summary>For the pictures: mood and short animations hold their moment, but for the steps of a walk.</summary>
        internal bool Still { get; set; }

        /// <summary>The bottle he drinks from is seen.</summary>
        public bool Drinks => _bottle != null && _bottle.gameObject.activeSelf;

        /// <summary>What the worker wears and holds now.</summary>
        public WorkerLook? Look => _look;

        /// <summary>The rounded meshes and their renderers are in place.</summary>
        public bool Dressed => _parts.Count > 0;

        /// <summary>A point of version 3 (it looks along −z) in Unity.</summary>
        internal static Vector3 Unity(Point p) => new Vector3(p.X, p.Y, -p.Z);

        /// <summary>
        /// Dresses the worker of <paramref name="view"/> for <paramref name="game"/>; <paramref name="running"/> is false while a dialog
        /// holds the run; <paramref name="mood"/>: the worker's mood (T-471), or null.
        /// </summary>
        public static WorkerView Attach(PlayerView view, HvGame.Rules.Game game, GameEventHub events, Func<bool> running, Func<MoodRun?>? mood = null)
        {
            var worker = view.gameObject.AddComponent<WorkerView>();
            (worker._view, worker._game, worker._running) = (view, game, running);
            worker._mood = mood ?? worker._mood;
            view.FirmFeet = true;
            view.KeyEveryBone();
            worker.Build(); // before the model is moved: hands and head are measured where the file has them
            if (view.ModelFromGlb)
            {
                view.Stand = new Vector3(0, WorkerBlend.LiftM, -WorkerBlend.AheadM);
                view.Place();
            }
            worker.Wire(events);
            worker.Show(0);
            return worker;
        }

        private void Build()
        {
            _materials = new WorkerMaterials(WorkerMaterials.OfModel());
            WorkerMeshes.Arms? arms = null;
            if (_view.ModelFromGlb && _view.Model is { } model)
            {
                _parts = WorkerMeshes.PutOn(model);
                arms = Skeleton(model);
            }
            Hand = HandView.Under(_view.Player.Eye!.transform, _materials, arms);
        }

        // Finds the bones, reads the poses that are needed from the clips and hangs the tool and the face shield on.
        private WorkerMeshes.Arms? Skeleton(GameObject model)
        {
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var body = WorkerMeshes.SkinsOf(model, "Worker_Body").FirstOrDefault() ?? skins.FirstOrDefault();
            if (body == null || body.bones.Length == 0)
            {
                Debug.LogError("[Worker] the model has no bones: no tool in the hand");
                return null;
            }
            var found = body.bones.ToList();
            _bones = found.OrderBy(Depth).ToArray(); // parents first
            var armature = _bones[0].parent;
            var toFrame = transform.worldToLocalMatrix * armature.localToWorldMatrix;
            var binds = body.sharedMesh.bindposes;
            var bind = _bones.Select(b =>
            {
                var at = toFrame * binds[found.IndexOf(b)].inverse;
                return Bone(b, at.GetColumn(3), at.rotation);
            }).ToList();
            (_clean, _wrote, _local) = (new Quaternion[_bones.Length], new Quaternion[_bones.Length], new Turn[_bones.Length]);
            (_cleanAt, _wroteAt) = (new Vector3[_bones.Length], new Vector3[_bones.Length]);

            var rest = _bones.Select(b => (b.localPosition, b.localRotation)).ToArray();
            var animated = model.GetComponentsInChildren<Animation>(true);
            var player = animated.Length > 0 ? animated[0].gameObject : model; // the clips' paths start here
            var clips = Resources.LoadAll<AnimationClip>(PlayerView.WorkerResource);
            AnimationClip? Clip(string name) => clips.FirstOrDefault(c => WorkerBlend.IsClip(c.name, name));
            void Rest()
            {
                for (var i = 0; i < _bones.Length; i++)
                {
                    (_bones[i].localPosition, _bones[i].localRotation) = rest[i];
                }
            }
            foreach (WorkerMove move in Enum.GetValues(typeof(WorkerMove)))
            {
                if (WorkerMoves.ClipOf(move) is { } name && !_clips.ContainsKey(name) && Clip(name) is { } clip)
                {
                    _clips[name] = WorkerClip.Of(clip, player, _bones, Rest);
                }
            }
            Rest();
            Clip(WorkerBlend.IdleClip)?.SampleAnimation(player, 0);
            var idle = _bones.Select(b => Bone(b, transform.InverseTransformPoint(b.position), Quaternion.Inverse(transform.rotation) * b.rotation)).ToList();
            var idleTurns = _bones.Select(b => WorkerBones.Local(new Turn(b.localRotation.x, b.localRotation.y, b.localRotation.z, b.localRotation.w))).ToList();
            Rest();
            for (var i = 0; i < _bones.Length; i++)
            {
                (_clean[i], _wrote[i]) = (_bones[i].localRotation, _bones[i].localRotation);
                (_cleanAt[i], _wroteAt[i]) = (_bones[i].localPosition, _bones[i].localPosition);
            }

            _pose = new WorkerPose(bind);
            (Motion, Moves) = (_pose.Motion, _pose.Moves);
            int Index(string name) => Array.FindIndex(_bones, b => CasualtyRig.Plain(b.name) == name);
            if (Index("FootL") is var left && Index("FootR") is var right && left >= 0 && right >= 0)
            {
                _feet = (_bones[left], _bones[right]);
            }
            _abdomen = Index("Abdomen");
            if (Index("Head") is var head && head >= 0)
            {
                Visor = Hang("Face shield", _bones[head], Of(WorkerBones.ToUnity(bind[head].Turn)), Vector3.zero, _materials.Visor);
                Visor.GetComponent<MeshFilter>().sharedMesh = WorkerMeshes.Visor(bind[head].At);
                Visor.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (InAsh)
                {
                    Mask = Hang("Dust mask", _bones[head], Of(WorkerBones.ToUnity(bind[head].Turn)), Vector3.zero, _materials.Tool);
                    Mask.GetComponent<MeshFilter>().sharedMesh = WorkerMeshes.Mask(bind[head].At);
                    Mask.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            try
            {
                (_raised, _carried) = (new WorkerHold(idle, true), new WorkerHold(idle, false));
                _pose.Gestures = new WorkerGestures(idle, idleTurns);
            }
            catch (ArgumentException error)
            {
                Debug.LogError($"[Worker] {error.Message}: no tool in the hand");
                return null;
            }
            Tool = Hang("Tool", _bones[Index("WristR")], Quaternion.identity, Vector3.zero, _materials.Tool);
            // From the file's points (x mirrored in Unity) through the armature into version 3's frame of the worker.
            var turned = System.Numerics.Matrix4x4.Transpose(new System.Numerics.Matrix4x4(
                -toFrame.m00, toFrame.m01, toFrame.m02, toFrame.m03, -toFrame.m10, toFrame.m11, toFrame.m12, toFrame.m13,
                toFrame.m20, -toFrame.m21, -toFrame.m22, -toFrame.m23, 0, 0, 0, 1));
            var bones = found.Select(b => Array.IndexOf(_bones, b)).ToArray(); // the arms are made beside the main thread
            return WorkerMeshes.ArmsOf(grip => new WorkerHold(idle, true, grip), turned, bind, j => bones[j]);
        }

        private static int Depth(Transform bone) => bone.parent == null ? 0 : 1 + Depth(bone.parent);

        // A place and a turn in the player's frame, in version 3's axes.
        private RigBone Bone(Transform bone, Vector3 at, Quaternion turn) => new RigBone(bone.name, Array.IndexOf(_bones, bone.parent),
            WorkerBones.At(new Point(at.x, at.y, at.z)), WorkerBones.FromUnity(new Turn(turn.x, turn.y, turn.z, turn.w)));

        // Something with the player's axes and metres at `at` from a bone that has `turn` in the player's frame.
        private static MeshRenderer Hang(string name, Transform bone, Quaternion turn, Vector3 at, Material? material)
        {
            var thing = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(bone, false);
            Put(thing.transform, turn, at);
            var renderer = thing.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            thing.SetActive(false);
            return renderer;
        }

        private static void Put(Transform thing, Quaternion turn, Vector3 at)
        {
            var back = Quaternion.Inverse(turn);
            var unit = thing.parent.lossyScale.x;
            (thing.localPosition, thing.localRotation, thing.localScale) = (back * at / unit, back, Vector3.one / unit);
        }

        private void Wire(GameEventHub events)
        {
            void On(string name, Action<GameEvent> handler) => _subscriptions.Add(events.On(name, handler));
            On(GameEventNames.Vicinity, _ => Moves.Play(WorkerMove.Recoil));
            On(GameEventNames.Heat, _ => Moves.Play(WorkerMove.Recoil));
            On(GameEventNames.Outage, _ => Moves.Play(WorkerMove.LookAround));
            On(GameEventNames.Respawn, _ => Moves.Reset());
            On(GameEventNames.Electrocuted, _ => Moves.Reset()); // nothing runs over the collapse
            On(GameEventNames.Burned, _ => Moves.Reset());
            On(GameEventNames.Sound, e =>
            {
                if (e.Args[0] as string == "success")
                {
                    Moves.Play(WorkerMove.Nod);
                }
            });
            On(GameEventNames.CaseDone, e =>
            {
                if (e.Args[1] is CaseResult { Completed: true })
                {
                    Moves.Finish(MoodRun.AfterStation(_game, _mood()));
                }
            });
            On(GameEventNames.Effect, e =>
            {
                var index = Convert.ToInt32(e.Args[0], System.Globalization.CultureInfo.InvariantCulture);
                var target = e.Args[1] as string;
                var move = WorkerMoves.For(_game, index, target);
                var player = _view.Player;
                var at = target != null && index < _game.Stations.Count && _game.Stations[index]?.Targets.TryGetValue(target, out var p) == true && p != null
                    ? WorkerMoves.AngleTo(player.FeetX, player.FeetZ, player.Yaw + Math.PI, p.X, p.Z) // version 3's 0 looks along -z
                    : 0;
                Moves.Play(move, at);
                Hand.Kick(move);
            });
        }

        private void LateUpdate() => Show(Time.deltaTime);

        /// <summary>One frame, after <see cref="PlayerView"/> has set the clips and the place of the model; tests call it directly.</summary>
        public void Show(float dt)
        {
            var look = WorkerLook.Of(_game.Equipped.Contains, _game.Held, InAsh);
            var shown = _swap.Update(look.Tool, dt); // also behind a dialog: the rules have the new tool already
            Dress(shown == look.Tool ? look : look with { Tool = shown });
            var moveDt = !Still && (_running() || _game.Finished) ? dt : 0; // the last animations still end once the run is finished
            var fallen = _view.Fall is { } plan && _view.FallSeconds is var seconds && seconds >= 0
                ? (_view.Burning ? BurnLook.Body(seconds, plan) : ElectrocutionLook.Body(seconds, plan, ElectrocutionPanel.ReduceFlash)) : (FallenBody?)null;
            Walk(dt, fallen != null);
            Moves.Tick(moveDt);
            var mood = _mood();
            mood?.Move(_view.Player.FeetX, _view.Player.FeetZ, !_running() && !Still, Still && _speed <= 0.1f ? 0 : dt, _speed > 0.1f, Stride,
                look.Tool == null && _game.Held == null && Moves.Current == null, look.HandToFace);
            var body = fallen == null ? mood?.Body : null;
            _materials.Burn(fallen?.Soot ?? 0, fallen?.Glow ?? 0);
            if (_view.Model is { activeInHierarchy: true } model)
            {
                if (fallen == null)
                {
                    var turn = Quaternion.AngleAxis(-(float)Motion.Legs * Mathf.Rad2Deg, Vector3.up);
                    model.transform.localRotation = turn;
                    model.transform.localPosition += Vector3.back * (float)Moves.Back + turn * _view.Stand - _view.Stand;
                }
                if (_pose != null)
                {
                    _pose.Arm = fallen != null ? 0 : (1 - Moves.Weight) * (1 - _swap.Low);
                    if (_pose.Gestures is { } gestures)
                    {
                        gestures.Mood = body;
                        gestures.Thumb = (fallen == null ? Moves.Thumb : 0, gestures.Thumb.Share > 0 ? gestures.Thumb.Left : _look?.Tool != null); // the same hand to the end
                    }
                    Drink(body, _pose);
                    _bounce = (float)(body?.Bounce ?? 0);
                    _pose.Fold = fallen != null && _view.Burning ? BurnLook.Fold(_view.FallSeconds) : 0;
                    Pose(_pose);
                }
                if (Tool != null)
                {
                    Tool.transform.localScale = Vector3.one * (float)WorkerPose.ToolSize(_swap.Low) / Tool.transform.parent.lossyScale.x;
                }
            }
            // In a headset the hands are where the player has them (XrGlove).
            Hand.Show(!Headset.Is && _view.View == ViewMode.First && !_view.Hidden && !_game.Dying, _speed, moveDt, _swap.Low, _view.Player.Eye!.fieldOfView);
        }

        // The bottle in the closed hand while he drinks. Broken off, it is gone before the arm is down.
        private void Drink(MoodBody? mood, WorkerPose pose)
        {
            var (mouth, along, seen) = mood?.Gesture == MoodGesture.Drink ? MoodBody.Bottle(mood.Progress) : default;
            seen &= mood?.Weight > 0.9;
            if (seen && _bottle == null)
            {
                _bottle = Hang("Bottle", _view.Model!.transform, Quaternion.identity, Vector3.zero, _materials.Tool);
                _bottle.GetComponent<MeshFilter>().sharedMesh = WorkerMeshes.Bottle();
                _bottle.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (_bottle == null)
            {
                return;
            }
            if (seen != Drinks)
            {
                _bottle.gameObject.SetActive(seen);
                if (_look?.Tool == null)
                {
                    pose.Hold = seen ? _raised : null; // only the fingers: the arm is the gesture's
                }
            }
            if (seen)
            {
                _bottle.transform.SetPositionAndRotation(transform.TransformPoint(Unity(mouth) + _view.Stand), transform.rotation * Quaternion.FromToRotation(Vector3.down, Unity(along)));
                pose.Arm = 0;
            }
        }

        // The steps since the last frame, in the worker's own directions.
        private void Walk(float dt, bool fallen)
        {
            var player = _view.Player;
            var (x, z) = (player.FeetX, player.FeetZ);
            var (dx, dz) = _stood is { } stood ? (x - stood.X, z - stood.Z) : (0, 0);
            _stood = (x, z);
            var moved = dt > 0 ? (float)(Math.Sqrt(dx * dx + dz * dz) / dt) : 0;
            if (moved > PlayerMotion.RunSpeed * 2)
            {
                (moved, dx, dz) = (0, 0, 0); // a respawn puts the feet elsewhere: not a run
            }
            _speed += (moved - _speed) * Mathf.Min(1, dt * 12);
            _blend.Update(_speed, dt);
            if (fallen)
            {
                Motion.Reset();
                return;
            }
            var yaw = player.Yaw + Math.PI;
            var (cos, sin) = (Math.Cos(yaw), Math.Sin(yaw));
            var walks = moved > 0.1;
            Motion.Update(walks ? dx * cos - dz * sin : 0, walks ? -dx * sin - dz * cos : 0, _blend.Idle * (1 - Moves.Weight), dt);
            if (Motion.Backwards)
            {
                _view.StepBackwards();
            }
        }

        private void Pose(WorkerPose pose)
        {
            for (var i = 0; i < _bones.Length; i++)
            {
                var (now, at) = (_bones[i].localRotation, _bones[i].localPosition);
                _clean[i] = now.Equals(_wrote[i]) ? _clean[i] : now;
                _cleanAt[i] = at.Equals(_wroteAt[i]) ? _cleanAt[i] : at;
            }
            var clip = Moves.Clip != null && _clips.TryGetValue(Moves.Clip, out var known) ? known : null;
            var share = clip != null ? (float)Moves.Weight : 0;
            for (var i = 0; i < _bones.Length; i++)
            {
                var (turn, at) = (_clean[i], _cleanAt[i]);
                if (share > 0)
                {
                    var (clipTurn, clipAt) = clip!.At(i, Moves.Progress);
                    (turn, at) = (Quaternion.Slerp(turn, clipTurn, share), Vector3.Lerp(at, clipAt, share));
                }
                if (i == _abdomen && _bounce > 0)
                {
                    var pelvis = _bones[i].parent;
                    at += Quaternion.Inverse(pelvis.rotation) * transform.up * (_bounce / pelvis.lossyScale.x); // the springy walk
                }
                _local[i] = WorkerBones.Local(new Turn(turn.x, turn.y, turn.z, turn.w));
                if (!at.Equals(_wroteAt[i]))
                {
                    _bones[i].localPosition = at;
                    _wroteAt[i] = _bones[i].localPosition;
                }
            }
            pose.Apply(_local);
            for (var i = 0; i < _bones.Length; i++)
            {
                _bones[i].localRotation = Of(WorkerBones.Local(_local[i]));
                _wrote[i] = _bones[i].localRotation; // as Unity keeps it
            }
        }

        private void Dress(WorkerLook look)
        {
            if (look == _look)
            {
                return;
            }
            var before = _look;
            _look = look;
            if (before == null || before with { Tool = look.Tool } != look)
            {
                _materials.Dress(look);
                foreach (var part in _parts)
                {
                    part.Show(_materials);
                }
                if (Visor != null)
                {
                    Visor.gameObject.SetActive(look.Visor);
                }
                if (Mask != null)
                {
                    Mask.gameObject.SetActive(look.DustMask);
                }
            }
            if (Tool != null && before?.Tool != look.Tool)
            {
                Tool.gameObject.SetActive(look.Tool != null);
                var hold = look.Tool == null ? null : HandTools.Carried(look.Tool) ? _carried : _raised;
                _pose!.Hold = hold;
                if (hold != null)
                {
                    Tool.GetComponent<MeshFilter>().sharedMesh = WorkerMeshes.Tool(look.Tool!).Mesh;
                    // Upright in the closed hand, whatever way the wrist is turned for that.
                    Put(Tool.transform, Of(WorkerBones.ToUnity(hold.Wrist.Turn)), Unity(hold.Grip - hold.Wrist.At));
                    Tool.transform.localRotation *= Quaternion.AngleAxis(-(float)HandTools.Lean(look.Tool!) * Mathf.Rad2Deg, Vector3.right);
                }
            }
            Hand.Dress(look);
        }

        private bool InAsh => _game.Weather?.Id == Atmosphere.AshId;

        private static Quaternion Of(Turn q) => new Quaternion(q.X, q.Y, q.Z, q.W);

        private void OnDestroy()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            _materials?.Dispose();
        }
    }

    /// <summary>
    /// A short clip as the bones' own turns and places, read once: played over the walk by <see cref="WorkerView"/>, whatever the
    /// Animation component mixes below it. A bone the clip does not move keeps the pose at rest.
    /// </summary>
    internal sealed class WorkerClip
    {
        private const float FramesPerSecond = 30;
        private readonly (Quaternion Turn, Vector3 At)[][] _frames;

        private WorkerClip((Quaternion, Vector3)[][] frames) => _frames = frames;

        public static WorkerClip Of(AnimationClip clip, GameObject player, Transform[] bones, Action rest)
        {
            var frames = new (Quaternion, Vector3)[Mathf.Max(2, Mathf.CeilToInt(clip.length * FramesPerSecond) + 1)][];
            for (var i = 0; i < frames.Length; i++)
            {
                rest();
                clip.SampleAnimation(player, clip.length * i / (frames.Length - 1));
                frames[i] = bones.Select(b => (b.localRotation, b.localPosition)).ToArray();
            }
            return new WorkerClip(frames);
        }

        /// <summary>A bone at <paramref name="progress"/> (0..1) through the clip.</summary>
        public (Quaternion Turn, Vector3 At) At(int bone, double progress)
        {
            var at = Mathf.Clamp01((float)progress) * (_frames.Length - 1);
            var i = Mathf.Min((int)at, _frames.Length - 2);
            var (a, b) = (_frames[i][bone], _frames[i + 1][bone]);
            return (Quaternion.Slerp(a.Turn, b.Turn, at - i), Vector3.Lerp(a.At, b.At, at - i));
        }
    }
}

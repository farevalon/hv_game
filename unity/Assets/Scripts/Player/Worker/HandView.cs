#nullable enable

using System;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The first-person view of the hand (T-422), version 3's <c>ViewModel</c>: forearm, hand or glove and the tool at the lower right of the view,
    /// a child of the camera. Shown only in first person with a tool in hand, never while the worker falls. No colliders, no shadows.
    /// </summary>
    public sealed class HandView : MonoBehaviour
    {
        /// <summary>The view angle version 3's places are made for, degrees.</summary>
        public const float MadeForDegrees = 70;

        private WorkerMaterials _materials = null!;
        private Transform _grip = null!;
        private MeshRenderer _arm = null!, _cuff = null!, _tool = null!;
        private WorkerMeshes.Arms? _arms;
        private GameObject? _warmUp;
        private WorkerLook? _look;
        private double _drop, _kick, _time;
        private int _frames;

        /// <summary>The tool shown.</summary>
        public Mesh? Tool => gameObject.activeSelf ? _tool.GetComponent<MeshFilter>().sharedMesh : null;

        /// <summary>A point of the tool in the world.</summary>
        internal Vector3 OfTool(Vector3 point) => _tool.transform.TransformPoint(point);

        /// <summary>The rolled edge of a glove is seen.</summary>
        public bool Cuff => _cuff.gameObject.activeSelf;

        /// <summary>The hand under the camera <paramref name="eye"/>; <paramref name="arms"/> are the worker's own, or null for a plain one.</summary>
        internal static HandView Under(Transform eye, WorkerMaterials materials, WorkerMeshes.Arms? arms)
        {
            var view = new GameObject("Hand view").AddComponent<HandView>();
            view.transform.SetParent(eye, false);
            view.transform.localScale = Vector3.one * (float)HandTools.ViewScale;
            view._materials = materials;
            view._grip = new GameObject("Grip").transform;
            view._grip.SetParent(view.transform, false);
            (view._arm, view._cuff, view._tool) = (view.Thing("Arm", null), view.Thing("Cuff", null), view.Thing("Tool", null));
            view._arms = arms;
            view._cuff.gameObject.SetActive(false);
            view._warmUp = view.WarmUp(eye);
            view.gameObject.SetActive(false);
            return view;
        }

        /// <summary>Shows the arm and the tool of <paramref name="look"/>.</summary>
        public void Dress(WorkerLook look)
        {
            var before = _look;
            _look = look;
            if (look.Tool is not { } id)
            {
                return;
            }
            if (before?.Tool != id)
            {
                (_tool.GetComponent<MeshFilter>().sharedMesh, _drop) = WorkerMeshes.Tool(id);
                _tool.sharedMaterial = _materials.Tool;
                var (y, turn) = HandTools.ViewPose(id);
                _tool.transform.localPosition = new Vector3(0, (float)y, 0);
                _tool.transform.localRotation = Quaternion.AngleAxis(-(float)turn * Mathf.Rad2Deg, Vector3.right);
            }
            if (_arms == null)
            {
                _arm.GetComponent<MeshFilter>().sharedMesh = WorkerMeshes.PlainArm(look);
                _arm.sharedMaterial = _materials.Tool;
                return;
            }
            var (arm, cuff) = _arms.For(HandTools.ViewGrip(id));
            (_arm.GetComponent<MeshFilter>().sharedMesh, _cuff.GetComponent<MeshFilter>().sharedMesh) = (arm, cuff);
            var glove = Glove(look);
            _arm.sharedMaterials = new[] { Sleeve(look), glove };
            _cuff.sharedMaterial = glove;
            _cuff.gameObject.SetActive(look.Gloves != WorkerGloves.Bare); // it belongs to a glove
        }

        /// <summary>Thrusts the tool forward for a use.</summary>
        public void Kick(WorkerMove move) => _kick = move == WorkerMove.Spray ? 1.8 : 0.5;

        /// <summary>One frame at <paramref name="speed"/> m/s, lowered by the share <paramref name="low"/> for a change of the tool, in a view of <paramref name="degrees"/> height.</summary>
        public void Show(bool shown, double speed, double dt, double low, float degrees)
        {
            if (_warmUp != null && ++_frames > 4)
            {
                SiteBuilder.DestroyNow(_warmUp);
                _warmUp = null;
            }
            _time += dt;
            _kick = Math.Max(0, _kick - dt);
            gameObject.SetActive(shown && _look?.Tool != null);
            var (x, y, z, turn) = HandTools.ViewSway(_time, speed, _kick, low, _drop);
            // In a narrower view it stands further away, so that it is where version 3 has it in the picture.
            var away = Mathf.Tan(MadeForDegrees / 2 * Mathf.Deg2Rad) / Mathf.Tan(degrees / 2 * Mathf.Deg2Rad);
            transform.localPosition = new Vector3((float)x, (float)y, -(float)z * away);
            _grip.localRotation = Quaternion.AngleAxis(-(float)turn * Mathf.Rad2Deg, Vector3.right);
        }

        private Material? Sleeve(WorkerLook look) => _materials.Arm(look.SuitColour, WorkerFinish.Cloth);

        private Material? Glove(WorkerLook look) => _materials.Arm(look.GloveColour, look.Finish(WorkerHands.GloveMaterial, false));

        private MeshRenderer Thing(string name, Mesh? mesh, Transform? parent = null)
        {
            var thing = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(parent != null ? parent : _grip, false);
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = thing.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        // Every tool and all that can be put on, drawn too small to see in the first frames: no shader is built at the first change of a tool.
        private GameObject WarmUp(Transform eye)
        {
            var all = new GameObject("Warm-up");
            all.transform.SetParent(eye, false);
            all.transform.localPosition = Vector3.forward;
            all.transform.localScale = Vector3.one * 1e-4f;
            foreach (var id in HandTools.Known)
            {
                Thing(id, WorkerMeshes.Tool(id).Mesh, all.transform).sharedMaterial = _materials.Tool;
            }
            if (_arms != null)
            {
                var shape = _arms.For(null).Arm;
                foreach (var material in WorkerLook.Arms.SelectMany(look => new[] { Sleeve(look), Glove(look) }).Distinct())
                {
                    Thing("Arm", shape, all.transform).sharedMaterials = new[] { material, material };
                }
            }
            Thing("Face shield", WorkerMeshes.Visor(System.Numerics.Vector3.Zero), all.transform).sharedMaterial = _materials.Visor;
            return all;
        }
    }
}

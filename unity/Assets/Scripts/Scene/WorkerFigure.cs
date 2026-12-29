#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The worker's model posed bone by bone instead of by its clips (T-417): 1.8 m high, standing on the origin of its parent and
    /// looking along +z there, which is −z in the pool's axes.
    /// </summary>
    public sealed class WorkerFigure : IDisposable
    {
        private readonly Transform _figure;
        private readonly List<Transform> _bones = new List<Transform>();
        private readonly List<int> _parentsFirst;
        private readonly Dictionary<Color32, Material> _materials = new Dictionary<Color32, Material>();
        private WorkerMaterials? _finished;

        private WorkerFigure(Transform figure, GameObject model)
        {
            _figure = figure;
            Model = model;
            foreach (var player in model.GetComponentsInChildren<Animation>(true))
            {
                SiteBuilder.DestroyNow(player); // the import plays the first clip by itself
            }
            foreach (var player in model.GetComponentsInChildren<Animator>(true))
            {
                SiteBuilder.DestroyNow(player);
            }
            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
            {
                SiteBuilder.DestroyNow(collider);
            }
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bound = new List<Matrix4x4>();
            foreach (var skin in skins)
            {
                skin.updateWhenOffscreen = true; // the box of the imported pose does not follow the bones
                var poses = skin.sharedMesh.bindposes;
                for (var i = 0; i < skin.bones.Length && i < poses.Length; i++)
                {
                    if (!_bones.Contains(skin.bones[i]))
                    {
                        _bones.Add(skin.bones[i]);
                        bound.Add(poses[i].inverse);
                    }
                }
            }
            if (_bones.Count == 0)
            {
                throw new ArgumentException("the worker model has no bones");
            }
            // The meshes and the pose they were bound in are in the frame of the armature, the parent of the first bone.
            var armature = _bones.First(b => !_bones.Contains(b.parent)).parent;
            var toFigure = figure.worldToLocalMatrix * armature.localToWorldMatrix;
            var heights = skins.SelectMany(s => Corners(s.sharedMesh.bounds)).Select(c => toFigure.MultiplyPoint3x4(c).y).ToList();
            model.transform.localScale *= PlayerView.WorkerHeight / (heights.Max() - heights.Min());
            toFigure = figure.worldToLocalMatrix * armature.localToWorldMatrix;
            Bones = _bones.Select((bone, i) =>
            {
                var at = toFigure * bound[i];
                var (p, q) = (at.GetColumn(3), at.rotation);
                return new RigBone(bone.name, _bones.IndexOf(bone.parent), WorkerBones.At(new System.Numerics.Vector3(p.x, p.y, p.z)),
                    WorkerBones.FromUnity(new System.Numerics.Quaternion(q.x, q.y, q.z, q.w)));
            }).ToList();
            _parentsFirst = Enumerable.Range(0, _bones.Count).OrderBy(i => Depth(_bones[i])).ToList();
            foreach (var bone in _bones)
            {
                bone.localScale = Vector3.one;
            }
        }

        /// <summary>Its renderers with what each of their materials is made of, once it is painted.</summary>
        internal IReadOnlyList<(SkinnedMeshRenderer Skin, WorkerFinish[] Finishes)> Finishes { get; private set; } = Array.Empty<(SkinnedMeshRenderer, WorkerFinish[])>();

        /// <summary>The model.</summary>
        public GameObject Model { get; }

        /// <summary>The bones in the pose the meshes were bound in, in the pool's axes.</summary>
        public IReadOnlyList<RigBone> Bones { get; }

        /// <summary>A new figure under <paramref name="figure"/>, or null with an error in the log.</summary>
        public static WorkerFigure? Load(Transform figure)
        {
            var prefab = Resources.Load<GameObject>(PlayerView.WorkerResource);
            if (prefab == null)
            {
                Debug.LogError($"[Scene] worker model Resources/{PlayerView.WorkerResource} is missing: no casualty");
                return null;
            }
            var model = UnityEngine.Object.Instantiate(prefab, figure, false);
            model.name = "Worker";
            try
            {
                return new WorkerFigure(figure, model);
            }
            catch (ArgumentException error)
            {
                Debug.LogError($"[Scene] {error.Message}: no casualty");
                SiteBuilder.DestroyNow(model);
                return null;
            }
        }

        /// <summary>
        /// Paints the model, rounded and in the materials of the player's worker (T-422), or in flat colours if its meshes cannot be read: <paramref name="colour"/> gets the name of a material and whether it is on the head, and
        /// gives null for the model's own colour. The eyes are closed: they get the colour of the skin.
        /// </summary>
        public void Paint(Func<string, bool, uint?> colour)
        {
            var parts = WorkerMeshes.PutOn(Model);
            if (parts.Count > 0)
            {
                _finished = new WorkerMaterials(WorkerMaterials.OfModel(), colour, true);
                foreach (var part in parts)
                {
                    part.Show(_finished);
                }
                Finishes = parts.Select(p => (p.Skin, p.Finishes.ToArray())).ToList();
                return;
            }
            foreach (var skin in Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var head = skin.name.Contains("Head") || skin.transform.parent.name.Contains("Head");
                var materials = skin.sharedMaterials;
                var face = materials.FirstOrDefault(m => m != null && m.name == "Skin");
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                    {
                        continue;
                    }
                    var own = SiteBuilder.BaseColourOf(materials[i].name == "Eye" && face != null ? face : materials[i]);
                    var painted = colour(materials[i].name, head) is { } rgb ? SceneLooks.Colour($"#{rgb:x6}") : own;
                    if (painted is { } c && SiteBuilder.MaterialFor(c, _materials) is { } material)
                    {
                        materials[i] = material;
                    }
                }
                skin.sharedMaterials = materials;
            }
            Finishes = Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => (s, Enumerable.Repeat(WorkerFinish.Cloth, s.sharedMaterials.Length).ToArray())).ToList();
        }

        /// <summary>Puts the bones where <paramref name="rig"/> has them.</summary>
        public void Pose(CasualtyRig rig)
        {
            var (at, turn) = (_figure.position, _figure.rotation);
            foreach (var i in _parentsFirst)
            {
                var (p, q) = rig.Global(i);
                p = WorkerBones.At(p);
                q = WorkerBones.ToUnity(q);
                _bones[i].SetPositionAndRotation(at + turn * new Vector3(p.X, p.Y, p.Z), turn * new Quaternion(q.X, q.Y, q.Z, q.W));
            }
        }

        /// <summary>Where a bone is now, in the pool's axes and the figure's frame; for tests.</summary>
        public System.Numerics.Vector3 At(string bone)
        {
            var i = Enumerable.Range(0, _bones.Count).First(b => CasualtyRig.Plain(_bones[b].name) == CasualtyRig.Plain(bone));
            var p = _figure.InverseTransformPoint(_bones[i].position);
            return WorkerBones.At(new System.Numerics.Vector3(p.x, p.y, p.z));
        }

        /// <summary>Destroys its materials.</summary>
        public void Dispose()
        {
            _finished?.Dispose();
            foreach (var material in _materials.Values)
            {
                SiteBuilder.DestroyNow(material);
            }
            _materials.Clear();
        }

        private static int Depth(Transform bone) => bone.parent == null ? 0 : 1 + Depth(bone.parent);

        private static IEnumerable<Vector3> Corners(Bounds box) => Enumerable.Range(0, 8).Select(i => new Vector3(
            (i & 1) == 0 ? box.min.x : box.max.x, (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z));
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// What <see cref="WorkerMesh"/> makes of the parts of Worker.glb (T-384): the hands become a part of their own (gloves),
    /// parts that always look the same are joined (fewer draw calls), and the blocks for eyes and eyebrows make way for the
    /// painted face (<see cref="WorkerPaint.Face"/>). Pure.
    /// </summary>
    public static class WorkerShape
    {
        /// <summary>Points this close are one point, metres (the importer may round each part a little differently).</summary>
        public const float WeldM = 0.0004f;

        /// <summary>Hair wholly above this height of the model is inside the helmet, metres.</summary>
        private const float UnderHelmetM = 1.67f;

        /// <summary>What looks backwards belongs to the back of the head from here on, metres behind the model's axis (in front of it are chin and nose).</summary>
        private const float BehindM = -0.02f;

        /// <summary>The material names of the glb.</summary>
        public const string Helmet = "Worker_Yellow", Bands = "Worker_Yellow", Vest = "Worker_Vest", Shirt = "LightBrown", Skin = "Skin",
            Trousers = "Brown", Pads = "Brown2", Sole = "Black", Shoe = "Grey", Hair = "Eyebrows", Eyes = "Eye", Moustache = "Moustache";

        /// <summary>How often the triangles are divided: the head has the coarsest shapes and shows most.</summary>
        public static int Levels(bool onHead) => onHead ? 2 : 1;

        /// <summary>The rounding of a part.</summary>
        public static WorkerMesh.Style Style(string name, bool onHead) => (name, onHead) switch
        {
            (Helmet, true) => new(50, WorkerMesh.Chart.Box),
            (Skin, true) => new(100, WorkerMesh.Chart.Front),
            (_, true) => new(70, WorkerMesh.Chart.Box),
            (Bands, _) => new(60, WorkerMesh.Chart.Band),
            (Skin or WorkerHands.GloveMaterial, _) => new(130, WorkerMesh.Chart.Box),
            (Sole, _) => new(45, WorkerMesh.Chart.Box),
            (Shoe, _) => new(70, WorkerMesh.Chart.Box),
            _ => new(65, WorkerMesh.Chart.Box),
        };

        /// <summary>The rounded parts of one mesh; <paramref name="isHand"/> tells the hands' joints, <paramref name="unit"/> is metres per unit.</summary>
        public static List<WorkerMesh.Refined> Refine(IReadOnlyList<WorkerMesh.Part> parts, bool onHead, Func<int, bool> isHand, float unit) =>
            WorkerMesh.Refine(Prepare(parts, onHead, isHand, unit), name => Style(name, onHead), Levels(onHead), unit, WeldM / unit);

        /// <summary>
        /// The head's skin with its back on the other half of <see cref="WorkerPaint.Head"/> (T-478): the face is laid on from the front, right through the head, and its mouth
        /// would show on the neck. The same as version 3's since 3.3.1 (T-480). Points on the border get a second one, so that no triangle spans both halves.
        /// </summary>
        public static WorkerMesh.Refined Turned(WorkerMesh.Refined skin, float unit)
        {
            var from = Enumerable.Range(0, skin.Points.Length).ToList();
            var behind = new Dictionary<int, int>();
            int[] Of(int[] index)
            {
                var turned = index.ToArray();
                for (var t = 0; t + 2 < turned.Length; t += 3)
                {
                    if (IsBehind(skin, turned[t], turned[t + 1], turned[t + 2], unit))
                    {
                        for (var i = t; i < t + 3; i++)
                        {
                            if (!behind.TryGetValue(turned[i], out var own))
                            {
                                own = behind[turned[i]] = from.Count;
                                from.Add(turned[i]);
                            }
                            turned[i] = own;
                        }
                    }
                }
                return turned;
            }
            var (all, coarser) = (Of(skin.Index), skin.Coarser.Select(c => c with { Index = Of(c.Index) }).ToList());
            T[] Each<T>(T[] values, int per = 1) => from.SelectMany(v => Enumerable.Range(v * per, per)).Select(i => values[i]).ToArray();
            var four = skin.Joints.Length / skin.Points.Length;
            var uv = Each(skin.Uv);
            foreach (var v in behind.Values)
            {
                uv[v] += new Vector2((float)WorkerPaint.FaceM, 0);
            }
            return new WorkerMesh.Refined(skin.Name, Each(skin.Points), Each(skin.Normals), Each(skin.Right), uv, Each(skin.Shade), Each(skin.Joints, four), Each(skin.Weights, four), all, coarser)
            {
                Colours = skin.Colours != null ? Each(skin.Colours) : null,
            };
        }

        // In the file's frame, where the face looks along -y.
        private static bool IsBehind(WorkerMesh.Refined skin, int a, int b, int c, float unit) =>
            skin.Normals[a].Y + skin.Normals[b].Y + skin.Normals[c].Y > 0 && (skin.Points[a].Y + skin.Points[b].Y + skin.Points[c].Y) / 3 * unit > BehindM;

        /// <summary>The parts as they are rounded.</summary>
        public static List<WorkerMesh.Part> Prepare(IReadOnlyList<WorkerMesh.Part> parts, bool onHead, Func<int, bool> isHand, float unit)
        {
            var result = new List<WorkerMesh.Part>();
            foreach (var part in parts)
            {
                if (part.Name == Eyes && onHead)
                {
                    continue; // painted
                }
                var into = part.Name switch { Pads => Trousers, Moustache => Hair, _ => part.Name };
                var kept = part.Name == Hair ? part with { Index = WithoutBrows(part, unit) } : part;
                if (part.Name == Skin && !onHead)
                {
                    var (bare, hand) = WorkerHands.Split(part.Index, part.Joints, part.Weights, part.PerVertex, isHand);
                    if (hand.Length > 0 && bare.Length > 0)
                    {
                        result.Add(part with { Index = bare });
                        result.Add(part with { Name = WorkerHands.GloveMaterial, Index = hand });
                        continue;
                    }
                }
                if (result.FindIndex(r => r.Name == into) is var same && same >= 0)
                {
                    result[same] = Join(result[same], kept);
                }
                else
                {
                    result.Add(kept with { Name = into });
                }
            }
            return result;
        }

        private static WorkerMesh.Part Join(WorkerMesh.Part a, WorkerMesh.Part b) => new(a.Name,
            a.Points.Concat(b.Points).ToArray(), a.Normals.Concat(b.Normals).ToArray(),
            a.Index.Concat(b.Index.Select(i => i + a.Points.Length)).ToArray(),
            a.Joints.Concat(b.Joints).ToArray(), a.Weights.Concat(b.Weights).ToArray());

        /// <summary>The hair without what the helmet hides and without the eyebrows, the two pieces wholly at the front of the face.</summary>
        private static int[] WithoutBrows(WorkerMesh.Part part, float unit)
        {
            var at = part.Points.Select(p => (MathF.Round(p.X * unit * 2000), MathF.Round(p.Y * unit * 2000), MathF.Round(p.Z * unit * 2000))).ToArray();
            var parent = Enumerable.Range(0, part.Points.Length).ToArray();
            int Root(int i) => parent[i] == i ? i : parent[i] = Root(parent[i]);
            var seen = new Dictionary<(float, float, float), int>();
            for (var i = 0; i < at.Length; i++)
            {
                if (!seen.TryAdd(at[i], i))
                {
                    parent[Root(i)] = Root(seen[at[i]]);
                }
            }
            for (var t = 0; t + 2 < part.Index.Length; t += 3)
            {
                parent[Root(part.Index[t])] = Root(part.Index[t + 1]);
                parent[Root(part.Index[t + 1])] = Root(part.Index[t + 2]);
            }
            var hair = new HashSet<int>(Enumerable.Range(0, at.Length).Where(i => part.Points[i].Y * unit > -0.1f).Select(Root));
            return part.Index.Where((_, i) => i / 3 * 3 is var t && hair.Contains(Root(part.Index[t]))
                && Math.Min(part.Points[part.Index[t]].Z, Math.Min(part.Points[part.Index[t + 1]].Z, part.Points[part.Index[t + 2]].Z)) * unit < UnderHelmetM).ToArray();
        }
    }
}

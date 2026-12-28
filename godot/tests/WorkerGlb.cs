#nullable enable

using System.Numerics;
using System.Text;
using HvGame.Rules.Tests;
using HvGame.Stations;
using Newtonsoft.Json.Linq;

namespace HvGame.GodotTests
{
    /// <summary>
    /// Reads web/assets/models/Worker.glb without Godot: the bones in the bind pose and the skinned vertices, in metres,
    /// 1.8 m high and facing −z, for tests of what the posed mesh really touches.
    /// </summary>
    internal sealed class WorkerGlb
    {
        private readonly byte[] _data;
        private readonly int _binary;
        private readonly JObject _json;

        /// <summary>One vertex: its position, four joints (indices of <see cref="Bones"/>) and their weights.</summary>
        public readonly record struct Vertex(Vector3 At, int[] Joints, float[] Weights, string Mesh);

        public WorkerGlb()
        {
            _data = File.ReadAllBytes(Path.Combine(RepoData.Root, "web", "assets", "models", "Worker.glb"));
            var length = BitConverter.ToInt32(_data, 12);
            _json = JObject.Parse(Encoding.UTF8.GetString(_data, 20, length));
            _binary = 20 + length + 8;
            var nodes = (JArray)_json["nodes"]!;
            var parents = new Dictionary<int, int>();
            for (var i = 0; i < nodes.Count; i++)
            {
                foreach (var child in nodes[i]["children"] ?? new JArray())
                {
                    parents[(int)child] = i;
                }
            }
            // The armature stands 100 times too small on its back (scale 100, −90° about x); the model then faces +z.
            var armature = Matrix4x4.CreateScale(100) * Matrix4x4.CreateRotationX(-MathF.PI / 2) * Matrix4x4.CreateRotationY(MathF.PI);
            var raw = new List<Vertex>();
            foreach (var node in nodes.Where(n => n["mesh"] != null))
            {
                var mesh = _json["meshes"]![(int)node["mesh"]!]!;
                foreach (var primitive in mesh["primitives"]!)
                {
                    var at = Floats((int)primitive["attributes"]!["POSITION"]!, 3);
                    var joints = Ints((int)primitive["attributes"]!["JOINTS_0"]!, 4);
                    var weights = Floats((int)primitive["attributes"]!["WEIGHTS_0"]!, 4);
                    raw.AddRange(at.Select((p, i) => new Vertex(Vector3.Transform(new Vector3(p[0], p[1], p[2]), armature),
                        joints[i], weights[i], (string)mesh["name"]!)));
                }
            }
            var scale = 1.8f / (raw.Max(v => v.At.Y) - raw.Min(v => v.At.Y));
            Vertices = raw.Select(v => v with { At = v.At * scale }).ToList();
            var skin = _json["skins"]![0]!;
            var ids = skin["joints"]!.Select(j => (int)j).ToList();
            var bind = Floats((int)skin["inverseBindMatrices"]!, 16);
            Bones = ids.Select((id, i) =>
            {
                var m = bind[i];
                Matrix4x4.Invert(new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13],
                    m[14], m[15]), out var world);
                Matrix4x4.Decompose(world * armature, out _, out var turn, out var at);
                return new RigBone((string)nodes[id]["name"]!, parents.TryGetValue(id, out var p) ? ids.IndexOf(p) : -1, at * scale, turn);
            }).ToList();
        }

        public IReadOnlyList<RigBone> Bones { get; }

        public IReadOnlyList<Vertex> Vertices { get; }

        /// <summary>Every vertex where <paramref name="rig"/> puts it, in the figure's frame.</summary>
        public List<Vertex> Posed(CasualtyRig rig)
        {
            var moves = Bones.Select((bone, i) =>
            {
                var (at, turn) = rig.Global(i);
                var move = turn * Quaternion.Conjugate(bone.Turn);
                return (Turn: move, At: at - Vector3.Transform(bone.At, move));
            }).ToList();
            return Vertices.Select(v =>
            {
                var sum = Vector3.Zero;
                for (var k = 0; k < 4; k++)
                {
                    var (turn, at) = moves[v.Joints[k]];
                    sum += v.Weights[k] * (Vector3.Transform(v.At, turn) + at);
                }
                return v with { At = sum };
            }).ToList();
        }

        private float[][] Floats(int accessor, int width) => Read(accessor, width, 4, BitConverter.ToSingle);

        private int[][] Ints(int accessor, int width) => (int)_json["accessors"]![accessor]!["componentType"]! == 5121
            ? Read(accessor, width, 1, (d, o) => (int)d[o])
            : Read(accessor, width, 2, (d, o) => (int)BitConverter.ToUInt16(d, o));

        private T[][] Read<T>(int accessor, int width, int bytes, Func<byte[], int, T> value)
        {
            var a = _json["accessors"]![accessor]!;
            var view = _json["bufferViews"]![(int)a["bufferView"]!]!;
            var start = _binary + ((int?)view["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0);
            var stride = (int?)view["byteStride"] ?? width * bytes;
            return Enumerable.Range(0, (int)a["count"]!)
                .Select(i => Enumerable.Range(0, width).Select(k => value(_data, start + i * stride + k * bytes)).ToArray()).ToArray();
        }
    }
}

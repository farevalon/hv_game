#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// A shape for the thermographic camera's picture, in Unity's axes: triangles with the temperature of each corner (version 3's
    /// <c>HeatView.HeatMesh</c>). Pure.
    /// </summary>
    public sealed class HeatMesh
    {
        // The sun is high: what looks towards it within about 45 degrees is fully warm.
        private const double Sunny = 1.4;

        private readonly HeatWeather _weather, _dry;
        private readonly Point3 _toSun;

        /// <summary>An empty one for a run in this weather, with the direction to the sun (scene.json's).</summary>
        public HeatMesh(HeatWeather weather, Point3 toSun) => (_weather, _dry, _toSun) = (weather, weather.Covered ? weather.Swept : weather.Dry, toSun);

        /// <summary>The corners.</summary>
        public List<Vector3> Points { get; } = new List<Vector3>();

        /// <summary>A unit normal per corner.</summary>
        public List<Vector3> Normals { get; } = new List<Vector3>();

        /// <summary>Its temperature over the air, K, and how much it mirrors its surroundings, 0-1.</summary>
        public List<Vector2> Heat { get; } = new List<Vector2>();

        /// <summary>What the oil alarm of E01 adds, K, and what a dry surface has more than a wet one, or a swept one more than a snowy one, K.</summary>
        public List<Vector2> More { get; } = new List<Vector2>();

        /// <summary>Three corners per triangle.</summary>
        public List<int> Triangles { get; } = new List<int>();

        /// <summary>
        /// Adds a piece. <paramref name="inPart"/>: its pose in the frame that its mark's heights are written in; <paramref name="at"/>: its pose in this
        /// mesh's frame; <paramref name="frame"/>: this mesh's frame in the world.
        /// </summary>
        public void Add(ShapeMesh mesh, ScenePose inPart, ScenePose at, ScenePose frame, SceneHeat mark)
        {
            var first = Points.Count;
            var turn = frame.Turn * at.Turn;
            foreach (var corner in mesh.Corners)
            {
                Corner(SceneAxes.Point(at.Point(corner.At)), SceneAxes.Point(at.Turn.Apply(corner.Normal)), turn.Apply(corner.Normal), mark,
                    mark.Height(inPart.Point(corner.At).Y));
            }
            foreach (var t in mesh.Triangles)
            {
                Triangles.Add(first + t);
            }
        }

        /// <summary>Adds the triangles of a mesh of the land whose corners <paramref name="take"/> names; it stands in the world's frame.</summary>
        public void Add(LandMesh mesh, SceneHeat mark, Func<int, bool> take)
        {
            var moved = new Dictionary<int, int>();
            for (var t = 0; t < mesh.Triangles.Count; t += 3)
            {
                if (!take(mesh.Triangles[t]))
                {
                    continue;
                }
                for (var i = t; i < t + 3; i++)
                {
                    var from = mesh.Triangles[i];
                    if (!moved.TryGetValue(from, out var to))
                    {
                        moved[from] = to = Points.Count;
                        var (p, n) = (mesh.Points[from], mesh.Normals[from]);
                        Corner(new Point3(p.X, p.Y, p.Z), new Point3(n.X, n.Y, n.Z), new Point3(n.X, n.Y, -n.Z), mark, 0);
                    }
                    Triangles.Add(to);
                }
            }
        }

        // `point` and `normal` in this mesh's frame, Unity's axes; `inWorld` is the normal in the world, the pool's axes.
        private void Corner(Point3 point, Point3 normal, Point3 inWorld, SceneHeat mark, double height)
        {
            Points.Add(LandMesh.Of(point));
            Normals.Add(LandMesh.Of(normal));
            var sun = Sunny * (inWorld.X * _toSun.X + inWorld.Y * _toSun.Y + inWorld.Z * _toSun.Z);
            double Warm(HeatWeather weather) => HeatTable.Kelvin(mark, height, weather, inWorld.Y, sun);
            var wet = Warm(_weather);
            Heat.Add(new Vector2((float)wet, (float)HeatTable.Shimmer(mark.Kind)));
            More.Add(new Vector2((float)(HeatTable.Overheat(mark.Kind, _weather) * (mark.Share ?? 1)), (float)(Warm(_dry) - wet)));
        }
    }
}

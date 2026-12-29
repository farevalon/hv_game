using HvGame.Game;
using HvGame.SceneData;

namespace HvGame.SceneData.Tests
{
    /// <summary>
    /// The aim ray at the bodies of a run in Unity's axes as the physics engine casts it: a ray does not meet a body it starts in, and
    /// not the layer of the bodies that stop only the camera.
    /// </summary>
    internal sealed class BodyRay
    {
        private const double MaxM = 8;

        private readonly WorldAxes _axes;
        private readonly List<(SceneBody Body, AimCandidate What)> _bodies;

        public BodyRay(RunPlan plan)
        {
            _axes = plan.Axes;
            _bodies = SceneBody.Of(plan.Scene!.Site).Select(b => (b, SceneAiming.Of(b, null)))
                .Concat(plan.Scene.Stations.SelectMany((s, i) => SceneBody.Of(s).Select(b => (b, SceneAiming.Of(b, i))))).ToList();
        }

        public IEnumerable<AimCandidate> Cast(Point3 from, Point3 way)
        {
            var hits = new List<AimCandidate>();
            foreach (var (body, what) in _bodies)
            {
                if (body.Stops == SceneCollider.CameraOnly || body.Box() is not { } box || Distance(body, SceneAxes.Box(box), from, way) is not { } d || d > MaxM)
                {
                    continue;
                }
                var (x, z) = _axes.Ground(from.X + way.X * d, from.Z + way.Z * d);
                hits.Add(new AimCandidate(what.Kind, what.Station, what.Target, what.Live, x, z, d));
            }
            return hits;
        }

        private static double? Distance(SceneBody body, PlacedBox box, Point3 from, Point3 way)
        {
            var turn = box.Pose.Turn;
            var back = new Turn(-turn.X, -turn.Y, -turn.Z, turn.W);
            var o = back.Apply(new Point3(from.X - box.Pose.At.X, from.Y - box.Pose.At.Y, from.Z - box.Pose.At.Z));
            var d = back.Apply(way);
            if (body.BallTarget != null)
            {
                var b = o.X * d.X + o.Y * d.Y + o.Z * d.Z;
                var c = o.X * o.X + o.Y * o.Y + o.Z * o.Z - body.Radius * body.Radius;
                var root = b * b - c;
                return c < 0 || root < 0 || b > 0 ? null : -b - Math.Sqrt(root);
            }
            double near = double.MinValue, far = double.MaxValue;
            foreach (var (p, v, half) in new[] { (o.X, d.X, box.Size.X / 2), (o.Y, d.Y, box.Size.Y / 2), (o.Z, d.Z, box.Size.Z / 2) })
            {
                if (Math.Abs(v) < 1e-12)
                {
                    if (Math.Abs(p) > half)
                    {
                        return null;
                    }
                    continue;
                }
                var (a, b) = ((-half - p) / v, (half - p) / v);
                near = Math.Max(near, Math.Min(a, b));
                far = Math.Min(far, Math.Max(a, b));
            }
            return near > far || near < 0 ? null : near;
        }
    }
}

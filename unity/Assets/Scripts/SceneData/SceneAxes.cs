#nullable enable

namespace HvGame.SceneData
{
    /// <summary>
    /// The scene's coordinates in Unity (docs/scene-data.md): metres and y up as in the file, but left-handed, so z
    /// changes its sign and the picture stays the same. Convert the place and turn of everything the same way and keep
    /// the order of parents. The scenes of version 2 (the hand-written <c>SitePlan</c> and <c>StationPlan</c> of
    /// HvGame.Game) use the pool's x and z as they are, which is the mirror image: never mix the two in one scene.
    /// The rules always count in the pool's axes: convert the player's position back with <see cref="Point"/>, which is
    /// its own inverse.
    /// </summary>
    public static class SceneAxes
    {
        /// <summary>A place or direction in Unity; the same call converts back.</summary>
        public static Point3 Point(Point3 p) => new Point3(p.X, p.Y, -p.Z);

        /// <summary>A turn in Unity (<c>new Quaternion(x, y, z, w)</c>); the same call converts back.</summary>
        public static Turn Turn(Turn q) => new Turn(-q.X, -q.Y, q.Z, q.W);

        /// <summary>A place with its turn in Unity.</summary>
        public static ScenePose Pose(ScenePose pose) => new ScenePose(Point(pose.At), Turn(pose.Turn));

        /// <summary>A box in Unity: the middle and turn are converted, the size stays.</summary>
        public static PlacedBox Box(PlacedBox box) => new PlacedBox(Pose(box.Pose), box.Size);

        /// <summary>A box along the axes in Unity: its lowest z was the highest.</summary>
        public static Extent Extent(Extent box) => new Extent(
            new Point3(box.Low.X, box.Low.Y, -box.High.Z), new Point3(box.High.X, box.High.Y, -box.Low.Z));

        /// <summary>Unity's angle about up for one of the pool, degrees (<c>Quaternion.Euler(0, y, 0)</c>).</summary>
        public static double YawDegrees(double poolDegrees) => -poolDegrees;
    }
}

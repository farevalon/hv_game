#nullable enable

using System;

namespace HvGame.Player
{
    /// <summary>The camera mode (controls.js <c>view</c>): third person over the shoulder, or first person at the eye.</summary>
    public enum ViewMode
    {
        /// <summary>Behind and above the worker's shoulder (the default, as on /play/).</summary>
        Third,

        /// <summary>At eye height, the worker model hidden.</summary>
        First,
    }

    /// <summary>
    /// Pure maths of the camera placement (T-295; v1's values from web/js/controls.js, as Unity's twin). Frame: the
    /// pivot's (x right, y up, z back, origin <see cref="PivotHeight"/> above the feet, turned by the pitch). In third
    /// person the camera sits at the shoulder offset and is pulled in when an obstacle lies between the pivot and the
    /// camera (the rig casts the ray and passes the hit distance). Camera data never reaches the rules.
    /// </summary>
    public static class ThirdPersonCamera
    {
        /// <summary>The point the camera orbits, metres above the feet (controls.js:10 <c>PIVOT_HEIGHT</c>).</summary>
        public const double PivotHeight = 1.6;

        /// <summary>Camera offset to the right of the pivot, metres (controls.js:13 <c>THIRD_PERSON.side</c>).</summary>
        public const double Side = 0.45;

        /// <summary>Camera offset above the pivot, metres (controls.js:13 <c>THIRD_PERSON.up</c>).</summary>
        public const double Up = 0.35;

        /// <summary>Camera offset behind the pivot, metres (controls.js:13 <c>THIRD_PERSON.back</c>).</summary>
        public const double Back = 3.0;

        /// <summary>Gap kept in front of a wall between the camera and the player, metres (controls.js:14).</summary>
        public const double Margin = 0.2;

        /// <summary>The camera never comes nearer the pivot than this, metres (controls.js:15).</summary>
        public const double MinDistance = 0.35;

        /// <summary>Lowest camera height above the ground when it would go below it, metres (controls.js:227).</summary>
        public const double MinHeight = 0.3;

        /// <summary>
        /// Hits nearer the camera than (camera-to-pivot distance minus this) are skipped by the third-person aim, so
        /// the worker's own body never blocks it (main.js:301).
        /// </summary>
        public const double AimSkipMargin = 0.3;

        /// <summary>The full camera distance from the pivot: the length of the shoulder offset (about 3.05 m).</summary>
        public static double MaxDistance => FullDistance(0);

        /// <summary>The full distance with the camera <paramref name="pullOut"/> metres further back (the electrocution).</summary>
        public static double FullDistance(double pullOut) =>
            Math.Sqrt(Side * Side + Up * Up + (Back + pullOut) * (Back + pullOut));

        /// <summary>The other view (controls.js:17 <c>nextView</c>); stays first person without third person (VR).</summary>
        public static ViewMode Next(ViewMode view, bool allowThirdPerson = true) =>
            view == ViewMode.First && allowThirdPerson ? ViewMode.Third : ViewMode.First;

        /// <summary>
        /// The unit direction from the pivot to the camera in the rig's frame for a pitch (the shoulder offset turned
        /// about x by the pitch): looking up lowers the camera, as in v1.
        /// </summary>
        /// <remarks>
        /// Already pitched: turn it only by the rig's yaw (the body's basis), never by the pivot's basis, which holds
        /// the pitch again (the double pitch of T-295's review).
        /// </remarks>
        public static (double X, double Y, double Z) Direction(double pitch, double pullOut = 0)
        {
            var max = FullDistance(pullOut);
            return PivotToRig(pitch, (Side / max, Up / max, (Back + pullOut) / max));
        }

        /// <summary>
        /// A vector in the pivot's (pitched) frame, e.g. <see cref="LocalOffset"/>, in the rig's yaw-only frame: turned
        /// about x by the pitch, as the pivot node's rotation does.
        /// </summary>
        public static (double X, double Y, double Z) PivotToRig(double pitch, (double X, double Y, double Z) local)
        {
            double c = Math.Cos(pitch), s = Math.Sin(pitch);
            return (local.X, local.Y * c - local.Z * s, local.Y * s + local.Z * c);
        }

        /// <summary>
        /// The camera distance from the pivot (controls.js <c>cameraDistance</c> and the ground clamp of
        /// <c>updateCamera</c>): the full distance, or <paramref name="hitDistance"/> − margin if an obstacle is hit,
        /// never below <see cref="MinDistance"/>, and not below <see cref="MinHeight"/> above the ground when the
        /// direction points down. <paramref name="pivotY"/> is the pivot's height above the ground.
        /// </summary>
        public static double Distance(double pitch, double? hitDistance, double pivotY = PivotHeight, double pullOut = 0)
        {
            var distance = FullDistance(pullOut);
            if (hitDistance is { } hit)
            {
                distance = Math.Min(distance, hit - Margin);
            }
            distance = Math.Max(distance, MinDistance);
            var dirY = Direction(pitch, pullOut).Y;
            if (dirY < 0 && pivotY + dirY * distance < MinHeight)
            {
                distance = Math.Max(MinDistance, (pivotY - MinHeight) / -dirY);
            }
            return distance;
        }

        /// <summary>
        /// The camera's offset from the pivot in the pivot's own (pitched) frame: (0, eye − pivot, 0) in first person,
        /// else the shoulder offset scaled to <see cref="Distance"/>.
        /// </summary>
        public static (double X, double Y, double Z) LocalOffset(ViewMode view, double pitch, double? hitDistance,
            double pivotY = PivotHeight, double pullOut = 0)
        {
            if (view == ViewMode.First)
            {
                return (0, PlayerMotion.EyeHeight - PivotHeight, 0);
            }
            var k = Distance(pitch, hitDistance, pivotY, pullOut) / FullDistance(pullOut);
            return (Side * k, Up * k, (Back + pullOut) * k);
        }

        /// <summary>
        /// The distance along the camera ray within which the third-person aim skips hits (main.js:301
        /// <c>behind</c>): camera-to-pivot distance minus <see cref="AimSkipMargin"/>, at least 0; 0 in first person.
        /// </summary>
        public static double AimSkip(ViewMode view, double cameraToPivot) =>
            view == ViewMode.First ? 0 : Math.Max(0, cameraToPivot - AimSkipMargin);
    }

    /// <summary>
    /// Pure blend of the worker's idle / walk / run clips by speed (player.js <c>updateModel</c>, as Unity's twin):
    /// weights eased towards their targets, walk and run sped up with the speed.
    /// </summary>
    public sealed class WorkerBlend
    {
        /// <summary>The glTF clip names the worker uses (player.js:11 <c>CLIP_FOR</c>, prefix <c>CharacterArmature|</c>).</summary>
        public const string IdleClip = "Idle";

        /// <summary>Walk clip name.</summary>
        public const string WalkClip = "Walk";

        /// <summary>Run clip name.</summary>
        public const string RunClip = "Run";

        /// <summary>The worker's height, metres (player.js:9 <c>WORKER_HEIGHT_M</c>).</summary>
        public const double HeightM = 1.8;

        /// <summary>The worker model file under the assets folder (player.js:8 <c>WORKER_FILE</c>).</summary>
        public const string File = "models/Worker.glb";

        /// <summary>The armature name the worker's glTF clips start with (<c>CharacterArmature|Walk</c>).</summary>
        public const string ArmaturePrefix = "CharacterArmature";

        /// <summary>Current weight of the idle clip.</summary>
        public double Idle { get; private set; } = 1;

        /// <summary>Current weight of the walk clip.</summary>
        public double Walk { get; private set; }

        /// <summary>Current weight of the run clip.</summary>
        public double Run { get; private set; }

        /// <summary>The share of moving clips (walk + run), the idle↔move blend amount.</summary>
        public double Moving => Walk + Run;

        /// <summary>The share of run within the moving clips, the walk↔run blend amount.</summary>
        public double Running => Moving > 1e-6 ? Run / Moving : 0;

        /// <summary>
        /// One frame at <paramref name="speed"/> m/s: player.js's targets (moving = speed / 1.0, running =
        /// (speed − 2.5) / 0.9, both clamped) approached with the factor 1 − e^(−10 dt).
        /// </summary>
        public void Update(double speed, double dt)
        {
            var moving = Clamp01(speed / 1.0);
            var running = Clamp01((speed - 2.5) / 0.9);
            var k = 1 - Math.Exp(-10 * Math.Max(0, dt));
            Idle += (1 - moving - Idle) * k;
            Walk += (moving * (1 - running) - Walk) * k;
            Run += (moving * running - Run) * k;
        }

        /// <summary>
        /// Ground speed of the walk and the run clip at their own pace for a worker 1.8 m high, m/s: how fast the standing foot
        /// moves back (measured from Worker.glb by a test). Played faster or slower by speed / this, the feet do not slide.
        /// </summary>
        public const double WalkClipMps = 1.31, RunClipMps = 3.13;

        /// <summary>Playback speed of the idle clip: its breath takes 1.7 s, too fast for a resting person.</summary>
        public const double IdleTimeScale = 0.6;

        /// <summary>Playback speed of the walk clip (player.js divides by 1.8, which lets the feet slide).</summary>
        public static double WalkTimeScale(double speed) => Math.Max(0.5, Math.Min(2.2, speed / WalkClipMps));

        /// <summary>Playback speed of the run clip.</summary>
        public static double RunTimeScale(double speed) => Math.Max(0.8, Math.Min(1.4, speed / RunClipMps));

        /// <summary>
        /// True if an imported animation name is the glTF clip <paramref name="clip"/>: the name without the armature
        /// prefix and its one separator character, or else the part after the last '|', equals it.
        /// </summary>
        public static bool IsClip(string importedName, string clip)
        {
            var name = importedName;
            if (name.StartsWith(ArmaturePrefix, StringComparison.Ordinal) && name.Length > ArmaturePrefix.Length + 1)
            {
                name = name.Substring(ArmaturePrefix.Length + 1);
            }
            else if (name.LastIndexOf('|') is var bar && bar >= 0)
            {
                name = name.Substring(bar + 1);
            }
            return string.Equals(name, clip, StringComparison.Ordinal);
        }

        private static double Clamp01(double v) => Math.Max(0, Math.Min(1, v));
    }
}

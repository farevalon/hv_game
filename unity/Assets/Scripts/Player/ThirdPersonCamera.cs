#nullable enable

using System;

namespace HvGame.Game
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
    /// Pure maths of the camera placement (T-265; no UnityEngine, so edit-mode tests cover it), version 1's values from
    /// web/js/controls.js. Frame: the player's local frame (x right, y up, z forward, origin at the feet), pitch in
    /// radians positive looking down (Unity's X rotation, <see cref="PlayerMotion.Look"/>). The camera orbits the pivot
    /// at <see cref="PivotHeight"/>; in third person it sits at the shoulder offset rotated by the pitch and is pulled in
    /// when an obstacle lies between the pivot and the camera (the MonoBehaviour casts the ray and passes the hit
    /// distance). Camera data never reaches the rules: <c>Game</c> gets the feet x/z and elevation only.
    /// </summary>
    public static class ThirdPersonCamera
    {
        /// <summary>The point the camera orbits, metres above the feet (controls.js:10 <c>PIVOT_HEIGHT</c>).</summary>
        public const float PivotHeight = 1.6f;

        /// <summary>Camera offset to the right of the pivot, metres (controls.js:13 <c>THIRD_PERSON.side</c>).</summary>
        public const float Side = 0.45f;

        /// <summary>Camera offset above the pivot, metres (controls.js:13 <c>THIRD_PERSON.up</c>).</summary>
        public const float Up = 0.35f;

        /// <summary>Camera offset behind the pivot, metres (controls.js:13 <c>THIRD_PERSON.back</c>).</summary>
        public const float Back = 3.0f;

        /// <summary>Gap kept in front of a wall between the camera and the player, metres (controls.js:14).</summary>
        public const float Margin = 0.2f;

        /// <summary>The camera never comes nearer the pivot than this, metres (controls.js:15).</summary>
        public const float MinDistance = 0.35f;

        /// <summary>Lowest camera height above the feet when it would go below the ground, metres (controls.js:227).</summary>
        public const float MinHeight = 0.3f;

        /// <summary>
        /// Hits nearer the camera than (camera-to-pivot distance minus this) are skipped by the third-person aim, so
        /// the worker's own head and shoulder never block it (main.js:301).
        /// </summary>
        public const float AimSkipMargin = 0.3f;

        /// <summary>The full camera distance from the pivot, metres: the length of the shoulder offset (about 3.05 m).</summary>
        public static float MaxDistance => FullDistance(0f);

        /// <summary>The full distance with the camera <paramref name="pullOut"/> metres farther back (a fall, T-417).</summary>
        public static float FullDistance(float pullOut) =>
            (float)Math.Sqrt(Side * Side + Up * Up + (Back + pullOut) * (Back + pullOut));

        /// <summary>The other view (controls.js <c>nextView</c>); stays first person if third person is not allowed (VR).</summary>
        public static ViewMode Next(ViewMode view, bool allowThirdPerson = true) =>
            view == ViewMode.First && allowThirdPerson ? ViewMode.Third : ViewMode.First;

        /// <summary>
        /// The unit direction from the pivot to the third-person camera in the player's frame for a pitch: the
        /// shoulder offset (side, up, −back) rotated about x. Looking down raises the camera, as in v1.
        /// </summary>
        public static (float X, float Y, float Z) Direction(float pitch, float pullOut = 0f)
        {
            var (y, z) = RotateX(Up, -Back - pullOut, pitch);
            var max = FullDistance(pullOut);
            return (Side / max, y / max, z / max);
        }

        /// <summary>
        /// The camera distance from the pivot (controls.js <c>cameraDistance</c> and the ground clamp of
        /// <c>updateCamera</c>): the full distance, or <paramref name="hitDistance"/> − margin if an obstacle is hit
        /// along the direction, never below <see cref="MinDistance"/>; and not below <see cref="MinHeight"/> above
        /// the ground when the direction points down. <paramref name="pivotHeight"/> is the pivot above the ground.
        /// </summary>
        public static float Distance(float pitch, float? hitDistance, float pivotHeight = PivotHeight, float pullOut = 0f)
        {
            var distance = FullDistance(pullOut);
            if (hitDistance is { } hit && hit - Margin < distance)
            {
                distance = hit - Margin;
            }
            distance = Math.Max(distance, MinDistance);
            var dirY = Direction(pitch, pullOut).Y;
            if (dirY < 0 && pivotHeight + dirY * distance < MinHeight)
            {
                distance = Math.Max(MinDistance, (pivotHeight - MinHeight) / -dirY);
            }
            return distance;
        }

        /// <summary>
        /// The camera position in the player's frame (feet at the origin): at the eye
        /// (<see cref="PlayerMotion.EyeHeight"/>) in first person; else the pivot plus the direction times
        /// <see cref="Distance"/>.
        /// </summary>
        public static (float X, float Y, float Z) LocalPosition(ViewMode view, float pitch, float? hitDistance)
        {
            if (view == ViewMode.First)
            {
                return (0f, PlayerMotion.EyeHeight, 0f);
            }
            var d = Distance(pitch, hitDistance);
            var (x, y, z) = Direction(pitch);
            return (x * d, PivotHeight + y * d, z * d);
        }

        /// <summary>
        /// The distance along the camera ray within which the third-person aim skips hits (main.js:301
        /// <c>behind</c>): camera-to-pivot distance minus <see cref="AimSkipMargin"/>, at least 0; 0 in first person.
        /// </summary>
        public static float AimSkip(ViewMode view, float cameraToPivot) =>
            view == ViewMode.First ? 0f : Math.Max(0f, cameraToPivot - AimSkipMargin);

        private static (float Y, float Z) RotateX(float y, float z, float angle)
        {
            var c = (float)Math.Cos(angle);
            var s = (float)Math.Sin(angle);
            // Unity's rotation about +x (left-handed): forward (0, 0, 1) tips down to (0, −sin a, cos a).
            return (y * c - z * s, y * s + z * c);
        }
    }

    /// <summary>
    /// Pure blend of the worker's idle / walk / run clips by speed (player.js <c>updateModel</c>, T-265): weights
    /// eased towards their targets, walk and run sped up with the speed. No UnityEngine.
    /// </summary>
    public sealed class WorkerBlend
    {
        /// <summary>The glTF clip names the worker uses (player.js:11 <c>CLIP_FOR</c>, prefix <c>CharacterArmature|</c>).</summary>
        public const string IdleClip = "Idle";

        /// <summary>Walk clip name.</summary>
        public const string WalkClip = "Walk";

        /// <summary>Run clip name.</summary>
        public const string RunClip = "Run";

        /// <summary>The electrocution's shock clip (player.js:11 <c>shock: "HitRecieve"</c>, the glb's spelling).</summary>
        public const string ShockClip = "HitRecieve";

        /// <summary>The death clip that follows the shock (player.js:11 <c>death: "Death"</c>).</summary>
        public const string DeathClip = "Death";

        /// <summary>Seconds the shock clip convulses before the death clip (player.js:504, 655: 0.6 s).</summary>
        public const float ShockSeconds = 0.6f;

        /// <summary>Playback speed of the looping shock clip (player.js:507: timeScale 3).</summary>
        public const float ShockTimeScale = 3f;

        /// <summary>Playback speed of the death clip, played once and held (player.js:659: timeScale 1.2).</summary>
        public const float DeathTimeScale = 1.2f;

        /// <summary>
        /// The electrocution pose <paramref name="seconds"/> after the electrocution (player.js
        /// <c>animateModelElectrocution</c>): the shock clip until <see cref="ShockSeconds"/>, then the death clip.
        /// </summary>
        public static string ElectrocutionClip(double seconds) => seconds < ShockSeconds ? ShockClip : DeathClip;

        /// <summary>Current weight of the idle clip.</summary>
        public float Idle { get; private set; } = 1f;

        /// <summary>Current weight of the walk clip.</summary>
        public float Walk { get; private set; }

        /// <summary>Current weight of the run clip.</summary>
        public float Run { get; private set; }

        /// <summary>
        /// One frame at <paramref name="speed"/> m/s: player.js's targets (moving = speed / 1.0, running =
        /// (speed − 2.5) / 0.9, both clamped) approached with the factor 1 − e^(−10 dt).
        /// </summary>
        public void Update(float speed, float dt)
        {
            var moving = Clamp01(speed / 1.0f);
            var running = Clamp01((speed - 2.5f) / 0.9f);
            var k = 1f - (float)Math.Exp(-10 * Math.Max(0f, dt));
            Idle += (1 - moving - Idle) * k;
            Walk += (moving * (1 - running) - Walk) * k;
            Run += (moving * running - Run) * k;
        }

        /// <summary>Playback speed of the walk clip (player.js:612: speed / 1.8 within 0.7-1.6).</summary>
        public static float WalkTimeScale(float speed) => Math.Max(0.7f, Math.Min(1.6f, speed / 1.8f));

        /// <summary>Playback speed of the run clip (player.js:613: speed / 3.6 within 0.8-1.4).</summary>
        public static float RunTimeScale(float speed) => Math.Max(0.8f, Math.Min(1.4f, speed / 3.6f));

        /// <summary>
        /// Ground speed of the walk and the run clip at their own pace for a worker 1.8 m high, m/s, version 3's (T-481): how fast the standing foot
        /// moves back. Played faster or slower by speed / this, the feet do not slide. The desktop game uses them, version 2 keeps player.js's 1.8 and 3.6.
        /// </summary>
        public const double WalkClipMps = 1.31, RunClipMps = 3.13;

        /// <summary>The feet of one who walks move at least this far past each other, metres (about 1.6 in the walk; a worker who glides has 0, T-483).</summary>
        public const double LeastSwingM = 0.4;

        /// <summary>The middle of the worker's box is this far ahead of the file's origin, and the origin this far above the soles, metres (T-483).</summary>
        public const float AheadM = 0.089f, LiftM = 0.004f;

        /// <summary>Playback speed of the idle clip in the desktop game: its breath takes 1.7 s, too fast for a resting person.</summary>
        public const float IdlePace = 0.6f;

        /// <summary>Playback speed of the walk clip in the desktop game.</summary>
        public static float WalkPace(float speed) => (float)Math.Max(0.5, Math.Min(2.2, speed / WalkClipMps));

        /// <summary>Playback speed of the run clip in the desktop game.</summary>
        public static float RunPace(float speed) => (float)Math.Max(0.8, Math.Min(1.4, speed / RunClipMps));

        /// <summary>
        /// True if an imported clip name is the glTF animation <paramref name="clip"/> (player.js finds
        /// <c>CharacterArmature|Idle</c>): the name without the armature prefix and its one separator character (an
        /// importer may write '|' as another character), or else the part after the last '|', equals it.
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

        /// <summary>The armature name the worker's glTF clips start with (<c>CharacterArmature|Walk</c>).</summary>
        public const string ArmaturePrefix = "CharacterArmature";

        private static float Clamp01(float v) => Math.Max(0f, Math.Min(1f, v));
    }
}

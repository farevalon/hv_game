#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// Pure movement and look maths of the first-person player (no UnityEngine, so edit-mode tests cover it). Values
    /// are version 1's (web/js/controls.js: WALK, RUN, EYE_HEIGHT, the 0.0022 rad/pixel mouse look, the ±1.4 rad pitch;
    /// web/js/main.js: the movement limit <c>layout.area_m / 2 - 0.3</c>). Not game rules: those stay in the rules'
    /// <c>Game</c>; the player only feeds its feet position and <c>bumped</c> to <c>Game.Update</c>.
    /// </summary>
    public static class PlayerMotion
    {
        /// <summary>Walking speed, m/s (controls.js WALK).</summary>
        public const float WalkSpeed = 2.2f;

        /// <summary>Running speed with Sprint held, m/s (controls.js RUN).</summary>
        public const float RunSpeed = 3.6f;

        /// <summary>Camera height above the feet in first person, metres (controls.js EYE_HEIGHT).</summary>
        public const float EyeHeight = 1.7f;

        /// <summary>Longest movement step, seconds (main.js clamps the clock's delta to 0.1).</summary>
        public const float MaxStepSeconds = 0.1f;

        /// <summary>Margin between the area edge and the movement limit, metres (main.js).</summary>
        public const float LimitMargin = 0.3f;

        /// <summary>Mouse look, radians per pixel of pointer movement (controls.js).</summary>
        public const float MouseRadiansPerPixel = 0.0022f;

        /// <summary>Stick look at full deflection, radians per second (gamepad; no v1 equivalent).</summary>
        public const float StickRadiansPerSecond = 2.5f;

        /// <summary>Largest pitch up or down, radians (controls.js:107 clamps the pitch to ±1.35).</summary>
        public const float MaxPitch = 1.35f;

        /// <summary>The movement limit for a square area of side <paramref name="areaM"/>: |x|, |z| ≤ area/2 − 0.3.</summary>
        public static float Limit(double areaM)
        {
            if (!(areaM > 2 * LimitMargin))
            {
                throw new ArgumentOutOfRangeException(nameof(areaM), areaM, "area must be larger than twice the margin");
            }
            return (float)(areaM / 2 - LimitMargin);
        }

        /// <summary>Clamps one coordinate to [−limit, limit].</summary>
        public static float Clamp(float value, float limit) => Math.Max(-limit, Math.Min(limit, value));

        /// <summary>
        /// The horizontal step for a move input (x = strafe right, y = forward, each −1..1) at heading
        /// <paramref name="yaw"/> (radians, 0 = facing +z, positive turns towards +x as Unity's Y rotation).
        /// Diagonals are normalised like v1; a stick's partial deflection keeps its length below 1.
        /// </summary>
        public static (float dx, float dz) Step(float moveX, float moveY, float yaw, bool sprint, float dt)
        {
            var length = (float)Math.Sqrt(moveX * moveX + moveY * moveY);
            if (length < 1e-4f || dt <= 0)
            {
                return (0f, 0f);
            }
            if (length > 1f)
            {
                moveX /= length;
                moveY /= length;
            }
            var distance = (sprint ? RunSpeed : WalkSpeed) * dt;
            var sin = (float)Math.Sin(yaw);
            var cos = (float)Math.Cos(yaw);
            // forward = (sin, cos), right = (cos, −sin) in (x, z).
            return ((sin * moveY + cos * moveX) * distance, (cos * moveY - sin * moveX) * distance);
        }

        /// <summary>
        /// The heading that faces along (<paramref name="dx"/>, <paramref name="dz"/>) in this class's convention
        /// (0 = +z, forward = (sin yaw, cos yaw)); 0 for a zero vector. Version 1 faces a point with
        /// controls.js <c>lookAt</c> (rig yaw <c>atan2(-dx, -dz)</c>, forward = (-sin, -cos)): see
        /// <see cref="FromV1Yaw"/>.
        /// </summary>
        public static float YawTowards(double dx, double dz) =>
            dx == 0 && dz == 0 ? 0f : (float)Math.Atan2(dx, dz);

        /// <summary>
        /// Converts a version 1 rig yaw (three.js <c>rig.rotation.y</c>, forward = (-sin, -cos) because a three.js
        /// camera looks along -z) to this class's heading (forward = (sin, cos)): the two differ by half a turn.
        /// </summary>
        public static float FromV1Yaw(double v1Yaw) => (float)Math.IEEERemainder(v1Yaw + Math.PI, 2 * Math.PI);

        /// <summary>
        /// Limits a step from (x, z) so the end stays inside the limit; returns the allowed step. Reaching the limit
        /// is not a bump (v1's tryMove clamps first and sets <c>bumped</c> only for obstacles).
        /// </summary>
        public static (float dx, float dz) ClampStep(float x, float z, float dx, float dz, float limit) =>
            (Clamp(x + dx, limit) - x, Clamp(z + dz, limit) - z);

        /// <summary>
        /// New (yaw, pitch) after a look input: pointer deltas are pixels (no <paramref name="dt"/>), stick values are
        /// rates (scaled by <paramref name="dt"/>). Pitch is positive looking down (Unity's X rotation) and clamped.
        /// </summary>
        public static (float yaw, float pitch) Look(float yaw, float pitch, float lookX, float lookY, bool pointer,
            float dt)
        {
            var scale = pointer ? MouseRadiansPerPixel : StickRadiansPerSecond * dt;
            yaw += lookX * scale;
            pitch = Math.Max(-MaxPitch, Math.Min(MaxPitch, pitch - lookY * scale));
            const float tau = (float)(2 * Math.PI);
            yaw %= tau;
            return (yaw, pitch);
        }
    }

    /// <summary>
    /// Drops pointer look input while the cursor lock settles (T-261). The click that takes the lock comes with the
    /// pointer's own move to the click point (a user's hand, or Playwright's move before the click), and that delta
    /// arrived as look input on the frame the lock was taken: in the CI play-through it turned the spawn view by about
    /// 150 degrees and 44 degrees down, into the perimeter fence behind the start. Pure (no UnityEngine): call
    /// <see cref="Allow"/> once per frame with the current lock state.
    /// </summary>
    public sealed class PointerLookSettle
    {
        /// <summary>Frames without pointer look from the frame the lock is taken (that frame and the next).</summary>
        public const int SettleFrames = 2;

        private bool _wasLocked;
        private int _skip;

        /// <summary>True if this frame's pointer look may turn the view; false while unlocked or settling.</summary>
        public bool Allow(bool locked)
        {
            if (locked && !_wasLocked)
            {
                _skip = SettleFrames;
            }
            _wasLocked = locked;
            if (!locked)
            {
                return false;
            }
            if (_skip > 0)
            {
                _skip--;
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Whether the player is in play (main.js <c>controls.enabled</c>), apart from the pointer lock (T-263). As on
    /// /play/, the run goes on with the keyboard without the lock (WASD move; mouse look needs the lock, a click takes
    /// it): the player is in play from the spawn, and again whenever a panel closes (main.js <c>resume</c>) or the
    /// lock is taken. Only losing the lock during play, with no panel open (WebGL: the browser's own Esc), stops it,
    /// which opens the pause screen (main.js <c>pointerlockchange</c>). A panel releasing the lock as it opens is not
    /// a loss: input is already disabled then. Pure (no UnityEngine): call <see cref="Update"/> once per frame.
    /// </summary>
    public sealed class PlayActivity
    {
        private bool _wasLocked;
        private bool _wasInputEnabled = true;

        /// <summary>True while in play (keyboard movement allowed; mouse look also needs the lock).</summary>
        public bool InPlay { get; private set; } = true;

        /// <summary>
        /// Updates <see cref="InPlay"/> from this frame's lock state and whether input is enabled (no panel). With a
        /// <paramref name="free"/> pointer (<see cref="CursorLock.Free"/>) play needs no lock, so letting go of one is no loss.
        /// </summary>
        public bool Update(bool locked, bool inputEnabled, bool free = false)
        {
            if (_wasLocked && !locked && _wasInputEnabled && inputEnabled && !free)
            {
                InPlay = false; // the lock was lost during play: pause
            }
            if (locked || (inputEnabled && !_wasInputEnabled))
            {
                InPlay = true; // the lock was taken, or a panel closed
            }
            _wasLocked = locked;
            _wasInputEnabled = inputEnabled;
            return InPlay;
        }

        /// <summary>
        /// Whether a click may take the pointer lock this frame (<see cref="CursorLock.Want"/>): in play and no panel
        /// open. It turns true in the frame a panel closes (input enabled again puts the player back in play), which is
        /// when the WebGL plugin asks for the lock if a click on the panel closed it (T-269: Resume locks in one click).
        /// </summary>
        public static bool WantsLock(bool inputEnabled, bool inPlay) => inputEnabled && inPlay;

        /// <summary>Back in play (a click on the game view, main.js <c>resume</c>).</summary>
        public void Resume() => InPlay = true;

        /// <summary>
        /// True if the "Click to look around" hint shows: in play, no panel open (input enabled), the pointer not
        /// locked and no gamepad in use (a stick looks without the lock).
        /// </summary>
        public static bool ShowLookHint(bool inPlay, bool inputEnabled, bool locked, bool gamepad) =>
            inPlay && inputEnabled && !locked && !gamepad;
    }
}

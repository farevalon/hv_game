#nullable enable

using System;
using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>The short animations of the worker (player.js <c>play</c>); the electrocution is separate.</summary>
    public enum WorkerMove
    {
        /// <summary>Works on the aimed object.</summary>
        Interact,

        /// <summary>Uses the extinguisher.</summary>
        Spray,

        /// <summary>A small nod after a done step.</summary>
        Nod,

        /// <summary>A finished station: the clip is a wave, named as in player.js.</summary>
        ThumbsUp,

        /// <summary>Steps back from a vicinity zone.</summary>
        Recoil,

        /// <summary>Looks around after an outage.</summary>
        LookAround,

        /// <summary>A finished station in a cheerful mood (T-471): a real thumbs-up (<see cref="WorkerThumb"/>).</summary>
        GoodJob,
    }

    /// <summary>
    /// The worker's running short animation (player.js <c>startClip</c> and the overlays of <c>updateModel</c>): which clip
    /// of Worker.glb it plays, how far, how strongly over the locomotion, and the turns of torso and head on top. Pure.
    /// </summary>
    public sealed class WorkerMoves
    {
        private double _t;
        private double _angle;

        /// <summary>The running animation, or null.</summary>
        public WorkerMove? Current { get; private set; }

        /// <summary>The glTF clip shown (it stays set while it fades out), or null.</summary>
        public string? Clip { get; private set; }

        /// <summary>How far the clip is, 0..1.</summary>
        public double Progress { get; private set; }

        /// <summary>The clip's weight over the locomotion, 0..1.</summary>
        public double Weight { get; private set; }

        /// <summary>The torso's turn about its long axis, radians.</summary>
        public double TorsoYaw { get; private set; }

        /// <summary>The head's turn about its long axis, radians.</summary>
        public double HeadYaw { get; private set; }

        /// <summary>The head's nod, radians.</summary>
        public double HeadPitch { get; private set; }

        /// <summary>The body's step back, metres (visual only: the player's position does not move).</summary>
        public double Back { get; private set; }

        /// <summary>How far the hand is up with the thumb, 0..1.</summary>
        public double Thumb { get; private set; }

        /// <summary>Length of <paramref name="move"/>, seconds (player.js <c>DURATIONS</c>).</summary>
        public static double Seconds(WorkerMove move) => move switch
        {
            WorkerMove.Interact => 0.9,
            WorkerMove.Spray => 1.8,
            WorkerMove.Nod => 0.7,
            WorkerMove.ThumbsUp => 1.2,
            WorkerMove.Recoil => 0.8,
            WorkerMove.GoodJob => 1.5,
            _ => 3.5,
        };

        /// <summary>The clip of <paramref name="move"/> (player.js <c>CLIP_FOR</c>), or null: it only turns head and torso.</summary>
        public static string? ClipOf(WorkerMove move) => move switch
        {
            WorkerMove.Interact or WorkerMove.Spray => "Interact",
            WorkerMove.ThumbsUp => "Wave",
            WorkerMove.Recoil => "HitRecieve", // the model's spelling
            _ => null,
        };

        /// <summary>Starts <paramref name="move"/>; <paramref name="angle"/> is the direction of what it is aimed at (<see cref="AngleTo"/>).</summary>
        public void Play(WorkerMove move, double angle = 0)
        {
            if (move == WorkerMove.Nod && Current != null)
            {
                return; // main.js: only when nothing else runs
            }
            Current = move;
            _t = 0;
            _angle = Math.Clamp(angle, -0.9, 0.9);
            if (ClipOf(move) is { } clip)
            {
                Clip = clip;
                Progress = 0;
            }
        }

        /// <summary>A station is done: <paramref name="move"/>, or none; then the nod for its last step, begun in the same moment, stops too.</summary>
        public void Finish(WorkerMove? move)
        {
            if (move is { } m)
            {
                Play(m);
            }
            else if (Current == WorkerMove.Nod)
            {
                Reset();
            }
        }

        /// <summary>Back to the neutral pose (respawn, a new run).</summary>
        public void Reset()
        {
            Current = null;
            Clip = null;
            Progress = Weight = TorsoYaw = HeadYaw = HeadPitch = Back = Thumb = 0;
        }

        /// <summary>One frame of <paramref name="dt"/> seconds.</summary>
        public void Tick(double dt)
        {
            TorsoYaw = HeadYaw = HeadPitch = Back = 0;
            _t += dt;
            Thumb = Math.Clamp(Thumb + dt / (Current == WorkerMove.GoodJob && _t < Seconds(WorkerMove.GoodJob) - 0.25 ? 0.25 : -0.25), 0, 1);
            if (Current is { } move && _t < Seconds(move))
            {
                var f = _t / Seconds(move);
                var bell = Math.Sin(Math.PI * f);
                var clip = ClipOf(move);
                Weight = Math.Clamp(Weight + (clip != null ? dt / 0.15 : -dt / 0.2), 0, 1);
                Progress = clip != null ? f : Progress;
                switch (move)
                {
                    case WorkerMove.Interact:
                        TorsoYaw = _angle * bell;
                        break;
                    case WorkerMove.Spray:
                        TorsoYaw = _angle * Math.Min(1, f * 5);
                        break;
                    case WorkerMove.Nod:
                        HeadPitch = Math.Sin(f * Math.PI * 4) * 0.25 * (1 - f);
                        break;
                    case WorkerMove.Recoil:
                        Back = 0.3 * bell;
                        break;
                    case WorkerMove.LookAround:
                        HeadYaw = Math.Sin(_t * 2.2) * 0.9;
                        TorsoYaw = Math.Sin(_t * 2.2 - 0.4) * 0.25;
                        break;
                }
                return;
            }
            Current = null;
            Weight = Math.Max(0, Weight - dt / 0.2); // the last pose fades out
            if (Weight <= 0)
            {
                Clip = null;
            }
        }

        /// <summary>
        /// The animation of a done step (main.js on <c>effect</c>): spraying if its tool or requirement is the CO2
        /// extinguisher, else working.
        /// </summary>
        public static WorkerMove For(Game game, int station, string? target)
        {
            const string spray = "co2_extinguisher";
            foreach (var step in game.Cases[station].Steps)
            {
                switch (step)
                {
                    case InteractStep i when i.Target == target:
                        return i.Requires.Contains(spray) ? WorkerMove.Spray : WorkerMove.Interact;
                    case UseStep u when u.Target == target:
                        return u.Tool == spray || u.Requires.Contains(spray) ? WorkerMove.Spray : WorkerMove.Interact;
                }
            }
            return WorkerMove.Interact;
        }

        /// <summary>
        /// The direction of (<paramref name="px"/>, <paramref name="pz"/>) seen from the feet at (x, z) looking along
        /// <paramref name="yaw"/> (player.js <c>angleTo</c>): 0 = straight ahead, positive = left.
        /// </summary>
        public static double AngleTo(double x, double z, double yaw, double px, double pz)
        {
            double dx = px - x, dz = pz - z, c = Math.Cos(yaw), s = Math.Sin(yaw);
            return Math.Atan2(-(dx * c - dz * s), -(dx * s + dz * c));
        }
    }
}

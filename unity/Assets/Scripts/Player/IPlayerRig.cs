#nullable enable

using System;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What differs between the player at a screen (<see cref="DesktopRig"/>) and the one in a headset (<see cref="XrRig"/>), as version 3's interface of
    /// the same name. The body is the same for both: <see cref="FirstPersonPlayer"/> holds the feet, the heading and the climbing, and the rules see only that.
    /// </summary>
    public interface IPlayerRig
    {
        /// <summary>The player wears a headset: always first person, no body, and nothing but the player moves the view.</summary>
        bool InHeadset { get; }

        /// <summary>The camera the player sees with.</summary>
        Camera Eye { get; }

        /// <summary>
        /// What the hand points along, or null while it cannot reach anything. Only in the headset: at a screen <see cref="AimPanel"/> aims with the camera itself.
        /// </summary>
        Ray? Pointer { get; }

        /// <summary>What the thermographic camera in the hand sees: its place, the vertical angle of its view in degrees and its width per height.</summary>
        (Transform At, float FovDeg, float Aspect) Looks { get; }

        /// <summary>Where the extinguisher in the hand sprays from, or null without one.</summary>
        Vector3? SprayFrom { get; }

        /// <summary>No lightning may begin now, as the view has pulsed enough (T-565). Only in the headset, where jumps and turns count too.</summary>
        bool SkyWaits { get; }
    }

    /// <summary>The player at a screen: today's classes, unchanged.</summary>
    public sealed class DesktopRig : IPlayerRig
    {
        private readonly FirstPersonPlayer _player;
        private readonly Func<WorkerView?> _worker;

        /// <summary>The rig of <paramref name="player"/>; <paramref name="worker"/>: the dressed worker, null in version 2.</summary>
        public DesktopRig(FirstPersonPlayer player, Func<WorkerView?> worker) => (_player, _worker) = (player, worker);

        /// <inheritdoc/>
        public bool InHeadset => false;

        /// <inheritdoc/>
        public Camera Eye => _player.Eye;

        /// <inheritdoc/>
        public Ray? Pointer => null;

        /// <inheritdoc/>
        public (Transform At, float FovDeg, float Aspect) Looks => (Eye.transform, Eye.fieldOfView, Eye.aspect);

        /// <inheritdoc/>
        public Vector3? SprayFrom => _worker() is { } worker && worker != null ? worker.Nozzle : null;

        /// <inheritdoc/>
        public bool SkyWaits => false; // a lightning alone is one flash in ten seconds or more
    }
}

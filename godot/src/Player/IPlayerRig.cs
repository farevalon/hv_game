#nullable enable

using System;
using Godot;
using HvGame.Rules;

namespace HvGame.Player
{
    /// <summary>What the world, its effects and the UI need of the player's rig: <see cref="DesktopRig"/> or <c>XrRig</c> (T-304).</summary>
    public interface IPlayerRig
    {
        /// <summary>The camera the player sees with.</summary>
        Camera3D Camera { get; }

        /// <summary>The player's body (hidden in first person; the effects stand on it).</summary>
        WorkerModel Worker { get; }

        /// <summary>What the player aims at within reach (last physics frame), or null.</summary>
        CollisionObject3D? Aimed { get; }

        /// <summary>The rules' hit for <see cref="Aimed"/>, with its label and info.</summary>
        Hit? AimedHit { get; }

        /// <summary>True if <see cref="Aimed"/> is the kiosk's SCADA screen.</summary>
        bool AimedScreen { get; }

        /// <summary>The UI's clock of the electrocution sequence and "Reduce flashing" (set by the world).</summary>
        Func<(double Elapsed, bool Reduced)>? Electrocution { get; set; }

        /// <summary>The electrocution sequence now: seconds since its start (below 0 = none) and "Reduce flashing".</summary>
        (double Elapsed, bool Reduced) Struck { get; }

        /// <summary>The last fall is that of burning clothes, not of an electrocution.</summary>
        bool Burning { get; }

        /// <summary>Where the extinguisher's spray starts.</summary>
        Vector3 SprayFrom { get; }

        /// <summary>What the thermographic camera in hand sees: its pose, vertical field of view and width per height.</summary>
        (Transform3D Pose, double FovDeg, double Aspect) Looks { get; }
    }
}

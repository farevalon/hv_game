#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.Rules;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The scene side of electrocution, respawn, step effects and the end of the run (T-91), wired like web/js/main.js
    /// on the runner's event hub. No rules: the rules decide when the player is electrocuted, how long the death
    /// sequence lasts (<c>Game.DeathTime</c>), where the respawn is and what counts as a violation; this only moves
    /// the player and freezes input.
    /// <list type="bullet">
    /// <item><c>electrocuted</c>: input frozen while <c>Game.Dying</c> (main.js <c>controls.frozen</c>), and after the
    /// run ends (<c>Game.Finished</c>: game over or route time-out).</item>
    /// <item><c>respawn</c>: teleport to the event's point, step out to a free spot outside any violation if an effect
    /// now covers it, and face the station's first target (at the station) or its approach.</item>
    /// <item><c>effect</c>: after GameRunner's <c>ApplyEffect</c>, the station's targets are re-read into the rules
    /// (main.js <c>Object.assign(game.stations[i].targets, gameTargets(...))</c>) and the player steps out of a moved
    /// obstacle to the nearest free spot outside any violation (controls.js <c>pushOut</c>).</item>
    /// <item><c>finished</c>: <see cref="RunEnded"/> with the rules' report (the <see cref="ReportPanel"/>, T-96, shows it).</item>
    /// </list>
    /// Runs before the player (execution order -50, after <see cref="PlayerGate"/>'s -100), so the freeze holds for
    /// the frame's movement even though GameRunner re-gates the player for open panels. Added by
    /// <see cref="ElectrocutionPanel"/> (one registry line, no scene edit).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class DeathSequence : MonoBehaviour
    {
        // Ignore the ground under the feet: the overlap capsule starts this far above them.
        private const float FloorClearanceM = 0.05f;

        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private GameRunner? _runner;

        /// <summary>The rules' report once the run ended (game over, route time-out or the last case), else null.</summary>
        public Report? EndReport { get; private set; }

        /// <summary>
        /// Raised once when the run ends, with the rules' report (game over, route time-out, or the last case done).
        /// </summary>
        public event Action<Report>? RunEnded;

        /// <summary>True while the player's input is frozen: the death sequence runs, or the run is over.</summary>
        public bool Frozen
        {
            get
            {
                var game = _runner != null ? _runner.Game : null;
                return game != null && (game.Dying || game.Finished);
            }
        }

        /// <summary>The runner this sequence reacts for (null before <see cref="Init"/>).</summary>
        public GameRunner? Runner => _runner;

        /// <summary>The sequence of <paramref name="runner"/>, added to its GameObject on first use.</summary>
        public static DeathSequence For(GameRunner runner)
        {
            var sequence = runner.GetComponent<DeathSequence>();
            if (sequence == null)
            {
                sequence = runner.gameObject.AddComponent<DeathSequence>();
            }
            sequence.Init(runner);
            return sequence;
        }

        /// <summary>Subscribes to <paramref name="runner"/>'s events (again after a UI reload: the old ones are dropped).</summary>
        public void Init(GameRunner runner)
        {
            Unsubscribe();
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
            var events = runner.Events;
            _subscriptions.Add(events.On(GameEventNames.Electrocuted, _ => Freeze()));
            _subscriptions.Add(events.On(GameEventNames.Respawn, e => OnRespawn(ToDouble(e.Args[0]), ToDouble(e.Args[1]))));
            _subscriptions.Add(events.On(GameEventNames.Effect, e => OnEffect(Convert.ToInt32(e.Args[0], CultureInfo.InvariantCulture))));
            _subscriptions.Add(events.On(GameEventNames.Climb, e =>
            {
                // Down from a ladder: its stand may be over a footprint.
                if (runner.Plan?.Scene != null && e.Arg<ClimbInfo>(0).Elevation <= 0)
                {
                    StepOutOfObstacles();
                }
            }));
            _subscriptions.Add(events.On(GameEventNames.Finished, e => OnFinished(e.Arg<Report>(0))));
        }

        private static double ToDouble(object? value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);

        private void Update()
        {
            if (Frozen)
            {
                Freeze();
            }
        }

        private void Freeze()
        {
            var player = _runner != null ? _runner.Player : null;
            if (player != null)
            {
                player.InputEnabled = false;
            }
        }

        private void OnRespawn(double x, double z)
        {
            var runner = _runner;
            var game = runner != null ? runner.Game : null;
            var player = runner != null ? runner.Player : null;
            if (game == null || player == null)
            {
                return;
            }
            player.Teleport((float)x, (float)z, player.Yaw);
            // The approach may since be covered by an effect (barrier): step out to a free, safe spot.
            StepOutOfObstacles();
            // main.js: face the station's first target at the station, otherwise its approach.
            var station = game.Station;
            (double X, double Z)? goal = null;
            if (station != null)
            {
                if (game.AtStation(x, z) && station.Targets.Count > 0)
                {
                    var target = station.Targets.Values.First();
                    goal = (target.X, target.Z);
                }
                else
                {
                    goal = (station.Approach.X, station.Approach.Z);
                }
            }
            var yaw = goal is { } g ? PlayerMotion.YawTowards(g.X - player.FeetX, g.Z - player.FeetZ) : player.Yaw;
            player.Teleport(player.FeetX, player.FeetZ, yaw);
            player.InputEnabled = !runner!.Panels.AnyOpen;
        }

        private void OnEffect(int index)
        {
            var runner = _runner;
            var game = runner != null ? runner.Game : null;
            if (game == null)
            {
                return;
            }
            if (runner!.Plan!.Scene != null)
            {
                // SceneRun.ApplyEffect gave the rules their targets again. On a ladder nobody steps aside: its stand may
                // be over a footprint (version 3's GameActions).
                if (!runner.Player!.Climbing)
                {
                    StepOutOfObstacles();
                }
                return;
            }
            // Effects can move a later step's target: re-read the station's target points into the rules.
            var built = index >= 0 && index < runner!.Stations.Count ? runner.Stations[index] : null;
            if (built != null && index < game.Stations.Count)
            {
                foreach (var pair in built.Data().Targets)
                {
                    game.Stations[index].Targets[pair.Key] = pair.Value;
                }
            }
            // If the moved object now covers the player, step aside (no ladders in the slice).
            StepOutOfObstacles();
        }

        private void OnFinished(Report report)
        {
            if (EndReport != null)
            {
                return;
            }
            EndReport = report;
            Freeze();
            RunEnded?.Invoke(report);
        }

        /// <summary>
        /// If the body overlaps an obstacle, moves it to the nearest free spot outside any violation (controls.js
        /// <c>pushOut</c> with <c>!game.verdictAt(x, z).startsWith("violation")</c>). Returns true if it moved.
        /// </summary>
        public bool StepOutOfObstacles()
        {
            var game = _runner != null ? _runner.Game : null;
            var player = _runner != null ? _runner.Player : null;
            if (game == null || player == null)
            {
                return false;
            }
            if (player.Mover is { } mover)
            {
                if (!mover.StepOut((x, z) => IsSafe(game, x, z)))
                {
                    return false;
                }
                player.Teleport((float)mover.X, (float)mover.Z, player.Yaw);
                return true;
            }
            Physics.SyncTransforms();
            var spot = PushOut.Find(player.FeetX, player.FeetZ, (x, z) => IsFree(player, x, z),
                (x, z) => IsSafe(game, x, z));
            if (spot is not { } p)
            {
                return false;
            }
            player.Teleport((float)p.X, (float)p.Z, player.Yaw);
            return true;
        }

        private static bool IsSafe(HvGame.Rules.Game game, double x, double z) =>
            game.VerdictAt(x, z) is not (Verdict.ViolationNoPpe or Verdict.ViolationLiveZone);

        /// <summary>True if the player's capsule at feet (x, z) is inside the movement limit and overlaps no solid collider.</summary>
        public bool IsFree(FirstPersonPlayer player, double x, double z)
        {
            if (player.Mover != null)
            {
                return player.Mover.IsFree(x, z);
            }
            if (Math.Abs(x) > player.Limit || Math.Abs(z) > player.Limit)
            {
                return false;
            }
            var feet = new Vector3((float)x, player.transform.position.y, (float)z);
            var radius = FirstPersonPlayer.BodyRadius;
            var bottom = feet + Vector3.up * (radius + FloorClearanceM);
            var top = feet + Vector3.up * (FirstPersonPlayer.BodyHeight - radius);
            foreach (var hit in Physics.OverlapCapsule(bottom, top, radius, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                if (hit.GetComponentInParent<FirstPersonPlayer>() == null)
                {
                    return false;
                }
            }
            return true;
        }

        private void Unsubscribe()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
        }

        private void OnDestroy() => Unsubscribe();
    }
}

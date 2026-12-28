#nullable enable

using System.Linq;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// What the rules' events change in the scene for the eye only (T-372): the arc of an electrocution, the flames on burning clothes (T-378), the dark section
    /// after an outage, the extinguisher's spray and the kiosk's screen and lamp. It reads the rules and the UI's flash clock and never calls a rule;
    /// its nodes have no colliders.
    /// </summary>
    public partial class WorldEffects : Node3D
    {
        private WorldRoot _world = null!;
        private CpuParticles3D _spray = null!;
        private double _sprayLeft;

        /// <summary>The arc.</summary>
        public ElectrocutionEffect Electrocution { get; private set; } = null!;

        /// <summary>The flames on burning clothes.</summary>
        public BurnEffect Burn { get; private set; } = null!;

        /// <summary>The darkness after an outage.</summary>
        public OutageDim Outage { get; private set; } = null!;

        /// <summary>The kiosk's screen and lamp, or null without a kiosk.</summary>
        public KioskDisplay? Kiosk { get; private set; }

        /// <summary>The effects of <paramref name="world"/>; add the node to it.</summary>
        public static WorldEffects For(WorldRoot world)
        {
            var effects = new WorldEffects
            {
                Name = "Effects",
                _world = world,
                Electrocution = new ElectrocutionEffect { Name = "Electrocution" },
                Burn = new BurnEffect { Name = "Burn" },
                Outage = new OutageDim { Name = "Outage" },
                _spray = Particles.Spray("Spray"),
            };
            effects.AddChild(effects.Electrocution);
            effects.AddChild(effects.Burn);
            effects.AddChild(effects.Outage);
            effects.AddChild(effects._spray);
            var game = world.Run.Game;
            effects.Kiosk = KioskDisplay.For(game, game.EmergencyIndex >= 0 ? world.Stations[game.EmergencyIndex] : null);
            if (effects.Kiosk != null)
            {
                effects.AddChild(effects.Kiosk);
            }
            game.On("electrocuted", e =>
            {
                if (e.Args[0] is ElectrocutionInfo info)
                {
                    var p = info.Point;
                    var feet = world.Actions;
                    effects.Electrocution.Strike(new Vector3((float)p.X, (float)p.Y, (float)p.Z),
                        new Vector3((float)feet.X, (float)(feet.Elevation + ElectrocutionLook.ChestM), (float)feet.Z));
                }
            });
            game.On("outage", _ => effects.Outage.Start(world));
            game.On("effect", e => effects.Spray(game, (int)e.Args[0]!, e.Args[1] as string));
            return effects;
        }

        public override void _Process(double delta)
        {
            var rig = _world.Rig;
            var held = _world.Actions.Paused && !_world.Run.Game.Finished;
            var (elapsed, reduced) = rig.Struck;
            var burnt = rig.Burning ? elapsed : -1;
            Electrocution.Show(rig.Burning ? -1 : elapsed, reduced, rig.Worker.Body.GlobalPosition, held);
            Burn.Show(burnt, reduced, burnt >= 0 ? rig.Worker.Points(BurnEffect.Bones) : System.Array.Empty<Vector3>(),
                _world.Actions.View == ViewMode.First ? rig.Camera : null, held);
            _sprayLeft -= held ? 0 : delta;
            _spray.Emitting = _sprayLeft > 0;
            _spray.SpeedScale = held ? 0 : 1;
        }

        /// <summary>The CO2 cloud from the horn towards the fire (player.js <c>emitSpray</c>).</summary>
        private void Spray(Game game, int station, string? target)
        {
            if (target == null || WorkerMoves.For(game, station, target) != WorkerMove.Spray
                || station >= game.Stations.Count || !game.Stations[station].Targets.TryGetValue(target, out var at))
            {
                return;
            }
            var rig = _world.Rig;
            var from = rig.Worker.Tool is { } tool && rig.Worker.Visible
                ? tool.GlobalPosition
                : rig.ToGlobal(new Vector3(0.2f, 1.1f, -0.3f));
            _spray.GlobalPosition = from;
            _spray.Direction = (new Vector3((float)at.X, (float)at.Y, (float)at.Z) - from).Normalized();
            _sprayLeft = 0.85 * WorkerMoves.Seconds(WorkerMove.Spray);
        }
    }
}

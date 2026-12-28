#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// The 3D world of one run (T-294-T-296): scene.js's sky, fog and lights, the site and the stations built from a
    /// <see cref="RunPlan"/>, and the desktop rig on the run's <see cref="GameActions"/>. It shows the rules' events in
    /// the scene: a done step's station effects, the ladder leaning when the player climbs, and the emergency's
    /// <c>effect</c> (<c>smoke</c> at the kiosk panel, the transformer <c>overheat</c>ing) while it runs.
    /// </summary>
    public partial class WorldRoot : Node3D
    {
        private readonly List<BuiltStation?> _stations = new();
        private MeshInstance3D? _tank;

        /// <summary>The run shown.</summary>
        public RunPlan Run { get; private set; } = null!;

        /// <summary>The action layer of the player.</summary>
        public GameActions Actions { get; private set; } = null!;

        /// <summary>The desktop rig.</summary>
        public DesktopRig Rig { get; private set; } = null!;

        /// <summary>The built stations in route order (null = unbuilt template).</summary>
        public IReadOnlyList<BuiltStation?> Stations => _stations;

        /// <summary>Builds the world of <paramref name="run"/> (add the node to the tree afterwards).</summary>
        public static WorldRoot Build(RunPlan run)
        {
            var world = new WorldRoot { Name = "World", Run = run };
            world.AddEnvironment();
            world.AddChild(SiteBuilder.Build(run.Site, out world._tank));
            for (var i = 0; i < run.RouteStations.Count; i++)
            {
                var plan = run.RouteStations[i];
                var built = plan != null ? StationBuilder.Build(plan, i) : null;
                if (built != null)
                {
                    world.AddChild(built.Root);
                }
                world._stations.Add(built);
            }
            world.Actions = new GameActions(run);
            world.Rig = DesktopRig.Attach(world.Actions);
            world.AddChild(world.Rig);
            world.Wire();
            return world;
        }

        /// <summary>
        /// Runs <paramref name="ui"/> over this world (T-338; attach the UI to <see cref="RunPlan.Game"/> first): the
        /// UI's <c>BlocksPlay</c> becomes the one pause state of <see cref="Actions"/> (dt = 0 and no play keys while a
        /// dialog is open), the UI keys of the InputMap layer go to <see cref="UiRoot.Command"/>, E on the kiosk screen
        /// opens the SCADA view, the HUD and sound read the last rule result and the listener (feet x/z and the
        /// camera's right vector), and the thermographic camera's viewfinder follows the camera (C12).
        /// </summary>
        public void Connect(UiRoot ui)
        {
            Actions.Blocks = () => ui.BlocksPlay;
            Actions.UiKeyPressed += (key, number) => ui.Command(key, number);
            Actions.ScadaRequested += ui.OpenScada;
            ui.LastUpdate = () => Actions.Last;
            ui.Listener = () =>
            {
                if (!IsInstanceValid(this) || !Rig.IsInsideTree())
                {
                    return null;
                }
                var right = Rig.Camera.GlobalBasis.X;
                return (Actions.X, Actions.Z, right.X, right.Z);
            };
            ui.Viewfinder = () =>
            {
                if (!IsInstanceValid(this) || !Rig.IsInsideTree())
                {
                    return null;
                }
                var camera = Rig.Camera;
                var size = camera.GetViewport().GetVisibleRect().Size;
                (double, double, double) V(Vector3 v) => (v.X, v.Y, v.Z);
                return ViewfinderModel.Of(Run.Game, Run.RouteStations, new ViewfinderCamera(V(camera.GlobalPosition),
                    V(camera.GlobalBasis.X), V(camera.GlobalBasis.Y), V(-camera.GlobalBasis.Z), camera.Fov, size.X / Math.Max(1, size.Y)));
            };
        }

        private void Wire()
        {
            Run.EffectApplied += (index, effects) => _stations[index]?.Show(effects);
            Actions.Climbed += info =>
            {
                if (info.Station >= 0 && info.Station < _stations.Count)
                {
                    _stations[info.Station]?.RaiseLadder(info.Target);
                }
            };
            var game = Run.Game;
            game.On("emergency", e => EmergencyEffect((e.Args[0] as Emergency)?.Effect, true));
            game.On("caseDone", e =>
            {
                if (e.Args[0] is Emergency)
                {
                    EmergencyEffect(null, false);
                }
            });
            game.On("outage", _ => EmergencyEffect(null, false));
            game.On("say", e => GD.Print($"[Game] {e.Args[0]}")); // also in the log; the UI's message line shows it
        }

        /// <summary>main.js <c>EFFECTS</c>: smoke at the kiosk's 460 V panel, the transformer tank glowing (overheat).</summary>
        private void EmergencyEffect(string? effect, bool on)
        {
            var kiosk = Run.Game.EmergencyIndex >= 0 ? _stations[Run.Game.EmergencyIndex] : null;
            kiosk?.SetEmergencySmoke(on && effect == "smoke");
            if (_tank?.MaterialOverride is StandardMaterial3D tank)
            {
                var glow = on && effect == "overheat";
                tank.EmissionEnabled = glow;
                tank.Emission = Materials.Srgb(0x661100); // main.js:204
            }
        }

        /// <summary>scene.js:174-181: sky 0xbfd4e6, linear fog 14-32 m, hemisphere sky/ground light and the sun.</summary>
        private void AddEnvironment()
        {
            var env = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Materials.Srgb(0xbfd4e6),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Materials.Srgb(0xa9b2bd), // between the hemisphere's 0xe8f1ff sky and 0x6b6250 ground
                AmbientLightEnergy = 1.0f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                TonemapExposure = 1.05f,
                FogEnabled = true,
                FogMode = Godot.Environment.FogModeEnum.Depth,
                FogLightColor = Materials.Srgb(0xbfd4e6),
                FogDepthBegin = 14,
                FogDepthEnd = 32,
            };
            AddChild(new WorldEnvironment { Name = "Environment", Environment = env });
            var sun = new DirectionalLight3D
            {
                Name = "Sun",
                LightColor = Materials.Srgb(0xfff4e0),
                LightEnergy = 1.6f,
                ShadowEnabled = true,
            };
            sun.Transform = new Transform3D(Basis.Identity, new Vector3(7, 14, 5)).LookingAt(Vector3.Zero, Vector3.Up); // scene.js:178
            AddChild(sun);
        }
    }
}

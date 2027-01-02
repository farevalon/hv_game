#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;

namespace HvGame.Run
{
    /// <summary>
    /// The 3D world of one run (T-294-T-296): the sky, haze and sun (T-376), the site and the stations built from a
    /// <see cref="RunPlan"/>, and the desktop rig on the run's <see cref="GameActions"/>. It shows the rules' events in
    /// the scene: a done step's station effects, the ladder leaning when the player climbs, and the emergency's
    /// <c>effect</c> (<c>smoke</c> at the kiosk panel, the transformer <c>overheat</c>ing) while it runs.
    /// </summary>
    public partial class WorldRoot : Node3D
    {
        private readonly List<BuiltStation?> _stations = new();
        private MeshInstance3D? _tank;
        private Godot.Environment _environment = null!;
        private DirectionalLight3D _sun = null!;
        private QualityLevel _quality = GraphicsQuality.Default;

        /// <summary>The run shown.</summary>
        public RunPlan Run { get; private set; } = null!;

        /// <summary>The action layer of the player.</summary>
        public GameActions Actions { get; private set; } = null!;

        /// <summary>The desktop rig (not there in a headset: <see cref="Headset"/>).</summary>
        public DesktopRig Rig { get; private set; } = null!;

        /// <summary>The headset's rig, or null on the desktop (T-304).</summary>
        public XrRig? Headset { get; private set; }

        /// <summary>The player's rig, whichever it is.</summary>
        public IPlayerRig Player => (IPlayerRig?)Headset ?? Rig;

        /// <summary>The cues in the scene, or null before <see cref="Connect"/>.</summary>
        public WorldCues? Cues { get; private set; }

        /// <summary>The yellow line on the ground, hidden in free choice without Guide me (T-442).</summary>
        public Node3D RouteLine { get; private set; } = null!;

        /// <summary>How this run's weather looks (T-434).</summary>
        public WeatherLook Look { get; private set; } = WeatherLook.Normal;

        /// <summary>The active thunderstorm with its van (T-449), or null in a run without one.</summary>
        public StormWeather? Storm { get; private set; }

        /// <summary>The share of the daylight left: 1, less after an outage.</summary>
        public double Day => Effects?.Outage.Share ?? 1;

        /// <summary>The falling rain, snow or ash, or null.</summary>
        public Precipitation? Precipitation { get; private set; }

        /// <summary>The wet, white, gray or dry ground, or null on a day that leaves it alone.</summary>
        public WeatherGround? WetGround { get; private set; }

        /// <summary>The film of volcanic ash (T-456) or the snow (T-459) on the equipment, or null.</summary>
        public WeatherFilm? Film { get; private set; }

        /// <summary>The shimmering air of a hot day (T-459), or null.</summary>
        public ShimmerView? Shimmer { get; private set; }

        /// <summary>The power lines and the land outside the fence, only to look at (T-380).</summary>
        public SurroundingsView Surroundings { get; private set; } = null!;

        /// <summary>The volcano on the horizon, behind the towers (T-451).</summary>
        public VolcanoView Volcano { get; private set; } = null!;

        /// <summary>What the thermographic camera shows of the whole site (T-444).</summary>
        public HeatView Heat { get; private set; } = null!;

        /// <summary>The effects of the rules' events in the scene (T-372).</summary>
        public WorldEffects Effects { get; private set; } = null!;

        /// <summary>The built stations in route order (null = unbuilt template).</summary>
        public IReadOnlyList<BuiltStation?> Stations => _stations;

        /// <summary>
        /// Builds the world of <paramref name="run"/> (add the node to the tree afterwards), with the desktop rig or, in a
        /// headset, with <see cref="XrRig"/>.
        /// </summary>
        public static WorldRoot Build(RunPlan run, bool headset = false)
        {
            var world = new WorldRoot { Name = "World", Run = run, Look = FirstLook(run.Game) };
            world.AddEnvironment();
            world.Heat = HeatView.For(run.Game.Weather?.Id);
            world.Heat.Falls = () => !run.Game.WeatherStopped;
            var site = SiteBuilder.Build(run.Site, out world._tank);
            CableView.Add(site, CableRoutes.For(run.Site, run.RouteStations));
            world.Heat.Bake(site); // before the meshes are joined
            var joined = StaticMeshes.Merge(site);
            world.RouteLine = site.GetNode<Node3D>(SiteBuilder.RouteLine);
            joined += StaticMeshes.Merge(world.RouteLine);
            StaticMeshes.UseMetres(site);
            world.AddChild(site);
            world.Surroundings = SurroundingsView.Build(run.Site);
            world.AddChild(world.Surroundings);
            world.Heat.AddLand(run.Site, world.Surroundings, world.PaintedLook);
            for (var i = 0; i < run.RouteStations.Count; i++)
            {
                var plan = run.RouteStations[i];
                var built = plan != null ? StationBuilder.Build(plan, i) : null;
                if (built != null)
                {
                    joined += StationMeshes.Finish(built, world.Heat, i);
                    world.AddChild(built.Root);
                }
                world._stations.Add(built);
            }
            GD.Print($"[Graphics] {joined} still meshes joined");
            world.AddWeather(site, headset);
            world.Actions = new GameActions(run);
            if (headset)
            {
                world.Headset = XrRig.Attach(world.Actions);
                world.AddChild(world.Headset);
            }
            else
            {
                world.Rig = DesktopRig.Attach(world.Actions);
                world.AddChild(world.Rig);
            }
            world.Wire();
            world.Effects = WorldEffects.For(world);
            world.AddChild(world.Effects);
            world.AddChild(world.Heat);
            return world;
        }

        /// <summary>
        /// Runs <paramref name="ui"/> over this world (T-338; attach the UI to <see cref="RunPlan.Game"/> first): the
        /// UI's <c>BlocksPlay</c> becomes the one pause state of <see cref="Actions"/> (dt = 0 and no play keys while a
        /// dialog is open), the UI keys of the InputMap layer go to <see cref="UiRoot.Command"/>, E on the kiosk screen
        /// opens the SCADA view, the HUD and sound read the last rule result and the listener (feet x/z and the
        /// camera's right vector), and the thermographic camera's viewfinder follows the camera (C12). The aiming help, the cues in the
        /// scene and the run's hum and buzz start here (T-369).
        /// </summary>
        public void Connect(UiRoot ui)
        {
            Actions.Blocks = () => ui.BlocksPlay;
            Actions.UiKeyPressed += (key, number) => ui.Command(key, number);
            Actions.ScadaRequested += ui.OpenScada;
            ui.LastUpdate = () => Actions.Last;
            ui.AlarmRuns = () => Effects.Kiosk?.Alarm == true;
            Player.Electrocution = () => (ui.Flash.Last.Elapsed, ui.Flash.Last.Reduced); // one clock for all that flashes
            if (Effects.Kiosk is { } kiosk)
            {
                kiosk.Bright = () => ui.AlarmBright;
            }
            foreach (var fire in _stations.Select(s => s?.Fire).OfType<FireEffect>())
            {
                fire.Reduced = () => ui.Settings.ReduceFlash;
            }
            foreach (var casualty in _stations.Select(s => s?.Casualty).OfType<CasualtyEffect>())
            {
                casualty.Reduced = () => ui.Settings.ReduceFlash;
            }
            if (Storm != null)
            {
                Storm.Now = () => ui.Storm;
                Storm.Reduced = () => ui.Settings.ReduceFlash;
            }
            Volcano.Reduced = () => ui.Settings.ReduceFlash;
            if (Shimmer != null)
            {
                Shimmer.Reduced = () => ui.Settings.ReduceFlash;
            }
            ui.Listener = () =>
            {
                if (!IsInstanceValid(this) || !IsInsideTree())
                {
                    return null;
                }
                var right = Player.Camera.GlobalBasis.X;
                return (Actions.X, Actions.Z, right.X, right.Z);
            };
            ui.SkyWaits = null;
            if (Headset is { } head)
            {
                head.Sky = () => ui.Storm?.Light ?? 0;
                ui.SkyWaits = () => head.SkyWaits;
            }
            if (Player is DesktopRig rig)
            {
                rig.Mood = () => ui.Mood;
            }
            ui.Ankles = () => IsInstanceValid(this) && IsInsideTree() ? Player.Worker.Ankles : null;
            ui.Viewfinder = () =>
            {
                if (!IsInstanceValid(this) || !IsInsideTree())
                {
                    return null;
                }
                if (Headset?.Screen is { Turns.CameraNext: false } && Run.Game.Held == ViewfinderModel.Tool)
                {
                    return _seen; // the camera's picture draws the site again only when it is its turn
                }
                var (pose, fov, aspect) = Player.Looks;
                (double, double, double) V(Vector3 v) => (v.X, v.Y, v.Z);
                var view = ViewfinderModel.Of(Run.Game, Run.RouteStations, new ViewfinderCamera(V(pose.Origin),
                    V(pose.Basis.X), V(pose.Basis.Y), V(-pose.Basis.Z), fov, aspect), Run.Covers);
                if (view != null)
                {
                    Heat.Look(pose, fov, aspect, ViewfinderModel.OwnScale(view));
                }
                _seen = view;
                return Headset?.Screen == null || ui.Finder.Visible ? view : null; // in the headset it appears when its picture is drawn, never with an old one
            };
            ui.ViewfinderHidden = () => _seen = null;
            Heat.Waits = () => Headset?.Screen?.Turns.CameraWaits == true;
            ui.HeatPicture = () => IsInstanceValid(this) && IsInsideTree() && Heat.Picture is { } picture ? (picture, Heat.Veiled) : null;
            void SetView(ViewMode view) => Actions.View = Actions.AllowThirdPerson ? view : ViewMode.First;
            SetView(ui.Settings.View); // the stored choice; V and the options change it (T-370)
            Actions.ViewToggled += view => ui.Settings.View = view;
            ui.ViewChosen = SetView;
            ui.QualityChosen = SetQuality;
            if (Headset == null)
            {
                ui.RemoteMouseChosen = Rig.SetRemoteMouse;
                Rig.SetRemoteMouse(ui.Settings.RemoteMouse);
            }
            _quality = ui.Settings.Quality;
            ui.Aim = () => IsInstanceValid(this) ? (Player.AimedHit, Player.AimedScreen, Actions.X, Actions.Z) : null;
            ui.Audio.AddRunAmbient(Run);
            Cues = WorldCues.For(this, ui);
            AddChild(Cues);
        }

        private ViewfinderView? _seen; // in the headset, until the next turn; null while it is hidden

        /// <summary>The renderer's settings belong to the window, so they wait until the world is in the tree.</summary>
        public override void _Ready()
        {
            Heat.AddLiving(_stations.OfType<BuiltStation>());
            SetQuality(_quality);
        }

        /// <summary>The ground of the weather, and what falls until it stops at a station (T-434).</summary>
        private void AddWeather(Node3D site, bool headset)
        {
            var painted = PaintedLook;
            WetGround = WeatherGround.Cover(painted, GroundCover.ClearSpots(Run.Site, Run.RouteStations), Surroundings,
                _stations.OfType<BuiltStation>().Select(s => (Node)s.Root).Prepend(site));
            Film = WeatherFilm.For(Look, Run, site, _stations, spare: headset);
            if (Film != null)
            {
                AddChild(Film);
                Heat.SnowOn = Film.On;
            }
            Shimmer = ShimmerView.For(Look, Run.Site.Half, headset);
            if (Shimmer != null)
            {
                AddChild(Shimmer);
            }
            Volcano = VolcanoView.Build(painted);
            Volcano.Light = () => (float)Day;
            Surroundings.AddChild(Volcano);
            Precipitation = Precipitation.For(Look, GroundCover.RoofOf(Run.RouteStations));
            if (Precipitation != null)
            {
                Precipitation.Falls = () => !Run.Game.WeatherStopped;
                Precipitation.Light = () => (float)Day; // an outage dims it with the sky
                AddChild(Precipitation);
            }
            Storm = StormWeather.For(this);
            if (Storm != null)
            {
                Precipitation = Storm.Rain;
                AddChild(Storm);
                if (Run.Game.StormPhase != "passed")
                {
                    WetGround?.Soak(0);
                    Volcano.Weather(Look.VolcanoGone, Look.VolcanoLight / painted.VolcanoLight);
                }
            }
        }

        /// <summary>A storm's ground and volcano are painted as after it, and shown dry and light until it comes (T-449).</summary>
        private WeatherLook PaintedLook => Run.Game.StormPhase != null ? WeatherLook.Storm("passed") : Look;

        private static WeatherLook FirstLook(Game game) =>
            game.StormPhase is { } phase ? WeatherLook.Storm(phase) : WeatherLook.Of(game.Weather?.Id);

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
            Heat.Overheated = on && effect == "overheat";
            if (_tank?.MaterialOverride is StandardMaterial3D tank)
            {
                var glow = on && effect == "overheat";
                tank.EmissionEnabled = glow;
                tank.Emission = Materials.Srgb(DrawnParts.OverheatGlow);
            }
        }

        /// <summary>
        /// The painted sky with its ambient light and reflections, haze and the sun of the run's
        /// <see cref="WeatherLook"/>, in the renderer's units (<see cref="SceneLight"/>; T-376, T-434).
        /// </summary>
        private void AddEnvironment()
        {
            _environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightSkyContribution = (float)SceneLight.SkyShare,
                AmbientLightEnergy = 1,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                TonemapExposure = (float)SceneLight.Exposure,
                TonemapWhite = (float)SceneLight.White,
                AdjustmentEnabled = true, // neutral values; makes the renderer tone-map after all lights are summed
                FogEnabled = true,
                FogMode = Godot.Environment.FogModeEnum.Depth,
                FogSkyAffect = 0, // the painted sky has its own haze
                SsaoRadius = 2,
                SsaoIntensity = 1.5f,
            };
            AddChild(new WorldEnvironment { Name = "Environment", Environment = _environment });
            _sun = new DirectionalLight3D
            {
                Name = "Sun",
                ShadowEnabled = Look.Shadows,
                ShadowNormalBias = 1.2f,
                DirectionalShadowSplit1 = 0.25f,
            };
            var (x, y, z) = SceneLight.SunPosition;
            _sun.Transform = new Transform3D(Basis.Identity, new Vector3((float)x, (float)y, (float)z)).LookingAt(Vector3.Zero, Vector3.Up);
            AddChild(_sun);
            UseLook(Look);
        }

        /// <summary>The sky, haze, sun and ambient light of <paramref name="look"/>, at once (a storm that has passed, T-449).</summary>
        public void UseLook(WeatherLook look)
        {
            Look = look;
            var day = (float)Day;
            _environment.Sky = Materials.PaintedSky(look);
            _environment.BackgroundEnergyMultiplier = day;
            _environment.AmbientLightColor = Materials.FromLinear(look.Fill);
            _environment.FogLightColor = Materials.Displayed(look.Haze);
            _environment.FogDepthBegin = (float)look.FogStart;
            _environment.FogDepthEnd = (float)look.FogEnd;
            _sun.LightColor = Materials.Srgb(look.Sun);
            _sun.LightEnergy = (float)(look.SunStrength * day * (_sun.ShadowEnabled ? SceneLight.SunShare : 1));
        }

        /// <summary>The share of the ground picture's shadows shown (<see cref="GroundShadow.Strength"/>).</summary>
        public double ShadeStrength
        {
            get => _shade;
            set
            {
                _shade = value;
                if (_groundShadow != null)
                {
                    _groundShadow.Strength = value;
                }
            }
        }

        private double _shade = 1;

        /// <summary>The sky, light and tone mapping.</summary>
        public Godot.Environment Environment => _environment;

        /// <summary>The sun.</summary>
        public DirectionalLight3D Sun => _sun;

        /// <summary>Shows the world in the graphics quality <paramref name="level"/>, at once.</summary>
        public void SetQuality(QualityLevel level)
        {
            if (IsInstanceValid(this) && IsInsideTree())
            {
                Graphics.Apply(level, GetViewport(), _environment, _sun, Look.Shadows);
                if (Headset != null)
                {
                    XrSession.Apply(level, GetViewport(), _environment);
                }
                Surroundings.Show(level);
                Heat.Show(level);
                Precipitation?.Show(GraphicsQuality.Of(level).Drops);
                if (Shimmer != null)
                {
                    Shimmer.Quality = level;
                }
                Volcano.Show(GraphicsQuality.Of(level).Drops / 100);
                WetGround?.UseMaps(Materials.HasNormalMaps, Materials.HasRoughnessMaps);
                UseGroundShadow(Headset != null
                    ? Look.Shadows && XrHeadset.GroundShadow(level)
                    : level == QualityLevel.Medium && GraphicsQuality.GroundShadowOnMedium);
                if (_warmUp != null && IsInstanceValid(_warmUp))
                {
                    _warmUp.QueueFree();
                }
                _warmUp = WarmUp.For(this); // each quality has its own programs
                Player.Camera.AddChild(_warmUp);
            }
        }

        private WarmUp? _warmUp;

        /// <summary>Materials that nothing in the world shows yet: of the stations' effects, the alarm lamp and the overheated tank.</summary>
        public IEnumerable<Material> LaterMaterials()
        {
            foreach (var plan in Run.RouteStations)
            {
                foreach (var effect in plan?.Effects ?? System.Array.Empty<StationEffect>())
                {
                    if (effect.Look is { } look)
                    {
                        yield return Materials.For(look);
                    }
                }
            }
            if (Effects.Kiosk is { } kiosk)
            {
                yield return kiosk.LampOn;
            }
            yield return Materials.Unshaded(0xffffff);
            if (_tank?.MaterialOverride is StandardMaterial3D tank)
            {
                var glowing = (StandardMaterial3D)tank.Duplicate();
                glowing.EmissionEnabled = true;
                yield return glowing;
            }
        }

        private GroundShadow? _groundShadow;

        /// <summary>Shows the ground's shadows as a picture drawn once and turns the sun's live ones off, or removes the picture.</summary>
        public void UseGroundShadow(bool on)
        {
            if (on)
            {
                Graphics.UseShadows(_sun, false);
                if (_groundShadow == null)
                {
                    _groundShadow = GroundShadow.Of(this, (Node3D)Player, rim: Headset == null);
                    AddChild(_groundShadow);
                    ShadeStrength = _shade;
                }
            }
            else if (_groundShadow != null)
            {
                _groundShadow.QueueFree(); // the quality's own shadows are set by Graphics.Apply
                _groundShadow = null;
            }
        }
    }
}

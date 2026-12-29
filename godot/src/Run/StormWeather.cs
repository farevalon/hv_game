#nullable enable

using System;
using System.Threading.Tasks;
using Godot;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// Shows an active thunderstorm in the world of its run (T-449) from the UI's <see cref="StormShow"/>: the sky, light and haze that
    /// darken, the rain, the wet ground, the lightning in the clouds, the van, and the clearing sky half an hour later, which
    /// comes while the view is black. Display only: it reads the rules' phase and changes no rule.
    /// </summary>
    public partial class StormWeather : Node3D
    {
        /// <summary>The ambient light's lift at the peak of a lightning: just to be felt on the ground, far below a flash.</summary>
        public const double LiftShare = 0.18;

        private static readonly WeatherLook Far = WeatherLook.Storm("distant"), Close = WeatherLook.Storm("near"), After = WeatherLook.Storm("passed");

        /// <summary>How much darker the near storm's sky makes the ground than the far one's: its picture replaces only the background.</summary>
        private static readonly double SkyShare = Grey(Close) / Grey(Far);

        private WorldRoot _world = null!;
        private Task<byte[]>? _nearSky;
        private Task? _afterSky;
        private ImageTexture? _near;
        private bool _ready, _passed;
        private (double, double, double, double, bool) _set = (-1, -1, -1, -1, false);

        /// <summary>For Godot only.</summary>
        public StormWeather() { }

        /// <summary>The storm to show, from the UI (<see cref="WorldRoot.Connect"/>); null: the first look stays.</summary>
        public Func<StormShow?> Now { get; set; } = () => null;

        /// <summary>"Reduce flashing": no lines of lightning, only the one slow glow.</summary>
        public Func<bool> Reduced { get; set; } = () => false;

        /// <summary>The clouds and the lightning.</summary>
        public StormSky Sky { get; private set; } = null!;

        /// <summary>The rain.</summary>
        public Precipitation Rain { get; private set; } = null!;

        /// <summary>The van.</summary>
        public VanView Van { get; private set; } = null!;

        /// <summary>True once every picture of the storm is there (painted behind the start screen).</summary>
        public bool Painted => _ready;

        /// <summary>The storm of <paramref name="world"/>'s run, or null in a run without one; add the node to the world.</summary>
        public static StormWeather? For(WorldRoot world)
        {
            if (world.Run.Game.Shelter is not { } shelter)
            {
                return null;
            }
            var storm = new StormWeather { Name = "Storm", _world = world, Sky = StormSky.Build(), Van = VanView.Build(shelter) };
            storm._passed = world.Run.Game.StormPhase == "passed";
            storm._ready = storm._passed; // a route without a gap for the storm: it has passed before the run begins
            if (!storm._ready)
            {
                storm._nearSky = Task.Run(() => SkyImage.Paint(weather: Close));
                storm._afterSky = Materials.PaintLater(After);
            }
            storm.Rain = Precipitation.For(Close, GroundCover.RoofOf(world.Run.RouteStations), wind: true)!;
            storm.Rain.StartDry();
            storm.Rain.Strength = () => storm.Now()?.Rain ?? 0;
            storm.Rain.Light = () => 0.62f * (float)world.Day; // drops under dark clouds
            HeatView.Mark(storm.Van.GetNode("Shape"), new HeatMark(HeatKind.Unloaded)); // parked, its engine cold: as warm as the air
            world.Heat.Bake(storm.Van);
            world.Heat.Storm = () => storm.Now() is { } now ? (now.Rain, now.Wet) : (0, storm._passed ? 1 : 0);
            storm.AddChild(storm.Sky);
            storm.AddChild(storm.Rain);
            storm.AddChild(storm.Van);
            return storm;
        }

        /// <inheritdoc/>
        public override void _Process(double delta)
        {
            Prepare();
            if (Now() is not { } show)
            {
                return;
            }
            Van.Lamps = show.Shown is "near" or "sheltered";
            Van.Lived = show.Inside;
            if (_world.Headset == null)
            {
                _world.Rig.Hidden = show.Inside; // the worker sits in the van
            }
            if (show.Shown == "passed")
            {
                Clear(show);
                return;
            }
            Sky.Show(_ready ? show.Near : 0, _world.Day, show.Light, show.Strike, Reduced());
            Darken(show.Near, show.Wet, show.Light);
        }

        /// <summary>Takes the pictures that were painted beside the game.</summary>
        private void Prepare()
        {
            if (_near == null && _nearSky is { IsCompleted: true } near)
            {
                _near = Materials.SkyTexture(near.Result);
                Sky.Use(((PanoramaSkyMaterial)Materials.PaintedSky(Far).SkyMaterial).Panorama, _near);
                _nearSky = null;
            }
            else if (!_ready && _near != null && _afterSky!.IsCompleted)
            {
                Materials.PaintedSky(After); // the texture is on the card before it is needed
                _ready = true;
            }
        }

        private void Darken(double near, double wet, double light)
        {
            var now = (near, wet, light, _world.Day, _world.Sun.ShadowEnabled);
            if (now == _set)
            {
                return;
            }
            _set = now;
            var e = _world.Environment;
            float Between(double a, double b) => (float)(a + (b - a) * near);
            static Color Mix(Color a, Color b, double t) => a.SrgbToLinear().Lerp(b.SrgbToLinear(), (float)t).LinearToSrgb();
            e.BackgroundEnergyMultiplier = Between(1, SkyShare) * (float)(_world.Day * (1 + LiftShare * light));
            e.AmbientLightColor = Mix(Materials.FromLinear(Far.Fill), Materials.FromLinear(Close.Fill), near);
            e.FogLightColor = Mix(Materials.Displayed(Far.Haze), Materials.Displayed(Close.Haze), near);
            (e.FogDepthBegin, e.FogDepthEnd) = (Between(Far.FogStart, Close.FogStart), Between(Far.FogEnd, Close.FogEnd));
            _world.Sun.LightColor = Mix(Materials.Srgb(Far.Sun), Materials.Srgb(Close.Sun), near);
            var sun = Far.SunStrength + (Close.SunStrength - Far.SunStrength) * near;
            _world.Sun.LightEnergy = (float)(sun * _world.Day * (_world.Sun.ShadowEnabled ? SceneLight.SunShare : 1));
            _world.ShadeStrength = sun / Far.SunStrength;
            _world.Volcano.Weather(Between(Far.VolcanoGone, Close.VolcanoGone), Between(Far.VolcanoLight, Close.VolcanoLight) / After.VolcanoLight);
            _world.WetGround?.Soak(wet);
        }

        /// <summary>Half an hour later: the clearing sky and the sun on the wet ground (today's look after a thunderstorm).</summary>
        private void Clear(StormShow show)
        {
            if (_passed)
            {
                return;
            }
            _passed = true;
            Sky.Show(0, 1, 0, -1, true);
            Rain.Dry();
            _world.UseLook(After);
            _world.WetGround?.Soak(show.Wet);
            _world.Volcano.Weather(After.VolcanoGone, 1);
            _world.ShadeStrength = 1;
            if (_world.Headset == null) // out of the van: the way back into the site, not the closed doors; in a headset nothing turns the view
            {
                _world.Actions.Yaw = Player.PlayerMotion.YawTowards(_world.Actions.X, _world.Actions.Z, 0, 0);
                _world.Actions.Pitch = 0;
            }
        }

        private static double Grey(WeatherLook look)
        {
            var (r, g, b) = SkyImage.Ambient((0, 1, 0), look);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }
    }
}

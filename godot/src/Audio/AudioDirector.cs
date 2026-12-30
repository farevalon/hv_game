#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;

namespace HvGame.Audio
{
    /// <summary>
    /// The game's sound (T-300), web/js/audio.js in Godot: every named sound of <see cref="SoundBank"/> rendered once
    /// into an <see cref="AudioStreamWav"/> (16-bit mono, generated, no audio files), played on the rules' events
    /// through <see cref="SoundCues"/>; the emergency siren loop; the transformer hum and the 24 kV buzz as looping
    /// streams whose volume follows <see cref="SoundCues.AmbientGain"/> (audio.js <c>humLevel</c>) and whose pan
    /// follows the view (one bus with an <see cref="AudioEffectPanner"/> per ambient source); M mutes the master bus and
    /// stores the choice (<see cref="UserSettings.Sound"/>). The world adds its ambient sources with
    /// <see cref="AddAmbient"/> (or <see cref="AddRunAmbient"/>) and calls <see cref="UpdateListener"/> each frame.
    /// </summary>
    public partial class AudioDirector : Node
    {
        /// <summary>Volume smoothing time, seconds (audio.js <c>setTargetAtTime(..., 0.1)</c>).</summary>
        public const double SmoothingSeconds = 0.1;

        private readonly Dictionary<string, AudioStreamWav> _streams = new Dictionary<string, AudioStreamWav>();
        private readonly List<AudioStreamPlayer> _oneShots = new List<AudioStreamPlayer>();
        private readonly List<Ambient> _ambient = new List<Ambient>();
        private AudioStreamPlayer? _siren;
        private Game? _game;
        private UserSettings? _settings;
        private bool _strain;
        private bool _silenced;

        /// <summary>Sounds played so far (names, in order): for tests and the play-through log.</summary>
        public List<string> Played { get; } = new List<string>();

        /// <summary>Sound off (M).</summary>
        public bool Muted { get; private set; }

        /// <summary>The siren loop runs.</summary>
        public bool SirenOn => _siren?.Playing ?? false;

        /// <summary>The ambient sources and their current volume (0..1, up to 1.8 under strain).</summary>
        public IEnumerable<(string Kind, double Volume)> AmbientLevels => _ambient.Select(a => (a.Source.Kind, a.Volume));

        /// <summary>A 16-bit mono stream of <paramref name="samples"/> at <see cref="SoundSynth.SampleRate"/>, looping if asked.</summary>
        public static AudioStreamWav Stream(float[] samples, bool loop = false)
        {
            var data = new byte[samples.Length * 2];
            for (var i = 0; i < samples.Length; i++)
            {
                var v = (short)Math.Round(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                data[2 * i] = (byte)(v & 0xFF);
                data[2 * i + 1] = (byte)((v >> 8) & 0xFF);
            }
            var stream = new AudioStreamWav
            {
                Format = AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = SoundSynth.SampleRate,
                Stereo = false,
                Data = data,
            };
            if (loop)
            {
                stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                stream.LoopBegin = 0;
                stream.LoopEnd = samples.Length;
            }
            return stream;
        }

        /// <summary>Render the sounds and listen to <paramref name="game"/>'s events.</summary>
        public void Attach(Game game, UserSettings settings)
        {
            Detach();
            _game = game ?? throw new ArgumentNullException(nameof(game));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (_streams.Count == 0)
            {
                foreach (var name in SoundBank.Names)
                {
                    _streams[name] = Stream(SoundBank.Render(name));
                }
                _streams["siren-loop"] = Stream(SoundBank.Siren(SoundBank.SirenPeriodSeconds), loop: true);
            }
            _siren ??= NewPlayer("Siren", _streams["siren-loop"]);
            _strain = false;
            _silenced = false;
            SetMuted(!settings.Sound, store: false);
            game.Emitted += OnEvent;
        }

        /// <summary>Stop listening (a new run attaches again).</summary>
        public void Detach()
        {
            if (_game != null)
            {
                _game.Emitted -= OnEvent;
                _game = null;
            }
            _siren?.Stop();
            foreach (var player in new[] { _roll, _wind, _rain, _air }.Concat(_loops.Values).Concat(_shoes))
            {
                player?.Stop();
            }
            (_windNow, _rainNow, _airNow) = (0, 0, 0);
            (_weather, _ground, _clock) = (null, null, new StepClock());
            foreach (var a in _ambient)
            {
                foreach (var player in new[] { a.Player, a.Fans })
                {
                    player?.Stop();
                    player?.QueueFree();
                }
                AudioServer.RemoveBus(AudioServer.GetBusIndex(a.Bus));
            }
            _ambient.Clear();
        }

        /// <summary>Play the named sound once (an unknown name is logged).</summary>
        public void Play(string name)
        {
            if (!_streams.TryGetValue(name, out var stream))
            {
                GD.PushWarning($"[Audio] no sound '{name}'");
                return;
            }
            Played.Add(name);
            _weather?.Heard(name);
            var player = _oneShots.FirstOrDefault(p => !p.Playing);
            if (player == null)
            {
                player = NewPlayer($"Sound{_oneShots.Count}", stream);
                _oneShots.Add(player);
            }
            player.Stream = stream;
            player.Play();
        }

        private AudioStreamPlayer? _air;
        private double _airNow;

        /// <summary>The quiet of an ash fall in this frame (T-456, <see cref="AshSounds"/>): <paramref name="ash"/> in such a run's play, <paramref name="falls"/> until it stops.</summary>
        public void Ash(bool ash, bool falls, double dt)
        {
            if (!ash && _air == null)
            {
                return;
            }
            _air ??= NewPlayer("Air", Stream(AshSounds.Air(), loop: true));
            _airNow = AshSounds.Gain(_airNow, ash, falls, dt);
            Run(_air, _airNow * (_weather?.Share ?? 1));
        }

        private readonly Dictionary<string, AudioStreamPlayer> _loops = new Dictionary<string, AudioStreamPlayer>();
        private readonly Dictionary<string, AudioStreamWav[]> _steps = new Dictionary<string, AudioStreamWav[]>();
        private readonly List<AudioStreamPlayer> _shoes = new List<AudioStreamPlayer>();
        private WeatherAmbience? _weather;
        private StepGround? _ground;
        private StepClock _clock = new StepClock();
        private int _step;

        /// <summary>The volume of every weather loop that plays now, the thunderstorm's and the ash fall's too: for tests.</summary>
        public IEnumerable<(string Name, double Volume)> WeatherLevels =>
            _loops.Values.Concat(new[] { _wind, _rain, _air }).OfType<AudioStreamPlayer>().Where(p => p.Playing).Select(p => ((string)p.Name, Mathf.DbToLinear((double)p.VolumeDb)));

        /// <summary>The steps heard so far, by their ground (T-459).</summary>
        public List<string> Stepped { get; } = new List<string>();

        /// <summary>
        /// The rain, wind and insects of this frame (T-459, <see cref="WeatherAmbience"/>) for a player at <paramref name="at"/>; also what all weather
        /// leaves to the sounds that warn and to the worker's <paramref name="voice"/>. After <see cref="UpdateListener"/>.
        /// </summary>
        public void Weather((double X, double Z)? at, bool stopped, bool hushed, double dt, bool voice = false)
        {
            if (_weather == null)
            {
                return;
            }
            var roof = at is { } p ? _ground!.Roofed(p.X, p.Z) : 0;
            _weather.Tick(dt, stopped, roof, hushed, SirenOn, _ambient.Select(a => (a.Source.Kind, a.Volume)), voice,
                Math.Max(_windNow / StormSounds.WindGain, _rainNow / StormSounds.RainGain));
            foreach (var loop in _weather.Loops)
            {
                if (!_loops.TryGetValue(loop, out var player))
                {
                    _loops[loop] = player = NewPlayer("Weather " + loop, Stream(WeatherSounds.Render(loop), loop: true));
                }
                Run(player, _weather.Gain(loop));
            }
        }

        /// <summary>The worker's steps (T-459, <see cref="StepClock"/>, <see cref="StepSounds"/>): about as loud as steady rain, and quieter beside a sound that warns.</summary>
        public void Steps(double x, double z, double height, (double Left, double Right)? ankles, double wet, bool counts, double dt)
        {
            if (_ground == null || !_clock.Tick(dt, x, z, height, ankles, counts, out var rung))
            {
                return;
            }
            var ground = rung ? StepSounds.Ladder : _ground.At(x, z, wet);
            if (!_steps.TryGetValue(ground, out var clips))
            {
                _steps[ground] = clips = Enumerable.Range(0, StepSounds.Variants).Select(v => Stream(StepSounds.Render(ground, v))).ToArray();
            }
            while (_shoes.Count < 2) // one per foot: a step ends before the same foot's next one
            {
                _shoes.Add(NewPlayer($"Shoe{_shoes.Count}", clips[0]));
            }
            var player = _shoes[_step % 2];
            player.Stream = clips[_step % clips.Length];
            player.VolumeDb = Db(StepSounds.Gain(ground) * _weather!.StepShare);
            player.Play();
            Stepped.Add(ground);
            _step++;
        }

        /// <summary>A loop at <paramref name="volume"/>, stopped when it cannot be heard.</summary>
        private static void Run(AudioStreamPlayer player, double volume)
        {
            player.VolumeDb = Db(volume);
            if (player.Playing != volume > 0.001)
            {
                player.Playing = volume > 0.001;
            }
        }

        private readonly AudioStreamWav?[] _thunder = new AudioStreamWav?[2]; // a far and a nearer one
        private AudioStreamPlayer? _roll, _wind, _rain;
        private double _windNow, _rainNow, _loud;

        /// <summary>
        /// The thunder, wind and rain of <paramref name="storm"/> in this frame (T-449, <see cref="StormSounds"/>); softer in the van, and
        /// silent while the storm stands still behind a dialog (<paramref name="hushed"/>). All of it is muted with the rest.
        /// </summary>
        public void Storm(World.StormShow storm, bool hushed, double dt)
        {
            if (_wind == null)
            {
                _wind = NewPlayer("Wind", Stream(StormSounds.Wind(), loop: true));
                _rain = NewPlayer("Rain", Stream(StormSounds.Rain(), loop: true));
                (_thunder[0], _thunder[1]) = (Stream(StormSounds.Thunder(0.5, 3)), Stream(StormSounds.Thunder(1, 5)));
                _roll = NewPlayer("Thunder", _thunder[0]!);
            }
            var (wind, rain) = StormSounds.Volumes(storm, hushed);
            var k = 1 - Math.Exp(-Math.Max(0, dt) / (hushed ? 0.12 : 0.4));
            _windNow += (wind - _windNow) * k;
            _rainNow += (rain - _rainNow) * k;
            var share = _weather?.Share ?? 1;
            Run(_wind, _windNow * share);
            Run(_rain!, _rainNow * share);
            _roll!.StreamPaused = hushed; // a pause stops the thunder, too; it rolls on afterwards
            if (storm.Thunder is { } loud)
            {
                Played.Add("thunder");
                _loud = loud;
                _roll!.Stream = _thunder[loud > 0.8 ? 1 : 0];
                _roll.Play();
            }
            else if (storm.Shown == "passed")
            {
                _roll!.Stop(); // half an hour later
            }
            _roll!.VolumeDb = Db(_loud * (storm.Inside ? 0.6 : 1));
        }

        /// <summary>M: sound off or on; stored unless <paramref name="store"/> is false.</summary>
        public void SetMuted(bool muted, bool store = true)
        {
            Muted = muted;
            AudioServer.SetBusMute(0, muted);
            if (store && _settings != null)
            {
                _settings.Sound = !muted;
            }
        }

        /// <summary>
        /// Adds an ambient source, silent until <see cref="UpdateListener"/>. A transformer also gets its cooling fans,
        /// heard only under strain (E01).
        /// </summary>
        public void AddAmbient(AmbientSource source)
        {
            var bus = $"Ambient{_ambient.Count}{GetInstanceId()}";
            var index = AudioServer.BusCount;
            AudioServer.AddBus(index);
            AudioServer.SetBusName(index, bus);
            AudioServer.SetBusSend(index, "Master");
            AudioServer.AddBusEffect(index, new AudioEffectPanner());
            var transformer = source.Kind == "transformer";
            var random = new Random(_ambient.Count + 1);
            AudioStreamPlayer Loop(string name, float[] samples)
            {
                var player = NewPlayer($"Ambient {name} {_ambient.Count}", Stream(samples, loop: true));
                player.Bus = bus;
                player.VolumeDb = -80;
                player.Play();
                return player;
            }
            var player = Loop(source.Kind, transformer ? SoundSynth.Hum() : SoundSynth.Buzz(random));
            _ambient.Add(new Ambient(source, player, transformer ? Loop("fans", SoundSynth.Fans(random)) : null, bus));
        }

        /// <summary>Adds every ambient source of <paramref name="run"/> (<see cref="AmbientSources"/>), its weather and its ground.</summary>
        public void AddRunAmbient(RunPlan run)
        {
            (_weather, _ground) = (new WeatherAmbience(run.Game.Weather?.Id), new StepGround(run));
            foreach (var source in AmbientSources.For(run))
            {
                AddAmbient(source);
            }
        }

        /// <summary>The listener's feet (<paramref name="x"/>, <paramref name="z"/>) and the view's right vector, each frame.</summary>
        public void UpdateListener(double x, double z, double rightX, double rightZ, double dt)
        {
            var k = 1 - Math.Exp(-Math.Max(0, dt) / SmoothingSeconds);
            foreach (var a in _ambient)
            {
                var (kind, box, level, isLive) = a.Source;
                var distance = Zones.DistanceToBox(x, z, (box.Min.X, box.Min.Y, box.Min.Z), (box.Max.X, box.Max.Y, box.Max.Z));
                var target = SoundCues.AmbientGain(kind, distance, level, !_silenced && isLive(), _strain);
                a.Volume += (target - a.Volume) * k;
                a.Player.VolumeDb = Db(a.Volume);
                if (a.Fans != null)
                {
                    a.Fans.VolumeDb = Db(SoundCues.FanGain(kind, a.Volume, _strain));
                }
                var cx = (box.Min.X + box.Max.X) / 2 - x;
                var cz = (box.Min.Z + box.Max.Z) / 2 - z;
                var bus = AudioServer.GetBusIndex(a.Bus);
                if (bus >= 0 && AudioServer.GetBusEffect(bus, 0) is AudioEffectPanner panner)
                {
                    panner.Pan = (float)(panner.Pan + (SoundBank.Pan(cx, cz, rightX, rightZ) - panner.Pan) * k);
                }
            }
        }

        public override void _ExitTree() => Detach();

        private void OnEvent(GameEvent e)
        {
            var cue = SoundCues.For(e);
            foreach (var name in cue.Play)
            {
                Play(name);
            }
            if (cue.Siren == true)
            {
                _siren?.Play();
            }
            else if (cue.Siren == false)
            {
                _siren?.Stop();
            }
            if (cue.Strain is { } strain)
            {
                _strain = strain;
            }
            _silenced |= cue.Silence;
        }

        private AudioStreamPlayer NewPlayer(string name, AudioStream stream)
        {
            var player = new AudioStreamPlayer { Name = name, Stream = stream };
            AddChild(player);
            return player;
        }

        private static float Db(double gain) => gain <= 0.0001 ? -80 : (float)(20 * Math.Log10(gain));

        private sealed class Ambient
        {
            public Ambient(AmbientSource source, AudioStreamPlayer player, AudioStreamPlayer? fans, string bus)
            {
                Source = source;
                Player = player;
                Fans = fans;
                Bus = bus;
            }

            public AmbientSource Source { get; }
            public AudioStreamPlayer Player { get; }
            public AudioStreamPlayer? Fans { get; }
            public string Bus { get; }
            public double Volume { get; set; }
        }
    }
}

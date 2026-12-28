#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Rules;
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

        /// <summary>The ambient sources and their current volume (0..1).</summary>
        public IEnumerable<(string Kind, double Volume)> AmbientLevels => _ambient.Select(a => (a.Kind, a.Volume));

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
            foreach (var a in _ambient)
            {
                a.Player.Stop();
                a.Player.QueueFree();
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
            var player = _oneShots.FirstOrDefault(p => !p.Playing);
            if (player == null)
            {
                player = NewPlayer($"Sound{_oneShots.Count}", stream);
                _oneShots.Add(player);
            }
            player.Stream = stream;
            player.Play();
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

        /// <summary>An ambient source: "transformer" (hum) or "buzz" (24 kV), around <paramref name="box"/>.</summary>
        public void AddAmbient(string kind, Box box, VoltageLevel level, Func<bool> isLive)
        {
            var bus = $"Ambient{_ambient.Count}{GetInstanceId()}";
            var index = AudioServer.BusCount;
            AudioServer.AddBus(index);
            AudioServer.SetBusName(index, bus);
            AudioServer.SetBusSend(index, "Master");
            AudioServer.AddBusEffect(index, new AudioEffectPanner());
            var samples = kind == "transformer" ? SoundSynth.Hum() : SoundSynth.Buzz(new Random(_ambient.Count + 1));
            var player = NewPlayer($"Ambient {kind} {_ambient.Count}", Stream(samples, loop: true));
            player.Bus = bus;
            player.VolumeDb = -80;
            player.Play();
            _ambient.Add(new Ambient(kind, box, level, isLive, player, bus));
        }

        /// <summary>
        /// main.js's sources for a run: the transformer hum at <paramref name="transformerTank"/> (if given), a buzz over
        /// the background's 24 kV parts and one over each station's 24 kV parts while that station is live.
        /// </summary>
        public void AddRunAmbient(Game game, Box? transformerTank)
        {
            if (!game.Pool.Voltages.TryGetValue("hv24", out var hv))
            {
                return;
            }
            if (transformerTank != null)
            {
                AddAmbient("transformer", transformerTank, hv, () => true);
            }
            if (game.Background.Count > 0)
            {
                AddAmbient("buzz", Union(game.Background.Select(p => p.Box)), hv, () => true);
            }
            for (var i = 0; i < game.Stations.Count; i++)
            {
                var index = i;
                var parts = game.Stations[i].Live.Where(p => p.Voltage == "hv24").ToList();
                if (parts.Count > 0)
                {
                    AddAmbient("buzz", Union(parts.Select(p => p.Box)), hv,
                        () => parts.Any(p => !(p.Deenergisable && game.Deenergised.Contains(index))));
                }
            }
        }

        /// <summary>The listener's feet (<paramref name="x"/>, <paramref name="z"/>) and the view's right vector, each frame.</summary>
        public void UpdateListener(double x, double z, double rightX, double rightZ, double dt)
        {
            var k = 1 - Math.Exp(-Math.Max(0, dt) / SmoothingSeconds);
            foreach (var a in _ambient)
            {
                var distance = Zones.DistanceToBox(x, z, (a.Box.Min.X, a.Box.Min.Y, a.Box.Min.Z), (a.Box.Max.X, a.Box.Max.Y, a.Box.Max.Z));
                var target = SoundCues.AmbientGain(a.Kind, distance, a.Level, !_silenced && a.IsLive(), _strain);
                a.Volume += (target - a.Volume) * k;
                a.Player.VolumeDb = a.Volume <= 0.0001 ? -80 : (float)(20 * Math.Log10(a.Volume));
                var cx = (a.Box.Min.X + a.Box.Max.X) / 2 - x;
                var cz = (a.Box.Min.Z + a.Box.Max.Z) / 2 - z;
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

        private static Box Union(IEnumerable<Box> boxes)
        {
            var list = boxes.ToList();
            return new Box(
                new Vec3 { X = list.Min(b => b.Min.X), Y = list.Min(b => b.Min.Y), Z = list.Min(b => b.Min.Z) },
                new Vec3 { X = list.Max(b => b.Max.X), Y = list.Max(b => b.Max.Y), Z = list.Max(b => b.Max.Z) });
        }

        private sealed class Ambient
        {
            public Ambient(string kind, Box box, VoltageLevel level, Func<bool> isLive, AudioStreamPlayer player, string bus)
            {
                Kind = kind;
                Box = box;
                Level = level;
                IsLive = isLive;
                Player = player;
                Bus = bus;
            }

            public string Kind { get; }
            public Box Box { get; }
            public VoltageLevel Level { get; }
            public Func<bool> IsLive { get; }
            public AudioStreamPlayer Player { get; }
            public string Bus { get; }
            public double Volume { get; set; }
        }
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace HvGame.Game
{
    /// <summary>
    /// v1's sounds in the Game scene (T-266), wired like web/js/main.js: the clips of <see cref="SoundBank"/> are made
    /// at start with <c>AudioClip.Create</c> (no audio files in the build). Rule events play them: <c>sound</c> by name
    /// (warning, violation, success, zap), a held tool or a climb a click, a switching step an arc, the emergency the
    /// siren every 2.5 s until it ends, an outage its crack and thud (and the installation falls silent), and the
    /// body's thud 1.15 s into the death sequence. The ambient noise is audio.js's <c>Ambient</c>: the transformer hum
    /// and a buzz near every group of 24 kV parts, each a looping 2D source whose volume follows
    /// <see cref="SoundBank.HumLevel"/> of the distance from the body surface and whose pan follows the view. Which sounds there are is in
    /// <see cref="SoundCues"/> and <see cref="AmbientSounds"/>; a run on the scene data has version 3's as well (T-417): C10's panel, C12's
    /// joint, E01's fans and burning clothes.
    /// M (the <c>ToggleSound</c> action) mutes; the choice is kept in PlayerPrefs under
    /// <see cref="SoundBank.StorageKey"/> as v1 keeps it in localStorage. Browsers start audio only after a user
    /// gesture: the ambient loops start on the first button press or pointer lock (<see cref="StartAmbient"/>), and a
    /// one-shot before that is simply not heard. <see cref="GameRunner"/> adds it in one line (<see cref="AddTo"/>).
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class AudioDirector : MonoBehaviour
    {
        /// <summary>Smoothing time of the ambient volume and pan, seconds (audio.js <c>setTargetAtTime(..., 0.1)</c>).</summary>
        public const float AmbientSmoothingSeconds = 0.1f;

        private const float Unheard = 0.001f;

        private const string FarThunder = "thunder-far", NearThunder = "thunder-near";

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<AudioClip, float[]> _samples = new Dictionary<AudioClip, float[]>(); // to make them again on another sound device
        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private readonly List<AmbientSource> _ambient = new List<AmbientSource>();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly List<string> _played = new List<string>();
        private GameRunner? _runner;
        private PlayerActions? _actions;
        private AudioSource? _oneShots;
        private AudioSource? _siren;
        private bool _strain;
        private bool _alarm; // the siren is due
        private bool _silenced;
        private double? _deathClock;
        private double _thudAt = SoundBank.ThudAtSeconds;
        private AudioSource? _wind, _rain, _roll; // of a storm
        private double _windNow, _rainNow, _loud;
        private AudioSource? _air; // while ash falls
        private double _airNow;
        private readonly Dictionary<string, AudioSource> _loops = new Dictionary<string, AudioSource>(); // of rain, snow or heat
        private readonly Dictionary<string, AudioClip[]> _steps = new Dictionary<string, AudioClip[]>();
        private readonly AudioSource[] _shoes = new AudioSource[2]; // one per foot: a step ends before the same foot's next one
        private readonly List<(string Kind, double Gain)> _near = new List<(string, double)>();
        private readonly List<string> _stepped = new List<string>();
        private readonly StepClock _clock = new StepClock();
        private WeatherAmbience? _weather;
        private StepGround? _ground;
        private AudioSource? _mouth;
        private AudioClip[] _voice = Array.Empty<AudioClip>();
        private (HvGame.SceneData.WorkerMood Mood, bool Masked)? _voiceOf;

        /// <summary>Whether sound is off (M).</summary>
        public bool Muted { get; private set; }

        /// <summary>Whether the ambient loops run (after the first user gesture).</summary>
        public bool AmbientStarted { get; private set; }

        /// <summary>Whether the emergency siren loops.</summary>
        public bool SirenOn => _siren != null && _siren.isPlaying;

        /// <summary>The names of the one-shot sounds played so far, oldest first (for tests and the console).</summary>
        public IReadOnlyList<string> Played => _played;

        /// <summary>The ambient sources (kind and current volume).</summary>
        public IReadOnlyList<AmbientSource> Ambient => _ambient;

        /// <summary>The weather's loops that are heard now with their volumes, the thunderstorm's and the ash fall's too: for tests.</summary>
        public IEnumerable<(string Name, float Volume)> WeatherLevels => _loops.Select(l => (l.Key, l.Value))
            .Concat(new[] { ("storm wind", _wind), ("storm rain", _rain), ("air", _air) }.Where(s => s.Item2 != null).Select(s => (s.Item1, s.Item2!)))
            .Where(s => s.Item2.volume > Unheard).Select(s => (s.Item1, s.Item2.volume));

        /// <summary>The steps heard so far, by their ground (T-471).</summary>
        public IReadOnlyList<string> Stepped => _stepped;

        /// <summary>The generated clip of a sound name, or null.</summary>
        public AudioClip? Clip(string name) => _clips.TryGetValue(name, out var clip) ? clip : null;

        /// <summary>Adds the director to <paramref name="runner"/>'s object and wires it to the run.</summary>
        public static AudioDirector AddTo(GameRunner runner)
        {
            var director = runner.gameObject.AddComponent<AudioDirector>();
            director.Attach(runner);
            return director;
        }

        private void Attach(GameRunner runner)
        {
            _runner = runner;
            foreach (var name in SoundBank.Names)
            {
                _clips[name] = MakeClip(name, SoundBank.Render(name));
            }
            if (runner.Plan?.Scene != null)
            {
                _clips[SoundBank.Whoosh] = MakeClip(SoundBank.Whoosh, SoundBank.Render(SoundBank.Whoosh));
            }
            _clips["siren-loop"] = MakeClip("siren-loop", SoundBank.Siren(SoundBank.SirenPeriodSeconds));
            var listenerHost = runner.Player != null ? runner.Player.Eye.gameObject : runner.gameObject;
            if (FindAnyObjectByType<AudioListener>() == null)
            {
                listenerHost.AddComponent<AudioListener>();
            }
            _oneShots = NewSource("Sounds");
            _siren = NewSource("Siren");
            _siren.clip = _clips["siren-loop"];
            _siren.loop = true;
            AddAmbientSources(runner);
            if (runner.Scene != null && runner.Game?.Weather?.Id == HvGame.SceneData.Atmosphere.AshId)
            {
                _air = Loop("air", 0, AshSounds.Air(), 1);
            }
            if (runner.Scene != null && runner.Game?.StormPhase is { } phase && phase != "passed")
            {
                _wind = Loop("wind", 0, StormSounds.Wind(), 1);
                _rain = Loop("rain", 0, StormSounds.Rain(), 1);
                _roll = NewSource("Thunder");
                _clips[FarThunder] = MakeClip(FarThunder, StormSounds.Thunder(0.5, 3));
                _clips[NearThunder] = MakeClip(NearThunder, StormSounds.Thunder(1, 5));
            }
            if (runner.Scene != null && runner.Plan?.Scene is { } run)
            {
                AddWeather(run);
            }
            try
            {
                Muted = !SoundBank.ChooseSound(DesktopSettings.Store.Get(SoundBank.StorageKey));
            }
            catch (Exception e) // storage is optional, as in main.js: sound stays on
            {
                Debug.LogWarning($"[Audio] no stored sound choice: {e.Message}");
            }
            ApplyMute();
            Subscribe(runner.Events);
            _actions = runner.Player?.Actions;
            if (_actions != null)
            {
                _actions.ToggleSound.performed += OnToggleSound;
            }
            _subscriptions.Add(InputSystem.onAnyButtonPress.CallOnce(_ => StartAmbient()));
            AudioSettings.OnAudioConfigurationChanged += OnAnotherDevice;
            _subscriptions.Add(new Unsubscribe(() => AudioSettings.OnAudioConfigurationChanged -= OnAnotherDevice));
        }

        /// <summary>
        /// Another sound device while the game runs, such as a headset that is plugged in (T-508): Unity starts its sound system again, which ends every
        /// sound and empties all that were made in memory; such a clip cannot be filled again. So every clip is made anew from its samples, and the loops go on. Rain,
        /// wind and the other sounds of the weather start with their next frame (<see cref="Hear"/>). What sounded once is over.
        /// </summary>
        private void OnAnotherDevice(bool deviceWasChanged)
        {
            var again = new Dictionary<AudioClip, AudioClip>();
            foreach (var (clip, samples) in _samples.ToList())
            {
                _samples.Remove(clip);
                again[clip] = MakeClip(clip.name, samples);
            }
            foreach (var name in _clips.Keys.ToList())
            {
                _clips[name] = again[_clips[name]];
            }
            foreach (var ground in _steps.Keys.ToList())
            {
                _steps[ground] = _steps[ground].Select(c => again[c]).ToArray();
            }
            _voice = _voice.Select(c => again[c]).ToArray();
            foreach (var source in _sources)
            {
                source.Stop(); // also where Unity still calls it playing
                if (source.clip is { } old && again.TryGetValue(old, out var made))
                {
                    source.clip = made;
                }
            }
            foreach (var clip in again.Keys)
            {
                Destroy(clip);
            }
            if (AmbientStarted)
            {
                PlayAmbient();
            }
            if (_alarm && _siren != null)
            {
                _siren.Play();
            }
            Debug.Log($"[Audio] another sound device or format ({(deviceWasChanged ? "device" : "settings")}): {again.Count} sounds made again");
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Threading.Tasks.Task<float[]>> Loops =
            new System.Collections.Concurrent.ConcurrentDictionary<string, System.Threading.Tasks.Task<float[]>>();

        private static System.Threading.Tasks.Task<float[]> LoopOf(string name) =>
            Loops.GetOrAdd(name, n => System.Threading.Tasks.Task.Run(() => WeatherSounds.Render(n)));

        /// <summary>Begins to make the long sounds of <paramref name="weather"/> on threads while the start screen is shown (T-497); they stay for the next run.</summary>
        internal static void Ahead(string? weather)
        {
            foreach (var name in new WeatherAmbience(weather).Loops)
            {
                LoopOf(name);
            }
        }

        /// <summary>Whether sounds begun with <see cref="Ahead"/> are still being made.</summary>
        internal static bool AheadRuns => Loops.Values.Any(l => !l.IsCompleted);

        // Everything is made at the start, so that no sound is computed during play; several at a time, as the loops are long.
        private void AddWeather(SceneRun run)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            (_weather, _ground) = (new WeatherAmbience(run.Game.Weather?.Id), new StepGround(run));
            foreach (var (name, samples) in _weather.Loops.Select(name => (name, LoopOf(name))).ToList())
            {
                _loops[name] = Loop(name, 0, samples.GetAwaiter().GetResult(), 1);
            }
            var steps = _ground.Grounds.AsParallel()
                .Select(ground => (ground, Enumerable.Range(0, StepSounds.Variants).Select(v => StepSounds.Render(ground, v)).ToArray())).ToList();
            foreach (var (ground, clips) in steps)
            {
                _steps[ground] = clips.Select((c, v) => MakeClip($"step on {ground} {v}", c)).ToArray();
            }
            for (var i = 0; i < _shoes.Length; i++)
            {
                _shoes[i] = NewSource($"Shoe {i}");
            }
            Debug.Log($"[Scene] sounds of the weather and the steps: {clock.ElapsedMilliseconds} ms");
        }

        private AudioClip MakeClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SoundSynth.SampleRate, false);
            clip.SetData(samples, 0);
            _samples[clip] = samples;
            return clip;
        }

        private AudioSource NewSource(string name)
        {
            var go = new GameObject($"Audio {name}");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            _sources.Add(source);
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D: volume and pan are set here, like audio.js's gain and StereoPanner
            return source;
        }

        // Of a run on the scene data the transformers also get their fans, and the hum is recorded as loud as it gets under strain, because an
        // AudioSource stops at volume 1. Version 2 sounds as it did.
        private void AddAmbientSources(GameRunner runner)
        {
            if (runner.Plan == null)
            {
                return;
            }
            var desktop = runner.Plan.Scene != null;
            foreach (var sound in AmbientSounds.For(runner.Plan))
            {
                var transformer = sound.Kind == AmbientSounds.Transformer;
                var number = _ambient.Count;
                var random = new System.Random(number + 1);
                var loudest = transformer && desktop ? (float)AmbientSounds.StrainFactor : 1f;
                var source = Loop(transformer ? "hum" : "buzz", number, transformer ? SoundSynth.Hum() : SoundSynth.Buzz(random), loudest);
                var fans = transformer && desktop ? Loop("fans", number, SoundSynth.Fans(random), loudest) : null;
                _ambient.Add(new AmbientSource(sound, source, fans, loudest));
            }
        }

        private AudioSource Loop(string name, int number, float[] samples, float loudest)
        {
            for (var i = 0; loudest != 1 && i < samples.Length; i++)
            {
                samples[i] *= loudest;
            }
            var source = NewSource($"Ambient {name} {number}");
            source.clip = MakeClip(name, samples);
            source.loop = true;
            source.volume = 0f;
            source.mute = Muted;
            return source;
        }

        private void OnInventoryPicked(string id) => Play("click");

        /// <summary>Runs an action when disposed (removes a static event handler with the other subscriptions).</summary>
        private sealed class Unsubscribe : IDisposable
        {
            private Action? _action;

            public Unsubscribe(Action action) => _action = action;

            public void Dispose()
            {
                _action?.Invoke();
                _action = null;
            }
        }

        private void Subscribe(GameEventHub events)
        {
            foreach (var name in SoundCues.Events)
            {
                _subscriptions.Add(events.On(name, e => Follow(SoundCues.For(e))));
            }
            InventoryPanel.Picked += OnInventoryPicked; // T-270: v1 clicks on every card (main.js:592)
            _subscriptions.Add(new Unsubscribe(() => InventoryPanel.Picked -= OnInventoryPicked));
            _subscriptions.Add(events.On(GameEventNames.Electrocuted, _ => (_deathClock, _thudAt) = (0, SoundBank.ThudAtSeconds)));
            _subscriptions.Add(events.On(GameEventNames.Burned, _ => (_deathClock, _thudAt) = (0, BurnLook.GroundAt)));
            _subscriptions.Add(events.On(GameEventNames.Respawn, _ => _deathClock = null));
        }

        private void Follow(SoundCue cue)
        {
            foreach (var name in cue.Play)
            {
                Play(name);
            }
            if (cue.Siren == true)
            {
                _alarm = true;
                _siren?.Play();
            }
            else if (cue.Siren == false)
            {
                _alarm = false;
                _siren?.Stop();
            }
            _strain = cue.Strain ?? _strain;
            _silenced |= cue.Silence; // the installation is de-energised: every hum and buzz stops
        }

        /// <summary>Plays the named sound of <see cref="SoundBank.Names"/> once (an unknown name is logged).</summary>
        public void Play(string name)
        {
            if (!_clips.TryGetValue(name, out var clip) || _oneShots == null)
            {
                Debug.LogWarning($"[Audio] no sound '{name}'");
                return;
            }
            _played.Add(name);
            _weather?.Heard(name);
            _oneShots.PlayOneShot(clip);
        }

        /// <summary>
        /// The rain, wind and insects of this frame (T-471, <see cref="WeatherAmbience"/>) for a player at (<paramref name="x"/>, <paramref name="z"/>) in the
        /// pool's axes; also what all weather leaves to the sounds that warn and to the worker's <paramref name="voice"/>.
        /// </summary>
        public void Weather(double x, double z, bool stopped, bool hushed, float dt, bool voice = false)
        {
            if (_weather == null)
            {
                return;
            }
            _near.Clear();
            foreach (var a in _ambient)
            {
                _near.Add((a.Kind, a.Source.volume * a.Loudest));
            }
            _weather.Tick(dt, stopped, _ground!.Roofed(x, z), hushed, SirenOn, _near, voice,
                Math.Max(_windNow / StormSounds.WindGain, _rainNow / StormSounds.RainGain));
            foreach (var loop in _loops)
            {
                Hear(loop.Value, _weather.Gain(loop.Key));
            }
        }

        /// <summary>
        /// The worker's steps (T-471, <see cref="StepClock"/>, <see cref="StepSounds"/>): quiet, and quieter still beside a sound that warns.
        /// <paramref name="ankles"/>: the drawn feet's heights, or null; <paramref name="wet"/>: how wet the storm has made the ground.
        /// </summary>
        public void Steps(double x, double z, double height, (double Left, double Right)? ankles, double wet, bool counts, float dt)
        {
            if (_ground == null || !_clock.Tick(dt, x, z, height, ankles, counts, out var rung))
            {
                return;
            }
            var ground = rung ? StepSounds.Ladder : _ground.At(x, z, wet);
            var shoe = _shoes[_stepped.Count % _shoes.Length];
            shoe.clip = _steps[ground][_stepped.Count % StepSounds.Variants];
            shoe.volume = (float)(StepSounds.Gain(ground) * _weather!.StepShare);
            shoe.Play();
            _stepped.Add(ground);
        }

        /// <summary>Makes the sounds of <paramref name="voice"/> before the play (T-471), and ends one that still plays.</summary>
        public void Prepare(MoodVoice voice)
        {
            if (_mouth != null)
            {
                _mouth.Stop();
            }
            if (!voice.HasVoice || voice.Mood is not { } mood || _voiceOf == (mood, voice.Masked))
            {
                return;
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _voiceOf = (mood, voice.Masked);
            FreeVoice();
            var clips = Enumerable.Range(0, voice.Count).AsParallel().AsOrdered().Select(i => MoodVoice.Render(mood, i, voice.Masked)).ToList();
            _voice = clips.Select((c, i) => MakeClip($"{HvGame.SceneData.MoodChoice.IdOf(mood)} {i}", c)).ToArray();
            _mouth ??= NewSource("Worker's voice");
            _mouth.mute = Muted;
            Debug.Log($"[Scene] the worker's voice: {clock.ElapsedMilliseconds} ms");
        }

        private void FreeVoice()
        {
            foreach (var clip in _voice)
            {
                _samples.Remove(clip);
                Destroy(clip);
            }
            _voice = Array.Empty<AudioClip>();
        }

        /// <summary>The worker hums or mumbles now: for tests.</summary>
        public bool Speaks => _mouth != null && _mouth.isPlaying;

        /// <summary>This frame of <paramref name="voice"/>, whose sounds <see cref="Prepare"/> has made.</summary>
        public void Speak(MoodVoice voice)
        {
            if (_mouth == null)
            {
                return;
            }
            if (voice.Began && voice.Playing is { } sound)
            {
                (_mouth.clip, _mouth.volume) = (_voice[sound], 1);
                _mouth.Play();
            }
            else if (_mouth.isPlaying)
            {
                if (voice.Playing == null)
                {
                    _mouth.Stop();
                }
                else
                {
                    _mouth.volume = (float)voice.Level;
                }
            }
        }

        /// <summary>The quiet of an ash fall in this frame (T-457, <see cref="AshSounds"/>): none unless <paramref name="heard"/>, quieter where it no longer <paramref name="falls"/>.</summary>
        public void Ash(bool heard, bool falls, float dt)
        {
            if (_air == null)
            {
                return;
            }
            _airNow = AshSounds.Gain(_airNow, heard, falls, dt);
            Hear(_air, _airNow * (_weather?.Share ?? 1));
        }

        // A loop at this volume; it stands still while nobody can hear it.
        private static void Hear(AudioSource source, double volume)
        {
            source.volume = (float)volume;
            if (volume > Unheard == source.isPlaying)
            {
                return;
            }
            if (source.isPlaying)
            {
                source.Stop();
            }
            else
            {
                source.Play();
            }
        }

        /// <summary>
        /// The thunder, wind and rain of <paramref name="storm"/> in this frame (T-450, <see cref="StormSounds"/>); softer in the van, and silent while the
        /// storm stands still behind a dialog (<paramref name="hushed"/>).
        /// </summary>
        public void Storm(HvGame.SceneData.StormShow storm, bool hushed, float dt)
        {
            if (_wind == null || _rain == null || _roll == null)
            {
                return;
            }
            var (wind, rain) = StormSounds.Volumes(storm, hushed);
            var k = 1 - Math.Exp(-Math.Max(0, dt) / (hushed ? 0.12 : 0.4));
            _windNow += (wind - _windNow) * k;
            _rainNow += (rain - _rainNow) * k;
            var share = _weather?.Share ?? 1;
            Hear(_wind, _windNow * share);
            Hear(_rain, _rainNow * share);
            if (hushed) // a pause stops the thunder, too; it rolls on afterwards
            {
                _roll.Pause();
            }
            else
            {
                _roll.UnPause();
            }
            if (storm.Thunder is { } loud)
            {
                _played.Add("thunder");
                _loud = loud;
                _roll.clip = _clips[loud > 0.8 ? NearThunder : FarThunder];
                _roll.Play();
            }
            else if (storm.Shown == "passed")
            {
                _roll.Stop(); // half an hour later
            }
            _roll.volume = (float)(_loud * (storm.Inside ? 0.6 : 1));
        }

        /// <summary>Starts the ambient loops (on the first user gesture; browsers block audio before one).</summary>
        public void StartAmbient()
        {
            if (AmbientStarted)
            {
                return;
            }
            AmbientStarted = true;
            PlayAmbient();
        }

        private void PlayAmbient()
        {
            foreach (var a in _ambient)
            {
                a.Source.Play();
                a.Fans?.Play();
            }
        }

        /// <summary>Turns sound off or on, stores the choice and says so on the message line (main.js, M).</summary>
        public void SetMuted(bool muted)
        {
            Muted = muted;
            ApplyMute();
            try
            {
                DesktopSettings.Store.Set(SoundBank.StorageKey, muted ? "off" : "on");
            }
            catch (Exception e) // storage blocked: the choice lasts for this run only
            {
                Debug.LogWarning($"[Audio] could not store the sound choice: {e.Message}");
            }
            _runner?.Events.Raise(new GameEvent(GameEventNames.Say,
                new object?[] { muted ? "Sound off (M)." : "Sound on (M).", "info", 2.0 }));
        }

        private void OnToggleSound(InputAction.CallbackContext _) => SetMuted(!Muted);

        private void ApplyMute()
        {
            if (_oneShots != null)
            {
                _oneShots.mute = Muted;
            }
            if (_siren != null)
            {
                _siren.mute = Muted;
            }
            foreach (var source in new[] { _wind, _rain, _roll, _air, _mouth }.Concat(_loops.Values).Concat(_shoes))
            {
                if (source != null)
                {
                    source.mute = Muted;
                }
            }
            foreach (var a in _ambient)
            {
                a.Source.mute = Muted;
                if (a.Fans != null)
                {
                    a.Fans.mute = Muted;
                }
            }
        }

        private void Update()
        {
            var runner = _runner;
            if (runner == null)
            {
                return;
            }
            var player = runner.Player;
            if (!AmbientStarted && player != null && player.Active)
            {
                StartAmbient(); // in play from the spawn (T-263); Start on the start screen was the browser's gesture
            }
            if (_deathClock is double clock)
            {
                // main.js animateDeath: the clock stops while an overlay is open.
                var next = clock + (runner.Running ? Time.deltaTime : 0);
                _deathClock = next;
                if (clock < _thudAt && next >= _thudAt)
                {
                    Play("thud");
                    _deathClock = null;
                }
            }
            if (AmbientStarted && player != null)
            {
                var right = player.Eye.transform.right;
                UpdateAmbient(player.FeetX, player.FeetZ, player.Axes.Ground(right.x, right.z));
            }
        }

        // Everything in the pool's axes, also the direction to the right of the view.
        private void UpdateAmbient(float x, float z, (double X, double Z) right)
        {
            var k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / AmbientSmoothingSeconds);
            foreach (var a in _ambient)
            {
                var distance = Zones.DistanceToBox(x, z, (a.Box.Min.X, a.Box.Min.Y, a.Box.Min.Z),
                    (a.Box.Max.X, a.Box.Max.Y, a.Box.Max.Z));
                var level = (float)AmbientSounds.Gain(a.Sound, distance, !_silenced && a.IsLive(), _strain) / a.Loudest;
                a.Source.volume += (Mathf.Min(level, 1f) - a.Source.volume) * k;
                a.Source.panStereo += ((float)AmbientSounds.Pan(a.Sound, x, z, right) - a.Source.panStereo) * k;
                if (a.Fans != null)
                {
                    a.Fans.volume = _strain ? a.Source.volume : 0;
                    a.Fans.panStereo = a.Source.panStereo;
                }
            }
        }

        private void OnDestroy()
        {
            if (_actions != null)
            {
                _actions.ToggleSound.performed -= OnToggleSound;
                _actions = null;
            }
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            FreeVoice();
            foreach (var clip in _clips.Values.Concat(_steps.Values.SelectMany(s => s)).Concat(_ambient.SelectMany(a => new[] { a.Source, a.Fans }).Concat(new[] { _wind, _rain, _air }).Concat(_loops.Values).Where(s => s != null).Select(s => s!.clip)))
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            }
        }

        /// <summary>One ambient source of audio.js's <c>Ambient</c>: the sound and its sources.</summary>
        public sealed class AmbientSource
        {
            internal AmbientSource(AmbientSound sound, AudioSource source, AudioSource? fans, float loudest)
            {
                Sound = sound;
                Source = source;
                Fans = fans;
                Loudest = loudest;
            }

            /// <summary>What sounds and where.</summary>
            public AmbientSound Sound { get; }

            /// <summary>"transformer" (hum) or "buzz" (buzz and corona crackle).</summary>
            public string Kind => Sound.Kind;

            /// <summary>The world box the distance is measured to.</summary>
            public Box Box => Sound.Box;

            /// <summary>False once the parts are de-energised.</summary>
            public Func<bool> IsLive => Sound.IsLive;

            /// <summary>The gain at volume 1.</summary>
            public float Loudest { get; }

            /// <summary>The cooling fans of a transformer, heard only under strain (E01), or null.</summary>
            public AudioSource? Fans { get; }

            /// <summary>The looping 2D source.</summary>
            public AudioSource Source { get; }
        }
    }
}

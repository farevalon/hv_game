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

        private const string FarThunder = "thunder-far", NearThunder = "thunder-near";

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly List<AmbientSource> _ambient = new List<AmbientSource>();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly List<string> _played = new List<string>();
        private GameRunner? _runner;
        private PlayerActions? _actions;
        private AudioSource? _oneShots;
        private AudioSource? _siren;
        private bool _strain;
        private bool _silenced;
        private double? _deathClock;
        private double _thudAt = SoundBank.ThudAtSeconds;
        private AudioSource? _wind, _rain, _roll; // of a storm
        private double _windNow, _rainNow, _loud;
        private AudioSource? _air; // while ash falls
        private double _airNow;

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
        }

        private static AudioClip MakeClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SoundSynth.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private AudioSource NewSource(string name)
        {
            var go = new GameObject($"Audio {name}");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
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
                _siren?.Play();
            }
            else if (cue.Siren == false)
            {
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
            _oneShots.PlayOneShot(clip);
        }

        /// <summary>The quiet of an ash fall in this frame (T-457, <see cref="AshSounds"/>): quieter still where it no longer <paramref name="falls"/>.</summary>
        public void Ash(bool falls, float dt)
        {
            if (_air == null)
            {
                return;
            }
            _airNow = AshSounds.Gain(_airNow, true, falls, dt);
            _air.volume = (float)_airNow;
            if (_airNow > 0.002 != _air.isPlaying)
            {
                if (_airNow > 0.002)
                {
                    _air.Play();
                }
                else
                {
                    _air.Stop();
                }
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
            var heard = (storm.Inside ? StormSounds.InVan : 1) * (1 - 0.8 * storm.Dark);
            var k = 1 - Math.Exp(-Math.Max(0, dt) / 0.4);
            _windNow += ((hushed ? 0 : storm.Wind * StormSounds.WindGain * heard) - _windNow) * k;
            _rainNow += ((hushed ? 0 : storm.Rain * StormSounds.RainGain * heard) - _rainNow) * k;
            foreach (var (source, volume) in new[] { (_wind, _windNow), (_rain, _rainNow) })
            {
                source.volume = (float)volume;
                if (volume > 0.002 != source.isPlaying)
                {
                    if (source.isPlaying)
                    {
                        source.Stop();
                    }
                    else
                    {
                        source.Play();
                    }
                }
            }
            if (storm.Thunder is { } loud)
            {
                _played.Add("thunder");
                _loud = loud;
                _roll.clip = _clips[loud > 0.8 ? NearThunder : FarThunder];
                _roll.Play();
            }
            else if (storm.Shown == "passed" && _roll.isPlaying)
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
            foreach (var source in new[] { _wind, _rain, _roll, _air })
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
            foreach (var clip in _clips.Values.Concat(_ambient.SelectMany(a => new[] { a.Source, a.Fans }).Concat(new[] { _wind, _rain, _air }).Where(s => s != null).Select(s => s!.clip)))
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

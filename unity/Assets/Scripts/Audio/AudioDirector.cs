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
    /// <see cref="SoundBank.HumLevel"/> of the distance from the body surface and whose pan follows the view.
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

        /// <summary>audio.js <c>setStrain</c>: the transformer hums louder under overtemperature (E01, effect overheat).</summary>
        public const float StrainFactor = 1.8f;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly List<AmbientSource> _ambient = new List<AmbientSource>();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly List<string> _played = new List<string>();
        private GameRunner? _runner;
        private PlayerActions? _actions;
        private AudioSource? _oneShots;
        private AudioSource? _siren;
        private float _strain = 1f;
        private bool _silenced;
        private double? _deathClock;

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
            try
            {
                Muted = !SoundBank.ChooseSound(PlayerPrefs.GetString(SoundBank.StorageKey, "on"));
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

        // main.js: the transformer hum, a buzz over all background 24 kV parts, and one over each station's.
        private void AddAmbientSources(GameRunner runner)
        {
            var game = runner.Game;
            var plan = runner.Plan;
            if (game == null || plan == null || !game.Pool.Voltages.TryGetValue("hv24", out var hv))
            {
                return;
            }
            if (plan.TransformerTank is { } tank)
            {
                AddAmbient("transformer", tank, hv, () => true);
            }
            if (game.Background.Count > 0)
            {
                AddAmbient("buzz", Union(game.Background.Select(p => p.Box)), hv, () => true);
            }
            for (var i = 0; i < game.Stations.Count; i++)
            {
                var index = i;
                var parts = game.Stations[i].Live.Where(p => p.Voltage == "hv24").ToList();
                if (parts.Count == 0)
                {
                    continue;
                }
                AddAmbient("buzz", Union(parts.Select(p => p.Box)), hv,
                    () => parts.Any(p => !(p.Deenergisable && game.Deenergised.Contains(index))));
            }
        }

        private void AddAmbient(string kind, Box box, VoltageLevel level, Func<bool> isLive)
        {
            var source = NewSource($"Ambient {kind} {_ambient.Count}");
            source.clip = kind == "transformer"
                ? MakeClip("hum", SoundSynth.Hum())
                : MakeClip("buzz", SoundSynth.Buzz(new System.Random(_ambient.Count + 1)));
            source.loop = true;
            source.volume = 0f;
            source.mute = Muted;
            _ambient.Add(new AmbientSource(kind, box, level, isLive, source));
        }

        private static Box Union(IEnumerable<Box> boxes)
        {
            var list = boxes.ToList();
            return new Box(
                new Vec3 { X = list.Min(b => b.Min.X), Y = list.Min(b => b.Min.Y), Z = list.Min(b => b.Min.Z) },
                new Vec3 { X = list.Max(b => b.Max.X), Y = list.Max(b => b.Max.Y), Z = list.Max(b => b.Max.Z) });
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
            _subscriptions.Add(events.On(GameEventNames.Sound, e => Play(e.Arg<string>(0))));
            _subscriptions.Add(events.On(GameEventNames.Held, _ => Play("click")));
            _subscriptions.Add(events.On(GameEventNames.Climb, _ => Play("click")));
            InventoryPanel.Picked += OnInventoryPicked; // T-270: v1 clicks on every card (main.js:592)
            _subscriptions.Add(new Unsubscribe(() => InventoryPanel.Picked -= OnInventoryPicked));
            _subscriptions.Add(events.On(GameEventNames.Effect, e =>
            {
                if (e.Args.Count > 1 && e.Args[1] is string target && SoundBank.SwitchingTargets.Contains(target))
                {
                    Play("switching");
                }
            }));
            _subscriptions.Add(events.On(GameEventNames.Emergency, e =>
            {
                _siren?.Play();
                if (e.Arg<Case>(0) is Emergency emergency && emergency.Effect == "overheat")
                {
                    _strain = StrainFactor;
                }
            }));
            _subscriptions.Add(events.On(GameEventNames.Outage, _ =>
            {
                StopEmergency();
                _silenced = true; // the installation is de-energised: every hum and buzz stops
                Play("outage");
            }));
            _subscriptions.Add(events.On(GameEventNames.CaseDone, e =>
            {
                if (e.Arg<Case>(0) is Emergency)
                {
                    StopEmergency();
                }
            }));
            _subscriptions.Add(events.On(GameEventNames.Finished, _ => StopEmergency()));
            _subscriptions.Add(events.On(GameEventNames.Electrocuted, _ => _deathClock = 0));
            _subscriptions.Add(events.On(GameEventNames.Respawn, _ => _deathClock = null));
        }

        private void StopEmergency()
        {
            _siren?.Stop();
            _strain = 1f;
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
            }
        }

        /// <summary>Turns sound off or on, stores the choice and says so on the message line (main.js, M).</summary>
        public void SetMuted(bool muted)
        {
            Muted = muted;
            ApplyMute();
            try
            {
                PlayerPrefs.SetString(SoundBank.StorageKey, muted ? "off" : "on");
                PlayerPrefs.Save();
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
            foreach (var a in _ambient)
            {
                a.Source.mute = Muted;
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
                if (clock < SoundBank.ThudAtSeconds && next >= SoundBank.ThudAtSeconds)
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
                var transformer = a.Kind == "transformer";
                var live = !_silenced && a.IsLive();
                var level = live
                    ? SoundBank.HumLevel(distance, Zones.Classify(distance, a.Level), transformer ? 8 : 5)
                      * (transformer ? _strain : 1)
                    : 0;
                // audio.js allows gains up to 1.8 under strain; an AudioSource stops at 1.
                a.Source.volume += (Mathf.Min((float)level, 1f) - a.Source.volume) * k;
                var cx = (a.Box.Min.X + a.Box.Max.X) / 2 - x;
                var cz = (a.Box.Min.Z + a.Box.Max.Z) / 2 - z;
                var pan = (float)SoundBank.Pan(cx, cz, right.X, right.Z);
                a.Source.panStereo += (pan - a.Source.panStereo) * k;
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
            foreach (var clip in _clips.Values.Concat(_ambient.Select(a => a.Source.clip)))
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            }
        }

        /// <summary>One ambient source of audio.js's <c>Ambient</c>: its kind, box, level, live check and source.</summary>
        public sealed class AmbientSource
        {
            internal AmbientSource(string kind, Box box, VoltageLevel level, Func<bool> isLive, AudioSource source)
            {
                Kind = kind;
                Box = box;
                Level = level;
                IsLive = isLive;
                Source = source;
            }

            /// <summary>"transformer" (hum) or "buzz" (buzz and corona crackle).</summary>
            public string Kind { get; }

            /// <summary>The world box the distance is measured to.</summary>
            public Box Box { get; }

            /// <summary>The voltage level (its zones boost the volume).</summary>
            public VoltageLevel Level { get; }

            /// <summary>False once the parts are de-energised.</summary>
            public Func<bool> IsLive { get; }

            /// <summary>The looping 2D source.</summary>
            public AudioSource Source { get; }
        }
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace HvGame.Game
{
    /// <summary>
    /// The renderer's side of the graphics choice in the desktop player (T-420), as version 3's GameDisplay: the project's quality level
    /// that <see cref="SceneQuality"/> names, the
    /// resolution of the 3D picture (<see cref="PictureScale"/>; panels and texts are drawn after it, always at full resolution) and the
    /// frame times for the log (<see cref="PlayStats"/>, <c>[Display] run:</c> and <c>[Display] quit:</c>). It changes the level's pipeline asset only in the
    /// memory of the running program and puts it back when it ends. Neither the browser build nor a player without a graphics device has it.
    /// </summary>
    internal sealed class DesktopDisplay : MonoBehaviour, IGraphicsTarget
    {
        private readonly PictureScale _picture = new PictureScale();
        private readonly PictureProbe _probe = new PictureProbe();
        private readonly PlayStats _run = new PlayStats(), _session = new PlayStats();
        private readonly PlayMoments _moments = new PlayMoments();
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private readonly Dictionary<UniversalRenderPipelineAsset, float> _original = new Dictionary<UniversalRenderPipelineAsset, float>();
        private int _level;
        private HvGame.Rules.Game? _measured;
        private DesktopUi? _ui;
        private QualityLevel? _quality;
        private PictureResolution _choice;
        private bool _scripted;
        private QualityLevel? _asked;
        private (int Width, int Height) _size;
        private long _last;
        private double _gpuMs, _playedS;
        private int _gpuFrames;

        /// <summary>The one of the running program, or null.</summary>
        public static DesktopDisplay? Current { get; private set; }

        /// <summary>The 3D picture's size relative to the window's, 0-1.</summary>
        public double Scale => PictureScale.Of(_choice) ?? _picture.Scale;

        /// <summary>The lines of the 3D picture.</summary>
        public int Lines => (int)(_size.Height * Scale);

        private bool Automatic => _choice == PictureResolution.Automatic;

        /// <summary>The quality in use.</summary>
        public QualityLevel Quality => _quality ?? GraphicsQuality.Default;

        // Before AfterSceneLoad, in which DesktopSettings hands over the stored choice.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateInPlayer()
        {
            if (DesktopApp.IsDesktop && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                var args = Environment.GetCommandLineArgs();
                var display = Create(ScriptedRun.Is(args)); // looks the same on every computer: full resolution
                display._asked = AskedQuality(args);
                if (args.Contains(DesktopBenchmark.Option))
                {
                    display.gameObject.AddComponent<DesktopBenchmark>();
                }
            }
        }

        // An unknown name is an error on the start screen (Boot).
        private static QualityLevel? AskedQuality(string[] args)
        {
            try
            {
                return RunChoice.QualityAsked(args);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Makes it and sets it as <see cref="GraphicsChoice.Target"/>.</summary>
        public static DesktopDisplay Create(bool scripted)
        {
            var go = new GameObject("DesktopDisplay");
            DontDestroyOnLoad(go);
            var display = go.AddComponent<DesktopDisplay>();
            display._scripted = scripted;
            GraphicsChoice.Target = display;
            return display;
        }

        private void Awake()
        {
            Current = this;
            _level = QualitySettings.GetQualityLevel();
            _size = (Screen.width, Screen.height);
            SceneManager.sceneLoaded += OnScene;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnScene;
            foreach (var (pipeline, scale) in _original)
            {
                pipeline.renderScale = scale;
            }
            QualitySettings.SetQualityLevel(_level); // only the Editor goes on after this
            if (ReferenceEquals(GraphicsChoice.Target, this))
            {
                GraphicsChoice.Target = null;
            }
            if (Current == this)
            {
                Current = null;
            }
        }

        private void OnApplicationQuit()
        {
            EndRun();
            Debug.Log(Line(_session, "quit"));
        }

        // Boot: everything the build has, behind the start screen. Game: what the scene made of it, mostly nothing new.
        private void OnScene(Scene scene, LoadSceneMode mode) => MaterialWarmUp.Begin(gameObject, scene);

        /// <inheritdoc/>
        public void Apply(QualityLevel quality, PictureResolution resolution)
        {
            quality = _asked ?? quality;
            if (_quality != quality)
            {
                _picture.ForgetFailures();
            }
            (_quality, _choice) = (quality, _scripted ? PictureResolution.Full : resolution);
            var level = Array.IndexOf(QualitySettings.names, SceneQuality.Of(quality).Name);
            if (level < 0)
            {
                Debug.LogError($"[Display] the project has no quality level \"{SceneQuality.Of(quality).Name}\"");
            }
            else if (level != QualitySettings.GetQualityLevel())
            {
                QualitySettings.SetQualityLevel(level);
            }
            var other = SceneQuality.Current != SceneQuality.Of(quality);
            SceneQuality.Use(quality);
            if (other && SceneManager.GetActiveScene() is { isLoaded: true } scene)
            {
                MaterialWarmUp.Begin(gameObject, scene);
            }
            FitSize();
        }

        /// <summary>Uses <paramref name="quality"/> from now on without storing it, as if the start had asked for it: for measurements.</summary>
        internal void Ask(QualityLevel quality)
        {
            _asked = quality;
            Apply(quality, _choice);
        }

        private void FitSize()
        {
            _size = (Screen.width, Screen.height);
            var rate = Screen.mainWindowDisplayInfo.refreshRate;
            _picture.Start(_size.Height, SceneQuality.Of(Quality).Scale, DesktopSettings.Current.AutomaticLines ?? _size.Height,
                rate.denominator > 0 ? (double)rate.numerator / rate.denominator : 0);
            _probe.Reset();
            ApplyScale();
        }

        private void ApplyScale() => Draw3DAt((float)Scale);

        private void Draw3DAt(float scale)
        {
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset pipeline && !Mathf.Approximately(pipeline.renderScale, scale))
            {
                if (!_original.ContainsKey(pipeline))
                {
                    _original[pipeline] = pipeline.renderScale;
                }
                pipeline.renderScale = scale;
            }
        }

        private void Update()
        {
            // The real time, not Unity's, which is smoothed to the screen's rate on some systems.
            var now = Stopwatch.GetTimestamp();
            var ms = _last == 0 ? 0 : 1000.0 * (now - _last) / Stopwatch.Frequency;
            _last = now;
            if (_quality != null && (Screen.width, Screen.height) != _size && Screen.width > 1 && Screen.height > 1)
            {
                FitSize();
            }
            var runner = GameRunner.Current;
            var game = runner != null ? runner.Game : null;
            if (game != _measured)
            {
                EndRun();
                _measured = game;
                _ui = null;
                _playedS = 0;
                _probe.Reset();
            }
            var gpu = GpuMs();
            if (game == null)
            {
                return;
            }
            _ui ??= runner!.Panels.Panels.OfType<DesktopUi>().FirstOrDefault();
            var playing = runner!.Running && _ui?.Flow is { BlocksPlay: false } && !game.Finished;
            var moments = _moments.Of(ms, playing, game.Dying, Lines, (int)Quality, GC.CollectionCount(GC.MaxGeneration));
            if (playing && gpu > 0 && gpu < 1000)
            {
                (_gpuMs, _gpuFrames) = (_gpuMs + gpu, _gpuFrames + 1);
            }
            _run.Add(ms, playing, game.Held, Lines, _picture.FrameMs, moments);
            _session.Add(ms, playing, game.Held, Lines, _picture.FrameMs, moments);
            if (game.Finished)
            {
                EndRun();
            }
            if (!Automatic)
            {
                return;
            }
            _playedS += playing ? ms / 1000 : 0;
            // What is being loaded says nothing about play: the first seconds of a run and the materials.
            var judged = playing && !game.Dying && _playedS > PlayStats.SkipS && !MaterialWarmUp.Runs;
            if (_picture.Frame(ms, gpu, judged))
            {
                _probe.Reset();
                ApplyScale();
                Keep();
            }
            else if (_probe.Due(ms, _picture.FrameMs, judged && _picture.MaySharpen) && Camera.main is { } eye)
            {
                TryFullSize(eye);
            }
        }

        /// <summary>
        /// Draws what the player sees at full resolution, beside the window and so without waiting for the screen, until the graphics card has finished
        /// (<see cref="PictureProbe"/>). The better of two drawings counts, as the first one may allocate buffers.
        /// </summary>
        private void TryFullSize(Camera eye)
        {
            var picture = RenderTexture.GetTemporary(_size.Width, _size.Height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear,
                Mathf.Max(1, QualitySettings.antiAliasing));
            var pixel = new Texture2D(1, 1, TextureFormat.RGBAHalf, false);
            var active = RenderTexture.active;
            var best = double.MaxValue;
            try
            {
                Draw3DAt(1);
                var request = new RenderPipeline.StandardRequest { destination = picture };
                if (!RenderPipeline.SupportsRenderRequest(eye, request))
                {
                    return;
                }
                for (var i = 0; i < 2; i++)
                {
                    var clock = Stopwatch.StartNew();
                    RenderPipeline.SubmitRenderRequest(eye, request);
                    RenderTexture.active = picture;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // waits for the graphics card
                    best = Math.Min(best, clock.Elapsed.TotalMilliseconds);
                }
                var sharper = _picture.Sharpen(best);
                Debug.Log(FormattableString.Invariant($"[Display] a frame at 100 % takes {best:0.0} ms: {(sharper ? "3D goes up to" : "3D stays at")} {Lines} lines"));
                if (sharper)
                {
                    Keep();
                }
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(picture);
                Destroy(pixel);
                ApplyScale();
            }
        }

        // The next start begins with it; what suits a quality asked for once would be wrong for the stored one.
        private void Keep()
        {
            if (_asked == null)
            {
                DesktopSettings.Current.AutomaticLines = Lines;
            }
        }

        // 0 where the driver has no clock: PictureScale then judges by the frame times alone.
        private double GpuMs()
        {
            FrameTimingManager.CaptureFrameTimings();
            return FrameTimingManager.GetLatestTimings(1, _timing) > 0 ? _timing[0].gpuFrameTime : 0;
        }

        private void EndRun()
        {
            if (_run.Frames > 0)
            {
                Debug.Log(Line(_run, "run"));
                // Without it PictureScale needs 20 s of even play for a step up of its own instead of 8 s.
                Debug.Log(_gpuFrames == 0 ? "[Display] graphics card: this driver gives no time"
                    : FormattableString.Invariant($"[Display] graphics card: {_gpuMs / _gpuFrames:0.0} ms a frame ({_gpuFrames} frames), {Lines} lines at the end"));
            }
            _run.Reset();
            (_gpuMs, _gpuFrames) = (0, 0);
            _moments.Reset();
        }

        private string Line(PlayStats stats, string name) =>
            stats.Line(name, _size.Width, _size.Height, Automatic ? "automatic" : "fixed", GraphicsQuality.NameOf(Quality));
    }
}

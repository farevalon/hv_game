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
        /// <summary>Command line: this quality for one start, without storing it.</summary>
        public const string QualityOption = "--quality=";

        private readonly PictureScale _picture = new PictureScale();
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
        private double _gpuMs;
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
                if (args.FirstOrDefault(a => a.StartsWith(QualityOption, StringComparison.Ordinal)) is { } asked)
                {
                    display._asked = GraphicsQuality.Parse(asked.Substring(QualityOption.Length));
                }
                if (args.Contains(DesktopBenchmark.Option))
                {
                    display.gameObject.AddComponent<DesktopBenchmark>();
                }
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
            SceneQuality.Use(quality);
            FitSize();
        }

        private void FitSize()
        {
            _size = (Screen.width, Screen.height);
            var rate = Screen.mainWindowDisplayInfo.refreshRate;
            _picture.Start(_size.Height, SceneQuality.Of(Quality).Scale, DesktopSettings.Current.AutomaticLines,
                rate.denominator > 0 ? (double)rate.numerator / rate.denominator : 0);
            ApplyScale();
        }

        private void ApplyScale()
        {
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset pipeline && !Mathf.Approximately(pipeline.renderScale, (float)Scale))
            {
                if (!_original.ContainsKey(pipeline))
                {
                    _original[pipeline] = pipeline.renderScale;
                }
                pipeline.renderScale = (float)Scale;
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
            }
            if (game == null)
            {
                return;
            }
            _ui ??= runner!.Panels.Panels.OfType<DesktopUi>().FirstOrDefault();
            var playing = runner!.Running && _ui?.Flow is { BlocksPlay: false } && !game.Finished;
            var moments = _moments.Of(ms, playing, game.Dying, Lines, (int)Quality, GC.CollectionCount(GC.MaxGeneration));
            var gpu = GpuMs();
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
            if (Automatic && _picture.Frame(ms, gpu, playing && !game.Dying))
            {
                ApplyScale();
                if (_asked == null) // what suits a quality asked for once would be wrong for the stored one
                {
                    DesktopSettings.Current.AutomaticLines = Lines; // the next start begins with it
                }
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
                // Without it the automatic resolution needs 20 s of even play for a step up instead of 8 s.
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

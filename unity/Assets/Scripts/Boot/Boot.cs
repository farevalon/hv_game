#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace HvGame.Game
{
    /// <summary>
    /// The Boot scene's loader: reads <c>StreamingAssets/cases.json</c> with UnityWebRequest (the same path in the
    /// Editor and in WebGL), takes the seed and release from the page address, and sets up the run with the rules
    /// package (<see cref="BootResult.Create"/>): the fixed <see cref="SliceRoute"/> by default, the seed's draw when
    /// <c>?release=</c> names one. The desktop player (version 4) reads the file from the disk and the seed and release
    /// from its command line, and always draws. The start screen shows <see cref="Result"/>.
    /// </summary>
    public sealed class Boot : MonoBehaviour
    {
        /// <summary>File name of the pool in StreamingAssets (written by <c>uv run hv-game export --unity</c>).</summary>
        public const string CasesFile = "cases.json";

        /// <summary>File name of the scene data next to it (the same export); only the desktop reads it.</summary>
        public const string SceneFile = "scene.json";

        /// <summary>
        /// Tests and the Editor: a query (<c>?seed=42&amp;release=v2.0</c>) used instead of the page address. Null
        /// means the address in a web build, or the command line (<see cref="CommandLineQuery"/>) elsewhere.
        /// </summary>
        public static string? QueryOverride { get; set; }

        /// <summary>Tests: the URL to load the pool from instead of StreamingAssets/cases.json.</summary>
        public static string? CasesUrlOverride { get; set; }

        /// <summary>The Boot of the loaded scene, if any.</summary>
        public static Boot? Current { get; private set; }

        /// <summary>The result so far (<see cref="BootStatus.Loading"/> until the request ends).</summary>
        public BootResult? Result { get; private set; }

        /// <summary>True once loading has ended, successfully or not.</summary>
        public bool Done => Result != null && Result.Status != BootStatus.Loading;

        /// <summary>
        /// The drawn route ids in order, the emergency at its route position (what <c>Game.Cases</c> holds); empty
        /// unless ready. Exposed for the browser checks of T-102.
        /// </summary>
        public IReadOnlyList<string> CaseIds =>
            Result?.Game?.Cases.Select(c => c.Id).ToList() ?? (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>Raised once when loading ends.</summary>
        public event Action<BootResult>? Finished;

        private void Awake()
        {
            Current = this;
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        private IEnumerator Start()
        {
            var options = RunOptions.FromUrl(Query(), RunOptions.NewSeed, DesktopApp.IsDesktop);
            if (DesktopApp.IsDesktop)
            {
                options = options.WithOrder(DesktopSettings.Current.FreeOrder ? RunChoice.Free : RunChoice.Guided);
            }
            Result = BootResult.Loading(options);
            if (DesktopApp.IsDesktop && CasesUrlOverride == null)
            {
                yield return null; // as a web request: Finished comes after every Awake and OnEnable
                if (WrongMood() is { } wrong)
                {
                    Finish(BootResult.LoadFailed(options, wrong));
                    yield break;
                }
                Finish(FromDisk(Path.Combine(Application.streamingAssetsPath, CasesFile), options));
                yield break;
            }
            var url = CasesUrlOverride ?? ToUrl(Application.streamingAssetsPath + "/" + CasesFile);
            using (var request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    var status = request.responseCode > 0 ? $" (HTTP {request.responseCode})" : "";
                    Finish(BootResult.LoadFailed(
                        options,
                        $"could not load {CasesFile}{status}: {request.error}. Run `uv run hv-game export --unity` and rebuild."));
                    yield break;
                }
                Finish(Create(request.downloadHandler.text, options));
            }
        }

        private static string? WrongMood()
        {
            try
            {
                RunChoice.MoodAsked(Environment.GetCommandLineArgs());
                return null;
            }
            catch (ArgumentException error)
            {
                return error.Message;
            }
        }

        /// <summary>
        /// The pool of a desktop player and the scene data next to it, read as files: no URL, so any folder works, also a network
        /// share or a name with special characters.
        /// </summary>
        public static BootResult FromDisk(string path, RunOptions options)
        {
            string json, scene;
            var reading = CasesFile;
            try
            {
                json = File.ReadAllText(path);
                reading = SceneFile;
                scene = File.ReadAllText(Path.Combine(Path.GetDirectoryName(path) ?? "", SceneFile));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return BootResult.LoadFailed(options, $"could not read {reading}: {error.Message} Unpack the game again.");
            }
            return Create(json, options, scene);
        }

        private static BootResult Create(string json, RunOptions options, string? scene = null)
        {
            try
            {
                return BootResult.Create(json, options, scene);
            }
            catch (Exception error)
            {
                // Boundary: Create turns the expected failures (bad pool, unknown release) into results; anything
                // else (a rules bug, a schema the C# model lags behind) must still reach the start screen as a
                // visible load error instead of leaving it on "Loading" with only a console exception.
                return BootResult.LoadFailed(options, $"{error.GetType().Name}: {error.Message}");
            }
        }

        private void Finish(BootResult result)
        {
            Result = result;
            if (result.Status == BootStatus.Ready)
            {
                Debug.Log($"[Boot] seed {result.Options!.Seed}, {result.Options.SourceName}: {string.Join(" ", CaseIds)}");
                if (result.Weather != null)
                {
                    Debug.Log($"[Boot] weather {result.Weather.Id}, {(result.FreeOrder ? "free choice" : "guided route")}");
                }
                if (DesktopApp.IsDesktop)
                {
                    AudioDirector.Ahead(result.Weather?.Id);
                }
                if (DesktopApp.IsDesktop && result.Unbuilt.Count > 0)
                {
                    Debug.Log($"[Boot] not built yet: {string.Join(" ", result.Unbuilt)}");
                }
            }
            else
            {
                Debug.LogWarning($"[Boot] {result.Message}");
            }
            Finished?.Invoke(result);
        }

        /// <summary>
        /// The query of the next Boot only (T-96: Restart, Replay and New random route reload Boot with it); taken once,
        /// before <see cref="QueryOverride"/> and the page address.
        /// </summary>
        public static string? NextQuery { get; private set; }

        /// <summary>Loads the Boot scene for <paramref name="query"/> (<see cref="RunOptions.QueryFor"/>): its start screen shows that run.</summary>
        public static void Reload(string query)
        {
            NextQuery = query ?? throw new ArgumentNullException(nameof(query));
            RunContext.Clear();
            UnityEngine.SceneManagement.SceneManager.LoadScene(GameInfo.BootScene);
        }

        // Domain reload is off: forget a pending query of an earlier play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => NextQuery = null;

        /// <summary>The query the run is read from (see <see cref="NextQuery"/> and <see cref="QueryOverride"/>).</summary>
        public static string Query()
        {
            if (NextQuery != null)
            {
                var next = NextQuery;
                NextQuery = null;
                return next;
            }
            if (QueryOverride != null)
            {
                return QueryOverride;
            }
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                return Application.absoluteURL ?? "";
            }
            return CommandLineQuery(Environment.GetCommandLineArgs());
        }

        /// <summary>
        /// The seed, release, weather and order of the command line as a query string: <c>--seed=N</c>, <c>--release=R</c>, <c>--weather=W</c>
        /// and <c>--order=O</c> as version 3 takes them (an empty <c>--release=</c> is kept), also with one dash, and <c>-seed N</c> etc.
        /// Pictures and measurements that name no weather get the normal one (<see cref="RunChoice.WeatherOf"/>).
        /// Other arguments (Unity's own) are ignored.
        /// </summary>
        public static string CommandLineQuery(IReadOnlyList<string> args)
        {
            var parts = new List<string>();
            for (var i = 0; i < args.Count; i++)
            {
                var arg = args[i];
                var dashes = arg.StartsWith("--", StringComparison.Ordinal) ? 2 : arg.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
                var eq = arg.IndexOf('=');
                var name = dashes == 0 ? "" : eq >= 0 ? arg.Substring(dashes, eq - dashes) : arg.Substring(dashes);
                if (name != "seed" && name != "release" && name != "weather" && name != "order")
                {
                    continue;
                }
                if (eq >= 0)
                {
                    parts.Add($"{name}={Uri.EscapeDataString(arg.Substring(eq + 1))}");
                }
                else if (i + 1 < args.Count && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    parts.Add($"{name}={Uri.EscapeDataString(args[++i])}");
                }
            }
            if (!parts.Any(p => p.StartsWith("weather=", StringComparison.Ordinal)) && RunChoice.WeatherOf(args) is { } plain)
            {
                parts.Add($"weather={plain}");
            }
            return parts.Count > 0 ? "?" + string.Join("&", parts) : "";
        }

        /// <summary>A StreamingAssets location as a URL: web builds already have one, local paths become file:// URIs.</summary>
        public static string ToUrl(string location) =>
            location.Contains("://") ? location : new Uri(location).AbsoluteUri;
    }
}

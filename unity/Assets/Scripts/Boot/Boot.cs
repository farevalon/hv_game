#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace HvGame.Game
{
    /// <summary>
    /// The Boot scene's loader: reads <c>StreamingAssets/cases.json</c> with UnityWebRequest (the same path in the
    /// Editor and in WebGL), takes the seed and release from the page address, and sets up the run with the rules
    /// package (<see cref="BootResult.Create"/>): the fixed <see cref="SliceRoute"/> by default, the seed's draw when
    /// <c>?release=</c> names one. The start screen shows <see cref="Result"/>.
    /// </summary>
    public sealed class Boot : MonoBehaviour
    {
        /// <summary>File name of the pool in StreamingAssets (written by <c>uv run hv-game export --unity</c>).</summary>
        public const string CasesFile = "cases.json";

        /// <summary>
        /// Tests and the Editor: a query (<c>?seed=42&amp;release=v2.0</c>) used instead of the page address. Null
        /// means the address in a web build, or the command-line arguments <c>-seed N</c> / <c>-release R</c>
        /// elsewhere.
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
            var options = RunOptions.FromUrl(Query(), RunOptions.NewSeed);
            Result = BootResult.Loading(options);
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
                BootResult result;
                try
                {
                    result = BootResult.Create(request.downloadHandler.text, options);
                }
                catch (Exception error)
                {
                    // Boundary: Create turns the expected failures (bad pool, unknown release) into results; anything
                    // else (a rules bug, a schema the C# model lags behind) must still reach the start screen as a
                    // visible load error instead of leaving it on "Loading" with only a console exception.
                    result = BootResult.LoadFailed(options, $"{error.GetType().Name}: {error.Message}");
                }
                Finish(result);
            }
        }

        private void Finish(BootResult result)
        {
            Result = result;
            if (result.Status == BootStatus.Ready)
            {
                var run = result.Slice ? SliceRoute.Name : $"release {result.Options!.Release}";
                Debug.Log($"[Boot] seed {result.Options!.Seed}, {run}: {string.Join(" ", CaseIds)}");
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

        /// <summary><c>-seed N</c> and <c>-release R</c> from command-line arguments, as a query string.</summary>
        public static string CommandLineQuery(IReadOnlyList<string> args)
        {
            var parts = new List<string>();
            for (var i = 0; i + 1 < args.Count; i++)
            {
                if (args[i] == "-seed" || args[i] == "-release")
                {
                    parts.Add($"{args[i].Substring(1)}={Uri.EscapeDataString(args[i + 1])}");
                }
            }
            return parts.Count > 0 ? "?" + string.Join("&", parts) : "";
        }

        /// <summary>A StreamingAssets location as a URL: web builds already have one, local paths become file:// URIs.</summary>
        public static string ToUrl(string location) =>
            location.Contains("://") ? location : new Uri(location).AbsoluteUri;
    }
}

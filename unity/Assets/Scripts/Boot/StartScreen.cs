#nullable enable

using System.Linq;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// Controller of the start screen (docs/unity-ui.md, screen 1, minimal for M3): the run label, the stations (the
    /// v2.0.0 slice: C01 and the emergency E04 with their briefings; a drawn release: the five stations and the
    /// emergency line) and Start, which hands the run to the Game scene; or the unknown-release message with Start
    /// disabled; or the load error with Reload. The desktop player also has Quit, and names the stations that are not
    /// built yet (T-411, T-412). Display only: the run comes from <see cref="Boot.Result"/>.
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class StartScreen : MonoBehaviour
    {
        [SerializeField] private Boot? boot;

        private PanelRenderer? _panel;
        private int _uiVersion;
        private Label? _heading;
        private Label? _run;
        private Label? _error;
        private VisualElement? _stations;
        private Label? _emergency;
        private Label? _clock;
        private Button? _start;
        private Button? _reload;
        private Button? _quit;
        private Label? _unbuilt;
        private DesktopStart? _desktop;
        private XrLobby? _lobby;

        /// <summary>The screen's root, for tests (null until the panel is ready).</summary>
        public VisualElement? Root { get; private set; }

        /// <summary>True once Start was pressed (the Game scene is then loading).</summary>
        public bool Started { get; private set; }

        /// <summary>Whether Start can be pressed now.</summary>
        public bool StartEnabled => _start != null && _start.enabledSelf;

        /// <summary>The visible error text, or "" when none is shown.</summary>
        public string ErrorText => _error != null && _error.style.display != DisplayStyle.None ? _error.text : "";

        /// <summary>The station rows as shown ("1. C06 [240 V] Thermographic check of a panel").</summary>
        public string[] StationLines => Texts("station");

        /// <summary>The briefings shown under the stations (the slice only), in the same order.</summary>
        public string[] BriefingLines => Texts("briefing");

        /// <summary>The heading above the stations.</summary>
        public string Heading => _heading?.text ?? "";

        /// <summary>The line naming the stations that are not built yet, or "" when all are.</summary>
        public string UnbuiltText => _unbuilt?.text ?? "";

        /// <summary>Whether Quit is shown (the desktop player only).</summary>
        public bool QuitShown => _quit != null && _quit.style.display != DisplayStyle.None;

        /// <summary>The run label ("seed 42, v2.0.0 slice").</summary>
        public string RunLabel => _run?.text ?? "";

        private void Awake()
        {
            boot ??= GetComponent<Boot>();
            _panel = GetComponent<PanelRenderer>();
            _panel.RegisterUIReloadCallback(OnUIReload);
            if (Headset.WholeGame)
            {
                CursorLock.Release(); // a run that ended with the pointer captured (restart, new route)
            }
            if (Headset.Is)
            {
                _lobby = XrLobby.Open(_panel);
            }
            if (boot != null)
            {
                boot.Finished += _ => Refresh();
            }
        }

        private void OnDestroy()
        {
            _panel?.UnregisterUIReloadCallback(OnUIReload);
        }

        private void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
        {
            if (version == _uiVersion)
            {
                return;
            }
            _uiVersion = version;
            Root = root;
            _heading = root.Q<Label>("heading");
            _run = root.Q<Label>("run");
            _error = root.Q<Label>("error");
            _stations = root.Q<VisualElement>("stations");
            _emergency = root.Q<Label>("emergency");
            _clock = root.Q<Label>("clock");
            _start = root.Q<Button>("start");
            _reload = root.Q<Button>("reload");
            _start.clicked += PressStart;
            _reload.clicked += OnReload;
            _quit = root.Q<Button>("quit");
            _unbuilt = root.Q<Label>("unbuilt");
            _quit.clicked += OnQuit;
            _desktop = Headset.WholeGame ? DesktopStart.Over(this, _panel, root) : null;
            _lobby?.Show(root);
            Refresh();
        }

        /// <summary>Show the current Boot result (also called when Boot finishes).</summary>
        public void Refresh()
        {
            if (Root == null || boot == null)
            {
                return;
            }
            _desktop?.Show(boot.Result, !Started);
            var result = boot.Result;
            var status = result?.Status ?? BootStatus.Loading;
            var options = result?.Options;
            var slice = result?.Slice ?? options?.PlaysSlice ?? false;
            _heading!.text = slice ? $"Your stations ({SliceRoute.Name})" : "Your 5 stations";
            _run!.text = options == null ? ""
                : slice ? $"seed {options.Seed}, {SliceRoute.Name}"
                : $"seed {options.Seed}, {options.SourceName}";
            _stations!.Clear();
            _emergency!.text = "";
            _clock!.text = "";
            _unbuilt!.text = "";
            Show(_unbuilt, false);
            Show(_quit!, Headset.WholeGame);
            Show(_error!, status == BootStatus.UnknownRelease || status == BootStatus.LoadError);
            _error!.text = result?.Message ?? "";
            Show(_reload!, status == BootStatus.LoadError);
            Show(_start!, status != BootStatus.LoadError);
            _start!.SetEnabled(status == BootStatus.Ready && !Started);
            Root.Q<VisualElement>("run-card").EnableInClassList("hidden", status == BootStatus.LoadError);
            if (status == BootStatus.Loading)
            {
                _stations.Add(new Label("Loading the stations ..."));
                return;
            }
            if (status != BootStatus.Ready)
            {
                return;
            }
            var pool = result!.Pool!;
            var game = result.Game!;
            var number = 1;
            foreach (var kase in result.Cases)
            {
                AddStation(pool, $"{number++}. ", kase, result.Slice);
            }
            if (result.Slice && result.Emergency != null)
            {
                // The slice's emergency is fixed, so its title and briefing are shown (a drawn one stays hidden).
                AddStation(pool, $"Emergency after station {game.EmergencyIndex}: ", result.Emergency, true);
            }
            else
            {
                _emergency.text = result.Emergency != null
                    ? $"+ one emergency ({result.Emergency.Id}) after station {game.EmergencyIndex}"
                    : "";
            }
            _unbuilt.text = StartModel.UnbuiltLine(result.Unbuilt, Headset.WholeGame);
            Show(_unbuilt, _unbuilt.text.Length > 0);
            var seconds = (int)System.Math.Round(game.RouteTimeTotal);
            _clock.text = $"Route clock: {seconds / 60} min {seconds % 60} s";
        }

        /// <summary>
        /// Start: hand the ready run to <see cref="RunContext"/> and load the Game scene. Acts once (a double click must
        /// not start two runs) and only when the run is ready.
        /// </summary>
        public void PressStart()
        {
            var result = boot?.Result;
            if (Started || result == null || result.Status != BootStatus.Ready)
            {
                return;
            }
            Started = true;
            _start?.SetEnabled(false);
            RunContext.Set(result);
            SceneManager.LoadScene(GameInfo.GameScene);
        }

        private void AddStation(Pool pool, string prefix, Case kase, bool withBriefing)
        {
            var row = new VisualElement();
            row.AddToClassList("station-row");
            var title = new Label($"{prefix}{kase.Id} [{pool.Voltages[kase.Voltage].Label}] {kase.Title}");
            title.AddToClassList("station");
            row.Add(title);
            if (withBriefing)
            {
                var briefing = new Label(kase.Briefing);
                briefing.AddToClassList("briefing");
                row.Add(briefing);
            }
            _stations!.Add(row);
        }

        private string[] Texts(string className) =>
            _stations?.Query<Label>(className: className).ToList().Select(l => l.text).ToArray() ?? new string[0];

        /// <summary>The line for stations without a builder (T-412).</summary>
        public static string UnbuiltLine(System.Collections.Generic.IReadOnlyList<string> ids) =>
            StartModel.UnbuiltLine(ids, desktop: true);

        private static void OnQuit() => DesktopApp.Quit();

        private static void OnReload()
        {
            SceneManager.LoadScene(GameInfo.BootScene);
        }

        private static void Show(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}

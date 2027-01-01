#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// The Game scene's entry (T-252), wired like web/js/main.js: takes the run Boot handed over in
    /// <see cref="RunContext"/>, builds the site and the stations of <see cref="RunPlan"/>, creates the rules'
    /// <c>Game</c> with their <see cref="StationData"/> and the background live parts, spawns the
    /// <see cref="FirstPersonPlayer"/> at <c>layout.start</c> facing the first station, and calls
    /// <c>Game.Update(dt, feet x, feet z, bumped)</c> every frame (after the player moved: execution order 100).
    /// Rule events are re-raised on <see cref="Events"/>; the panels of <see cref="GamePanelRegistry"/> attach to the
    /// containers of the scene's one PanelRenderer (UI/Screens/Game.uxml). Holds no rules: the visual effects of
    /// steps and of the emergency's <c>effect</c> are the only scene changes made here.
    /// Play runs only while <see cref="FirstPersonPlayer.Active"/> (main.js <c>controls.enabled</c>) and no panel is
    /// open; <see cref="PlayerGate"/> freezes the player's input before it moves while a panel is open.
    /// Not here yet (T-91): the electrocution freeze, the respawn teleport and refreshing aim targets after effects.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class GameRunner : MonoBehaviour
    {
        /// <summary>Longest frame step passed to the rules, seconds (main.js clamps the clock's delta to 0.1).</summary>
        public const float MaxFrameSeconds = 0.1f;

        private readonly List<BuiltStation?> _stations = new List<BuiltStation?>();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private PanelRenderer? _panel;
        private int _uiVersion;
        private bool _started;
        private (float X, float Z, float At) _logged;
        private (float Yaw, float At) _lookLogged;
        private bool _lockLogged;

        /// <summary>The GameRunner of the loaded scene, if any.</summary>
        public static GameRunner? Current { get; private set; }

        /// <summary>The handed-over run (null if the scene was opened without Boot).</summary>
        public BootResult? Run { get; private set; }

        /// <summary>The world of the run as data (null without a run).</summary>
        public RunPlan? Plan { get; private set; }

        /// <summary>The rules' game of the run, with the built stations (null without a run).</summary>
        public RulesGame? Game => Plan?.Game;

        /// <summary>The rule events, re-raised for panels and scene effects.</summary>
        public GameEventHub Events { get; } = new GameEventHub();

        /// <summary>The attached panels.</summary>
        public GamePanelHost Panels { get; } = new GamePanelHost();

        /// <summary>The built scene of a run on the scene data (the desktop, T-416), else null.</summary>
        public SceneView? Scene { get; private set; }

        /// <summary>Version 2's built site (null without a run, or with <see cref="Scene"/>).</summary>
        public BuiltSite? Site { get; private set; }

        /// <summary>Version 2's built stations in <c>Game.Cases</c> order (null where a template is not built yet); empty with <see cref="Scene"/>.</summary>
        public IReadOnlyList<BuiltStation?> Stations => _stations;

        /// <summary>The player (null without a run).</summary>
        public FirstPersonPlayer? Player { get; private set; }

        /// <summary>The player's camera mode and worker model (T-265; null before the run is built).</summary>
        public PlayerView? View { get; private set; }

        /// <summary>How the player sees and points: at a screen or in a headset (null before the run is built).</summary>
        public IPlayerRig? Rig { get; private set; }

        /// <summary>The dressed worker of the desktop version, or null.</summary>
        public WorkerView? Worker { get; private set; }

        /// <summary>The worker's mood in a run on the scene data (T-471), or null.</summary>
        public MoodRun? Mood { get; private set; }

        /// <summary>The worker has <paramref name="mood"/> from now on; null: none.</summary>
        internal void SetMood(HvGame.SceneData.WorkerMood? mood)
        {
            Mood?.Dispose();
            Mood = Plan?.Scene != null ? new MoodRun(Plan.Game, mood, new System.Random()) : null;
            if (Mood != null && TryGetComponent<AudioDirector>(out var audio))
            {
                audio.Prepare(Mood.Voice);
            }
        }

        /// <summary>The result of the last <c>Game.Update</c> (nearest part, verdict), or null before the first.</summary>
        public UpdateResult? LastUpdate { get; private set; }

        /// <summary>The root of the panel containers, once the UI is loaded.</summary>
        public VisualElement? UiRoot { get; private set; }

        /// <summary>
        /// True while play runs (main.js <c>running</c>): no panel open, and the player is active (in play, with or
        /// without the pointer lock, T-263; or a gamepad in use) or the death sequence runs. Otherwise the rules get dt = 0 and no bump.
        /// </summary>
        public bool Running => Game != null && Player != null && !Panels.AnyOpen && (Player.Active || Game.Dying);

        // Domain reload is off: forget a runner of an earlier play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        private void Awake()
        {
            Current = this;
            Run = RunContext.Take();
            if (Run == null)
            {
                Debug.LogWarning("[Game] no run handed over; start from the Boot scene");
                return;
            }
            Plan = RunPlan.For(Run.Pool!, Run.Cases, Run.Emergency, Run.Options!.Seed, Run.Scene, Run.Weather, Run.FreeOrder);
            if (Plan.Unbuilt.Count > 0)
            {
                Debug.LogWarning($"[Game] no station built yet for {string.Join(", ", Plan.Unbuilt)} (docs/future-features.md)");
            }
            Plan.Game.Emitted += Events.Raise;
            BuildWorld(Plan);
            gameObject.AddComponent<PlayerGate>().Runner = this;
            WireEffects();
            AudioDirector.AddTo(this);
            SetMood(Plan.Scene != null ? DesktopSettings.MoodFor(Run.Options.Seed) : null);
            ToolInput.AddTo(this);
            Debug.Log($"[Game] run: {string.Join(" ", Plan.Game.Cases.Select(c => c.Id))}");
            _panel = GetComponent<PanelRenderer>();
            if (_panel != null)
            {
                _panel.RegisterUIReloadCallback(OnUIReload);
            }
            else
            {
                Debug.LogWarning("[Game] the scene has no PanelRenderer: no panels");
                RaiseStartedOnce();
            }
        }

        // Started comes after the panels' first attach, so a panel that subscribes in Attach sees it.
        private void RaiseStartedOnce()
        {
            if (_started)
            {
                return;
            }
            _started = true;
            Events.RaiseStarted(this);
        }

        /// <summary>The Player-map actions that are off while a panel is open (T-257).</summary>
        public PlayerActionGate ActionGate { get; } = new PlayerActionGate();

        /// <summary>
        /// Freezes the player's move and look input while a panel is open (main.js stops the controls behind an
        /// overlay) and turns the play actions off (<see cref="ActionGate"/>: tool keys, Interact, Pause, ...).
        /// <see cref="PlayerGate"/> calls it every frame before the player moves; the runner again after the panels' tick.
        /// </summary>
        public void GatePlayer()
        {
            if (Player != null)
            {
                var open = Panels.OpenPanels;
                Player.InputEnabled = open.Count == 0;
                ActionGate.Apply(Player.Actions, open);
            }
        }

        private void BuildWorld(RunPlan plan)
        {
            var world = new GameObject("World").transform;
            if (plan.Scene != null)
            {
                Scene = SceneView.Build(plan.Scene, world);
            }
            else
            {
                Site = SiteBuilder.Build(plan.Site, world);
                foreach (var station in plan.RouteStations)
                {
                    _stations.Add(station != null ? StationBuilder.Build(station, world) : null);
                }
                AddLight(world);
            }
            var spawn = plan.Spawn;
            Player = FirstPersonPlayer.Create(spawn.X, spawn.Z, spawn.Yaw, plan.Layout.AreaM, axes: plan.Axes, obstacles: plan.Scene?.Obstacles());
            View = PlayerView.Attach(Player); // third person with v1's worker by default, V toggles (T-265)
            Scene?.Effects.Follow(View);
            if (Scene != null && Scene.Storm != null)
            {
                Scene.Storm.Follow(View);
            }
            if (plan.Scene != null)
            {
                Player.Eye.fieldOfView = SceneFovDeg;
                Worker = WorkerView.Attach(View, plan.Game, Events, () => Running, () => Mood); // clothes, equipment and tools (T-422)
            }
            Rig = Headset.Is && Scene != null ? XrRig.Attach(this) : (IPlayerRig)new DesktopRig(Player, () => Worker);
            if (Scene != null)
            {
                Scene.Effects.SprayFrom = () => Rig.SprayFrom;
            }
            if (Scene != null)
            {
                Scene.Atmosphere.Show(Player.Eye);
            }
            else
            {
                Player.Eye.clearFlags = CameraClearFlags.SolidColor;
                Player.Eye.backgroundColor = Sky;
            }
            Debug.Log(SpawnLine(Player.FeetX, Player.FeetZ, Player.Yaw));
            _logged = (Player.FeetX, Player.FeetZ, Time.unscaledTime);
            _lookLogged = (Player.Yaw, Time.unscaledTime);
        }

        /// <summary>
        /// Feet movement since the last <c>[Player]</c> line that logs a new position, metres. Small (T-262), so the
        /// line after the feet stop (at most a second later) is within 0.05 m of where they stopped and the CI
        /// play-through's measured distance is not under-reported by up to half a metre.
        /// </summary>
        public const float PositionLogMinMetres = 0.05f;

        /// <summary>Shortest time between two <c>[Player] pos</c> lines, seconds.</summary>
        public const float PositionLogMinSeconds = 1f;

        /// <summary>The console line after spawn (T-261; the CI play-through reads it): feet metres, yaw degrees.</summary>
        public static string SpawnLine(float x, float z, float yaw) =>
            FormattableString.Invariant($"[Player] spawn x={x:0.00} z={z:0.00} yaw={yaw * Mathf.Rad2Deg:0.0}");

        /// <summary>The console line of a new feet position (T-261; the CI play-through checks movement with it).</summary>
        public static string PositionLine(float x, float z) =>
            FormattableString.Invariant($"[Player] pos x={x:0.00} z={z:0.00}");

        /// <summary>Heading change since the last <c>[Player] look</c> line that logs a new heading, degrees.</summary>
        public const float LookLogMinDegrees = 2f;

        /// <summary>
        /// The console line of a new heading (T-263; the CI play-through checks a mouse turn with it): yaw and pitch,
        /// degrees.
        /// </summary>
        public static string LookLine(float yaw, float pitch) =>
            FormattableString.Invariant($"[Player] look yaw={yaw * Mathf.Rad2Deg:0.0} pitch={pitch * Mathf.Rad2Deg:0.0}");

        /// <summary>The console line when the pointer lock is taken or released (T-263).</summary>
        public static string LockLine(bool locked) => locked ? "[Player] pointer lock on" : "[Player] pointer lock off";

        /// <summary>The smallest difference between two headings, degrees in [0, 180].</summary>
        public static float HeadingDifferenceDegrees(float a, float b) =>
            Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg));

        // At most once a second, and only after the heading changed: never a line per frame.
        private void LogLook(FirstPersonPlayer player)
        {
            var locked = player.PointerLocked;
            if (locked != _lockLogged)
            {
                _lockLogged = locked;
                Debug.Log(LockLine(locked));
            }
            var now = Time.unscaledTime;
            var (yaw, t) = _lookLogged;
            if (now - t < PositionLogMinSeconds || HeadingDifferenceDegrees(yaw, player.Yaw) < LookLogMinDegrees)
            {
                return;
            }
            _lookLogged = (player.Yaw, now);
            Debug.Log(LookLine(player.Yaw, player.Pitch));
        }

        /// <summary>
        /// Whether a new <c>[Player] pos</c> line is due (pure, T-262): at least <see cref="PositionLogMinSeconds"/>
        /// after the last line and at least <see cref="PositionLogMinMetres"/> away from its position, so never a
        /// line per frame and none while standing still.
        /// </summary>
        public static bool PositionLogDue(float lastX, float lastZ, float lastAt, float x, float z, float now)
        {
            if (now - lastAt < PositionLogMinSeconds)
            {
                return false;
            }
            var dx = x - lastX;
            var dz = z - lastZ;
            return dx * dx + dz * dz >= PositionLogMinMetres * PositionLogMinMetres;
        }

        // At most once a second, and only after the feet moved: never a line per frame.
        private void LogPosition(FirstPersonPlayer player)
        {
            var now = Time.unscaledTime;
            var (x, z, t) = _logged;
            if (!PositionLogDue(x, z, t, player.FeetX, player.FeetZ, now))
            {
                return;
            }
            _logged = (player.FeetX, player.FeetZ, now);
            Debug.Log(PositionLine(player.FeetX, player.FeetZ));
            if (Worker != null && View is { ModelVisible: true })
            {
                Debug.Log(View.LegsLine());
            }
        }

        /// <summary>The camera's opening angle from top to bottom in a run on the scene data, degrees, as in versions 1 and 3; version 2 keeps Unity's 60.</summary>
        public const float SceneFovDeg = 70f;

        // scene.js createScene: the sky colour, fog and lights live in SceneLighting (T-266).
        private static readonly Color Sky = SceneLighting.Sky;

        // T-260: no skybox (URP does not draw the built-in Default-Skybox); the eye camera clears to the sky colour.
        private static void AddLight(Transform parent) => SceneLighting.Apply(parent);

        /// <summary>
        /// Scene effects of rule events (main.js <c>game.on</c>): a done step runs its station's effect (the C01
        /// barrier is placed); an emergency with <c>effect: smoke</c> shows the kiosk's smoke until it ends.
        /// </summary>
        private void WireEffects()
        {
            _subscriptions.Add(Events.On(GameEventNames.Effect, e =>
            {
                var index = Convert.ToInt32(e.Args[0], System.Globalization.CultureInfo.InvariantCulture);
                var target = e.Arg<string>(1);
                if (Plan?.Scene is { } scene)
                {
                    scene.ApplyEffect(index, target);
                    Scene!.Refresh(index);
                    Scene.Effects.Done(index, target);
                    Player!.Mover!.Obstacles = scene.Obstacles();
                    return;
                }
                StationAt(index)?.ApplyEffect(target);
            }));
            _subscriptions.Add(Events.On(GameEventNames.Electrocuted, e =>
            {
                var info = e.Arg<ElectrocutionInfo>(0);
                Scene?.Effects.Fall.Strike(info.Point, info.Player, Player!.Elevation);
            }));
            _subscriptions.Add(Events.On(GameEventNames.Climb, e =>
            {
                if (Plan?.Scene is { } scene)
                {
                    var climb = e.Arg<ClimbInfo>(0);
                    scene.Climb(climb);
                    Scene!.Refresh(climb.Station);
                    Player!.Climb((float)climb.X, (float)climb.Z, (float)climb.Elevation);
                }
            }));
            _subscriptions.Add(Events.On(GameEventNames.Emergency, e =>
            {
                if (e.Arg<Case>(0) is Emergency emergency)
                {
                    SetSmoke(emergency.Effect == "smoke");
                    SetOverheat(emergency.Effect == "overheat");
                }
            }));
            _subscriptions.Add(Events.On(GameEventNames.Outage, _ =>
            {
                SetSmoke(false);
                SetOverheat(false);
                if (Scene != null)
                {
                    Scene.Atmosphere.Outage(); // the section goes dark (T-421)
                }
            }));
            _subscriptions.Add(Events.On(GameEventNames.CaseDone, e =>
            {
                if (e.Arg<Case>(0) is Emergency)
                {
                    SetSmoke(false);
                    SetOverheat(false);
                }
            }));
        }

        // Only the desktop's scene shows it: version 2's greybox has no such glow.
        private void SetOverheat(bool on)
        {
            if (Scene != null)
            {
                Scene.Effects.Emergency.Overheats = on;
            }
        }

        private BuiltStation? StationAt(int index) => index >= 0 && index < _stations.Count ? _stations[index] : null;

        private void SetSmoke(bool on)
        {
            if (Plan?.Scene is { } scene)
            {
                var index = scene.Game.EmergencyIndex;
                if (index >= 0 && scene.Stations[index].ShowEmergencySmoke(on))
                {
                    Scene!.Refresh(index);
                }
                return;
            }
            var kiosk = Game != null ? StationAt(Game.EmergencyIndex) : null;
            if (kiosk != null && kiosk.Groups.TryGetValue("Smoke", out var smoke))
            {
                smoke.SetActive(on);
            }
        }

        private void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
        {
            if (version == _uiVersion)
            {
                return;
            }
            _uiVersion = version;
            Panels.Detach();
            UiRoot = root;
            Panels.Attach(this, root, GamePanelRegistry.Current);
            RaiseStartedOnce();
        }

        private void Update()
        {
            var game = Game;
            var player = Player;
            if (game == null || player == null)
            {
                return;
            }
            var dt = Mathf.Min(Time.deltaTime, MaxFrameSeconds);
            var running = Running;
            // main.js: the rules always see the feet; overlays pass dt = 0 and no bump (the rules' own Paused, e.g. a
            // question, and the death sequence are handled inside Game.Update).
            var result = game.Update(running ? dt : 0, player.FeetX, player.FeetZ, running && player.Bumped);
            LastUpdate = result;
            if (player.Active && !Panels.AnyOpen)
            {
                game.CheckEquip(); // main.js: started && controls.enabled
            }
            Events.RaiseUpdated(result, dt);
            Panels.Tick(dt);
            GatePlayer();
            LogPosition(player);
            LogLook(player);
        }

        private void OnDestroy()
        {
            Mood?.Dispose();
            Panels.Detach();
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            if (Plan != null)
            {
                Plan.Game.Emitted -= Events.Raise;
            }
            _panel?.UnregisterUIReloadCallback(OnUIReload);
            if (Current == this)
            {
                Current = null;
            }
        }
    }
}

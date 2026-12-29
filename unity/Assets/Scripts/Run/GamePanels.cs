#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// A panel of the Game scene (HUD, inventory, question, SCADA, summary, report, pause). It lives in one of the
    /// empty containers of UI/Screens/Game.uxml and talks to the run only through <see cref="GameRunner"/>: its
    /// <c>Game</c> (rule calls), <c>Events</c> (the hub) and <c>Player</c>. No rules in a panel.
    /// </summary>
    public interface IGamePanel
    {
        /// <summary>
        /// True while the panel is an open overlay that stops play: the runner then passes dt = 0 and no bump to
        /// <c>Game.Update</c> (main.js <c>running</c>). A HUD is never open.
        /// </summary>
        bool Open { get; }

        /// <summary>Called once, when the run and the panel's container exist: build the UI and subscribe.</summary>
        void Attach(GameRunner runner, VisualElement container);

        /// <summary>Called every frame after <c>Game.Update</c>.</summary>
        void Tick(float dt);

        /// <summary>Called when the scene ends: unsubscribe.</summary>
        void Detach();
    }

    /// <summary>
    /// The names of the containers in UI/Screens/Game.uxml. A container may hold several panels (the HUD and the aim
    /// prompt share <see cref="Hud"/>): each panel adds its own elements and never clears the container.
    /// </summary>
    public static class GamePanelSlots
    {
        /// <summary>HUD: lives, clocks, distance meter, messages (T-93).</summary>
        public const string Hud = "hud";

        /// <summary>Inventory (T-95).</summary>
        public const string Inventory = "inventory";

        /// <summary>Question of a choose step (T-95).</summary>
        public const string Question = "question";

        /// <summary>Full-screen SCADA view (T-192).</summary>
        public const string Scada = "scada";

        /// <summary>Case summary (T-96).</summary>
        public const string Summary = "summary";

        /// <summary>Final report (T-96).</summary>
        public const string Report = "report";

        /// <summary>Pause screen (T-96).</summary>
        public const string Pause = "pause";

        /// <summary>All containers, back to front.</summary>
        public static readonly IReadOnlyList<string> All = new[] { Hud, Inventory, Question, Scada, Summary, Report, Pause };
    }

    /// <summary>A registered panel: the container it goes into and how to create it.</summary>
    public sealed class GamePanelEntry
    {
        /// <summary>Create an entry.</summary>
        public GamePanelEntry(string slot, Func<IGamePanel> create)
        {
            Slot = slot ?? throw new ArgumentNullException(nameof(slot));
            Create = create ?? throw new ArgumentNullException(nameof(create));
        }

        /// <summary>The container name (<see cref="GamePanelSlots"/>).</summary>
        public string Slot { get; }

        /// <summary>Creates the panel.</summary>
        public Func<IGamePanel> Create { get; }
    }

    /// <summary>
    /// The panel registry: each panel of the Game scene registers here with one line, so no later task edits
    /// Game.unity (scene rule of the v2.0.0 slice). Add a line like
    /// <c>new GamePanelEntry(GamePanelSlots.Hud, () => new HudPanel()),</c>. Several entries may name the same slot;
    /// each panel type is registered once (RunPlanTests.RegistryNamesKnownSlotsAndEachPanelOnce).
    /// </summary>
    public static class GamePanelRegistry
    {
        /// <summary>The panels of this player: version 2's, or the desktop version's (T-418).</summary>
        public static IReadOnlyList<GamePanelEntry> Current => DesktopApp.IsDesktop ? Desktop : Panels;

        /// <summary>The desktop version's panels: aim and flash as in version 2, all others in <see cref="DesktopUi"/>.</summary>
        public static readonly IReadOnlyList<GamePanelEntry> Desktop = new GamePanelEntry[]
        {
            new GamePanelEntry(GamePanelSlots.Hud, () => new AimPanel()),
            new GamePanelEntry(GamePanelSlots.Hud, () => new ElectrocutionPanel(desktop: true)),
            new GamePanelEntry(GamePanelSlots.Pause, () => new DesktopUi()), // after AimPanel: takes over its prompt
        };

        /// <summary>The panels, attached in this order.</summary>
        public static readonly IReadOnlyList<GamePanelEntry> Panels = new GamePanelEntry[]
        {
            // T-93 HUD, T-90 crosshair and aim prompt, T-95 inventory/question/messages, T-96 pause/summary/report,
            // T-192 SCADA: one line each here; a slot may take several panels, a panel type appears once.
            new GamePanelEntry(GamePanelSlots.Hud, () => new HudPanel()),
            new GamePanelEntry(GamePanelSlots.Hud, () => new AimPanel()),
            new GamePanelEntry(GamePanelSlots.Hud, () => new ElectrocutionPanel()),
            new GamePanelEntry(GamePanelSlots.Hud, () => new MessagePanel()), // after the flash: readable over the fade
            new GamePanelEntry(GamePanelSlots.Inventory, () => new InventoryPanel()),
            new GamePanelEntry(GamePanelSlots.Question, () => new QuestionPanel()),
            new GamePanelEntry(GamePanelSlots.Scada, () => new ScadaPanel()), // after AimPanel: subscribes to ScadaRequested
            new GamePanelEntry(GamePanelSlots.Summary, () => new SummaryPanel()),
            new GamePanelEntry(GamePanelSlots.Report, () => new ReportPanel()),
            new GamePanelEntry(GamePanelSlots.Pause, () => new PausePanel()), // last: sees the other panels' Open
        };
    }

    /// <summary>
    /// Holds the attached panels of a run: creates each registered panel, attaches it to its container and ticks
    /// it. Each panel call (create, <c>Attach</c>, <c>Tick</c>, <c>Open</c>, <c>Detach</c>) runs in the same try/log
    /// pattern as <see cref="GameEventHub"/>: a panel that throws is reported to <see cref="OnError"/> and does not
    /// stop the other panels or the frame loop. Plain C# so edit-mode tests drive it with a hand-made container tree.
    /// </summary>
    public sealed class GamePanelHost
    {
        private readonly List<IGamePanel> _panels = new List<IGamePanel>();

        /// <summary>The attached panels, in registry order (a panel whose attach failed is left out).</summary>
        public IReadOnlyList<IGamePanel> Panels => _panels;

        /// <summary>Where a panel's exception goes (default: Unity's console).</summary>
        public Action<Exception> OnError { get; set; } = UnityEngine.Debug.LogException;

        /// <summary>True while any panel is open (play stops). A panel whose <c>Open</c> throws counts as closed.</summary>
        public bool AnyOpen
        {
            get
            {
                var open = false;
                foreach (var panel in _panels)
                {
                    open |= Call(() => panel.Open);
                }
                return open;
            }
        }

        /// <summary>The open panels, in registry order. A panel whose <c>Open</c> throws counts as closed.</summary>
        public IReadOnlyList<IGamePanel> OpenPanels => _panels.Where(panel => Call(() => panel.Open)).ToList();

        /// <summary>
        /// Creates and attaches the <paramref name="entries"/> to the containers named by their slot under
        /// <paramref name="root"/>. A slot that names no container (a typo, or Game.uxml lacks it) or a panel that
        /// throws in its constructor or <c>Attach</c> is reported to <see cref="OnError"/> and skipped; the later
        /// panels still attach.
        /// </summary>
        public void Attach(GameRunner runner, VisualElement root, IEnumerable<GamePanelEntry> entries)
        {
            foreach (var entry in entries)
            {
                var panel = Call<IGamePanel?>(() =>
                {
                    var container = root.Q<VisualElement>(entry.Slot)
                        ?? throw new ArgumentException($"Game.uxml has no container \"{entry.Slot}\"", nameof(entries));
                    var created = entry.Create();
                    created.Attach(runner, container);
                    return created;
                });
                if (panel != null)
                {
                    _panels.Add(panel);
                }
            }
        }

        /// <summary>Ticks every panel.</summary>
        public void Tick(float dt)
        {
            foreach (var panel in _panels.ToList())
            {
                Call(() => panel.Tick(dt));
            }
        }

        /// <summary>Detaches every panel and forgets them.</summary>
        public void Detach()
        {
            foreach (var panel in _panels)
            {
                Call(panel.Detach);
            }
            _panels.Clear();
        }

        private void Call(Action action) => Call<object?>(() =>
        {
            action();
            return null;
        });

        private T Call<T>(Func<T> action)
        {
            try
            {
                return action();
            }
            catch (Exception error) // a broken panel must not stop the other panels or the frame loop
            {
                OnError(error);
                return default!;
            }
        }

        /// <summary>The empty container tree of Game.uxml, built in code (tests, and a scene without the panel).</summary>
        public static VisualElement BuildContainers()
        {
            var root = new VisualElement { name = "game-ui", pickingMode = PickingMode.Ignore };
            root.style.flexGrow = 1;
            foreach (var slot in GamePanelSlots.All)
            {
                var container = new VisualElement { name = slot, pickingMode = PickingMode.Ignore };
                container.AddToClassList("panel-slot");
                root.Add(container);
            }
            return root;
        }
    }
}

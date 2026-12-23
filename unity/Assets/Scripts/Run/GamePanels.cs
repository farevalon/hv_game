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

    /// <summary>The names of the containers in UI/Screens/Game.uxml, one per panel.</summary>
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
    /// <c>new GamePanelEntry(GamePanelSlots.Hud, () => new HudPanel()),</c>.
    /// </summary>
    public static class GamePanelRegistry
    {
        /// <summary>The panels, attached in this order.</summary>
        public static readonly IReadOnlyList<GamePanelEntry> Panels = new GamePanelEntry[]
        {
            // T-93 HUD, T-90 aim prompt, T-95 inventory/question/messages, T-96 pause/summary/report, T-192 SCADA:
            // one line each here.
        };
    }

    /// <summary>
    /// Holds the attached panels of a run: creates each registered panel, attaches it to its container and ticks
    /// it. Plain C# so edit-mode tests drive it with a hand-made container tree.
    /// </summary>
    public sealed class GamePanelHost
    {
        private readonly List<IGamePanel> _panels = new List<IGamePanel>();

        /// <summary>The attached panels, in registry order.</summary>
        public IReadOnlyList<IGamePanel> Panels => _panels;

        /// <summary>True while any panel is open (play stops).</summary>
        public bool AnyOpen => _panels.Any(p => p.Open);

        /// <summary>
        /// Creates and attaches the <paramref name="entries"/> to the containers named by their slot under
        /// <paramref name="root"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A slot names no container (e.g. a typo, or Game.uxml lacks it).</exception>
        public void Attach(GameRunner runner, VisualElement root, IEnumerable<GamePanelEntry> entries)
        {
            foreach (var entry in entries)
            {
                var container = root.Q<VisualElement>(entry.Slot)
                    ?? throw new ArgumentException($"Game.uxml has no container \"{entry.Slot}\"", nameof(entries));
                var panel = entry.Create();
                panel.Attach(runner, container);
                _panels.Add(panel);
            }
        }

        /// <summary>Ticks every panel.</summary>
        public void Tick(float dt)
        {
            foreach (var panel in _panels)
            {
                panel.Tick(dt);
            }
        }

        /// <summary>Detaches every panel and forgets them.</summary>
        public void Detach()
        {
            foreach (var panel in _panels)
            {
                panel.Detach();
            }
            _panels.Clear();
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

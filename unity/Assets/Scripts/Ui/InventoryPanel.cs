#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The inventory overlay (T-95, docs/unity-ui.md screen 7; ui.js <c>inventory</c>, main.js KeyI): the pool's PPE and
    /// tools in two tabs, one card per item; a click (or Submit on the focused card) calls <c>Game.ToggleItem</c>, so
    /// the rules equip, hold the first tool and announce a distractor. An equipped distractor gets a red diagonal
    /// strike, the word UNSUITABLE and the item's <c>unsafe</c> reason (readable here: the message line that also says
    /// it is dimmed behind the backdrop, T-257). Inventory (I) toggles it, Done or Cancel (Esc) closes it. While it is open play
    /// stops (<see cref="Open"/>). It does not open while dying, after the run or over another panel. Styles in
    /// UI/Inventory/Inventory.uss. Registered in <see cref="GamePanelRegistry"/> (inventory container).
    /// </summary>
    public sealed class InventoryPanel : IGamePanel
    {
        private readonly PanelInput _input = new PanelInput();
        private readonly Dictionary<string, Button> _cards = new Dictionary<string, Button>();
        private GameRunner? _runner;
        private VisualElement? _root;
        private VisualElement? _grid;
        private Button? _ppeTab;
        private Button? _toolTab;
        private Button? _done;

        /// <summary>The shown tab: <see cref="InventoryModel.Ppe"/> or <see cref="InventoryModel.Tool"/>.</summary>
        public string Tab { get; private set; } = InventoryModel.Ppe;

        /// <summary>The model last shown (null before the first open).</summary>
        public InventoryModel? Shown { get; private set; }

        /// <summary>The card buttons of the shown tab, by item id.</summary>
        public IReadOnlyDictionary<string, Button> Cards => _cards;

        /// <summary>The overlay root (null before <see cref="Attach"/>).</summary>
        public VisualElement? Root => _root;

        /// <inheritdoc />
        public bool Open { get; private set; }

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _root = new VisualElement { name = "inventory-root" };
            _root.AddToClassList("overlay");
            var backdrop = new VisualElement { name = "inventory-backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("overlay-backdrop");
            _root.Add(backdrop);

            var card = new VisualElement { name = "inventory-card" };
            card.AddToClassList("overlay-card");
            card.AddToClassList("inv-card-frame");
            var header = new VisualElement();
            header.AddToClassList("inv-header");
            var title = new Label(InventoryModel.Title);
            title.AddToClassList("overlay-title");
            header.Add(title);
            var hint = new Label(InventoryModel.Hint);
            hint.AddToClassList("overlay-hint");
            header.Add(hint);
            var tabs = new VisualElement();
            tabs.AddToClassList("inv-tabs");
            _ppeTab = new Button(() => ShowTab(InventoryModel.Ppe)) { name = "inventory-tab-ppe" };
            _toolTab = new Button(() => ShowTab(InventoryModel.Tool)) { name = "inventory-tab-tool" };
            foreach (var tab in new[] { _ppeTab, _toolTab })
            {
                tab.AddToClassList("inv-tab");
                tabs.Add(tab);
            }
            header.Add(tabs);
            card.Add(header);
            _grid = new ScrollView { name = "inventory-grid" };
            _grid.AddToClassList("inv-grid");
            ((ScrollView)_grid).contentContainer.AddToClassList("inv-grid-content");
            card.Add(_grid);
            _done = new Button(Close) { name = "inventory-done", text = "Done" };
            _done.AddToClassList("overlay-button");
            card.Add(_done);
            _root.Add(card);
            _root.style.display = DisplayStyle.None;
            container.Add(_root); // the container may hold other panels' elements: add, never clear

            _input.On(runner.Player?.Actions?.Inventory, Toggle);
            _input.On(PanelInput.Ui(PanelInput.AssetOf(runner), "Cancel"), () =>
            {
                if (Open)
                {
                    Close();
                }
            });
        }

        /// <summary>Inventory (I): opens if allowed, closes if open (main.js KeyI).</summary>
        public void Toggle()
        {
            if (Open)
            {
                Close();
            }
            else
            {
                Show();
            }
        }

        /// <summary>
        /// Opens the inventory unless the rules' game is dying or finished or another panel is open; releases the
        /// cursor so the cards can be clicked. Returns whether it is open.
        /// </summary>
        public bool Show()
        {
            var game = _runner?.Game;
            if (Open || game == null || _root == null || game.Dying || game.Finished || _runner!.Panels.AnyOpen)
            {
                return Open;
            }
            Open = true;
            _root.style.display = DisplayStyle.Flex;
            FirstPersonPlayer.ReleaseCursor();
            Render();
            FocusFirst();
            return true;
        }

        /// <summary>Closes it (Done, Esc, I); the next click locks the cursor again.</summary>
        public void Close()
        {
            if (!Open || _root == null)
            {
                return;
            }
            Open = false;
            _root.style.display = DisplayStyle.None;
        }

        /// <summary>Shows tab <paramref name="kind"/>.</summary>
        public void ShowTab(string kind)
        {
            Tab = kind == InventoryModel.Tool ? InventoryModel.Tool : InventoryModel.Ppe;
            Render();
            FocusFirst();
        }

        /// <summary>
        /// Raised after a card was picked (the item id), for the card's click sound (main.js:592 <c>sounds.click()</c>);
        /// the rules know nothing of it. <see cref="AudioDirector"/> listens.
        /// </summary>
        public static event Action<string>? Picked;

        /// <summary>A card was picked: <c>Game.ToggleItem</c>, then redraw. Ignored while closed.</summary>
        public void Pick(string id)
        {
            var game = _runner?.Game;
            if (!Open || game == null)
            {
                return;
            }
            game.ToggleItem(id);
            Picked?.Invoke(id);
            Render();
            if (_cards.TryGetValue(id, out var card))
            {
                card.Focus();
            }
        }

        private void FocusFirst()
        {
            // docs/unity-ui.md decision 12: focus starts on the first actionable control (reading order after that).
            foreach (var card in _cards.Values)
            {
                card.Focus();
                return;
            }
            _done?.Focus();
        }

        private void Render()
        {
            var game = _runner?.Game;
            if (game == null || _grid == null || _ppeTab == null || _toolTab == null)
            {
                return;
            }
            var model = InventoryModel.Of(game);
            Shown = model;
            _ppeTab.text = model.TabCaption(InventoryModel.Ppe);
            _toolTab.text = model.TabCaption(InventoryModel.Tool);
            _ppeTab.EnableInClassList("inv-tab--active", Tab == InventoryModel.Ppe);
            _toolTab.EnableInClassList("inv-tab--active", Tab == InventoryModel.Tool);
            _grid.Clear();
            _cards.Clear();
            foreach (var item in model.Cards(Tab))
            {
                var id = item.Id;
                var button = new Button(() => Pick(id)) { name = "inventory-item-" + id };
                button.AddToClassList("inv-item");
                button.EnableInClassList("inv-item--on", item.On);
                button.EnableInClassList("inv-item--unsuitable", item.Unsuitable);
                var state = new Label(item.State) { name = "state", pickingMode = PickingMode.Ignore };
                state.AddToClassList("inv-item-state");
                button.Add(state);
                var label = new Label(item.Label) { name = "label", pickingMode = PickingMode.Ignore };
                label.AddToClassList("inv-item-label");
                button.Add(label);
                var description = new Label(item.Description) { name = "description", pickingMode = PickingMode.Ignore };
                description.AddToClassList("inv-item-description");
                button.Add(description);
                if (item.Unsuitable)
                {
                    var warning = new Label(item.Warning) { name = "warning", pickingMode = PickingMode.Ignore };
                    warning.AddToClassList("inv-item-warning");
                    button.Add(warning);
                    var strike = new VisualElement { name = "strike", pickingMode = PickingMode.Ignore };
                    strike.AddToClassList("inv-item-strike");
                    button.Add(strike);
                    var reason = new Label(item.Reason) { name = "reason", pickingMode = PickingMode.Ignore };
                    reason.AddToClassList("inv-item-reason"); // after the strike: drawn over it, on its own fill
                    button.Add(reason);
                }
                _grid.Add(button);
                _cards[id] = button;
            }
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var game = _runner?.Game;
            if (Open && game != null && (game.Dying || game.Finished))
            {
                Close(); // an electrocution or the end of the run never happens behind it, but never leave it stuck
            }
        }

        /// <inheritdoc />
        public void Detach()
        {
            _input.Clear();
            _root?.RemoveFromHierarchy();
            _root = null;
            _grid = null;
            _cards.Clear();
            _runner = null;
            Open = false;
        }
    }
}

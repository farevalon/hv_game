#nullable enable

using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The HUD panel (T-93, docs/unity-ui.md screen 4): adds a <see cref="HudView"/> to the hud container and, every
    /// frame, shows <see cref="HudModel.Of"/> of the runner's <c>Game</c> and <c>LastUpdate</c>. Never open (play goes
    /// on under it); display only. Registered in <see cref="GamePanelRegistry"/>.
    /// </summary>
    public sealed class HudPanel : IGamePanel
    {
        private GameRunner? _runner;
        private string _runLabel = "";

        /// <summary>The view (null before <see cref="Attach"/>).</summary>
        public HudView? View { get; private set; }

        /// <inheritdoc />
        public bool Open => false;

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            var run = runner.Run;
            _runLabel = run?.Options != null ? HudFormat.RunLabel(run.Options.Seed, run.Options.Release, run.Slice) : "";
            View = new HudView();
            container.Add(View.Root); // the container may hold other panels' elements: add, never clear
            Tick(0);
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var game = _runner != null ? _runner.Game : null;
            if (game == null || View == null)
            {
                return;
            }
            View.Show(HudModel.Of(game, _runner!.LastUpdate, _runLabel));
        }

        /// <inheritdoc />
        public void Detach()
        {
            View?.Root.RemoveFromHierarchy();
            View = null;
            _runner = null;
        }
    }
}

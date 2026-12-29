#nullable enable

using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Ui
{
    /// <summary>
    /// The aiming help (T-369; main.js's loop and hud.js <c>setPrompt</c>): the crosshair, and below it what E or X
    /// would do now. The text is the rules' own (<c>Game.UseAction</c> when X would act, else <c>Game.ActionFor</c>), so
    /// it never says more than the browser game. Hidden behind a dialog, during an electrocution and after the run.
    /// </summary>
    public sealed class AimModel
    {
        /// <summary>main.js: the prompt on the kiosk's SCADA screen, where E opens the full view (no rule is called).</summary>
        public const string ScreenPrompt = "E: open the SCADA screen (full screen)";

        /// <summary>Nothing shown.</summary>
        public static readonly AimModel Hidden = new AimModel(false, "", false);

        private AimModel(bool shown, string prompt, bool emphasised)
        {
            Shown = shown;
            Prompt = prompt;
            Emphasised = emphasised;
        }

        /// <summary>The crosshair is shown.</summary>
        public bool Shown { get; }

        /// <summary>The prompt, or "" for none.</summary>
        public string Prompt { get; }

        /// <summary>The prompt is an action to take now (hud.js <c>primary</c>).</summary>
        public bool Emphasised { get; }

        /// <summary>hud.js <c>drawCross(active)</c>: the crosshair is larger and blue while there is a prompt.</summary>
        public bool Active => Prompt.Length > 0;

        /// <summary>The prompt's style class (<see cref="Palette.Styles"/>).</summary>
        public string ClassName => Emphasised ? "aim-prompt--action" : "aim-prompt";

        /// <summary>True while the player can aim: no dialog (<paramref name="blocked"/>), not dying, not finished.</summary>
        public static bool Aims(RulesGame game, bool blocked) => !blocked && !game.Dying && !game.Finished;

        /// <summary>The help for the aimed <paramref name="hit"/> (null = nothing) with the feet at (x, z).</summary>
        public static AimModel Of(RulesGame game, bool blocked, Hit? hit, bool screen, double x, double z)
        {
            if (!Aims(game, blocked))
            {
                return Hidden;
            }
            if (screen)
            {
                return new AimModel(true, ScreenPrompt, true);
            }
            var use = game.UseAction(hit, x, z);
            var action = use.Kind is "use" or "pushFree" ? use : game.ActionFor(hit, x, z);
            return new AimModel(true, action.Prompt, action.Kind is "step" or "decide" or "start" or "shelter" or "use" or "pushFree");
        }
    }
}

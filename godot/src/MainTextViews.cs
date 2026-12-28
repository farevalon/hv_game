#nullable enable

using System;
using System.Linq;
using Godot;
using HvGame.Rules;

namespace HvGame
{
    /// <summary>CI's pictures of the texts (T-398; <c>--screenshot</c> with <c>--text-views</c>).</summary>
    public partial class Main
    {
        /// <summary>
        /// With <c>--text-views</c>, at the first station in full HD, laid out as <see cref="Run.GameDisplay"/> does: the briefing
        /// with the current step and an unsuitable item's message (<c>-text-danger.png</c>), a question's step with the prompt and a warning
        /// (<c>-text-warning.png</c>), the question (<c>-text-question.png</c>), its answer (<c>-text-answer.png</c>) and the station's
        /// summary (<c>-text-summary.png</c>). Last of the views: the station is over then.
        /// </summary>
        private async System.Threading.Tasks.Task TextViews(string file, Run.WorldRoot world, Func<int, System.Threading.Tasks.Task> frames)
        {
            var (game, flow, window) = (world.Run.Game, Ui.Flow!, GetWindow());
            window.Size = new Vector2I(1920, 1080);
            window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            window.ContentScaleAspect = Window.ContentScaleAspectEnum.Expand;
            window.ContentScaleSize = new Vector2I(1280, 720);
            async System.Threading.Tasks.Task Shot(string name)
            {
                await frames(10);
                Save(file.Replace(".png", $"-text-{name}.png"));
            }
            var place = world.Run.RouteStations.First(p => p != null)!;
            world.Actions.PlaceAt(place);
            var unsuitable = game.Pool.Items.OrderByDescending(i => i.Unsafe?.Length ?? 0).First();
            game.ToggleItem(unsuitable.Id);
            await Shot("danger");
            game.ToggleItem(unsuitable.Id);
            var step = game.Kase!.Steps.FindIndex(s => s is ChooseStep);
            if (step >= 0)
            {
                game.StepIndex = step;
                flow.Say($"Out of order. Now: {game.Step!.Text}.", "warning", 4); // the rules' words for a wrong part
                await Shot("warning");
                game.Interact(place.Approach.X, place.Approach.Z);
                await Shot("question");
                flow.AnswerKey(1);
                await Shot("answer");
                flow.ContinueQuestion();
            }
            game.Outage();
            await Seconds(HvGame.Ui.UiFlow.SummaryDelaySeconds + 0.2);
            await Shot("summary");
            flow.ContinueSummary();
        }
    }
}

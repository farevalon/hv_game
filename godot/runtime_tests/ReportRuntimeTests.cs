#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Run;
using HvGame.Ui;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-360, in the Godot runtime: the report's case titles are readable at 1280 x 720 (one or two lines).</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class ReportRuntimeTests
    {
        [TestCase]
        public async Task CaseTitlesTakeAtMostTwoLines()
        {
            var model = ReportModel.Of(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease).Game.Report(), "seed 42");
            var view = AutoFree(new SubViewport { Size = new Vector2I(1280, 720) })!;
            var panel = new ReportPanel();
            view.AddChild(panel);
            await RuntimeWorld.Add(view);
            panel.Show(model);
            for (var i = 0; i < 3; i++) // the containers lay out, then the labels wrap at their width
            {
                await RuntimeWorld.Tree.ToSignal(RuntimeWorld.Tree, SceneTree.SignalName.ProcessFrame);
            }
            var labels = RuntimeWorld.All<Label>(panel);
            foreach (var row in model.Rows)
            {
                var title = labels.First(l => l.Text == row.Title);
                AssertThat(title.GetLineCount())
                    .OverrideFailureMessage($"'{row.Title}' takes {title.GetLineCount()} lines at {title.Size.X} px").IsLessEqual(2);
            }
        }
    }
}

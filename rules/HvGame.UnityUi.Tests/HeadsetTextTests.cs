#nullable enable

using System.Text.RegularExpressions;
using HvGame.Game;
using HvGame.Rules.Tests;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    /// <summary>In a headset no panel names a key, the mouse or the screen (T-552). Version 3's <c>WordingTests</c> is the model; the wording itself is compared in HvGame.UnityXr.Tests.</summary>
    public class HeadsetTextTests
    {
        private static readonly Regex Desktop = new(
            @"(?<![\w°/.-]|\d |\d\()[ECXIQTMV](?![\w°/-])|\b1-[49]\b|\bkeys 1-|\b(?:Esc|F11|Shift|[Mm]ouse|[Ww]heel|[Cc]lick\w*|[Kk]eyboard|full screen|top right|on the left(?! hand))\b",
            RegexOptions.CultureInvariant);

        // Shown only at a screen.
        private static readonly string[] DesktopOnly = { StartModel.FullScreenLabel, StartModel.RemoteMouseLabel };

        private static IEnumerable<(string File, string Code)> Sources(params string[] places) =>
            places.Select(p => Path.Combine(RepoData.Root, "unity/Assets/Scripts", p))
                .SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*.cs", SearchOption.AllDirectories) : new[] { p })
                .Select(f => (Path.GetFileName(f), string.Join("\n", File.ReadLines(f).Where(l => !l.TrimStart().StartsWith("//") && !l.Contains("new ControlLine(")))));

        private static IEnumerable<Match> Literals(string code) => Regex.Matches(code, "\"((?:[^\"\\\\\n]|\\\\.)*)\"");

        [Test]
        public void NoTextOfThePanelsNamesAKey()
        {
            var (seen, mapped) = (0, 0);
            foreach (var (file, code) in Sources("Ui/Desktop", "Xr", "Ui/HudModel.cs", "Ui/PanelModels.cs", "Ui/RunScreenModels.cs", "Ui/ScadaView.cs", "Interaction/Aiming.cs"))
            {
                if (file is "Wording.cs" or "KeyedText.cs" or "Pictograms.cs")
                {
                    continue; // the patterns themselves, and pictures
                }
                foreach (var literal in Literals(code))
                {
                    var text = Regex.Replace(literal.Groups[1].Value, @"\{[^{}]*\}", "…");
                    if (!text.Contains(' ') || DesktopOnly.Contains(text))
                    {
                        continue;
                    }
                    seen++;
                    mapped += Wording.Headset(text) != text ? 1 : 0;
                    var left = Desktop.Match(Wording.Headset(text, _ => "#"));
                    Assert.That(left.Success, Is.False, $"{file}: \"{text}\" still says \"{left.Value}\" in a headset");
                }
            }
            Assert.That(seen, Is.GreaterThan(200));
            Assert.That(mapped, Is.GreaterThan(8), "the scan finds the texts with keys");
        }

        /// <summary>A second time would make the grip (the desktop's X) of the inventory's X.</summary>
        [Test]
        public void EveryTextIsWordedOnce()
        {
            var here = 0;
            foreach (var (file, code) in Sources("Ui/Desktop", "Xr").Where(s => s.File is not ("Wording.cs" or "KeyedText.cs")))
            {
                foreach (Match call in Regex.Matches(code, @"Wording\.Of\((?<inside>(?:[^()]|\((?<d>)|\)(?<-d>))*)(?(d)(?!))\)"))
                {
                    Assert.That(call.Groups["inside"].Value, Does.Not.Contain("Wording.Of").And.Not.Contain("KeyedText"), $"{file}: {call.Value}");
                }
                Assert.That(code, Does.Not.Match(@"KeyedText\.Of\([^;]*Wording\.Of"), $"{file}: KeyedText words its text itself");
                var view = !code.Contains("Pure.") && File.Exists(Path.Combine(RepoData.Root, "unity/Assets/Scripts/Ui/Desktop", file)); // a model hands its texts on as they are
                foreach (var literal in Literals(code).Where(l => view && l.Value.Contains(' ') && Wording.Headset(l.Groups[1].Value) != l.Groups[1].Value))
                {
                    here++;
                    Assert.That(code[..literal.Index], Does.EndWith("Wording.Of("), $"{file}: {literal.Value} is shown as it is");
                }
            }
            Assert.That(here, Is.GreaterThanOrEqualTo(3));
        }

        private static string Styles => File.ReadAllText(Path.Combine(RepoData.Root, "unity/Assets/UI/Desktop/Desktop.uss"));

        /// <summary>About one degree or more on every board, from where it is read.</summary>
        [Test]
        public void TheSmallestLettersAreAboutADegreeHigh()
        {
            var sizes = Regex.Matches(Styles, @"font-size:\s*([\d.]+)px").Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.That(sizes, Has.Count.GreaterThan(4));
            foreach (var (name, plan) in new[] { ("dialog", XrBoards.Dialog), ("hand", XrBoards.Hand), ("view", XrBoards.View), ("finder", XrBoards.Finder) })
            {
                Assert.That(plan.Degrees(sizes.Min()), Is.GreaterThan(0.95), name);
            }
            Assert.That(XrBoards.Dialog.Degrees(XrBoards.ScadaText), Is.GreaterThan(1));
        }

        /// <summary>T-545: the scroll bar stands beside the text at all times, so it changes no line break.</summary>
        [Test]
        public void TheScrollBarHasItsOwnRoom()
        {
            double Px(string selector, string property) =>
                double.Parse(Regex.Match(Styles, Regex.Escape(selector) + @" \{[^}]*?(?<![-\w])" + property + @": (\d+)px").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(Px(".dt-board .dt-dialog-scroll .unity-scroll-view__content-viewport", "margin-right"),
                Is.GreaterThan(Px(".dt-board .dt-dialog-scroll .unity-scroller--vertical", "width")));
            Assert.That(Regex.Match(Styles, @"\.dt-board \.dt-dialog-scroll \.unity-scroller--vertical \{[^}]*\}").Value, Does.Contain("position: absolute"));
        }
    }
}

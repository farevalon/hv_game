#nullable enable

using System.Text.Json;
using System.Text.RegularExpressions;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-306: in a headset no text names a key, the mouse or the screen; the desktop's texts stay as they are.</summary>
    public class WordingTests
    {
        // A key's letter alone, or a word of the desktop. "class E" and the like would have to be listed in Allowed.
        private static readonly Regex Desktop = new(
            @"(?<![\w°/.-]|\d |\d\()[ECXIQTMV](?![\w°/-])|\b1-[49]\b|\bkeys 1-|\b(?:Esc|F11|Shift|[Mm]ouse|[Ww]heel|[Cc]lick\w*|[Kk]eyboard|full screen|top right|on the left(?! hand))\b",
            RegexOptions.CultureInvariant);

        /// <summary>Texts of the desktop only: no headset shows them.</summary>
        private static readonly string[] DesktopOnly =
        {
            StartModel.FullScreenLabel, StartModel.RemoteMouseLabel,
        };

        private static string Marked(string text) => Wording.Headset(text, _ => "#");

        private static void NoKeyIn(string text, string where)
        {
            var left = Desktop.Match(Marked(text));
            Assert.That(left.Success, Is.False, $"{where}: \"{text}\" still says \"{left.Value}\": \"{Wording.Headset(text)}\"");
        }

        [TestCase("Press I and equip: Helmet.", "Press X and equip: Helmet.")]
        [TestCase("Press I and take the HV detector, then press X", "Press X and take the HV detector, then press the grip")]
        [TestCase("Select the HV detector (1-9 or the mouse wheel) and press X", "Select the HV detector (A) and press the grip")]
        [TestCase("Nothing in hand: select a tool with 1-9 or the mouse wheel (press I to take tools).", "Nothing in hand: select a tool with A (press X to take tools).")]
        [TestCase("On the ladder (2 m): movement is locked; C or E climbs down. ", "On the ladder (2 m): movement is locked; B or the trigger climbs down. ")]
        [TestCase("On the ladder: press C or E to climb down.", "On the ladder: press B or the trigger to climb down.")]
        [TestCase("E or C: climb down the ladder", "The trigger or B: climb down the ladder")]
        [TestCase("Compare the phases. X saves the reading.", "Compare the phases. The grip saves the reading.")]
        [TestCase("In hand (2): HV detector. X uses it, Q: next tool.", "In hand (2): HV detector. The grip uses it, A: next tool.")]
        [TestCase("Locker open: choose your PPE in the inventory (I).", "Locker open: choose your PPE in the inventory (X).")]
        [TestCase("Task panel on (T).", "Task panel on (Y).")]
        [TestCase("Close (E or Esc)", "Close (B)")]
        [TestCase("Close (I)", "Close (X)")]
        [TestCase("click to equip or remove · I or Esc to close", "point and press the trigger to equip or remove · X or B to close")]
        [TestCase("Press 1-4 or click an answer.", "Point at an answer and press the trigger.")]
        [TestCase("NETA MTS, 40 °C, L1, class E", "NETA MTS, 40 °C, L1, class E")]
        public void AHeadsetNamesTheControllersButtons(string text, string expected)
        {
            Assert.That(Wording.Headset(text), Is.EqualTo(expected));
            Assert.That(Wording.Of(text), Is.EqualTo(text), "the desktop");
        }

        [TestCase("E: decide — Decide how to go on", "Trigger", "decide", "Decide how to go on")]
        [TestCase("E or C: climb down the ladder", "Trigger|B", "climb down the ladder", "")]
        [TestCase("X: use the HV detector", "Grip", "use the HV detector", "")]
        [TestCase("Press I and take the HV detector, then press X", "X|Grip", "Press X and take the HV detector, then press the grip", "")]
        [TestCase("Select the HV detector (1-9 or the mouse wheel) and press X", "A|Grip", "Select the HV detector (A) and press the grip", "")]
        [TestCase("T: hide or show this panel", "Y", "hide or show this panel", "")]
        public void TheCapsShowTheButtons(string text, string keys, string head, string detail)
        {
            var keyed = KeyedText.Of(text, headset: true);
            Assert.That(string.Join("|", keyed.Keys), Is.EqualTo(keys));
            Assert.That((keyed.Head, keyed.Detail), Is.EqualTo((head, detail)));
        }

        [Test]
        public void TheTaskCardNamesTheButtonOfThePrompt()
        {
            var (grips, triggers) = (0, 0);
            try
            {
                foreach (var (kase, tools) in TestRuns.Pool.Cases.Concat(TestRuns.Pool.Emergencies).SelectMany(k => new[] { (k, true), (k, false) }))
                {
                    var game = new Game(TestRuns.Pool, new[] { kase }, new[] { TestRuns.Station(kase) }, 1, new FloorPoint(0, 0));
                    using var flow = new UiFlow(game, 1, null, new UserSettings(new MemorySettingsStore()));
                    foreach (var tool in kase.Steps.OfType<InteractStep>().SelectMany(s => s.Requires).Concat(kase.Steps.OfType<UseStep>().Select(s => s.Tool)).Distinct().Where(_ => tools))
                    {
                        game.ToggleItem(tool);
                    }
                    for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                    {
                        if (((game.Step as InteractStep)?.Target ?? (game.Step as UseStep)?.Target) is not { } target)
                        {
                            continue;
                        }
                        for (var slot = 1; slot <= Math.Max(1, game.ToolSlots.Count); slot++)
                        {
                            game.SelectSlot(slot);
                            var hit = new Hit(0, target, target);
                            // From where the prompt names a button, not a way to go.
                            var prompt = new[] { 0.5, 0.9, 1.3, 1.8, 2.4 }.Select(z => AimModel.Of(game, false, hit, false, 0, z))
                                .FirstOrDefault(m => m.Emphasised && Regex.IsMatch(m.Prompt, "^[EX]: "))?.Prompt ?? "";
                            Wording.InHeadset = false;
                            var desktop = flow.TaskPanelNow(new FloorPoint(0, 0)).Hint;
                            Wording.InHeadset = true;
                            var card = flow.TaskPanelNow(new FloorPoint(0, 0));
                            var where = $"{kase.Id} {game.Step!.Id} with {game.Held ?? "nothing"}: \"{prompt}\", \"{card.Hint}\"";
                            Assert.That(desktop, Is.EqualTo(game.Hint(0, 0)), "the desktop keeps the rules' text");
                            if (prompt.Length == 0 || !card.Hint.StartsWith("Go to the highlighted part and press ", StringComparison.Ordinal))
                            {
                                continue;
                            }
                            var button = Wording.Cap(prompt.Substring(0, 1));
                            Assert.That(card.Action.Keys, Is.EqualTo(new[] { button }), where);
                            Assert.That(Wording.Of(card.Hint), Does.EndWith($"press the {button.ToLowerInvariant()}."), where);
                            _ = button == "Grip" ? grips++ : triggers++;
                        }
                    }
                }
            }
            finally
            {
                Wording.InHeadset = false;
            }
            Assert.That((grips, triggers), Is.GreaterThan((10, 100)));
        }

        [Test]
        public void NoTextOfTheRulesOrThePanelsNamesAKey()
        {
            var folders = new[] { "rules/HvGame.Rules/Runtime", "godot/src/Ui", "godot/src/Xr" };
            var seen = 0;
            var mapped = 0;
            foreach (var file in folders.SelectMany(f => Directory.EnumerateFiles(Path.Combine(RepoData.Root, f), "*.cs", SearchOption.AllDirectories)))
            {
                var name = Path.GetFileName(file);
                if (name is "Wording.cs" or "KeyedText.cs" or "UiSmoke.cs" or "Pictograms.cs")
                {
                    continue; // the patterns themselves, and what the smoke run prints; and SVG paths
                }
                var code = string.Join("\n", File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//") && !l.Contains("new ControlLine(")));
                foreach (Match literal in Regex.Matches(code, "\"((?:[^\"\\\\\n]|\\\\.)*)\""))
                {
                    // Single words are ids, keys and node names; what stands in {braces} is a value or a word of the pool.
                    var text = Regex.Replace(literal.Groups[1].Value, @"\{[^{}]*\}", "…");
                    if (!text.Contains(' ') || DesktopOnly.Contains(text) || text.Contains("shader_type"))
                    {
                        continue;
                    }
                    seen++;
                    mapped += Wording.Headset(text) != text ? 1 : 0;
                    NoKeyIn(text, name);
                }
            }
            Assert.That(seen, Is.GreaterThan(300));
            Assert.That(mapped, Is.GreaterThan(35), "the scan finds the texts with keys");
        }

        private static IEnumerable<string> Strings(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.String => new[] { e.GetString()! },
            JsonValueKind.Array => e.EnumerateArray().SelectMany(Strings),
            JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Strings(p.Value)),
            _ => Array.Empty<string>(),
        };

        [Test]
        public void NoTextOfThePoolOrOfAPlayedRunNamesAKey()
        {
            var files = Directory.GetFiles(Path.Combine(RepoData.Root, "tests/parity/traces"), "*.json").Append(RepoData.CasesJson).ToList();
            Assert.That(files, Has.Count.GreaterThan(20));
            var texts = files.SelectMany(f => Strings(JsonDocument.Parse(File.ReadAllText(f)).RootElement)).Where(t => t.Contains(' ') && !t.Contains("scripts/traces.mjs")).ToHashSet();
            Assert.That(texts, Has.Count.GreaterThan(500));
            foreach (var text in texts)
            {
                NoKeyIn(text, "pool or trace");
                NoKeyIn(KeyedText.Of(text).Head, "without its key");
            }
        }

        [Test]
        public void TheControlsListHasEveryButtonOnce()
        {
            var keys = Wording.HeadsetControls.SelectMany(c => c.Keys).ToList();
            Assert.That(keys, Is.EquivalentTo(new[] { "Trigger", "Grip", "A", "B", "X", "Y", "Menu", "Left stick", "Right stick" }));
            Assert.That(Wording.Controls, Is.SameAs(HowToPlay.Controls), "the desktop");
            foreach (var line in Wording.HeadsetControls)
            {
                Assert.That(Desktop.IsMatch(line.Text), Is.False, line.Text);
            }
        }

        [Test]
        public void TheSeedIsTypedWithButtons()
        {
            var entry = new SeedEntry("421337");
            Assert.That(entry.Add(0), Is.EqualTo("0"), "the first digit starts a new seed");
            Assert.That(entry.Add(4), Is.EqualTo("4"), "no leading zero");
            Assert.That(entry.Add(2), Is.EqualTo("42"));
            Assert.That(entry.Delete(), Is.EqualTo("4"));
            Assert.That(entry.Delete() + entry.Delete(), Is.EqualTo(""));
            for (var i = 0; i < 12; i++)
            {
                entry.Add(9);
            }
            Assert.That(entry.Text, Has.Length.EqualTo(SeedEntry.MostDigits));
            Assert.That(StartModel.ParseSeed(entry.Text), Is.Null, "too large: the start screen says so");
            Assert.That(new SeedEntry("421").Delete(), Is.EqualTo("42"), "the shown seed can be changed");
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// T-90 in the Game scene: the registered <see cref="AimPanel"/> aims along the camera centre. At C01's approach
    /// the prompt is the rules' question prompt and E opens the question; after it, aiming at the barrier spot shows
    /// "E: &lt;step text&gt;", E completes the step (the rules emit the effect, the barrier moves to the spot), the
    /// aimed barrier rail is tinted and the tint goes when nothing is aimed. Batchmode has no pointer lock or
    /// keyboard: the test sets <see cref="FirstPersonPlayer.Active"/>, turns the view with
    /// <see cref="FirstPersonPlayer.Turn"/> and presses E through <see cref="AimPanel.PressInteract"/>, the method the
    /// Interact action calls.
    /// </summary>
    public class AimPanelTests
    {
        [TearDown]
        public void ResetOverrides()
        {
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator StartSlice()
        {
            Boot.QueryOverride = "?seed=7";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null;
            UnityEngine.Object.FindAnyObjectByType<StartScreen>().PressStart();
            waited = 0f;
            while ((GameRunner.Current == null || Aim(GameRunner.Current) == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            Assert.IsNotNull(Aim(GameRunner.Current), "the aim panel is registered and attached");
        }

        private static AimPanel Aim(GameRunner runner) => runner.Panels.Panels.OfType<AimPanel>().FirstOrDefault();

        /// <summary>Feet 1 m (or the approach, if nearer) from C01's barrier spot towards the approach.</summary>
        private static (float X, float Z) NearBarrier(HvGame.Rules.Game game)
        {
            var target = game.Stations[0].Targets["barrier"];
            var approach = game.Stations[0].Approach;
            double dx = approach.X - target.X, dz = approach.Z - target.Z;
            var length = Math.Sqrt(dx * dx + dz * dz);
            var d = Math.Min(1.0, length);
            return ((float)(target.X + dx / length * d), (float)(target.Z + dz / length * d));
        }

        /// <summary>
        /// Puts the feet at (x, z) and turns the camera centre onto <paramref name="point"/>, in first person (the
        /// third-person aim is <see cref="PlayerViewTests"/>'s: there the camera moves with the pitch).
        /// </summary>
        private static void LookAt(FirstPersonPlayer player, float x, float z, Vector3 point)
        {
            player.Teleport(x, z, PlayerMotion.YawTowards(point.x - x, point.z - z));
            GameRunner.Current?.View?.SetView(ViewMode.First);
            var eye = player.Eye.transform.position;
            var horizontal = Mathf.Sqrt((point.x - eye.x) * (point.x - eye.x) + (point.z - eye.z) * (point.z - eye.z));
            var pitch = Mathf.Atan2(eye.y - point.y, horizontal); // positive looks down
            player.Turn(new Vector2(0f, -pitch / PlayerMotion.MouseRadiansPerPixel), true, 0f);
        }

        [UnityTest]
        public IEnumerator LookHintShowsInPlayWithoutTheLock()
        {
            // T-263: batchmode has no pointer lock, so the player is in play unlocked: the hint shows.
            yield return StartSlice();
            var runner = GameRunner.Current;
            var player = runner.Player;
            var aim = Aim(runner);
            player.ClearActive();
            yield return null;
            yield return null;
            Assert.IsTrue(player.Active, "in play without the lock");
            Assert.IsTrue(aim.LookHintShown, "the hint shows while unlocked");
            Assert.AreEqual(AimPanel.LookHintText, aim.LookHintLabel.text);
            Assert.AreEqual(DisplayStyle.Flex, aim.LookHintLabel.style.display.value);
            Assert.IsTrue(aim.LookHintLabel.ClassListContains("aim-look-hint"));

            player.Active = false; // paused (the lock was lost during play)
            yield return null;
            Assert.IsFalse(aim.LookHintShown, "no hint while not in play");
            Assert.AreEqual(DisplayStyle.None, aim.LookHintLabel.style.display.value);
            player.ClearActive();
        }

        [UnityTest]
        public IEnumerator AimingAtC01sBarrierAndPressingEPlacesIt()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var player = runner.Player;
            var game = runner.Game;
            var aim = Aim(runner);
            player.Active = true;
            var target = game.Stations[0].Targets["barrier"];
            var spot = new Vector3((float)target.X, (float)target.Y, (float)target.Z);

            // At the approach, C01's first step is a question: E decides whatever is aimed at.
            var approach = game.Stations[0].Approach;
            LookAt(player, (float)approach.X, (float)approach.Z, spot);
            yield return null;
            yield return null;
            Assert.IsInstanceOf<ChooseStep>(game.Step);
            Assert.AreEqual(game.ActionFor(aim.AimedHit, player.FeetX, player.FeetZ).Prompt, aim.Prompt);
            StringAssert.StartsWith("E: decide", aim.Prompt);
            var questions = new List<GameEvent>();
            runner.Events.On(GameEventNames.Question, questions.Add);
            aim.PressInteract();
            Assert.AreEqual(1, questions.Count, "E opened the question");
            Assert.IsTrue(game.Paused);
            game.Answer(((ChooseStep)game.Step).Answer); // the question panel is T-95
            game.CloseQuestion();

            // The barrier step: aim at its spot from within max_m.
            var step = (InteractStep)game.Step;
            Assert.AreEqual("barrier", step.Target);
            var (x, z) = NearBarrier(game);
            LookAt(player, x, z, spot);
            yield return null;
            yield return null;
            Assert.AreEqual(AimKind.Target, aim.Aimed?.Kind, $"aimed: {aim.Aimed}");
            Assert.AreEqual("barrier", aim.AimedHit.Target);
            Assert.AreEqual(0, aim.AimedHit.Station);
            Assert.AreEqual($"E: {step.Text}", aim.Prompt, "the prompt is the rules' text");
            Assert.AreEqual(aim.Prompt, aim.PromptLabel.text);
            Assert.AreEqual(DisplayStyle.Flex, aim.PromptLabel.style.display.value, "the prompt line is shown");
            Assert.IsTrue(aim.PromptLabel.ClassListContains("aim-prompt"));
            Assert.IsTrue(aim.PromptLabel.ClassListContains("aim-prompt--action"), "the current step: primary fill");
            Assert.IsTrue(aim.Crosshair.ClassListContains("aim-crosshair--active"), "the crosshair is active");

            // The barrier spot is a point target: an invisible pick volume, so no tint but the outline box on it.
            Assert.IsNull(aim.Tinted, "a pick volume has no mesh to tint");
            var pick = aim.AimedObject.GetComponent<Collider>();
            Assert.IsNotNull(aim.Highlight, "the outline box exists");
            Assert.IsTrue(aim.Highlight.activeSelf, "the outline box is shown on the barrier spot");
            Assert.AreEqual(12, aim.Highlight.transform.childCount, "twelve edges");
            Assert.That(Vector3.Distance(pick.bounds.center, aim.Highlight.transform.position), Is.LessThan(1e-4f),
                "the box is centred on the pick volume");
            var size = pick.bounds.size;
            var longest = Enumerable.Range(0, 12)
                .Select(i => aim.Highlight.transform.GetChild(i).localScale)
                .Max(v => Mathf.Max(v.x, v.y, v.z));
            Assert.AreEqual(Mathf.Max(size.x, size.y, size.z) + AimPanel.HighlightEdgeM, longest, 1e-4f,
                "the edges span the collider's bounds");
            var highlight = aim.Highlight;

            var effects = new List<GameEvent>();
            runner.Events.On(GameEventNames.Effect, effects.Add);
            var stepIndex = game.StepIndex;
            var action = aim.PressInteract();
            Assert.AreEqual("step", action?.Kind);
            Assert.AreEqual(stepIndex + 1, game.StepIndex, "the rules recorded the barrier step");
            Assert.IsTrue(effects.Any(e => Convert.ToInt32(e.Args[0]) == 0 && e.Arg<string>(1) == "barrier"),
                "the rules emitted the barrier's effect");
            var barrier = runner.Stations[0].Groups["Barrier"].transform;
            Assert.AreEqual(2.0f, barrier.localPosition.z, 1e-4f, "the barrier stands at the spot");

            // The placed barrier rail is equipment: aimed, it is tinted; aiming at the sky clears the tint.
            var rail = runner.Stations[0].Objects.First(o => o.Part.Name == "Barrier rail").Object;
            var railRenderer = rail.GetComponent<Renderer>();
            var eye = player.Eye.transform.position;
            aim.RayOverride = new Ray(eye, rail.transform.TransformPoint(new Vector3(0.4f, 0f, 0f)) - eye);
            aim.Refresh();
            Assert.AreEqual(AimKind.Equipment, aim.Aimed?.Kind, $"aimed: {aim.Aimed}");
            Assert.AreSame(rail, aim.AimedObject);
            Assert.AreSame(railRenderer, aim.Tinted);
            Assert.IsTrue(railRenderer.HasPropertyBlock(), "the rail is tinted");
            Assert.IsFalse(highlight.activeSelf, "a mesh is tinted, not outlined");
            Assert.AreEqual(game.ActionFor(aim.AimedHit, player.FeetX, player.FeetZ).Prompt, aim.Prompt);

            aim.RayOverride = new Ray(eye, Vector3.up);
            aim.Refresh();
            Assert.IsNull(aim.Aimed);
            Assert.IsNull(aim.Tinted, "nothing is tinted when nothing is aimed");
            Assert.IsFalse(railRenderer.HasPropertyBlock(), "the rail's tint is cleared");
            Assert.AreSame(highlight, aim.Highlight, "one outline box, reused");
            Assert.IsFalse(highlight.activeSelf, "no outline when nothing is aimed");
            // C01's next step (c01-refit) is a question: at the station E decides whatever is aimed at, the sky too,
            // so the rules still give the decide prompt and the line stays shown.
            Assert.IsInstanceOf<ChooseStep>(game.Step);
            Assert.AreEqual(game.ActionFor(null, player.FeetX, player.FeetZ).Prompt, aim.Prompt);
            StringAssert.StartsWith("E: decide", aim.Prompt);
            Assert.AreEqual(aim.Prompt, aim.PromptLabel.text);
            Assert.AreEqual(DisplayStyle.Flex, aim.PromptLabel.style.display.value, "the decide prompt is shown");
            Assert.IsTrue(aim.Crosshair.ClassListContains("aim-crosshair--active"), "the crosshair is active");

            // Away from the station (the kiosk's approach) with nothing aimed, the rules give no prompt: the line is
            // hidden and the crosshair is white again.
            var away = game.Stations[game.EmergencyIndex].Approach;
            Assert.IsFalse(game.AtStation(away.X, away.Z), "the kiosk's approach is outside C01's station radius");
            player.Teleport((float)away.X, (float)away.Z, player.Yaw);
            aim.RayOverride = new Ray(player.Eye.transform.position, Vector3.up);
            aim.Refresh();
            Assert.IsNull(aim.Aimed);
            Assert.AreEqual("", aim.Prompt, "no prompt");
            Assert.AreEqual("", aim.PromptLabel.text);
            Assert.AreEqual(DisplayStyle.None, aim.PromptLabel.style.display.value, "the prompt line is hidden");
            Assert.IsFalse(aim.PromptLabel.ClassListContains("aim-prompt--action"));
            Assert.IsFalse(aim.Crosshair.ClassListContains("aim-crosshair--active"), "the crosshair is white again");
            aim.RayOverride = null;
        }

        /// <summary>The game.js trace whose emergency is E04 at full marks (scripts/traces.mjs).</summary>
        private const string E04Trace = "full-marks-seed-2.json";

        /// <summary>
        /// E04 in the slice, played through the aim panel like the trace of game.js plays it: the decision, the phone,
        /// breaker_control, taking the CO2 extinguisher and the extinguish step (an interact step that requires it).
        /// The rules' events (names and arguments), the prompts and E's actions must match the trace's E04 ops.
        /// C01 is skipped with <c>Game.NextCase</c> (the summary panel's call, T-96); the trace's E04 sits at another
        /// route index, so effect indices are compared as "the emergency" and positions are moved by the difference
        /// of the kiosk approaches. The carried items and the tool in hand are set to the trace's before E04. The
        /// inventory panel is T-95: the test toggles the item through the rules.
        /// </summary>
        [UnityTest]
        public IEnumerator E04WalkMatchesTheGameJsTrace()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "tests", "parity", "traces", E04Trace));
            var trace = JObject.Parse(File.ReadAllText(path));
            Assert.AreEqual("E04", (string)trace["emergency"], $"{E04Trace} plays E04");
            var traceEmergency = (int)trace["emergencyIndex"];
            var ops = ((JArray)trace["ops"]).Cast<JObject>().ToList();
            var first = ops.FindIndex(o => (string)o["op"] == "next"
                && ((JArray)o["events"]).Any(e => (string)e[0] == "emergency"));
            Assert.GreaterOrEqual(first, 0, "the trace starts E04 with a next op");
            var last = ops.FindIndex(first + 1, o => (string)o["op"] == "next");
            Assert.Greater(last, first, "the trace leaves E04 with a next op");

            yield return StartSlice();
            var runner = GameRunner.Current;
            var player = runner.Player;
            var game = runner.Game;
            var aim = Aim(runner);
            player.Active = true;
            Assert.AreEqual(1, game.EmergencyIndex, "the slice plays E04 after C01");
            var kiosk = game.Stations[game.EmergencyIndex];
            var traceApproach = trace["stations"][traceEmergency]["approach"];
            var dx = kiosk.Approach.X - (double)traceApproach["x"];
            var dz = kiosk.Approach.Z - (double)traceApproach["z"];

            // C01 is skipped, so nothing it would have carried is: set the carried items and the tool in hand to the
            // trace's state before E04 (the state after the op before the "next" that starts it) through the rules'
            // inventory, so taking the CO2 extinguisher emits what game.js emitted (no "held": the hand is not empty).
            // This runs before the recording starts; ToggleItem announces only unsafe items, and the trace has none.
            var before = ops[first - 1]["state"];
            var carried = ((JArray)before["equipped"]).Select(t => (string)t).ToList();
            foreach (var id in game.Equipped.Where(id => !carried.Contains(id)).ToList())
            {
                game.ToggleItem(id);
            }
            foreach (var id in carried.Where(id => !game.Equipped.Contains(id)))
            {
                game.ToggleItem(id);
            }
            game.Hold((string)before["held"]);
            CollectionAssert.AreEquivalent(carried, game.Equipped, "carried as in the trace before E04");
            Assert.AreEqual((string)before["held"], game.Held, "in hand as in the trace before E04");

            var expected = new List<string>();
            var actual = new List<string>();
            void Record(GameEvent e) => actual.Add(Format(e.Name, e.Args.Select(ArgOf).ToList(), game.EmergencyIndex));
            game.Emitted += Record;
            try
            {
                JObject lastFrame = null;
                foreach (var op in ops.Skip(first).Take(last - first))
                {
                    var kind = (string)op["op"];
                    switch (kind)
                    {
                        case "next":
                            game.NextCase();
                            break;
                        case "frame":
                            Place(player, kiosk, op, dx, dz);
                            yield return null;
                            yield return null;
                            lastFrame = op;
                            break;
                        case "e":
                        {
                            var hit = op["hit"] as JObject;
                            var x = (float)((double)op["x"] + dx);
                            var z = (float)((double)op["z"] + dz);
                            if (hit != null)
                            {
                                var target = kiosk.Targets[(string)hit["target"]];
                                LookAt(player, x, z, new Vector3((float)target.X, (float)target.Y, (float)target.Z));
                            }
                            else
                            {
                                player.Teleport(x, z, player.Yaw);
                            }
                            yield return null;
                            yield return null;
                            if (hit != null)
                            {
                                Assert.AreEqual((string)hit["target"], aim.AimedHit?.Target, $"aimed: {aim.Aimed}");
                                Assert.AreEqual(game.EmergencyIndex, aim.AimedHit.Station);
                                var promptE = lastFrame?["result"]?["e"];
                                if (promptE != null)
                                {
                                    Assert.AreEqual((string)promptE["prompt"], aim.Prompt, "the prompt is game.js's");
                                }
                            }
                            var action = aim.PressInteract();
                            Assert.AreEqual((string)op["result"]["kind"], action?.Kind, $"E at {hit?["target"]}");
                            Assert.AreEqual((string)op["result"]["prompt"], action?.Prompt);
                            break;
                        }
                        case "answer":
                            Assert.AreEqual((bool)op["result"]["correct"], game.Answer((int)op["index"]).Correct);
                            break;
                        case "close":
                            game.CloseQuestion();
                            break;
                        case "toggle":
                            Assert.AreEqual((bool)op["result"], game.ToggleItem((string)op["id"]));
                            break;
                        default:
                            Assert.Fail($"op {kind} is not scripted here: extend the walk");
                            break;
                    }
                    foreach (JArray e in (JArray)op["events"])
                    {
                        expected.Add(Format((string)e[0], e.Skip(1).Select(ArgOf).ToList(), traceEmergency));
                    }
                    CollectionAssert.AreEqual(expected, actual, $"events after op {kind} (expected | actual)");
                }
            }
            finally
            {
                game.Emitted -= Record;
            }
            Assert.IsTrue(game.Results[game.EmergencyIndex].Completed, "E04 is completed");
            Assert.AreEqual(100, game.Results[game.EmergencyIndex].Points);
        }

        /// <summary>A frame op's feet, moved by the approach difference; its aim, if any, turns the view there.</summary>
        private static void Place(FirstPersonPlayer player, StationData kiosk, JObject op, double dx, double dz)
        {
            var x = (float)((double)op["x"] + dx);
            var z = (float)((double)op["z"] + dz);
            if (op["aim"] is JObject aimed && aimed["target"] != null
                && kiosk.Targets.TryGetValue((string)aimed["target"], out var t))
            {
                LookAt(player, x, z, new Vector3((float)t.X, (float)t.Y, (float)t.Z));
            }
            else
            {
                player.Teleport(x, z, player.Yaw);
            }
        }

        // One event as text: its name and arguments, with the emergency's route index written as "emergency" (effect)
        // and objects reduced to what the trace records (case id, step id, a result's id, points and completion).
        private static string Format(string name, IReadOnlyList<string> args, int emergencyIndex)
        {
            var parts = args.ToList();
            var index = emergencyIndex.ToString(CultureInfo.InvariantCulture);
            if (name == "effect" && parts.Count > 0 && parts[0] == index)
            {
                parts[0] = "emergency";
            }
            return $"{name}({string.Join(", ", parts)})";
        }

        private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string ArgOf(object arg) => arg switch
        {
            null => "null",
            string s => s,
            bool b => b ? "true" : "false",
            int i => Number(i),
            double d => Number(d),
            Case c => c.Id,
            Step step => step.Id,
            CaseResult r => $"{r.Id}:{Number(r.Points)}:{(r.Completed ? "true" : "false")}",
            _ => arg.ToString(),
        };

        private static string ArgOf(JToken arg) => arg.Type switch
        {
            JTokenType.Null => "null",
            JTokenType.String => (string)arg,
            JTokenType.Boolean => (bool)arg ? "true" : "false",
            JTokenType.Integer or JTokenType.Float => Number(arg.Value<double>()),
            JTokenType.Object when arg["case"] != null => (string)arg["case"],
            JTokenType.Object when arg["step"] != null => (string)arg["step"],
            JTokenType.Object when arg["points"] != null =>
                $"{(string)arg["id"]}:{Number((double)arg["points"])}:{((bool)arg["completed"] ? "true" : "false")}",
            _ => arg.ToString(Formatting.None),
        };
    }
}

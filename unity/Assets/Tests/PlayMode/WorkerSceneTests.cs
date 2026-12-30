#nullable enable

using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using HvGame.SceneData;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HvGame.Tests
{
    /// <summary>T-422: in the desktop game the worker wears the equipment and holds the tool, in both views; the browser's worker stays as it was.</summary>
    public class WorkerSceneTests
    {
        private ViewMode _view;

        [SetUp]
        public void Remember() => _view = DesktopSettings.Current.View; // the run stores the view the tests choose

        [TearDown]
        public void Reset()
        {
            DesktopSettings.Current.View = _view;
            DesktopApp.IsDesktopOverride = null;
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator StartRun(bool desktop, ViewMode mode, string more = "")
        {
            DesktopApp.IsDesktopOverride = desktop;
            Boot.QueryOverride = "?seed=42" + more;
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            for (var waited = 0f; (Boot.Current == null || !Boot.Current.Done) && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            yield return null;
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            for (var waited = 0f; (GameRunner.Current == null || GameRunner.Current.View == null) && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            Assert.IsTrue(GameRunner.Current != null && GameRunner.Current.View != null, "the Game scene did not start");
            yield return null;
            GameRunner.Current!.View!.SetView(mode);
        }

        private static IEnumerator Seconds(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                yield return null;
            }
        }

        private static Transform Bone(PlayerView view, string name) =>
            view.Model!.GetComponentsInChildren<Transform>().Single(t => CasualtyRig.Plain(t.name) == name);

        [UnityTest]
        public IEnumerator EquipmentAndToolAreSeenOnTheWorker()
        {
            yield return StartRun(true, ViewMode.Third);
            var runner = GameRunner.Current!;
            var (game, view) = (runner.Game!, runner.View!);
            var worker = view.GetComponent<WorkerView>();
            Assert.IsTrue(worker.Dressed);
            Assert.IsFalse(worker.Tool!.gameObject.activeSelf);
            Assert.IsFalse(worker.Visor!.gameObject.activeSelf);
            Assert.IsTrue(worker.Mask == null, "no ash falls");
            Assert.IsEmpty(worker.GetComponentsInChildren<Collider>().Where(c => !(c is CharacterController)), "only a picture");

            game.Equipped.Add("gloves_class0");
            game.Equipped.Add("face_shield");
            game.Equipped.Add("lv_tester");
            game.Held = "lv_tester";
            yield return Seconds(0.4f);
            var body = view.Model!.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.StartsWith("Worker_Body"));
            var glove = body.sharedMaterials.Single(m => m.name == $"Worker {WorkerHands.GloveMaterial}");
            Assert.AreEqual((Color32)WorkerMaterials.OnLit(WorkerMaterials.Srgb(0xc62828)), (Color32)glove.color); // a material rounds its colour
            Assert.IsTrue(worker.Visor.gameObject.activeInHierarchy);
            Assert.IsTrue(worker.Tool.gameObject.activeInHierarchy);

            // The tool is upright in the closed hand, in front of the worker on the right; the face shield is before the face.
            var player = runner.Player!.transform;
            var (wrist, tool) = (Bone(view, "WristR"), worker.Tool.transform);
            Assert.Less(Vector3.Distance(wrist.position, tool.position), 0.2f, "in the hand");
            var at = player.InverseTransformPoint(tool.position) - view.Stand; // in the frame of the body
            Assert.Greater(at.x, 0.05f, $"at the right side: {at}");
            Assert.Greater(at.z, 0f, $"before the body: {at}");
            Assert.That(at.y, Is.InRange(0.7f, 1.5f), $"{at}");
            Assert.AreEqual(1f, tool.lossyScale.x, 0.01f, "in metres");
            var shield = player.InverseTransformPoint(worker.Visor.bounds.center) - view.Stand;
            Assert.That(shield.y, Is.InRange(1.4f, 1.75f), $"{shield}");
            Assert.Greater(shield.z, 0.05f, $"{shield}");

            // The bones do not turn on and on: the same pose after a second.
            var before = Bone(view, "Abdomen").localRotation;
            yield return Seconds(1f);
            Assert.Less(Quaternion.Angle(before, Bone(view, "Abdomen").localRotation), 5f);
            Assert.Greater(Bone(view, "Head").position.y - player.position.y, 1.2f, "they stand");

            // The extinguisher hangs from the hand and sprays from its horn, before the knees.
            Assert.IsNull(worker.Nozzle);
            game.Equipped.Add("co2_extinguisher"); // only what is taken along is shown in the hand
            game.Held = "co2_extinguisher";
            yield return Seconds(0.4f);
            var nozzle = player.InverseTransformPoint(worker.Nozzle!.Value) - view.Stand;
            Assert.That(nozzle.y, Is.InRange(0.3f, 0.8f), $"{nozzle}");
            Assert.Greater(nozzle.z, 0.1f, $"{nozzle}");

            game.Held = null;
            yield return Seconds(0.4f);
            Assert.IsFalse(worker.Tool.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator TheToolIsInTheFirstPersonViewToo()
        {
            yield return StartRun(true, ViewMode.First);
            var runner = GameRunner.Current!;
            var (game, view) = (runner.Game!, runner.View!);
            var hand = view.GetComponent<WorkerView>().Hand;
            Assert.IsNull(hand.Tool, "an empty hand is not shown");
            game.Equipped.Add("lv_tester");
            game.Held = "lv_tester";
            yield return Seconds(0.4f);
            Assert.AreSame(WorkerMeshes.Tool("lv_tester").Mesh, hand.Tool);
            Assert.IsFalse(hand.Cuff, "bare hands");
            var seen = runner.Player!.Eye!.WorldToViewportPoint(hand.transform.position);
            Assert.That(seen.x, Is.InRange(0.5f, 1f), $"{seen}");
            Assert.That(seen.y, Is.InRange(0f, 0.5f), $"{seen}");
            Assert.Greater(seen.z, runner.Player.Eye.nearClipPlane);
            game.Equipped.Add("gloves_class0");
            yield return null;
            yield return null;
            Assert.IsTrue(hand.Cuff, "the edge of the glove");
            view.SetView(ViewMode.Third);
            yield return null;
            yield return null;
            Assert.IsNull(hand.Tool);
        }

        [UnityTest]
        public IEnumerator TheHandsLieOverTheFaceWhileTheClothesBurn()
        {
            yield return StartRun(true, ViewMode.Third);
            var runner = GameRunner.Current!;
            var (player, view) = (runner.Player!, runner.View!);
            float Off(string side) => Vector3.Distance(Bone(view, "Middle2" + side).position, Bone(view, "Head").position);
            view.Fell(new Vec3(player.FeetX, 1, player.FeetZ + 1), true);
            view.FallClock = () => 1.6;
            yield return null;
            yield return null;
            Assert.Less(Off("L"), 0.35f);
            Assert.Less(Off("R"), 0.35f);
            view.FallClock = () => -1;
            view.Revive();
            yield return Seconds(0.3f);
            Assert.Greater(Off("L"), 0.4f);
        }

        /// <summary>T-471: in the heat he drinks from a bottle, and a cheerful one holds the thumb up; the wrist is where the plan says.</summary>
        [UnityTest]
        public IEnumerator TheMoodMovesTheArmsAndShowsTheBottle()
        {
            yield return StartRun(true, ViewMode.Third, "&weather=extreme_heat");
            var runner = GameRunner.Current!;
            var (player, view, worker) = (runner.Player!.transform, runner.View!, runner.Worker!);
            Vector3 Wrist()
            {
                var at = player.InverseTransformPoint(Bone(view, "WristR").position) - view.Stand; // in the frame of the body
                return new Vector3(at.x, at.y, -at.z); // the plan looks along -z
            }
            float Off(System.Numerics.Vector3 to) => Vector3.Distance(Wrist(), new Vector3(to.X, to.Y, to.Z));
            worker.Still = true;
            runner.SetMood(WorkerMood.Quiet);
            var body = runner.Mood!.Body;
            body.Show(MoodGesture.Drink);
            while (body.Progress < 0.5)
            {
                body.Tick(0.02, Hush.None, false, null, true);
            }
            yield return null;
            yield return null;
            Assert.IsTrue(worker.Drinks);
            Assert.Less(Off(MoodBody.Hands(MoodGesture.Drink, body.Progress).Right!.Value.Wrist), 0.06f, $"{Wrist()}");

            runner.SetMood(WorkerMood.Cheerful);
            worker.Moves.Play(runner.Mood!.Body.AfterStation);
            for (var i = 0; i < 25; i++)
            {
                worker.Moves.Tick(0.02);
            }
            yield return null;
            yield return null;
            Assert.IsFalse(worker.Drinks);
            Assert.Less(Off(WorkerThumb.Wrist), 0.06f, $"{Wrist()}");
            worker.Still = false;
        }

        [UnityTest]
        public IEnumerator TheBrowsersWorkerStaysPlain()
        {
            yield return StartRun(false, ViewMode.Third);
            Assert.IsNull(GameRunner.Current!.View!.GetComponent<WorkerView>());
        }
    }
}

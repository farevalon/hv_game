using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HvGame.Tests
{
    /// <summary>
    /// T-265 (CI): the Game scene starts in third person with v1's worker model (imported from the glb by glTFast,
    /// with its Idle and Walk clips) visible behind and above the shoulder; V (<see cref="PlayerView.Toggle"/>, the
    /// method the ToggleView action calls) switches to first person (camera at the eye, model hidden) and back. A wall
    /// behind the player pulls the camera in front of it. In third person the aim still finds C01's barrier spot one
    /// metre ahead through v1's second ray from the pivot.
    /// </summary>
    public class PlayerViewTests
    {
        private FirstPersonPlayer _player;
        private GameObject _wall;

        [TearDown]
        public void Clean()
        {
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
            if (_player != null)
            {
                Object.Destroy(_player.gameObject);
            }
            if (_wall != null)
            {
                Object.Destroy(_wall);
            }
        }

        private static AimPanel Aim(GameRunner runner) => runner.Panels.Panels.OfType<AimPanel>().FirstOrDefault();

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
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            waited = 0f;
            while ((GameRunner.Current == null || Aim(GameRunner.Current) == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
        }

        [UnityTest]
        public IEnumerator ElectrocutionShakesThenTheWorkerFallsAndStandsAfterTheRespawn()
        {
            yield return StartSlice();
            var view = GameRunner.Current.View;
            yield return null;
            Assert.IsNull(view.ElectrocutionPose, "alive: the idle/walk/run blend");
            var head = view.Model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
            Assert.IsNotNull(head, "the glb's Head bone");

            // T-275 (player.js animateModelElectrocution): the shock clip for 0.6 s, then the death clip, held.
            view.Electrocute();
            yield return Wait(0.3f);
            Assert.AreEqual(WorkerBlend.ShockClip, view.ElectrocutionPose, "first the shock");
            yield return Wait(2.5f);
            Assert.AreEqual(WorkerBlend.DeathClip, view.ElectrocutionPose, "then the death clip");
            var lying = head.position.y - view.Model.transform.position.y;
            Assert.Less(lying, 0.9f, $"the worker lies on the ground (head {lying:F2} m)");

            view.Revive();
            yield return Wait(1f);
            Assert.IsNull(view.ElectrocutionPose);
            var standing = head.position.y - view.Model.transform.position.y;
            Assert.Greater(standing, 1.2f, $"standing again after the respawn (head {standing:F2} m)");
        }

        [UnityTest]
        public IEnumerator ElectrocutedEventStartsTheFall()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var view = runner.View;
            yield return null;
            // Step into C01's live working zone (as ElectrocutionTests.LiveZonePoint): the rules electrocute, and the
            // worker's pose follows the electrocuted event.
            var game = runner.Game;
            var station = game.Stations[0];
            var part = station.Live[0];
            var box = part.Box;
            double cx = (box.Min.X + box.Max.X) / 2, cz = (box.Min.Z + box.Max.Z) / 2;
            double vx = station.Approach.X - cx, vz = station.Approach.Z - cz;
            var length = System.Math.Sqrt(vx * vx + vz * vz);
            vx /= length;
            vz /= length;
            var half = System.Math.Abs(vx) * (box.Max.X - box.Min.X) / 2 + System.Math.Abs(vz) * (box.Max.Z - box.Min.Z) / 2;
            var reach = half + FirstPersonPlayer.BodyRadius + game.Pool.Voltages[part.Voltage].DlM / 2;
            runner.Player.Active = true;
            runner.Player.Teleport((float)(cx + vx * reach), (float)(cz + vz * reach), runner.Player.Yaw);
            var waited = 0f;
            while (view.ElectrocutionPose == null && waited < 3f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.IsNotNull(view.ElectrocutionPose, "the electrocuted event starts the shock and fall");
        }

        private static IEnumerator Wait(float seconds)
        {
            var end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ThirdPersonByDefaultWithTheWorkerAndVSwitches()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var view = runner.View;
            var player = runner.Player;
            Assert.IsNotNull(view, "GameRunner attaches the player view");
            yield return null;
            Assert.AreEqual(ViewMode.Third, view.View, "third person by default, as on /play/");
            Assert.IsTrue(view.ModelVisible, "the worker is shown in third person");
            Assert.IsTrue(view.ModelFromGlb, "v1's worker from Resources/Models/Worker.glb (glTFast import)");
            Assert.IsNotNull(view.ClipNames[0], "the glb's Idle clip");
            Assert.IsNotNull(view.ClipNames[1], "the glb's Walk clip");
            var renderers = view.Model.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(renderers, "the worker has meshes");
            var height = renderers.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }).size.y;
            Assert.AreEqual(PlayerView.WorkerHeight, height, 0.25, "scaled to about 1.8 m");
            var eye = player.Eye.transform.localPosition;
            Assert.Less(eye.z, -0.3f, "the camera is behind the worker");
            Assert.Greater(eye.y, ThirdPersonCamera.PivotHeight, "and above the pivot at level pitch");

            // T-273: the worker stands. Only Idle/Walk/Run play (the glb's default clip, Death, made it fall over in the
            // player), and after 1.5 s of standing still the head is still well above the ground.
            var started = Time.time;
            while (Time.time - started < 1.5f)
            {
                yield return null;
            }
            foreach (var playing in view.PlayingClips)
            {
                Assert.Contains(playing, view.ClipNames.ToList(), $"only Idle/Walk/Run play, not {playing}");
            }
            var head = view.Model.GetComponentsInChildren<Transform>()
                .FirstOrDefault(t => t.name == "Head"); // the bone, not the skinned mesh node Worker_Head
            if (head != null)
            {
                var standing = head.position.y - view.Model.transform.position.y;
                Assert.Greater(standing, 1.2f, $"the worker stands ({head.name})");
            }

            // T-272: the worker faces the player's heading. v1 turns the glb half a turn (player.js:241, the model faces
            // +z); here glTFast's axis conversion has to keep its front along the player's forward. The toes (Foot ->
            // Foot_end bones) of both feet, averaged on the ground plane, must point forward, not back.
            var bones = view.Model.GetComponentsInChildren<Transform>()
                .GroupBy(t => t.name, System.StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), System.StringComparer.Ordinal);
            var toes = Vector3.zero;
            foreach (var side in new[] { "L", "R" })
            {
                if (bones.TryGetValue($"Foot.{side}", out var foot) && bones.TryGetValue($"Foot.{side}_end", out var tip))
                {
                    toes += Vector3.ProjectOnPlane(tip.position - foot.position, Vector3.up).normalized;
                }
            }
            Assert.AreNotEqual(Vector3.zero, toes, "the glb's Foot.L/R and Foot.L/R_end bones are found");
            var forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            var facing = Vector3.Dot(toes.normalized, forward);
            Assert.Greater(facing, 0.5f, $"the worker faces the heading (toes {toes.normalized}, dot {facing:F2})");

            Assert.AreEqual(ViewMode.First, view.Toggle(), "V: first person");
            Assert.IsFalse(view.ModelVisible, "the model is hidden in first person");
            Assert.AreEqual(new Vector3(0f, PlayerMotion.EyeHeight, 0f), player.Eye.transform.localPosition);
            yield return null;
            Assert.AreEqual(PlayerMotion.EyeHeight, player.Eye.transform.localPosition.y, 1e-4f, "stays at the eye");

            Assert.AreEqual(ViewMode.Third, view.Toggle(), "V again: third person");
            Assert.IsTrue(view.ModelVisible);
            view.AllowThirdPerson = false;
            Assert.AreEqual(ViewMode.First, view.Toggle(), "VR forces first person");
            Assert.AreEqual(ViewMode.First, view.Toggle(), "and V cannot switch back");
        }

        [UnityTest]
        public IEnumerator AWallBehindPullsTheCameraIn()
        {
            _player = FirstPersonPlayer.Create(0, 0, 0, 20);
            var view = PlayerView.Attach(_player);
            yield return null;
            view.Place();
            Assert.AreEqual(ThirdPersonCamera.MaxDistance, view.CameraDistance, 1e-3f, "nothing behind: full distance");

            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.transform.position = new Vector3(0f, 1.5f, -1.5f);
            _wall.transform.localScale = new Vector3(6f, 3f, 0.2f);
            Physics.SyncTransforms();
            view.Place();
            Assert.Less(view.CameraDistance, 1.5f, "pulled in front of the wall");
            Assert.Greater(_player.Eye.transform.position.z, -1.4f, "the camera stays on the player's side");
        }

        [UnityTest]
        public IEnumerator ThirdPersonAimFindsTheBarrierSpotThroughThePivotRay()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var player = runner.Player;
            var view = runner.View;
            var aim = Aim(runner);
            player.Active = true;
            Assert.AreEqual("decide", game.InteractWith(null, game.Stations[0].Approach.X, game.Stations[0].Approach.Z).Kind);
            game.Answer(((ChooseStep)game.Step).Answer);
            game.CloseQuestion();
            yield return null; // GatePlayer: no panel open, input enabled
            Assert.AreEqual("barrier", ((InteractStep)game.Step).Target);
            Assert.IsFalse(runner.Panels.AnyOpen, "no panel is open");

            var target = game.Stations[0].Targets["barrier"];
            var approach = game.Stations[0].Approach;
            double dx = approach.X - target.X, dz = approach.Z - target.Z;
            var length = System.Math.Sqrt(dx * dx + dz * dz);
            var d = System.Math.Min(1.0, length);
            var x = (float)(target.X + dx / length * d);
            var z = (float)(target.Z + dz / length * d);
            var spot = new Vector3((float)target.X, (float)target.Y, (float)target.Z);
            player.Teleport(x, z, PlayerMotion.YawTowards(spot.x - x, spot.z - z));
            view.SetView(ViewMode.Third);
            var pivot = view.Pivot;
            var horizontal = new Vector2(spot.x - pivot.x, spot.z - pivot.z).magnitude;
            var pitch = Mathf.Atan2(pivot.y - spot.y, horizontal); // the pivot's line to the spot
            player.Turn(new Vector2(0f, -pitch / PlayerMotion.MouseRadiansPerPixel), true, 0f);
            view.Place();
            aim.Refresh();
            Assert.AreEqual(AimKind.Target, aim.Aimed?.Kind, $"aimed: {aim.Aimed}");
            Assert.AreEqual("barrier", aim.AimedHit.Target);
        }
    }
}

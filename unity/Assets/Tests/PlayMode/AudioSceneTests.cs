using System;
using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HvGame.Tests
{
    /// <summary>
    /// T-266 in the Game scene: GameRunner adds the <see cref="AudioDirector"/> with its generated clips (no audio
    /// files), an AudioListener and audio.js's ambient sources; the ambient loops start on a user gesture; stepping
    /// into C01's live working zone plays the electrocution crack (the rules' <c>sound zap</c>) and, 1.15 s into the
    /// death sequence, the thud; M mutes every source and stores "off" under <see cref="SoundBank.StorageKey"/>, and M
    /// again turns sound back on. Batchmode may have no audio device, so the test checks what was played, not the
    /// mixer's output.
    /// </summary>
    public class AudioSceneTests
    {
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _background;
        private string _storedSound;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif

        [SetUp]
        public void AddKeyboard()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _storedSound = PlayerPrefs.HasKey(SoundBank.StorageKey) ? PlayerPrefs.GetString(SoundBank.StorageKey) : null;
            PlayerPrefs.DeleteKey(SoundBank.StorageKey);
        }

        [TearDown]
        public void ResetOverrides()
        {
            if (_keyboard != null)
            {
                InputSystem.RemoveDevice(_keyboard);
                _keyboard = null;
            }
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            if (_storedSound != null)
            {
                PlayerPrefs.SetString(SoundBank.StorageKey, _storedSound);
            }
            else
            {
                PlayerPrefs.DeleteKey(SoundBank.StorageKey);
            }
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
        }

        [UnityTearDown]
        public IEnumerator UnloadTheGameScene()
        {
            var empty = SceneManager.CreateScene($"AudioSceneTestsEmpty{Time.frameCount}");
            SceneManager.SetActiveScene(empty);
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }
            }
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
            while ((GameRunner.Current == null || GameRunner.Current.Game == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            yield return null;
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        /// <summary>Feet in front of C01's first live part, the body surface half the level's DL from it.</summary>
        private static (float X, float Z) LiveZonePoint(HvGame.Rules.Game game)
        {
            var station = game.Stations[0];
            var part = station.Live[0];
            var level = game.Pool.Voltages[part.Voltage];
            var box = part.Box;
            double cx = (box.Min.X + box.Max.X) / 2, cz = (box.Min.Z + box.Max.Z) / 2;
            double vx = station.Approach.X - cx, vz = station.Approach.Z - cz;
            var length = Math.Sqrt(vx * vx + vz * vz);
            vx /= length;
            vz /= length;
            var half = Math.Abs(vx) * (box.Max.X - box.Min.X) / 2 + Math.Abs(vz) * (box.Max.Z - box.Min.Z) / 2;
            var reach = half + FirstPersonPlayer.BodyRadius + level.DlM / 2;
            return ((float)(cx + vx * reach), (float)(cz + vz * reach));
        }

        [UnityTest]
        public IEnumerator DirectorPlaysTheCrackOnElectrocutionAndMMutes()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var director = runner.GetComponent<AudioDirector>();
            Assert.IsNotNull(director, "GameRunner adds the AudioDirector");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<AudioListener>(), "an AudioListener hears the run");
            foreach (var name in SoundBank.Names)
            {
                Assert.IsNotNull(director.Clip(name), $"clip '{name}' generated");
            }
            Assert.AreEqual(1, director.Ambient.Count(a => a.Kind == "transformer"), "the transformer hum");
            Assert.GreaterOrEqual(director.Ambient.Count(a => a.Kind == "buzz"), 1, "a buzz near the 24 kV parts");
            Assert.IsFalse(director.Muted, "sound is on by default");

            yield return Press(Key.W); // a user gesture: browsers allow audio after one
            Assert.IsTrue(director.AmbientStarted, "the ambient loops start on the first key");

            var player = runner.Player;
            player.Active = true;
            var (x, z) = LiveZonePoint(runner.Game);
            player.Teleport(x, z, player.Yaw);
            var waited = 0f;
            while (!director.Played.Contains("zap") && waited < 2f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.Contains("zap", director.Played.ToList(), "electrocution plays the crack");
            waited = 0f;
            while (!director.Played.Contains("thud") && waited < 5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.Contains("thud", director.Played.ToList(), "the body's thud follows");

            yield return Press(Key.M);
            Assert.IsTrue(director.Muted, "M mutes");
            Assert.AreEqual("off", PlayerPrefs.GetString(SoundBank.StorageKey), "the choice is stored");
            Assert.IsTrue(director.Ambient.All(a => a.Source.mute), "every ambient source is muted");
            yield return Press(Key.M);
            Assert.IsFalse(director.Muted, "M again turns sound on");
            Assert.AreEqual("on", PlayerPrefs.GetString(SoundBank.StorageKey));
        }
    }
}

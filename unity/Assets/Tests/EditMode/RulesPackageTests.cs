using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEditor;

namespace HvGame.Tests
{
    /// <summary>The rules package loads in Unity and behaves as under dotnet test (Mono scripting backend).</summary>
    public class RulesPackageTests
    {
        [Test]
        public void RulesAssemblyLoads()
        {
            Assert.AreEqual(RulesInfo.Name, typeof(RulesInfo).Assembly.GetName().Name);
            Assert.AreEqual(GameInfo.Name, typeof(GameInfo).Assembly.GetName().Name);
        }

        // Game.Num must print numbers like JavaScript's String(n), so texts match game.js (T-78).
        [Test]
        public void NumPrintsJsStyleNumbers()
        {
            Assert.AreEqual("0.30000000000000004", HvGame.Rules.Game.Num(0.1 + 0.2));
            Assert.AreEqual("2.25", HvGame.Rules.Game.Num(2.25));
        }

        [Test]
        public void BuildScenesAreBootThenGame()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(2, scenes.Length);
            Assert.AreEqual("Assets/Scenes/" + GameInfo.BootScene + ".unity", scenes[0].path);
            Assert.AreEqual("Assets/Scenes/" + GameInfo.GameScene + ".unity", scenes[1].path);
            Assert.IsTrue(scenes[0].enabled && scenes[1].enabled);
        }
    }
}

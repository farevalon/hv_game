using HvGame.Game;
using NUnit.Framework;

namespace HvGame.Tests
{
    /// <summary>T-421: the picture mode starts only with its option.</summary>
    public class SceneShotsTests
    {
        [Test]
        public void TheOptionNamesTheFolder()
        {
            Assert.AreEqual("/tmp/a b", SceneShots.FolderOf(new[] { "game", "-batchmode", "--shots=/tmp/a b", "--seed=42" }));
            Assert.IsNull(SceneShots.FolderOf(new[] { "game", "--shots=", "--shots", "shots=/tmp/x" }));
        }

        [Test]
        public void TheEditorAndVersion2NeverTakePictures() => Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<SceneShots>());
    }
}

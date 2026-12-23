using System.Collections;
using HvGame.Game;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HvGame.Tests
{
    public class BootSceneTests
    {
        [UnityTest]
        public IEnumerator BootSceneLoads()
        {
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            Assert.AreEqual(GameInfo.BootScene, SceneManager.GetActiveScene().name);
        }
    }
}

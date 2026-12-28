using System.IO;
using HvGame.Rules;
using HvGame.SceneData;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>
    /// T-414: the exported scene.json is read by Unity's own Newtonsoft and compiler. Everything else about it is tested without
    /// Unity in rules/HvGame.SceneData.Tests.
    /// </summary>
    public class SceneDataTests
    {
        private static string Exported(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", file));

        [Test]
        public void EveryStationOfThePoolIsInTheExportedScene()
        {
            var scene = SceneLoader.Load(Exported("scene.json"));
            var pool = PoolLoader.Load(Exported("cases.json"));
            foreach (var kase in pool.Cases)
            {
                Assert.IsNotEmpty(StationScene.For(scene, kase, pool.Layout.Slots[0]).Data().Targets, kase.Id);
            }
            foreach (var emergency in pool.Emergencies)
            {
                Assert.IsNotEmpty(StationScene.For(scene, emergency, pool.Layout.EmergencySlot).Data().Targets, emergency.Id);
            }
        }
    }
}

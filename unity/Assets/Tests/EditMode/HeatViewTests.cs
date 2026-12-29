#nullable enable

using System;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using HvGame.SceneData;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>T-445: the thermographic camera's picture as objects. The temperatures are compared with version 3 in <c>dotnet test rules</c>.</summary>
    public class HeatViewTests
    {
        private static readonly string Data = Path.Combine(Application.dataPath, "StreamingAssets");
        private static readonly Lazy<Pool> ThePool = new Lazy<Pool>(() => PoolLoader.Load(File.ReadAllText(Path.Combine(Data, "cases.json"))));
        private static readonly Lazy<SceneFile> TheScene = new Lazy<SceneFile>(() => SceneLoader.Load(File.ReadAllText(Path.Combine(Data, "scene.json"))));

        private GameObject? _root;

        [TearDown]
        public void Clear()
        {
            if (_root != null)
            {
                UnityEngine.Object.DestroyImmediate(_root);
            }
        }

        private (RunPlan Plan, SceneView View) Build(int start, string? weather = null)
        {
            var pool = ThePool.Value;
            var cases = Enumerable.Range(start, 5).Select(i => pool.Cases[i % pool.Cases.Count]).ToList();
            var plan = RunPlan.For(pool, cases, pool.Emergencies[0], 1, TheScene.Value, weather == null ? null : Selection.RunWeather(pool, 1, weather));
            _root = new GameObject("World");
            return (plan, SceneView.Build(plan.Scene!, _root.transform));
        }

        private Renderer[] Twins() => _root!.GetComponentsInChildren<Renderer>(true).Where(r => r.gameObject.layer == HeatView.Layer).ToArray();

        /// <summary>Start 9: C10's casualty and C11's fire are among them.</summary>
        [Test]
        public void TheTwinsAreForTheEyeOfOneCameraOnly([Values(0, 5, 9)] int start)
        {
            var (_, view) = Build(start);
            view.Land.Finish();
            view.Volcano.Finish();
            view.Heat.Tick(0.1f);
            var twins = Twins();
            Assert.AreEqual(view.Heat.Twins, twins.Length);
            Assert.Greater(twins.Length, 20);
            Assert.Less(twins.Length, 400, "the pieces of a station are joined");
            foreach (var twin in twins)
            {
                StringAssert.StartsWith("HvGame/Heat", twin.sharedMaterial.shader.name);
                Assert.IsNull(twin.GetComponent<Collider>());
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, twin.shadowCastingMode);
                Assert.AreEqual(0, twin.transform.childCount, "a twin never has a twin");
                Assert.IsTrue(twin.transform.parent.gameObject.layer != HeatView.Layer, "nor is it one of a twin");
            }
            var heat = view.Heat.GetComponentInChildren<Camera>(true);
            Assert.AreEqual(1 << HeatView.Layer, heat.cullingMask);
            Assert.IsFalse(heat.enabled, "nobody looks through it");
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.SetParent(_root!.transform);
            HeatView.Leave(eye);
            Assert.AreEqual(0, eye.cullingMask & (1 << HeatView.Layer));
            Assert.AreNotEqual(0, eye.cullingMask & 1);
        }

        /// <summary>A later change of the scene makes no new twins, and more pictures make no more objects.</summary>
        [Test]
        public void NoTwinIsMadeAgain()
        {
            var (plan, view) = Build(0);
            view.Land.Finish();
            view.Volcano.Finish();
            view.Heat.Tick(0.1f);
            var before = view.Heat.Twins;
            for (var i = 0; i < plan.Scene!.Stations.Count; i++)
            {
                view.Refresh(i);
            }
            view.Heat.Tick(0.1f);
            view.Heat.Tick(0.1f);
            Assert.AreEqual(before, view.Heat.Twins);
            Assert.AreEqual(before, Twins().Length);
        }

        [Test]
        public void EveryWeatherHasItsPicture([ValueSource(typeof(HeatWeather), nameof(HeatWeather.Ids))] string id)
        {
            var (_, view) = Build(0, id);
            view.Heat.Tick(0.1f);
            Assert.AreEqual(id == "heavy_rain", view.Heat.Veiled, "from the first frame on");
            view.Heat.Falls = () => false;
            view.Heat.Tick(0.3f);
            Assert.AreEqual(id == "heavy_rain", view.Heat.Veiled, "the rain does not stop at once");
            view.Heat.Tick(2);
            Assert.IsFalse(view.Heat.Veiled);
        }

        [Test]
        public void TheOilAlarmHeatsTheTankSlowly()
        {
            var (_, view) = Build(0);
            view.Heat.Tick(1);
            Assert.AreEqual(0, view.Heat.Overheat);
            view.Effects.Emergency.Overheats = true;
            view.Heat.Tick(1);
            Assert.AreEqual(1 / 3f, view.Heat.Overheat, 1e-3f);
            view.Heat.Tick(5);
            Assert.AreEqual(1, view.Heat.Overheat);
        }
    }
}

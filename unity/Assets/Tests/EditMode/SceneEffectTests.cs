#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using HvGame.SceneData;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>T-417: what moves or glows by itself in a run on the scene data. <c>dotnet test rules</c> tests how it moves; here it is seen.</summary>
    public class SceneEffectTests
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

        /// <summary>A run with the case <paramref name="id"/> first and the emergency <paramref name="emergency"/>.</summary>
        private (SceneRun Run, SceneView View) Build(string id, string? emergency = null)
        {
            var pool = ThePool.Value;
            var cases = pool.Cases.Where(c => c.Id == id).Concat(pool.Cases.Where(c => c.Id != id).Take(4)).ToList();
            var plan = RunPlan.For(pool, cases, pool.Emergencies.First(e => emergency == null || e.Id == emergency), 1, TheScene.Value);
            _root = new GameObject("World");
            return (plan.Scene!, SceneView.Build(plan.Scene!, _root.transform));
        }

        private static void Play(SceneView view, float seconds, bool reduced = false)
        {
            for (var t = 0f; t < seconds; t += 0.05f)
            {
                view.Effects.Show(0.05f, reduced);
            }
        }

        [Test]
        public void TheCasualtyHoldsTheBusbarAndFallsWhenTheSupplyIsOff()
        {
            var (run, view) = Build("C10");
            var casualty = view.Effects.Casualty(0)!;
            Assert.IsNull(view.Effects.Casualty(1));
            var worker = casualty.Worker!;
            // The same places as in version 3's CasualtyRigTests, so the import of the model and its axes are right.
            var hand = worker.At("Middle2.R");
            Assert.Less(System.Numerics.Vector3.Distance(hand, new System.Numerics.Vector3(0.17f, 1.55f, -0.665f)), 0.03f, $"{hand}");
            Assert.That(worker.At("Head").Y, Is.InRange(1.4f, 1.75f));
            Assert.Less(worker.At("Foot.L").Y, 0.2f);
            foreach (var skin in worker.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Assert.IsTrue(skin.sharedMaterials.All(m => m.shader.name == "Universal Render Pipeline/Particles/Lit"), $"{skin.name} is rounded");
            }
            Assert.IsEmpty(worker.Model.GetComponentsInChildren<Collider>());

            var most = 0;
            for (var i = 0; i < 100; i++)
            {
                view.Effects.Show(0.05f, false);
                most = Math.Max(most, casualty.Sparks);
            }
            Assert.That(most, Is.InRange(4, 6), "sparks in five seconds");

            run.ApplyEffect(0, "isolator");
            view.Refresh(0);
            Play(view, 1.2f);
            Assert.AreEqual(CasualtyState.Down, casualty.Motion.State);
            Assert.Less(worker.At("Head").Y, 0.4f, "on the ground");
            Assert.Less(worker.At("Hips").Y, 0.3f);
            Assert.AreEqual(0, casualty.Sparks);
            run.ApplyEffect(0, "victim");
            view.Refresh(0);
            run.ApplyEffect(0, "victim");
            view.Refresh(0);
            Play(view, 1.2f);
            Assert.AreEqual(CasualtyState.Recovery, casualty.Motion.State);
            Assert.Less(Math.Abs(worker.At("Middle2.R").Y - CasualtyRig.CheekHandM), 0.05f, "the hand under the cheek");
        }

        [Test]
        public void TheFireBurnsUntilItIsPutOut()
        {
            var (_, view) = Build("C11");
            var fire = view.Effects.Fire(0)!;
            Assert.IsNull(view.Effects.Fire(1));
            view.Effects.Show(0.05f, false);
            Assert.AreEqual(5, fire.Flames);
            Assert.Greater(fire.Light, 0.5f);
            var renderers = view.Effects.GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsTrue(renderers.All(r => SceneViewTests.Shaders.Contains(r.sharedMaterial.shader.name)));
            Assert.IsEmpty(view.Effects.GetComponentsInChildren<Collider>(true));
            Assert.That(renderers.Count(r => r.enabled && r.name.StartsWith("Puff", StringComparison.Ordinal)), Is.InRange(12, 18), "smoke, no cloud yet");

            view.Effects.Done(0, "door");
            Assert.IsTrue(fire.Burns);
            view.Effects.Done(0, "fire_base");
            view.Effects.Show(0.05f, false);
            Assert.IsFalse(fire.Burns);
            Assert.AreEqual(0, fire.Flames);
            Assert.AreEqual(0, fire.Light);
        }

        [Test]
        public void WithReduceFlashingTheFireStandsStill()
        {
            var (_, view) = Build("C11");
            var fire = view.Effects.Fire(0)!;
            view.Effects.Show(0.05f, true);
            var light = fire.Light;
            var flame = view.Effects.GetComponentsInChildren<Transform>().First(t => t.name == "Flame 1");
            var size = flame.localScale;
            Play(view, 0.3f, true);
            Assert.AreEqual(light, fire.Light);
            Assert.AreEqual(size, flame.localScale);
        }

        [Test]
        public void SmokeRisesOverTheKioskWhileItsEmergencyRuns()
        {
            var smoky = ThePool.Value.Emergencies.First(e => e.Effect == "smoke").Id;
            var (run, view) = Build("C01", smoky);
            var kiosk = run.Game.EmergencyIndex;
            Play(view, 0.1f);
            Assert.AreEqual(0, view.Effects.Emergency.Smoke);
            Assert.IsTrue(run.Stations[kiosk].ShowEmergencySmoke(true));
            view.Refresh(kiosk);
            Play(view, 0.1f);
            Assert.That(view.Effects.Emergency.Smoke, Is.InRange(9, 12));
            run.ApplyEffect(kiosk, "smoke_panel");
            view.Refresh(kiosk);
            Assert.AreEqual(0, view.Effects.Emergency.Smoke, "the fire is out");
        }

        [Test]
        public void TheOverheatedTankGlowsSlowlyAndCools()
        {
            var (_, view) = Build("C01");
            var emergency = view.Effects.Emergency;
            var shell = view.Effects.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Overheat");
            Play(view, 0.1f);
            Assert.IsFalse(shell.enabled);
            emergency.Overheats = true;
            Play(view, 0.5f);
            Assert.That(emergency.Glow, Is.InRange(0.2f, 0.5f));
            Play(view, EmergencyView.GlowSeconds);
            Assert.AreEqual(1f, emergency.Glow);
            Assert.IsTrue(shell.enabled);
            Assert.That(shell.bounds.size.y, Is.InRange(1.8f, 1.83f), "just around the tank");
            emergency.Overheats = false;
            Play(view, EmergencyView.GlowSeconds + 0.1f);
            Assert.IsFalse(shell.enabled);
        }

        [Test]
        public void TheLandLiesAroundTheSiteWithItsPictures()
        {
            var (_, view) = Build("C01");
            var land = view.Land;
            land.Finish(); // the game waits for the painter's thread
            Assert.IsTrue(land.Painted);
            var renderers = land.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(5 + Land.Tones, renderers.Length, "grass, edges, roof with towers, walls, line, plants: one draw call each, and one for the patches");
            foreach (var renderer in renderers)
            {
                Assert.IsTrue(renderer.enabled, renderer.name);
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.AreEqual(renderer.name == "Walls" ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Simple Lit", material.shader.name, renderer.name);
                    Assert.IsNotNull(material.mainTexture, renderer.name);
                }
            }
            Assert.IsEmpty(land.GetComponentsInChildren<Collider>());
            var bounds = renderers.Single(r => r.name == "Grass").bounds;
            Assert.AreEqual(240f, bounds.size.x, 0.1f);
            Assert.AreEqual(0.02f, bounds.max.y, 0.01f);
        }
    }
}

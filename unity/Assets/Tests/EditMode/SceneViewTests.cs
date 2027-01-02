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
using UnityEngine.Rendering.Universal;
using QualityLevel = HvGame.Game.QualityLevel;

namespace HvGame.Tests
{
    /// <summary>
    /// T-416: runs on the scene data as GameObjects. Twelve runs hold every case once at every slot and every emergency three times. The
    /// test runner fails a test that logs an error, so a missing material, font or mesh does.
    /// </summary>
    public class SceneViewTests
    {
        private static readonly string Data = Path.Combine(Application.dataPath, "StreamingAssets");

        private static readonly Lazy<Pool> ThePool = new Lazy<Pool>(() => PoolLoader.Load(File.ReadAllText(Path.Combine(Data, "cases.json"))));
        private static readonly Lazy<SceneFile> TheScene = new Lazy<SceneFile>(() => SceneLoader.Load(File.ReadAllText(Path.Combine(Data, "scene.json"))));

        internal static readonly string[] Shaders = { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "HvGame/Display", "HvGame/Volcano",
            "HvGame/Heat", "HvGame/HeatSeeThrough", "HvGame/AshFilm", "HvGame/SnowFilm", "HvGame/LandCover", "HvGame/Shimmer", "HvGame/Eruption" };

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
            var plan = RunPlan.For(pool, cases, pool.Emergencies[start % pool.Emergencies.Count], 1, TheScene.Value,
                weather == null ? null : Selection.RunWeather(pool, 1, weather));
            _root = new GameObject("World");
            return (plan, SceneView.Build(plan.Scene!, _root.transform));
        }

        [Test]
        public void EveryStationIsDrawn([NUnit.Framework.Range(0, 11)] int start)
        {
            var (plan, view) = Build(start);
            Assert.AreEqual(6, plan.Scene!.Stations.Count);
            Assert.AreEqual(TheScene.Value.Site.Props.Count, view.Props.Count, "props");
            Assert.Less(view.MeshCount, 500, "the pieces of a station are joined");
            Assert.Greater(view.PieceCount, 2 * view.MeshCount);
            foreach (var renderer in _root!.GetComponentsInChildren<Renderer>(true).Where(r => !(r is SkinnedMeshRenderer))) // the casualty: SceneEffectTests
            {
                Assert.IsNotNull(renderer.sharedMaterial, renderer.name);
                Assert.Contains(renderer.sharedMaterial.shader.name, Shaders, renderer.name);
            }
            foreach (var filter in _root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name != "Text"))
            {
                Assert.Greater(filter.sharedMesh.vertexCount, 0, filter.name);
            }
            for (var i = 0; i < 6; i++)
            {
                // Drawn where the rules have it: the middle of the station is near its slot, mirrored into Unity's axes.
                var bounds = new Bounds();
                var first = true;
                foreach (var renderer in view.Drawn(i).Where(d => d.Drawing.Name == "Fixed").SelectMany(d => d.Object.GetComponentsInChildren<Renderer>()))
                {
                    if (first)
                    {
                        bounds = renderer.bounds;
                        first = false;
                    }
                    bounds.Encapsulate(renderer.bounds);
                }
                var at = SceneAxes.Point(plan.Scene.Stations[i].Pose.At);
                Assert.Less(new Vector2(bounds.center.x - (float)at.X, bounds.center.z - (float)at.Z).magnitude, 1.5f, plan.Scene.Stations[i].Case.Id);
            }
        }

        [Test]
        public void SignsHaveTextOnTheirFront()
        {
            var (_, view) = Build(0);
            var texts = _root!.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Text").ToList();
            Assert.Greater(texts.Count, TheScene.Value.Site.Signs.Count, "signs of the site and of stations");
            foreach (var text in texts)
            {
                Assert.Greater(text.sharedMesh.vertexCount, 0, text.sharedMesh.name);
                Assert.Less(text.sharedMesh.normals[0].z, -0.99f, "the front of a sign is -z in Unity");
            }
            Assert.IsNotNull(view);
        }

        /// <summary>
        /// Every step of all 16 cases: from a free place outside the zones the ray at the colliders reaches the step's target, and the
        /// step is done. <c>dotnet test rules</c> plays the same with its own ray.
        /// </summary>
        [Test]
        public void TheAimRayReachesEveryStep([NUnit.Framework.Range(0, 11)] int start)
        {
            var (plan, view) = Build(start);
            var ray = new AimRay(plan.Axes);
            static Vector3 ToUnity(Point3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
            var player = new ScenePlayer(plan, (from, way) => ray.Cast(new Ray(ToUnity(from), ToUnity(way))).Select(h => h.Item1).ToList(), view.Refresh);
            var steps = 0;
            while (!plan.Game.Finished)
            {
                Assert.Less(steps++, 200);
                if (plan.Game.Step == null || plan.Game.Paused)
                {
                    plan.Game.NextCase();
                    continue;
                }
                player.DoStep();
            }
            Assert.AreEqual(100, plan.Game.Report().Percent);
        }

        [Test]
        public void CollidersAreWhereTheDataHasThem()
        {
            var (plan, view) = Build(4);
            for (var i = 0; i < plan.Scene!.Stations.Count; i++)
            {
                foreach (var (body, collider) in view.Colliders(i))
                {
                    var box = body.Box();
                    Assert.AreEqual(box != null, collider.gameObject.activeSelf, body.Name);
                    if (box == null)
                    {
                        continue;
                    }
                    var want = SceneAxes.Box(box).Bounds();
                    Assert.AreEqual(want.Low.X, collider.bounds.min.x, 1e-3, body.Name);
                    Assert.AreEqual(want.Low.Z, collider.bounds.min.z, 1e-3, body.Name);
                    Assert.AreEqual(want.High.Y, collider.bounds.max.y, 1e-3, body.Name);
                    Assert.AreEqual(body.Stops == null, collider.isTrigger, body.Name);
                    Assert.AreEqual(body.Stops == SceneCollider.CameraOnly ? AimRay.CameraOnlyLayer : 0, collider.gameObject.layer, body.Name);
                }
            }
        }

        [Test]
        public void EveryLookHasAMaterial()
        {
            using var looks = new SceneLooks(TheScene.Value);
            foreach (var name in TheScene.Value.Looks.Keys)
            {
                var material = looks.For(name);
                Assert.IsNotNull(material, name);
                var look = TheScene.Value.Looks[name];
                Assert.AreEqual(look.Unlit, material!.shader.name == "HvGame/Display", name);
                Assert.AreEqual(look.Emission != null, material.IsKeywordEnabled("_EMISSION"), name);
                Assert.AreEqual(look.Alpha != null || look.Wire != null, material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), name);
                Assert.AreEqual(look.TileM != null, material.mainTexture != null, name);
            }
        }

        // T-435: an error in a shader would only show as a pink or empty picture.
        [Test]
        public void TheGamesOwnShadersCompile()
        {
            foreach (var name in new[] { "Glow", "Sky", "Falling", "Lightning", "Puddle", "Volcano", "Eruption", "AshFilm", "SnowFilm", "LandCover", "Shimmer", "Heat", "HeatSeeThrough" })
            {
                var shader = Resources.Load<Material>($"Scene/{name}").shader;
                StringAssert.StartsWith("HvGame/", shader.name);
                Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), shader.name);
            }
        }

        [Test]
        public void EveryWeatherIsShown([ValueSource(typeof(Atmosphere), nameof(Atmosphere.Ids))] string id)
        {
            var (_, view) = Build(0, id);
            var air = Atmosphere.Of(id, TheScene.Value.Light);
            view.Atmosphere.Finish();
            view.Land.Finish();
            view.Volcano.Finish();
            Assert.IsTrue(view.Volcano.Painted);
            var cone = view.Volcano.GetComponentInChildren<MeshRenderer>();
            Assert.IsTrue(cone.enabled);
            Assert.IsNotNull(cone.sharedMaterial.mainTexture);
            Assert.IsEmpty(view.Volcano.GetComponentsInChildren<Collider>());
            Assert.AreEqual(id == Atmosphere.StormId, view.Storm != null);
            view.Atmosphere.Clear(); // of a storm that is still far away: the look after it
            Assert.AreEqual(id, view.Atmosphere.Air.Name);
            Assert.AreEqual((float)air.FogFullM, RenderSettings.fogEndDistance);
            Assert.AreEqual(air.Shadows ? LightShadows.Soft : LightShadows.None, view.Atmosphere.Sun.shadows);
            var ground = view.transform.Find("Weather ground");
            Assert.AreEqual(air.Puddles > 0 || air.Snow > 0 || air.Ash > 0, ground != null);
            if (ground != null)
            {
                foreach (var renderer in ground.GetComponentsInChildren<MeshRenderer>())
                {
                    Assert.IsNotNull(renderer.sharedMaterial, renderer.name);
                    Assert.IsNotNull(renderer.sharedMaterial.mainTexture, renderer.name);
                    Assert.Less(renderer.sharedMaterial.renderQueue, 2990, "below the shade at the foot of equipment");
                }
                Assert.IsEmpty(ground.GetComponentsInChildren<Collider>());
            }
            Assert.AreEqual(air.Falls != Falling.Nothing || view.Storm != null, view.Falling != null); // a storm brings its rain later
            if (view.Falling is { } falling && view.Storm == null)
            {
                Assert.AreEqual(SceneQuality.Current.Drops, falling.Count);
                Assert.IsEmpty(falling.GetComponentsInChildren<Collider>());
                falling.Show(1, false, 1);
                Assert.That(falling.Amount, Is.InRange(0.5f, 0.8f), "it thins out");
                falling.Show(5, false, 1);
                Assert.IsTrue(falling.GetComponentsInChildren<MeshRenderer>().All(r => !r.enabled), "stopped at this station");
                falling.Show(5, true, 1);
                Assert.AreEqual(1, falling.Amount, "and back at the next");
            }
        }

        /// <summary>T-457: the eruption, the fountain only without "Reduce flashing", and the film that goes where people work.</summary>
        [Test]
        public void TheVolcanoEruptsAndAshLiesOnTheEquipment([Values] bool reduced)
        {
            var (plan, view) = Build(0, Atmosphere.AshId);
            var before = DesktopSettings.Current.ReduceFlash;
            try
            {
                DesktopSettings.Current.ReduceFlash = reduced;
                var volcano = view.Volcano;
                volcano.Finish();
                Assert.AreEqual(3, volcano.GetComponentsInChildren<MeshRenderer>().Length, "cone, column, fountain");
                Assert.IsNotNull(volcano.Seen!.Value.Heat);
                volcano.Clock = 1;
                Assert.IsFalse(volcano.Plays);
                volcano.Clock = 16;
                Assert.AreEqual(!reduced, volcano.Plays);
            }
            finally
            {
                DesktopSettings.Current.ReduceFlash = before;
            }

            foreach (var feature in BenchmarkPlan.Features)
            {
                view.Draw(feature, false);
                view.Draw(feature, true); // what --benchmark --off= does
            }
            view.Draw("ash", false);
            Assert.IsEmpty(_root!.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.sharedMaterials.Any(m => m != null && m.shader.name == "HvGame/AshFilm")));
            view.Draw("ash", true);
            var film = view.Film!;
            Assert.Greater(film.Count, 50);
            Assert.IsEmpty(view.RouteLine.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterials.Length > 1), "the yellow line stays clear");
            var game = plan.Game;
            var asked = AshPlan.FirstAsked(game)!.Value;
            Assert.AreEqual(1, film.On(asked));
            game.WeatherStoppedAt.Add(asked);
            film.Step((float)AshPlan.WipeS / 2);
            Assert.AreEqual(0.5f, film.On(asked), 1e-3f, "slowly");
            film.Step((float)AshPlan.WipeS);
            Assert.AreEqual(0, film.On(asked));
            Assert.AreEqual(1, film.On(5), "the rest of the site stays gray");
        }

        /// <summary>T-550: in the headset each drawing has one film for all its parts, and none is drawn where it is wiped off, as each draw call counts there.</summary>
        [Test]
        public void InTheHeadsetTheAshTakesFewDrawCalls()
        {
            Headset.Override = true;
            try
            {
                var (plan, view) = Build(0, Atmosphere.AshId);
                var film = view.Film!;
                var drawn = Enumerable.Range(0, plan.Scene!.Stations.Count).SelectMany(i => view.Drawn(i)).Concat(view.Drawn(null)).ToList();
                List<MeshRenderer> Ash() => _root!.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.sharedMaterials.Any(m => m != null && m.shader.name == "HvGame/AshFilm")).ToList();
                // Nothing of the weather keeps anybody from the run's first station, so that one is clean from the start.
                var clean = Enumerable.Range(0, plan.Scene.Stations.Count).Where(i => AshPlan.Clean(plan.Game, i))
                    .SelectMany(i => view.Drawn(i)).Count(d => d.Object.transform.Cast<Transform>().Any(t => t.name == "Ash"));
                var all = Ash();
                Assert.AreEqual(film.Count - clean, all.Count);
                Assert.That(all.Count, Is.InRange(20, drawn.Count + 60), "one for each drawing, and those of the props");
                Assert.IsTrue(all.All(r => r.sharedMaterials.Distinct().Count() == 1), "no second material on anything");
                var asked = AshPlan.FirstAsked(plan.Game)!.Value;
                plan.Game.WeatherStoppedAt.Add(asked);
                film.Step((float)AshPlan.WipeS / 2);
                Assert.AreEqual(all.Count, Ash().Count, "half wiped off it is still seen");
                film.Step((float)AshPlan.WipeS);
                Assert.Less(Ash().Count, all.Count);
                Assert.IsFalse(view.Drawn(asked).Any(d => d.Object.transform.Cast<Transform>().Any(t => t.name == "Ash" && t.GetComponent<MeshRenderer>().enabled)));
            }
            finally
            {
                Headset.Override = null;
            }
        }

        /// <summary>T-471: the snow lies on meshes of its own, moves with what carries it and is wiped off where people work; the plants carry it by their picture.</summary>
        [Test]
        public void SnowLiesOnTheEquipmentAndIsWipedOff()
        {
            var (plan, view) = Build(0, Atmosphere.SnowId);
            view.Land.Finish();
            var film = view.Film!;
            Assert.IsTrue(film.Snow);
            Assert.Greater(film.Count, 5);
            List<MeshRenderer> With(string shader) => _root!.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.sharedMaterials.Any(m => m != null && m.shader.name == shader)).ToList();
            // The snow hangs on what carries it, also on what is not seen yet: C01's barrier sign, C02's connections with the blades open.
            List<MeshRenderer> Snow() => _root!.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader.name == "HvGame/SnowFilm").ToList();
            var drawn = Enumerable.Range(0, plan.Scene!.Stations.Count).SelectMany(i => view.Drawn(i)).Concat(view.Drawn(null)).ToList();
            void SeenWithItsCarrier()
            {
                foreach (var snow in Snow())
                {
                    var carrier = drawn.Single(d => d.Object.transform == snow.transform.parent).Drawing;
                    Assert.AreEqual(carrier.Shown, snow.gameObject.activeInHierarchy, carrier.Name);
                }
            }
            Assert.AreEqual(film.Count, Snow().Count);
            SeenWithItsCarrier();
            var barrier = Snow().Where(r => r.transform.parent.name.StartsWith("Barrier sign")).ToList();
            Assert.IsNotEmpty(barrier);
            Assert.IsFalse(barrier.Any(r => r.gameObject.activeInHierarchy), "the sign is not there before the barrier is placed");
            plan.Scene.ApplyEffect(0, "barrier");
            view.Refresh(0);
            Assert.IsTrue(barrier.All(r => r.gameObject.activeInHierarchy), "its snow comes with it");
            SeenWithItsCarrier();
            Assert.AreEqual(3 + Land.Tones, With("HvGame/LandCover").Count, "meadow, edge, building with towers, plants; not the line's wires and insulators (T-472)");
            Assert.AreEqual(1, view.Land.transform.Find("Line").GetComponent<MeshRenderer>().sharedMaterials.Length, "no snow on them");
            foreach (var renderer in With("HvGame/LandCover").Where(r => r.name.StartsWith("Plants")))
            {
                Assert.AreSame(view.Land.Leaves, renderer.sharedMaterials[1].GetTexture("_Main"));
            }
            view.Draw("snow", false);
            Assert.IsEmpty(Snow().Concat(With("HvGame/LandCover")));
            view.Draw("snow", true);
            Assert.AreEqual(film.Count, Snow().Count);
            var asked = AshPlan.FirstAsked(plan.Game)!.Value;
            Assert.AreEqual(1, view.Heat.SnowOn(asked));
            plan.Game.WeatherStoppedAt.Add(asked);
            film.Step((float)AshPlan.WipeS);
            Assert.AreEqual(0, view.Heat.SnowOn(asked), "the camera sees the housing's own temperature again");
        }

        /// <summary>T-471: the hot air shimmers only with its quality and without "Reduce flashing", and asks the camera for its copies only then.</summary>
        [Test]
        public void HotAirShimmersAndCanBeOff()
        {
            Assert.IsNull(Build(0, "haze").View.Shimmer);
            UnityEngine.Object.DestroyImmediate(_root);
            var shimmer = Build(0, Atmosphere.HeatId).View.Shimmer!;
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.SetParent(_root!.transform, false);
            var data = eye.GetUniversalAdditionalCameraData();
            var level = GraphicsQuality.Default;
            try
            {
                foreach (var (quality, reduced, shown) in new[] { (QualityLevel.High, false, true), (QualityLevel.High, true, false), (QualityLevel.Medium, false, true), (QualityLevel.Low, false, false) })
                {
                    SceneQuality.Use(quality);
                    shimmer.Show(0.1f, eye, reduced);
                    Assert.AreEqual(shown, shimmer.Visible, $"{quality} {reduced}");
                    var asked = shown ? CameraOverrideOption.On : CameraOverrideOption.UsePipelineSettings;
                    Assert.AreEqual((asked, asked), (data.requiresColorOption, data.requiresDepthOption));
                }
            }
            finally
            {
                SceneQuality.Use(level);
            }
        }

        /// <summary>T-450: far away, near with lightning, in the van and half an hour later. The numbers are compared with version 3 in <c>dotnet test rules</c>.</summary>
        [Test]
        public void TheStormComesAndPasses([Values] bool reduced)
        {
            var (plan, view) = Build(0, Atmosphere.StormId);
            var (storm, light) = (view.Storm!, TheScene.Value.Light);
            view.Atmosphere.Finish();
            Assert.IsTrue(storm.Ready);
            Assert.IsEmpty(storm.GetComponentsInChildren<Collider>(), "its box is a body of the site");
            Assert.AreEqual(1, view.GetComponentsInChildren<Collider>().Count(c => c.name == "Van"));
            foreach (var renderer in storm.Van.GetComponentsInChildren<MeshRenderer>().Where(r => r.gameObject.layer != HeatView.Layer))
            {
                Assert.IsNotNull(renderer.sharedMaterial, renderer.name);
            }
            var lines = 0;
            void Go(string phase, double seconds)
            {
                for (var t = 0.0; t < seconds; t += 0.05)
                {
                    storm.Show.Tick(0.05, phase, reduced, false);
                    storm.Tick(reduced);
                    lines += storm.Line >= 0 ? 1 : 0;
                    Assert.LessOrEqual(RenderSettings.reflectionIntensity, 1);
                }
            }
            storm.Tick(reduced);
            Assert.AreEqual((float)Atmosphere.Storm("distant", light).FogFullM, RenderSettings.fogEndDistance, 1e-3f);
            StringAssert.EndsWith(Atmosphere.Storm("distant", light).Name, RenderSettings.customReflectionTexture.name);
            view.Falling!.Show(60, true, 1);
            Assert.AreEqual(0, view.Falling.Amount, "dry");
            storm.Van.Step(5);
            Assert.AreEqual((0f, 0f), storm.Van.Lit);
            Go("near", 100);
            Assert.AreEqual((float)Atmosphere.Storm("near", light).FogFullM, RenderSettings.fogEndDistance, 1e-3f);
            StringAssert.EndsWith($"storm {StormMirror.Steps}", RenderSettings.customReflectionTexture.name, "puddles mirror the dark clouds");
            Assert.AreEqual(!reduced, lines > 0, "lines of lightning, but none with Reduce flashing");
            view.Falling.Show(60, true, 1);
            Assert.AreEqual(1, view.Falling.Amount, 1e-4f, "it pours");
            storm.Van.Step(5);
            Assert.AreEqual((1f, 0f), storm.Van.Lit);
            Go("sheltered", 4);
            storm.Van.Step(5);
            Assert.AreEqual((1f, 1f), storm.Van.Lit);
            Go("passed", 5);
            Assert.AreEqual(Atmosphere.StormId, view.Atmosphere.Air.Name);
            Assert.AreEqual((float)Atmosphere.Of(Atmosphere.StormId, light).FogFullM, RenderSettings.fogEndDistance, 1e-3f);
            Assert.AreEqual(-1, storm.Line);
            view.Falling.Show(60, true, 1);
            Assert.AreEqual(0, view.Falling.Amount, "the rain is over");
            storm.Van.Step(5);
            Assert.AreEqual((0f, 0f), storm.Van.Lit);
        }

        /// <summary>T-475: without it everything would be shown pale, and nothing else would tell.</summary>
        [Test]
        public void TheCamerasGetTheCurve()
        {
            var (_, view) = Build(0);
            var curve = view.GetComponentsInChildren<SceneCurve>().Single();
            Assert.IsTrue(curve.Works);
            Assert.AreEqual(0, curve.gameObject.layer, "where the cameras look for volumes");
            var table = SceneCurve.Picture();
            Assert.IsFalse(table.isDataSRGB);
            Assert.AreEqual((ToneMap.TableSide * ToneMap.TableSide, ToneMap.TableSide), (table.width, table.height));
            UnityEngine.Object.DestroyImmediate(table);
        }

        [Test]
        public void TheAtmosphereIsTheFairDayAndFollowsTheQuality()
        {
            var (_, view) = Build(0);
            var air = view.Atmosphere;
            air.Finish(); // the game waits for the painter's thread
            Assert.IsTrue(air.Painted);
            Assert.IsTrue(air.Mirrors);
            Assert.IsNotNull(RenderSettings.customReflectionTexture);
            Assert.AreEqual("HvGame/Sky", RenderSettings.skybox.shader.name);
            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual((float)Atmosphere.Normal(TheScene.Value.Light).FogFullM, RenderSettings.fogEndDistance);
            var down = air.Sun.transform.forward;
            var sun = TheScene.Value.Light.ToSun;
            Assert.Less(Vector3.Distance(down, new Vector3(-(float)sun.X, -(float)sun.Y, (float)sun.Z)), 1e-3f, "the sun shines from its place");
            try
            {
                SceneQuality.Use(QualityLevel.Low);
                Assert.AreEqual(LightShadows.None, air.Sun.shadows);
                air.Finish();
                Assert.AreEqual(SceneQuality.Current.Reflections, RenderSettings.customReflectionTexture.width);
                SceneQuality.Use(QualityLevel.High);
                Assert.AreEqual(LightShadows.Soft, air.Sun.shadows);
            }
            finally
            {
                SceneQuality.Use(GraphicsQuality.Default);
            }
            // More light from above than from the ground, and all of it positive.
            var light = new Color[2];
            RenderSettings.ambientProbe.Evaluate(new[] { Vector3.up, Vector3.down }, light);
            Assert.Greater(light[0].b, light[1].b);
            Assert.Greater(light[1].b, 0.05f);
            Assert.IsFalse(air.Dark, "a run starts bright");
            Assert.AreEqual(1, RenderSettings.reflectionIntensity);
            air.Outage();
            Assert.IsTrue(air.Dark);
        }

        // T-421: a build keeps only the shader variants of its material assets, so no quality may ask for another one.
        [Test]
        public void EveryQualityUsesTheKeywordsOfAnAsset()
        {
            var assets = Resources.LoadAll<Material>("Scene").Select(Variant).ToList();
            using var looks = new SceneLooks(TheScene.Value);
            var steel = looks.For("steel")!;
            var bar = looks.For(TheScene.Value.Looks.First(l => l.Value.Relief != null).Key)!;
            foreach (var name in TheScene.Value.Looks.Keys)
            {
                looks.For(name);
            }
            try
            {
                foreach (var level in new[] { QualityLevel.Low, QualityLevel.High, QualityLevel.Medium })
                {
                    SceneQuality.Use(level);
                    var quality = SceneQuality.Of(level);
                    Assert.AreEqual(quality.NormalMaps, steel.IsKeywordEnabled("_NORMALMAP"), level.ToString());
                    Assert.AreEqual(quality.NormalMaps, bar.IsKeywordEnabled("_NORMALMAP"), level.ToString());
                    Assert.AreEqual(quality.RoughnessMaps, steel.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), level.ToString());
                    foreach (var material in looks.Made)
                    {
                        Assert.Contains(Variant(material), assets, $"{material.name} on {level}");
                    }
                }
            }
            finally
            {
                SceneQuality.Use(GraphicsQuality.Default);
            }
            static string Variant(Material m) => $"{m.shader.name}: {string.Join(" ", m.shaderKeywords.OrderBy(k => k, StringComparer.Ordinal))}";
        }
    }
}

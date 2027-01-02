#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What moves or glows by itself in a run on the scene data (T-417), for the eye only: it reads the rules, never calls them, and has no
    /// colliders. How everything moves is in classes without Unity, tested by <c>dotnet test rules</c>; "Reduce flashing" is asked for in every frame.
    /// </summary>
    [DefaultExecutionOrder(200)] // the cards turn to the camera after PlayerView has put it
    public sealed class SceneEffects : MonoBehaviour
    {
        private const int CloudPuffs = 24;
        private const double CloudSeconds = 1.5, CloudM = 1.4;

        private readonly List<CasualtyView?> _casualties = new List<CasualtyView?>();
        private readonly List<FireView?> _fires = new List<FireView?>();
        private readonly List<SceneCards.Card> _cloud = new List<SceneCards.Card>();
        private Transform _horn = null!;
        private double _cloudTime = double.MaxValue;
        private PlayerView? _player;
        private SceneRun _run = null!;
        private SceneCards _cards = null!;
        private double _time;

        /// <summary>The effects of a run under a new object "Effects".</summary>
        public static SceneEffects Build(SceneRun run, SceneLooks looks, SceneCards cards, Transform parent)
        {
            var root = SceneView.Holder("Effects", parent);
            var effects = root.gameObject.AddComponent<SceneEffects>();
            effects._run = run;
            effects._cards = cards;
            foreach (var station in run.Stations)
            {
                effects._casualties.Add(station.Station.Casualty ? new CasualtyView(run.File.Casualty, station, root, cards) : null);
                effects._fires.Add(station.Station.Fire is { } fire ? new FireView(fire, station, root, cards) : null);
            }
            var colours = run.File.Stations.Values.Select(s => s.Fire).First(f => f != null)!.Colours;
            effects.Fall = new FallView(colours.Select(SceneLooks.Colour).ToList(), root, cards, looks);
            effects.Emergency = new EmergencyView(run, root, cards, looks);
            effects._horn = SceneView.Holder("Extinguisher cloud", root);
            for (var i = 0; i < CloudPuffs; i++)
            {
                effects._cloud.Add(cards.Make($"Puff {i + 1}", effects._horn, SceneLooks.TranslucentResource, cards.Spot));
            }
            return effects;
        }

        /// <summary>The casualty of a station (C10), or null.</summary>
        public CasualtyView? Casualty(int station) => _casualties[station];

        /// <summary>The fire of a station (C11), or null.</summary>
        public FireView? Fire(int station) => _fires[station];

        /// <summary>The arc and the flames on a worker who falls.</summary>
        public FallView Fall { get; private set; } = null!;

        /// <summary>What an emergency shows.</summary>
        public EmergencyView Emergency { get; private set; } = null!;

        /// <summary>Where the extinguisher in the player's hand sprays from (<see cref="IPlayerRig.SprayFrom"/>); null, or null from it: in front of the body.</summary>
        public System.Func<Vector3?>? SprayFrom { get; set; }

        /// <summary>The player whose falls are shown.</summary>
        public void Follow(PlayerView player)
        {
            _player = player;
            Shade = player.Model != null && player.ModelFromGlb ? new PersonShade(player.Model, transform, _cards) : null;
        }

        /// <summary>The dark spots under the worker's shoes, or under the body on the ground (T-483); null without the model.</summary>
        public PersonShade? Shade { get; private set; }

        /// <summary>The rules' event <c>effect</c>: a step on <paramref name="target"/> is done. The fire goes out under the extinguisher's cloud.</summary>
        public void Done(int station, string target)
        {
            var burnt = _fires[station]?.Burns ?? false;
            _fires[station]?.Done(target);
            if (burnt && !_fires[station]!.Burns && _player != null)
            {
                var hand = SprayFrom?.Invoke()
                    ?? _player.transform.TransformPoint(new Vector3(0.2f, 1.1f, 0.3f));
                _horn.position = hand;
                _horn.rotation = Quaternion.LookRotation(SceneView.ToUnity(SceneAxes.Point(_run.Stations[station].TargetPoint(target))) - hand);
                _cloudTime = 0;
            }
        }

        /// <summary>A lamp that throws no shadows, off at first.</summary>
        public static Light PointLight(string name, Transform parent, Color colour, float rangeM)
        {
            var light = SceneView.Holder(name, parent).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.range = rangeM;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        /// <summary>After the rules' event <c>effect</c> at a station.</summary>
        public void Refresh(int station)
        {
            if (_run.Stations[station].Parts.Select(p => p.CasualtyPose).FirstOrDefault(p => p != null) is { } pose)
            {
                _casualties[station]?.Motion.Go(pose);
            }
        }

        /// <summary>Moves everything on by <paramref name="dt"/> seconds; tests call it directly.</summary>
        public void Show(float dt, bool reduced)
        {
            _time += dt;
            foreach (var casualty in _casualties)
            {
                casualty?.Show(dt, _time, reduced);
            }
            foreach (var fire in _fires)
            {
                fire?.Show(_time, reduced);
            }
            Emergency.Show(dt, _time);
            if (_cloudTime > 10)
            {
                return;
            }
            _cloudTime += dt;
            for (var i = 0; i < _cloud.Count; i++)
            {
                var puff = ParticleMotion.Spray(i, _cloud.Count, _cloudTime, CloudSeconds, CloudM);
                _cloud[i].Smoke(puff, new Vector3((float)puff.X, (float)puff.Y, (float)puff.Z), 1, Cloud, 1);
            }
        }

        private static readonly Color Cloud = SceneLooks.Colour("#f2f6fa");

        /// <summary>Seconds that the effects have run: a pause or an open panel holds fire, smoke and sparks, as it holds the rules.</summary>
        public double Seconds => _time;

        private void Update() => Show(SceneView.PlaySeconds, ElectrocutionPanel.ReduceFlash);

        private void LateUpdate()
        {
            Shade?.Follow(); // after the clips, the fall and WorkerView
            foreach (var casualty in _casualties)
            {
                casualty?.Shade?.Follow();
            }
            var eye = Camera.main;
            if (eye != null)
            {
                if (_player != null)
                {
                    Fall.Show(_player, eye.transform, ElectrocutionPanel.ReduceFlash);
                }
                _cards.Face(eye.transform);
            }
        }

        private void OnDestroy()
        {
            foreach (var casualty in _casualties)
            {
                casualty?.Dispose();
            }
            Fall.Dispose();
            Emergency.Dispose();
        }
    }
}

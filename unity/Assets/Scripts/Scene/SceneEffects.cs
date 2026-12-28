#nullable enable

using System.Collections.Generic;
using System.Linq;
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
        private readonly List<CasualtyView?> _casualties = new List<CasualtyView?>();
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
            }
            return effects;
        }

        /// <summary>The casualty of a station (C10), or null.</summary>
        public CasualtyView? Casualty(int station) => _casualties[station];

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
        }

        private void Update() => Show(Time.deltaTime, ElectrocutionPanel.ReduceFlash);

        private void LateUpdate()
        {
            var eye = Camera.main;
            if (eye != null)
            {
                _cards.Face(eye.transform);
            }
        }

        private void OnDestroy()
        {
            foreach (var casualty in _casualties)
            {
                casualty?.Dispose();
            }
        }
    }
}

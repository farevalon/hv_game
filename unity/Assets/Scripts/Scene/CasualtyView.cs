#nullable enable

using System;
using System.Collections.Generic;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The casualty of C10 (T-417) as version 3's <c>CasualtyEffect</c>: the worker's model with one fist on the busbar, a fine tremor and
    /// small sparks until the supply is off, then the poses of the first aid (<see cref="CasualtyMotion"/>, <see cref="CasualtyRig"/>).
    /// </summary>
    public sealed class CasualtyView : IDisposable
    {
        private const float SparkM = 0.03f, FlashM = 0.09f; // the outer half of the soft spot is nearly clear
        private static readonly Color Warm = SceneLooks.Colour("#fff3a0"), Hot = SceneLooks.Colour("#ff8a1a");

        private readonly Transform _figure;
        private readonly CasualtyRig? _rig;
        private readonly List<SceneCards.Card> _sparks = new List<SceneCards.Card>();
        private readonly SceneCards.Card _flash;
        private (CasualtyState State, float Share)? _posed;

        /// <summary>The casualty of <paramref name="station"/>, stuck to the busbar.</summary>
        public CasualtyView(SceneCasualty casualty, StationScene station, Transform parent, SceneCards cards)
        {
            var root = SceneView.Holder("Casualty", parent);
            SceneView.Put(root, station.Pose.Of(new ScenePose(casualty.At)));
            Motion = new CasualtyMotion(casualty, new System.Random());
            _figure = SceneView.Holder("Figure", root);
            Worker = WorkerFigure.Load(_figure);
            if (Worker != null)
            {
                Worker.Paint(CasualtyRig.Paint);
                Shade = new PersonShade(Worker.Model, root, cards);
                try
                {
                    _rig = new CasualtyRig(casualty, Worker.Bones);
                }
                catch (ArgumentException error)
                {
                    Debug.LogError($"[Scene] {error.Message}: the casualty has no pose");
                }
            }
            var sparks = SceneView.Holder("Sparks", root);
            sparks.localPosition = SceneView.ToUnity(SceneAxes.Point(casualty.Contact));
            for (var i = 0; i < SparkBursts.Max; i++)
            {
                _sparks.Add(cards.Make($"Spark {i + 1}", sparks, SceneLooks.LettersResource, cards.Spot));
            }
            _flash = cards.Make("Flash", sparks, SceneLooks.LettersResource, cards.Spot);
            _flash.Put(Vector3.zero, FlashM, FlashM);
            SceneLooks.Shine(_flash.Material, SceneLooks.Colour("#fff1b0"));
            Show(0, 0, false);
        }

        /// <summary>The dark spots where it touches the ground (T-483), or null without the model.</summary>
        public PersonShade? Shade { get; }

        /// <summary>What it does.</summary>
        public CasualtyMotion Motion { get; }

        /// <summary>The model, or null if it is missing.</summary>
        public WorkerFigure? Worker { get; }

        /// <summary>The number of sparks that are seen.</summary>
        public int Sparks { get; private set; }

        /// <summary>One frame of <paramref name="dt"/> seconds at <paramref name="time"/>.</summary>
        public void Show(float dt, double time, bool reduced)
        {
            Motion.Update(dt, time, reduced);
            _figure.localPosition = new Vector3((float)Motion.ShakeX, 0, 0);
            _figure.localRotation = Quaternion.Euler(0, 0, (float)Motion.ShakeRoll * Mathf.Rad2Deg);
            if (_rig != null && _posed != (Motion.State, Motion.Share)) // a still casualty costs nothing
            {
                _posed = (Motion.State, Motion.Share);
                _rig.Show(Motion.State, Motion.Share);
                Worker!.Pose(_rig);
            }
            var sparks = Motion.Sparks;
            _flash.Shown = sparks.Flash;
            Sparks = sparks.Visible ? sparks.Count : 0;
            for (var i = 0; i < _sparks.Count; i++)
            {
                _sparks[i].Shown = i < Sparks;
                if (i < Sparks)
                {
                    var p = sparks.Positions[i];
                    _sparks[i].Put(new Vector3(p.X, p.Y, -p.Z), SparkM, SparkM);
                    SceneLooks.Shine(_sparks[i].Material, Color.Lerp(Warm, Hot, sparks.Warmth[i]), (float)sparks.Opacity);
                }
            }
        }

        /// <summary>Destroys its materials.</summary>
        public void Dispose() => Worker?.Dispose();
    }
}

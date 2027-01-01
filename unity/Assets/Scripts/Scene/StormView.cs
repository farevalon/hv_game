#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// Shows an active thunderstorm in the scene of its run (T-450) from its <see cref="StormShow"/>, which the panels advance: the sky, light and haze that
    /// darken, the rain, the wet ground, the lightning in and between the clouds, the van, and the clearing sky half an hour later, which comes while the
    /// view is black. Display only: it reads the rules' phase and changes no rule. Lightning never comes near people or equipment.
    /// </summary>
    [DefaultExecutionOrder(105)] // after GameRunner's panels, which advance the storm
    public sealed class StormView : MonoBehaviour
    {
        /// <summary>Drops below dark clouds have this share of the day's light.</summary>
        public const float RainLight = 0.62f;

        private const int BehindVolcano = 410; // of what is see-through: after the sky, before the volcano

        private static readonly int Flash = Shader.PropertyToID("_Flash");

        private readonly List<MeshRenderer?> _lines = new List<MeshRenderer?>();
        private readonly List<Object> _made = new List<Object>();
        private SceneView _view = null!;
        private Atmosphere _far = null!, _near = null!;
        private Material? _bolt;
        private PlayerView? _player;
        private bool _passed;

        /// <summary>The storm now; <c>DesktopUi</c> advances it.</summary>
        public StormShow Show { get; private set; } = null!;

        /// <summary>The van.</summary>
        public VanView Van { get; private set; } = null!;

        /// <summary>Its skies are painted.</summary>
        public bool Ready => _view.Atmosphere.Ready;

        /// <summary>The number of the line of lightning that is seen, or -1.</summary>
        public int Line => _lines.FindIndex(l => l != null && l.enabled);

        /// <summary>The storm of <paramref name="view"/>'s run with the van <paramref name="shelter"/> under a new object "Storm".</summary>
        internal static StormView Build(SceneView view, Shelter shelter, SceneLooks looks, Transform parent)
        {
            var storm = SceneView.Holder("Storm", parent).gameObject.AddComponent<StormView>();
            var (game, light) = (view.Run.Game, view.Run.File.Light);
            storm._view = view;
            (storm._far, storm._near) = (Atmosphere.Storm("distant", light), Atmosphere.Storm("near", light));
            storm.Show = StormShow.Of(game)!;
            storm._passed = game.StormPhase == "passed"; // a route without a gap for the storm: it has passed before the run begins
            storm.Van = VanView.Build(shelter, looks, storm.transform);
            view.Heat.Add(storm.Van.gameObject, HeatKind.Unloaded); // parked, its engine cold: as warm as the air
            view.Heat.Storm = () => (storm.Show.Rain, storm.Show.Wet);
            if (!storm._passed)
            {
                storm.Lines(looks);
                view.Falling!.Strength = () => storm.Show.Rain;
                view.Falling.GoesOn = () => storm.Show.Inside;
                view.Falling.Light = RainLight;
                view.Soak(0);
            }
            return storm;
        }

        /// <summary>The player, who is not to be seen in the van.</summary>
        public void Follow(PlayerView player) => _player = player;

        private void Lines(SceneLooks looks)
        {
            _bolt = looks.Own("Lightning", SceneLooks.LightningResource);
            if (_bolt != null)
            {
                _bolt.renderQueue -= BehindVolcano;
            }
            foreach (var strike in StormStrike.All)
            {
                if (strike.Lines.Count == 0)
                {
                    _lines.Add(null);
                    continue;
                }
                var mesh = SceneView.ToMesh("Lightning", strike.Ribbons());
                mesh.bounds = new Bounds(Vector3.zero, 1000 * Vector3.one); // the shader puts it around the camera: never cull it
                _made.Add(mesh);
                var renderer = SceneView.Renderer("Lightning", transform, mesh);
                renderer.sharedMaterial = _bolt;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                _lines.Add(renderer);
            }
        }

        private void Update() => Tick(DesktopSettings.Current.ReduceFlash);

        /// <summary>Shows <see cref="Show"/> as it is now; with "Reduce flashing" there are no lines of lightning, only the one slow glow.</summary>
        internal void Tick(bool reduced)
        {
            Van.Lamps = Show.Shown is "near" or "sheltered";
            Van.Lived = Show.Inside;
            if (_player != null)
            {
                _player.Hidden = Show.Inside; // the worker sits in the van
            }
            if (_passed)
            {
                return;
            }
            if (Show.Shown == "passed")
            {
                Clear();
                return;
            }
            var (light, strike) = (Show.Light, Show.Strike);
            var place = StormStrike.Of(strike);
            _view.Atmosphere.Darken(Show.Near, light, StormStrike.Towards(place.AzimuthDeg, place.UpDeg));
            if (_bolt != null)
            {
                _bolt.SetFloat(Flash, (float)light);
            }
            for (var i = 0; i < _lines.Count; i++)
            {
                if (_lines[i] is { } line)
                {
                    line.enabled = light > 0 && !reduced && strike >= 0 && i == strike % _lines.Count;
                }
            }
            double Between(double far, double near) => far + (near - far) * Show.Near;
            _view.Volcano.Weather(Between(_far.VolcanoGone, _near.VolcanoGone), Between(_far.VolcanoLight, _near.VolcanoLight) / _view.Volcano.Air.VolcanoLight);
            _view.Soak(Show.Wet);
        }

        // Half an hour later: the clearing sky and the sun on the wet ground (the look after a thunderstorm).
        private void Clear()
        {
            _passed = true;
            foreach (var line in _lines.OfType<MeshRenderer>())
            {
                line.enabled = false;
            }
            _view.Falling!.Dry();
            _view.Atmosphere.Clear();
            _view.Volcano.Weather(_view.Volcano.Air.VolcanoGone, 1);
            _view.Soak(Show.Wet);
            if (_player != null && !Headset.Is) // out of the van: the way back into the site, not the closed doors; in a headset nothing turns the view
            {
                var player = _player.Player;
                player.Teleport(player.FeetX, player.FeetZ, PlayerMotion.YawTowards(-player.FeetX, -player.FeetZ));
            }
        }

        private void OnDestroy()
        {
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }
    }
}

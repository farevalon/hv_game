#nullable enable

using System;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The kiosk's displays in the scene (T-418): the SCADA diagram on its screen, drawn into a texture when the rules' model
    /// or the blink changes, and the alarm lamp that blinks red while the emergency runs, both on the one
    /// <see cref="AlarmBlink"/> clock. The screen and the lamp are the scene's (<see cref="IDesktopWorld"/>).
    /// </summary>
    internal sealed class KioskScreen : IDisposable
    {
        private const float Interval = 0.25f; // the model is looked at four times a second

        private readonly GameObject? _host;
        private readonly PanelSettings? _settings;
        private readonly Renderer? _screen, _lamp;
        private readonly Material? _screenBefore, _lampBefore;
        private readonly Material? _picture, _lampOn;
        private float _next;
        private bool _bright;

        /// <summary>The displays of <paramref name="world"/>; <paramref name="settings"/> is the panel settings to copy the theme from.</summary>
        public KioskScreen(IDesktopWorld world, PanelSettings? settings)
        {
            _screen = world.ScadaScreen;
            _lamp = world.AlarmLamp;
            if (_lamp != null)
            {
                _lampBefore = _lamp.sharedMaterial;
                _lampOn = Copy(PictogramView.InkOf(Palette.ScadaInk["alert"]));
            }
            if (_screen == null || settings == null)
            {
                return;
            }
            Texture = new RenderTexture(ScadaDrawing.ScreenWidth, ScadaDrawing.ScreenHeight, 24) { name = "SCADA screen" };
            _settings = UnityEngine.Object.Instantiate(settings);
            _settings.name = "SCADA screen";
            _settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _settings.scale = 1;
            _settings.targetTexture = Texture;
            _settings.clearColor = true;
            _host = new GameObject("SCADA screen panel");
            _host.SetActive(false); // the document reads its settings when it wakes up
            var document = _host.AddComponent<UIDocument>();
            document.panelSettings = _settings;
            _host.SetActive(true);
            var root = document.rootVisualElement;
            root.style.flexGrow = 1;
            Diagram.style.flexGrow = 1;
            root.Add(Diagram);
            _screenBefore = _screen.sharedMaterial;
            _picture = Copy(Color.white);
            if (_picture != null)
            {
                _picture.mainTexture = Texture;
                _picture.mainTextureScale = Vector2.one;
                _screen.sharedMaterial = _picture;
            }
        }

        /// <summary>The picture on the screen, 1024 x 440, or null without a screen.</summary>
        public RenderTexture? Texture { get; }

        /// <summary>The diagram on the screen.</summary>
        public ScadaDiagram Diagram { get; } = new ScadaDiagram();

        /// <summary>The lamp is lit.</summary>
        public bool LampLit { get; private set; }

        /// <summary>Each frame: <paramref name="bright"/> is the blink's bright half, <paramref name="alarm"/> the running emergency.</summary>
        public void Tick(HvGame.Rules.Game game, float dt, bool bright, bool alarm)
        {
            var lit = alarm && bright;
            if (lit != LampLit && _lamp != null && _lampOn != null)
            {
                _lamp.sharedMaterial = lit ? _lampOn : _lampBefore;
            }
            LampLit = lit;
            _next -= dt;
            if (_host == null || (_next > 0 && bright == _bright))
            {
                return;
            }
            (_next, _bright) = (Interval, bright);
            Diagram.Show(Scada.Model(game), bright);
        }

        // The greybox material is in every build; a shader of its own could be stripped (CLAUDE.md, T-260).
        private static Material? Copy(Color colour) =>
            SiteBuilder.MaterialFor(colour, new System.Collections.Generic.Dictionary<Color32, Material>());

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_screen != null && _screenBefore != null)
            {
                _screen.sharedMaterial = _screenBefore;
            }
            if (_lamp != null && _lampBefore != null)
            {
                _lamp.sharedMaterial = _lampBefore;
            }
            foreach (var made in new UnityEngine.Object?[] { _host, _settings, _picture, _lampOn, Texture })
            {
                if (made != null)
                {
                    SiteBuilder.DestroyNow(made);
                }
            }
        }
    }
}

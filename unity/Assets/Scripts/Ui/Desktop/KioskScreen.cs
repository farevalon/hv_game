#nullable enable

using System;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.Rendering;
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
        private readonly Renderer? _screen;
        private readonly GameObject? _lamp;
        private readonly Material? _screenBefore, _picture;
        private float _next;
        private bool _bright;

        /// <summary>The displays of <paramref name="world"/>; <paramref name="settings"/> is the panel settings to copy the theme from.</summary>
        public KioskScreen(IDesktopWorld world, PanelSettings? settings)
        {
            _screen = world.ScadaScreen;
            _lamp = world.LampLight;
            if (_screen == null || settings == null || !Draws(SystemInfo.graphicsDeviceType))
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
            _picture = GlowMaterial.Of(Texture, Color.white);
            if (_picture != null)
            {
                _screen.sharedMaterial = _picture;
                _screen.enabled = true;
            }
        }

        /// <summary>
        /// A picture can be drawn. Not without a graphics device (<c>-nographics</c>, the smoke test): nobody sees it, and Unity
        /// repaints a panel with a target texture there all the same, though never the panel of the screen. The material of the
        /// default font has no texture then, so UI Toolkit throws in every frame (<c>TextUtilities.GetTextCoreSettingsForElement</c>).
        /// </summary>
        internal static bool Draws(GraphicsDeviceType device) => device != GraphicsDeviceType.Null;

        /// <summary>The picture on the screen, 1024 x 440, or null without a screen or a graphics device.</summary>
        public RenderTexture? Texture { get; }

        /// <summary>The diagram on the screen.</summary>
        public ScadaDiagram Diagram { get; } = new ScadaDiagram();

        /// <summary>The lamp is lit.</summary>
        public bool LampLit { get; private set; }

        /// <summary>Each frame: <paramref name="bright"/> is the blink's bright half, <paramref name="alarm"/> the running emergency.</summary>
        public void Tick(HvGame.Rules.Game game, float dt, bool bright, bool alarm)
        {
            var lit = alarm && bright;
            if (lit != LampLit && _lamp != null)
            {
                _lamp.SetActive(lit);
            }
            LampLit = lit;
            _next -= dt;
            if (_host == null || (_next > 0 && bright == _bright))
            {
                return;
            }
            (_next, _bright) = (Interval, bright);
            Diagram.Show(Scada.Model(game), bright, !game.Started);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_screen != null && _screenBefore != null)
            {
                _screen.sharedMaterial = _screenBefore;
            }
            foreach (var made in new UnityEngine.Object?[] { _host, _settings, _picture, Texture })
            {
                if (made != null)
                {
                    SiteBuilder.DestroyNow(made);
                }
            }
        }
    }
}

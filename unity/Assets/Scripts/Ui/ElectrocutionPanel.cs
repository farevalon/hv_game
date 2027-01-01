#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The electrocution overlay (T-91), like hud.js' flash and fader and main.js' messages for the emergency, the
    /// outage: a full-screen flash on <c>electrocuted</c> following
    /// <see cref="FlashSchedule.Opacity"/> (white-blue strobe at most 2.5 flashes a second, or with "Reduce flashing"
    /// one steady red fade), a fade to black at the end of the death sequence and back in after the respawn, and a
    /// banner with the emergency's alarm (main.js composes it; it is not a rules <c>say</c>). The rules' messages
    /// (electrocution, outage, route time-out, ...) show once, on the <see cref="MessagePanel"/>'s line (T-95). Timing comes from the rules (<c>Game.DeathTime</c>), so a paused sequence
    /// pauses the flash too. Never open; display only. Attaching it also adds the <see cref="DeathSequence"/> (freeze,
    /// respawn teleport, target refresh and push-out). Registered in <see cref="GamePanelRegistry"/> (HUD container).
    /// </summary>
    public sealed class ElectrocutionPanel : IGamePanel
    {
        /// <summary>The strobe's colour (hud.js <c>flashColour(false)</c>: rgba(225, 240, 255, 0.85)).</summary>
        public static readonly Color StrobeColour = new Color32(225, 240, 255, 217);

        /// <summary>The steady fade's colour: the palette's <c>fill-danger</c> #B34700 (flash.js <c>flashColour(true)</c>).</summary>
        public static readonly Color ReducedColour = new Color32(0xB3, 0x47, 0x00, 0xFF);

        private readonly bool _desktop;
        private GameRunner? _runner;
        private VisualElement? _root;
        private VisualElement? _flash;
        private VisualElement? _fade;
        private Label? _banner;
        private double _bannerTime;
        private double _fadeIn;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private bool _bannerShown;

        private static bool? _reduceFlash;

        /// <summary>
        /// "Reduce flashing" (<see cref="FlashSchedule.ReduceFlashKey"/> in <see cref="DesktopSettings.Store"/>, "on"/"off"; default off). Read
        /// from there once and cached (Tick reads it every frame); the pause screen's checkbox sets it (T-96).
        /// </summary>
        public static bool ReduceFlash
        {
            get => _reduceFlash ??= FlashSchedule.ChooseReduceFlash(DesktopSettings.Store.Get(FlashSchedule.ReduceFlashKey));
            set
            {
                _reduceFlash = value;
                DesktopSettings.Store.Set(FlashSchedule.ReduceFlashKey, value ? "on" : "off");
            }
        }

        /// <summary>Drops the cached setting: the next read goes to PlayerPrefs again (tests that edit PlayerPrefs).</summary>
        public static void ForgetReduceFlash() => _reduceFlash = null;

        // Domain reload is off: read PlayerPrefs again in a new play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _reduceFlash = null;

        /// <summary>
        /// The overlay; with <paramref name="desktop"/> (T-418) without the banner, as the message line shows the alarm, and
        /// without the strobe while clothes burn: that is no electric arc.
        /// </summary>
        public ElectrocutionPanel(bool desktop = false) => _desktop = desktop;

        /// <summary>The scene side of the death sequence (null before <see cref="Attach"/>).</summary>
        public DeathSequence? Sequence { get; private set; }

        /// <summary>Current flash opacity, 0..1 (the schedule, before the colour's own alpha).</summary>
        public float FlashOpacity { get; private set; }

        /// <summary>The flash's colour now, with its opacity.</summary>
        public Color Flash { get; private set; }

        /// <summary>Current black overlay opacity, 0..1.</summary>
        public float FadeOpacity { get; private set; }

        /// <summary>The banner text ("" when hidden).</summary>
        public string Banner => _banner != null && _bannerShown ? _banner.text : "";

        /// <inheritdoc />
        public bool Open => false;

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _root = Layer("electrocution-root");
            _fade = Layer("electrocution-fade");
            _fade.style.backgroundColor = Color.black;
            _flash = Layer("electrocution-flash");
            _banner = new Label { name = "electrocution-banner", pickingMode = PickingMode.Ignore };
            var s = _banner.style;
            s.position = Position.Absolute;
            s.top = new Length(18, LengthUnit.Percent);
            s.left = new Length(15, LengthUnit.Percent);
            s.right = new Length(15, LengthUnit.Percent);
            s.backgroundColor = ReducedColour; // fill-danger, white text (docs/unity-ui.md contrast table)
            s.color = Color.white;
            s.fontSize = 22;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.whiteSpace = WhiteSpace.Normal;
            s.paddingTop = s.paddingBottom = 10;
            s.paddingLeft = s.paddingRight = 16;
            s.display = DisplayStyle.None;
            if (_desktop)
            {
                PanelFonts.OnDark(_banner, bold: true);
            }
            _root.Add(_fade);
            _root.Add(_flash);
            _root.Add(_banner);
            container.Add(_root); // the container holds other panels' elements: add, never clear

            var events = runner.Events;
            _subscriptions.Add(events.On(GameEventNames.Respawn, _ => _fadeIn = FlashSchedule.DeathFadeSeconds));
            _subscriptions.Add(events.On(GameEventNames.Emergency, e =>
            {
                // main.js: `${kase.alarm} Go to the control kiosk: ${Math.round(seconds)} s.` for 7 s.
                if (!_desktop && e.Arg<Case>(0) is Emergency emergency)
                {
                    var seconds = Math.Floor(Convert.ToDouble(e.Args[1], CultureInfo.InvariantCulture) + 0.5);
                    Show($"{emergency.Alarm} Go to the control kiosk: {seconds.ToString(CultureInfo.InvariantCulture)} s.", 7);
                }
            }));
            Sequence = DeathSequence.For(runner);
            Tick(0);
        }

        private static VisualElement Layer(string name)
        {
            var layer = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0;
            return layer;
        }

        private void Show(string text, double seconds)
        {
            if (_banner == null)
            {
                return;
            }
            _banner.text = text;
            _banner.style.display = DisplayStyle.Flex;
            _bannerShown = true;
            _bannerTime = seconds;
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var game = _runner != null ? _runner.Game : null;
            if (game == null || _flash == null || _fade == null || _banner == null)
            {
                return;
            }
            var reduced = ReduceFlash;
            // Seconds into the death sequence, from the rules' countdown (0 when not dying).
            var elapsed = game.Dying ? HvGame.Rules.Game.DeathSeconds - game.DeathTime : -1;
            FlashOpacity = (float)FlashSchedule.Opacity(_desktop && game.Burning ? -1 : elapsed, reduced);
            var colour = reduced ? ReducedColour : StrobeColour;
            colour.a *= FlashOpacity;
            Flash = colour;
            _flash.style.backgroundColor = colour;
            _flash.style.display = FlashOpacity > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            if (game.Dying)
            {
                FadeOpacity = (float)FlashSchedule.DeathFade(elapsed, HvGame.Rules.Game.DeathSeconds);
            }
            else if (game.GameOver)
            {
                FadeOpacity = 1; // the last sequence ended in black; the report (T-96) comes on top
            }
            else
            {
                _fadeIn = Math.Max(0, _fadeIn - dt);
                FadeOpacity = (float)FlashSchedule.FadeIn(_fadeIn);
            }
            _fade.style.opacity = FadeOpacity;
            _fade.style.display = FadeOpacity > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;

            if (_bannerTime > 0 && (_bannerTime -= dt) <= 0)
            {
                _banner.style.display = DisplayStyle.None;
                _bannerShown = false;
            }
        }

        /// <inheritdoc />
        public void Detach()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            _root?.RemoveFromHierarchy();
            _root = _flash = _fade = null;
            _banner = null;
            _runner = null;
        }
    }
}

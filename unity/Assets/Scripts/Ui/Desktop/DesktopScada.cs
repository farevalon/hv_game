#nullable enable

using System;
using HvGame.Rules;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>The full view of the kiosk's SCADA screen: the diagram as on the screen, and below it the same in words.</summary>
    internal sealed class DesktopScada : DesktopDialog
    {
        private readonly ScadaScreen _words = new ScadaScreen();
        private readonly Button _close;
        private string _key = "";

        /// <summary>The hidden view. Close stays while the view changes, so a click on it is never lost.</summary>
        public DesktopScada(Action closed) : base("desktop-scada", 84, 94)
        {
            Diagram.In(Scroll);
            Diagram.style.height = 470;
            Diagram.style.flexShrink = 0;
            _words.In(Scroll);
            _close = Dt.Button("scada-close", "Close (E or Esc)", closed).In(Footer);
        }

        /// <summary>The single-line diagram.</summary>
        public ScadaDiagram Diagram { get; } = new ScadaDiagram();

        /// <summary>Shows <paramref name="model"/>; <paramref name="bright"/> is the blink's bright half.</summary>
        public void Show(ScadaModel model, bool bright)
        {
            if (!Shown)
            {
                Dt.Show(this, true);
                FocusSoon(_close);
            }
            Diagram.Show(model, bright);
            var view = ScadaView.Of(model);
            if (view.Key != _key)
            {
                _key = view.Key;
                _words.Show(view);
            }
            _words.Blink(bright);
        }
    }
}

#nullable enable

using System;
using HvGame.Rules;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>The full view of the kiosk's SCADA screen: the picture of the screen, once and without scrolling (T-437).</summary>
    internal sealed class DesktopScada : DesktopDialog
    {
        private readonly Button _close;

        /// <summary>The hidden view. Close stays while the view changes, so a click on it is never lost.</summary>
        public DesktopScada(Action closed) : base("desktop-scada", 84, 94)
        {
            Fill(Diagram);
            _close = Dt.Button("scada-close", "Close (E or Esc)", closed).In(Footer);
        }

        /// <summary>The single-line diagram.</summary>
        public ScadaDiagram Diagram { get; } = new ScadaDiagram();

        /// <summary>Shows <paramref name="model"/>; <paramref name="bright"/> is the blink's bright half, <paramref name="choosing"/>: no station is started.</summary>
        public void Show(ScadaModel model, bool bright, bool choosing = false)
        {
            if (!Shown)
            {
                Dt.Show(this, true);
                FocusSoon(_close);
            }
            Diagram.Show(model, bright, choosing);
        }
    }
}

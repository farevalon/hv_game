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
            if (Headset.Is) // its board is farther away than a screen: the card fills it, and no letters are smaller than a degree (T-531)
            {
                Diagram.LeastText = XrBoards.ScadaText;
                (Card.style.width, Card.style.height) = (Length.Percent(98), Length.Percent(98));
            }
            Fill(Diagram);
            _close = Dt.Button("scada-close", Wording.Of("Close (E or Esc)"), closed).In(Footer);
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

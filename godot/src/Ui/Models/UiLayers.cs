#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Ui
{
    /// <summary>The layers of the run's UI, one Control each under <c>UiRoot</c>.</summary>
    public enum UiLayer
    {
        /// <summary>The electrocution flash and the black death fade.</summary>
        ElectrocutionOverlay,

        /// <summary>The crosshair and the prompt at the bottom.</summary>
        Aim,

        /// <summary>The task panel (left sidebar).</summary>
        TaskPanel,

        /// <summary>The HUD (legend, status, distance meter).</summary>
        Hud,

        /// <summary>The live viewfinder of the thermographic camera in hand (C12).</summary>
        Viewfinder,

        /// <summary>The message line.</summary>
        MessageLine,

        /// <summary>The dimmed view behind an open dialog (style.css <c>.overlay</c>).</summary>
        Backdrop,

        /// <summary>The start screen.</summary>
        Start,

        /// <summary>The inventory.</summary>
        Inventory,

        /// <summary>The question card.</summary>
        Question,

        /// <summary>The SCADA full view.</summary>
        Scada,

        /// <summary>The case summary.</summary>
        Summary,

        /// <summary>The final report.</summary>
        Report,

        /// <summary>The pause and help screen.</summary>
        Pause,
    }

    /// <summary>
    /// The drawing order of the UI's layers, back to front (Godot draws later children on top). The electrocution
    /// overlay is the backmost layer, over the world only, as hud.js's fader (renderOrder 999: "under the message and
    /// legend, over the scene"): the black that stays after a game over never covers the report, the HUD or the message
    /// line, and a dialog opened during the sequence (pause) is drawn over the flash. Pure, so a test checks the order.
    /// </summary>
    public static class UiLayers
    {
        /// <summary>The layers back to front.</summary>
        public static IReadOnlyList<UiLayer> Order { get; } = new[]
        {
            UiLayer.ElectrocutionOverlay, UiLayer.Aim, UiLayer.TaskPanel, UiLayer.Hud, UiLayer.Viewfinder, UiLayer.MessageLine, UiLayer.Backdrop,
            UiLayer.Start, UiLayer.Inventory, UiLayer.Question, UiLayer.Scada, UiLayer.Summary, UiLayer.Report, UiLayer.Pause,
        };

        /// <summary>The layer of <paramref name="dialog"/>'s panel (<see cref="Dialog.None"/>: the HUD).</summary>
        public static UiLayer Of(Dialog dialog) => dialog switch
        {
            Dialog.Start => UiLayer.Start,
            Dialog.Inventory => UiLayer.Inventory,
            Dialog.Question => UiLayer.Question,
            Dialog.Scada => UiLayer.Scada,
            Dialog.Summary => UiLayer.Summary,
            Dialog.Report => UiLayer.Report,
            Dialog.Pause => UiLayer.Pause,
            Dialog.None => UiLayer.Hud,
            _ => throw new ArgumentOutOfRangeException(nameof(dialog), dialog, null),
        };

        /// <summary>The position of <paramref name="layer"/> back to front (0 = backmost).</summary>
        public static int Depth(UiLayer layer)
        {
            for (var i = 0; i < Order.Count; i++)
            {
                if (Order[i] == layer)
                {
                    return i;
                }
            }
            throw new ArgumentOutOfRangeException(nameof(layer), layer, null);
        }
    }
}

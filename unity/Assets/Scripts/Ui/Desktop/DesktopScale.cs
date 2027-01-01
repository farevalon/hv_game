#nullable enable

using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The size of the desktop version's panels (T-418): drawn for 1280 x 720, larger in a larger window, and never wider or
    /// higher than it. The panel settings are shared with version 2, so they change only in the running desktop player. In a headset the boards have a scale of their own
    /// (<see cref="XrPicture"/>), whatever the size of the window.
    /// </summary>
    internal static class DesktopScale
    {
        /// <summary>Sets it for <paramref name="settings"/>.</summary>
        public static void Apply(PanelSettings? settings)
        {
            if (settings == null || Application.isEditor || !DesktopApp.IsDesktop || Headset.Is)
            {
                return; // in the Editor this would change the asset on disk
            }
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(DesktopWindow.MinWidth, DesktopWindow.MinHeight);
            settings.screenMatchMode = PanelScreenMatchMode.Expand;
        }
    }
}

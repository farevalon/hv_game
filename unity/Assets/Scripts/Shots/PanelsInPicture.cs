#nullable enable

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// While it lives, the panels are drawn into a picture and laid out for its size, over what a camera has drawn there: they are drawn after LateUpdate, so
    /// draw the camera, wait a frame and save. For <see cref="DesktopPlaythrough"/> and <see cref="SceneShots"/>.
    /// </summary>
    internal sealed class PanelsInPicture : IDisposable
    {
        private readonly PanelSettings? _settings;
        private readonly bool _clear;

        /// <summary>The panels of <paramref name="panel"/>, if there are any, go into <paramref name="picture"/>.</summary>
        public PanelsInPicture(PanelRenderer? panel, RenderTexture picture)
        {
            _settings = panel != null ? panel.panelSettings : null;
            if (_settings != null)
            {
                _clear = _settings.clearColor;
                _settings.clearColor = false;
                _settings.targetTexture = picture;
            }
        }

        /// <summary>The panels belong to the window again.</summary>
        public void Dispose()
        {
            if (_settings != null)
            {
                _settings.targetTexture = null;
                _settings.clearColor = _clear;
            }
        }
    }
}

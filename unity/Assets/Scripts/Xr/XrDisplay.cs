#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace HvGame.Game
{
    /// <summary>
    /// The graphics choice in the headset (T-550), the counterpart of <see cref="DesktopDisplay"/>: the same quality levels with the values of <see cref="XrHeadset"/>
    /// for the picture of each eye. The renderer hands its scale and its samples to the headset. Changed only in the memory of the running program. It also draws each kind of
    /// material once behind the start screen (<see cref="MaterialWarmUp"/>): in a headset a picture that comes late is felt.
    /// </summary>
    internal sealed class XrDisplay : MonoBehaviour, IGraphicsTarget
    {
        private readonly List<XRDisplaySubsystem> _displays = new List<XRDisplaySubsystem>();
        private XRDisplaySubsystem? _display;

        // The headset's display starts some frames after the program, and may come anew. Unity draws without foveation until it is told otherwise.
        private void Update()
        {
            if (_display is { running: true })
            {
                return;
            }
            _display = null;
            SubsystemManager.GetSubsystems(_displays);
            foreach (var display in _displays)
            {
                if (display.running)
                {
                    _display = display;
                    display.foveatedRenderingLevel = XrHeadset.Foveation;
                    Debug.Log(FormattableString.Invariant($"[Display] foveation: {display.foveatedRenderingLevel:0.0} at most ({SystemInfo.foveatedRenderingCaps})"));
                    return;
                }
            }
        }

        // Before AfterSceneLoad, in which DesktopSettings hands over the stored choice.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateInApp()
        {
            if (Application.platform != RuntimePlatform.Android)
            {
                return;
            }
            Wording.InHeadset = true;
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                var go = new GameObject("XrDisplay");
                DontDestroyOnLoad(go);
                GraphicsChoice.Target = go.AddComponent<XrDisplay>();
                go.AddComponent<XrSpeedLog>();
                SceneManager.sceneLoaded += (scene, _) => MaterialWarmUp.Begin(go, scene);
            }
        }

        /// <inheritdoc/>
        public void Apply(QualityLevel quality, PictureResolution resolution)
        {
            var level = Array.IndexOf(QualitySettings.names, SceneQuality.Of(quality).Name);
            if (level < 0)
            {
                Debug.LogError($"[Display] the app has no quality level \"{SceneQuality.Of(quality).Name}\"");
            }
            else if (level != QualitySettings.GetQualityLevel())
            {
                QualitySettings.SetQualityLevel(level);
            }
            SceneQuality.Use(quality);
            if (SceneManager.GetActiveScene() is { isLoaded: true } scene)
            {
                MaterialWarmUp.Begin(gameObject, scene); // every quality has programs of its own
            }
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset pipeline)
            {
                (pipeline.renderScale, pipeline.msaaSampleCount) = ((float)XrHeadset.PictureScale(quality), XrHeadset.Msaa);
            }
            Debug.Log($"[Display] headset: {GraphicsQuality.NameOf(quality)}, {XrHeadset.PictureScale(quality):0.0} of the recommended picture, {XrHeadset.Msaa} samples");
        }
    }
}

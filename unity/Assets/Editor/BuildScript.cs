using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HvGame.Editor
{
    /// <summary>
    /// The WebGL build of version 2: menu <c>HV Game/Build WebGL</c>, or batchmode
    /// <c>-executeMethod HvGame.Editor.BuildScript.WebGL</c> (scripts/unity.py build, and GameCI's buildMethod in
    /// T-101). Output: <c>unity/Builds/WebGL</c> (gitignored). In batchmode a failed build exits with code 1.
    /// </summary>
    public static class BuildScript
    {
        /// <summary>Output folder, relative to the project.</summary>
        public const string OutputPath = "Builds/WebGL";

        /// <summary>WebGL template: Assets/WebGLTemplates/HvGame (Minimal's loader, full-window canvas).</summary>
        public const string Template = "PROJECT:HvGame";

        /// <summary>
        /// Build the scenes of the Build Settings for WebGL with the release settings of <see cref="ApplyWebSettings"/>.
        /// </summary>
        [MenuItem("HV Game/Build WebGL")]
        public static void WebGL()
        {
            BuildReport report = null;
            try
            {
                report = Build();
            }
            catch (Exception error)
            {
                Debug.LogError($"[BuildScript] WebGL build threw: {error}");
            }
            var ok = report != null && report.summary.result == BuildResult.Succeeded;
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(ok ? 0 : 1);
            }
        }

        /// <summary>Apply the web settings, build and log the result; returns the report.</summary>
        public static BuildReport Build()
        {
            ApplyWebSettings();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("no enabled scene in the Build Settings");
            }
            if (Directory.Exists(OutputPath))
            {
                Directory.Delete(OutputPath, true); // no stale files from an earlier build in the size check
            }
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildScript] WebGL build succeeded: {summary.outputPath}, {summary.totalSize} bytes, "
                    + $"{summary.totalTime.TotalSeconds:F0} s");
            }
            else
            {
                var errors = report.steps.SelectMany(step => step.messages)
                    .Where(m => m.type == LogType.Error || m.type == LogType.Exception)
                    .Select(m => "  " + m.content);
                Debug.LogError($"[BuildScript] WebGL build {summary.result} with {summary.totalErrors} error(s):\n"
                    + string.Join("\n", errors));
            }
            return report;
        }

        /// <summary>
        /// Release settings for the web build (docs/development.md, "Build the WebGL game locally"): Brotli with the
        /// decompression fallback (GitHub Pages sends no Content-Encoding), engine code stripping, managed stripping
        /// High (the rules package marks what Newtonsoft fills by reflection with [Preserve]), explicitly thrown
        /// exceptions only (PoolLoader and Boot catch exceptions), the project template Assets/WebGLTemplates/HvGame (a
        /// full-window canvas) and a size-optimised Wasm.
        /// Saved to ProjectSettings so the Editor, local builds and CI agree.
        /// </summary>
        public static void ApplyWebSettings()
        {
            var target = NamedBuildTarget.WebGL;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.template = Template;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
#if UNITY_WEBGL
            // Stored in Library/ (per machine), so it is set on every build rather than committed.
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSize;
#endif
            // Save only the Player Settings (SaveAssets would also write unrelated dirty assets, e.g. URP upgrades).
            foreach (var settings in Resources.FindObjectsOfTypeAll<PlayerSettings>())
            {
                AssetDatabase.SaveAssetIfDirty(settings);
            }
        }
    }
}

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
    /// The builds of the project: WebGL (version 2) and the desktop players for Windows and Linux (version 4, T-410).
    /// Menu <c>HV Game/Build ...</c>, or batchmode <c>-executeMethod HvGame.Editor.BuildScript.WebGL</c>,
    /// <c>.Windows</c> or <c>.Linux</c> (scripts/unity.py build, and GameCI's buildMethod in unity.yml and
    /// unity-desktop.yml). Output: <c>unity/Builds/WebGL</c>, <c>Windows</c>, <c>Linux</c> (gitignored). In batchmode a
    /// failed build exits with code 1.
    /// </summary>
    public static class BuildScript
    {
        /// <summary>Output folder of the WebGL build, relative to the project.</summary>
        public const string OutputPath = "Builds/WebGL";

        /// <summary>The Windows player, relative to the project; its folder is the whole game.</summary>
        public const string WindowsPlayer = "Builds/Windows/HvSafetyTrainer.exe";

        /// <summary>The Linux player, relative to the project; its folder is the whole game.</summary>
        public const string LinuxPlayer = "Builds/Linux/HvSafetyTrainer.x86_64";

        /// <summary>WebGL template: Assets/WebGLTemplates/HvGame (Minimal's loader, full-window canvas).</summary>
        public const string Template = "PROJECT:HvGame";

        /// <summary>
        /// Build the scenes of the Build Settings for WebGL with the release settings of <see cref="ApplyWebSettings"/>.
        /// </summary>
        [MenuItem("HV Game/Build WebGL")]
        public static void WebGL() => Run("WebGL", Build);

        /// <summary>Build the desktop player for Windows (64 bit).</summary>
        [MenuItem("HV Game/Build Windows")]
        public static void Windows() =>
            Run("Windows", () => BuildDesktop("Windows", BuildTarget.StandaloneWindows64, WindowsPlayer));

        /// <summary>Build the desktop player for Linux (64 bit).</summary>
        [MenuItem("HV Game/Build Linux")]
        public static void Linux() =>
            Run("Linux", () => BuildDesktop("Linux", BuildTarget.StandaloneLinux64, LinuxPlayer));

        /// <summary>Runs <paramref name="build"/>; in batchmode the Editor exits with 0, or 1 if it failed. Also for the Quest's build (Editor/Quest).</summary>
        public static void Run(string name, Func<BuildReport> build)
        {
            BuildReport report = null;
            try
            {
                report = build();
            }
            catch (Exception error)
            {
                Debug.LogError($"[BuildScript] {name} build threw: {error}");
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
            return BuildPlayer("WebGL", BuildTarget.WebGL, BuildTargetGroup.WebGL, OutputPath, OutputPath);
        }

        /// <summary>Builds a desktop player with the settings of version 4 into <paramref name="player"/>'s folder. Also for the pictures with a mock headset (Editor/Mock).</summary>
        public static BuildReport BuildDesktop(string name, BuildTarget target, string player)
        {
            ApplyDesktopSettings();
            var folder = Path.GetDirectoryName(player);
            var report = BuildPlayer(name, target, BuildTargetGroup.Standalone, player, folder);
            if (Directory.Exists(folder))
            {
                // Unity and Burst put debug folders next to the player that must not be handed on.
                foreach (var extra in Directory.GetDirectories(folder, "*DoNotShip")
                             .Concat(Directory.GetDirectories(folder, "*_BackUpThisFolder_*")))
                {
                    Directory.Delete(extra, true);
                }
            }
            return report;
        }

        /// <summary>Builds the scenes of the Build Settings into <paramref name="folder"/>, which is emptied first, and logs the result.</summary>
        public static BuildReport BuildPlayer(string name, BuildTarget target, BuildTargetGroup group, string location,
            string folder)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("no enabled scene in the Build Settings");
            }
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true); // no stale files from an earlier build in the size check
            }
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = location,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildScript] {name} build succeeded: {summary.outputPath}, {summary.totalSize} bytes, "
                    + $"{summary.totalTime.TotalSeconds:F0} s");
            }
            else
            {
                var errors = report.steps.SelectMany(step => step.messages)
                    .Where(m => m.type == LogType.Error || m.type == LogType.Exception)
                    .Select(m => "  " + m.content);
                Debug.LogError($"[BuildScript] {name} build {summary.result} with {summary.totalErrors} error(s):\n"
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
            PlayerSettings.enableFrameTimingStats = false; // only the desktop measures the GPU's time
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
#if UNITY_WEBGL
            // Stored in Library/ (per machine), so it is set on every build rather than committed.
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSize;
#endif
            SavePlayerSettings();
        }

        /// <summary>
        /// Settings of the desktop players: the Mono backend, the only one a Linux Editor can build for Windows, and the
        /// same for Linux, so that CI's start of the Linux player tests what Windows gets; our own and Newtonsoft's
        /// code unstripped (Minimal); full screen (the project settings hold the screen's own resolution), with a
        /// resizable window on F11 (<c>DesktopApp</c>).
        /// </summary>
        public static void ApplyDesktopSettings()
        {
            var target = NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.enableFrameTimingStats = true; // the GPU's time for the automatic resolution (DesktopDisplay)
            SavePlayerSettings();
        }

        private static void SavePlayerSettings()
        {
            // Save only the Player Settings (SaveAssets would also write unrelated dirty assets, e.g. URP upgrades).
            foreach (var settings in Resources.FindObjectsOfTypeAll<PlayerSettings>())
            {
                AssetDatabase.SaveAssetIfDirty(settings);
            }
        }
    }
}

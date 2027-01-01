#nullable enable

using System;
using System.IO;
using Unity.XR.MockHMD;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;

namespace HvGame.Editor.Mock
{
    /// <summary>
    /// A Windows player that believes in a headset (T-550, docs/unity-v4-vr.md): it draws both eyes in one pass, as the Quest's app does, which only so can be
    /// looked at without a headset. Batchmode <c>-executeMethod HvGame.Editor.Mock.MockBuild.Windows</c>, in <c>.github/workflows/unity-mock-hmd.yml</c> only: this assembly
    /// exists only where the Mock HMD package is, and that comes into the job's checkout with <c>scripts/unity_quest.py prepare --mock</c>. Nobody is given this player.
    /// </summary>
    public static class MockBuild
    {
        /// <summary>The player, relative to the project.</summary>
        public const string Player = "Builds/Mock/HvSafetyTrainer.exe";

        private const string SettingsFolder = "Assets/XR";

        /// <summary>Builds <see cref="Player"/>; a failed build exits with code 1.</summary>
        public static void Windows() => BuildScript.Run("Mock", () =>
        {
            TurnOnMock();
            return BuildScript.BuildDesktop("Mock", BuildTarget.StandaloneWindows64, Player);
        });

        private static void TurnOnMock()
        {
            const BuildTargetGroup group = BuildTargetGroup.Standalone;
            var all = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            Directory.CreateDirectory(SettingsFolder);
            AssetDatabase.CreateAsset(all, $"{SettingsFolder}/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, all, true);
            all.CreateDefaultManagerSettingsForBuildTarget(group);
            all.SettingsForBuildTarget(group).InitManagerOnStart = true;
            if (!XRPackageMetadataStore.AssignLoader(all.ManagerSettingsForBuildTarget(group), typeof(MockHMDLoader).FullName!, group))
            {
                throw new InvalidOperationException("the Mock HMD loader was not found: has the package changed?");
            }
            var mock = ScriptableObject.CreateInstance<MockHMDBuildSettings>();
            mock.renderMode = MockHMDBuildSettings.RenderMode.SinglePassInstanced;
            AssetDatabase.CreateAsset(mock, $"{SettingsFolder}/MockHMDBuildSettings.asset");
            EditorBuildSettings.AddConfigObject(MockHMDBuildSettings.BuildSettingsKey, mock, true);
            AssetDatabase.SaveAssets();
        }
    }
}

#nullable enable

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace HvGame.Editor.Quest
{
    /// <summary>
    /// The app for the Meta Quest 3 (version 4.1, T-550, docs/unity-v4-vr.md): batchmode <c>-executeMethod HvGame.Editor.Quest.QuestBuild.Apk</c>, in
    /// <c>.github/workflows/unity-quest.yml</c> only. This assembly exists only where the OpenXR package is, and that comes into the job's checkout with
    /// <c>scripts/unity_quest.py prepare</c>. Everything it sets stays in that checkout: the desktop and browser builds never see it.
    /// </summary>
    public static class QuestBuild
    {
        /// <summary>The app, relative to the project.</summary>
        public const string App = "Builds/Quest/HvGameVR-Unity.apk";

        /// <summary>Another name than Godot's app, so that both can be on one headset.</summary>
        public const string PackageName = "hvgame.safetytrainer.vr.unity";

        /// <summary>What the headset's library shows.</summary>
        public const string Title = "HV Safety Trainer VR (Unity)";

        /// <summary>The version the headset's settings show.</summary>
        public const string Version = "4.1.0";

        /// <summary>Meta's own name of the Quest 3 in the manifest; the package writes an older one (<c>eureka</c>).</summary>
        public const string Device = "quest3";

        private const string SettingsFolder = "Assets/XR";

        /// <summary>Builds <see cref="App"/>; a failed build exits with code 1.</summary>
        public static void Apk() => BuildScript.Run("Quest", Build);

        private static BuildReport Build()
        {
            LogSdk();
            ApplySettings();
            TurnOnOpenXr();
            return BuildScript.BuildPlayer("Quest", BuildTarget.Android, BuildTargetGroup.Android, App, Path.GetDirectoryName(App)!);
        }

        private static void ApplySettings()
        {
            var target = NamedBuildTarget.Android;
            PlayerSettings.productName = Title;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(target, PackageName);
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Low);
            PlayerSettings.stripEngineCode = true; // Assets/link.xml names what only the code's own scene needs
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32; // both as Meta recommends, docs/unity-v4-vr.md
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            PlayerSettings.Android.useCustomKeystore = false; // Unity's debug key, made new in every job
            PlayerSettings.enableFrameTimingStats = true;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            AssetDatabase.SaveAssets();
        }

        private static void TurnOnOpenXr()
        {
            const BuildTargetGroup group = BuildTargetGroup.Android;
            var all = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            Directory.CreateDirectory(SettingsFolder);
            AssetDatabase.CreateAsset(all, $"{SettingsFolder}/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, all, true);
            all.CreateDefaultManagerSettingsForBuildTarget(group);
            all.SettingsForBuildTarget(group).InitManagerOnStart = true;
            Need(XRPackageMetadataStore.AssignLoader(all.ManagerSettingsForBuildTarget(group), typeof(OpenXRLoader).FullName!, group), "the OpenXR loader");

            FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            Need(settings != null, "OpenXR's settings");
            foreach (var feature in settings!.GetFeatures())
            {
                feature.enabled = false; // only what is named below
            }
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced; // one drawing for both eyes
            settings.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
            TurnOn<OculusTouchControllerProfile>(settings);
            TurnOn<MetaQuestTouchPlusControllerProfile>(settings); // the Quest 3's own controllers
            var foveation = TurnOn<FoveatedRenderingFeature>(settings); // XrDisplay sets how much: the package begins with none
            Set(foveation, "useEyeTracking", false); // the Quest 3 has none, and it would ask for a permission
            Set(foveation, "m_EnableDynamicFoveation", true); // only as much as the graphics chip needs
            Set(foveation, "m_SkipFDMForFinalPassesSRP", true); // Unity's own choice for a Quest, which the plain Android target does not get
            Set(foveation, "m_SkipFDMForFinalPassesSRPOverridden", true);
            Need(settings.foveatedRenderingApi == OpenXRSettings.BackendFovationApi.SRPFoveation, "the foveation through the render pipeline");
            var quest = TurnOn<MetaQuestFeature>(settings);
            quest.ForceRemoveInternetPermission = true;
            quest.AddTargetDevice(Device, "Quest 3", true);
            OnlyDevice(quest);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Quest] OpenXR features: {string.Join(", ", settings.GetFeatures().Where(f => f.enabled).Select(f => f.GetType().Name))}");
        }

        private static T TurnOn<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            Need(feature != null, typeof(T).Name);
            feature!.enabled = true;
            EditorUtility.SetDirty(feature);
            return feature;
        }

        private static void Set(UnityEngine.Object of, string field, bool value)
        {
            var data = new SerializedObject(of);
            var property = data.FindProperty(field);
            Need(property != null, $"{of.GetType().Name}.{field}");
            property!.boolValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // The package keeps its list of headsets to itself; the serialized one is the way in.
        private static void OnlyDevice(MetaQuestFeature quest)
        {
            var data = new SerializedObject(quest);
            var devices = data.FindProperty("targetDevices");
            Need(devices != null && devices.arraySize > 0, "the list of headsets");
            for (var i = 0; i < devices!.arraySize; i++)
            {
                var device = devices.GetArrayElementAtIndex(i);
                device.FindPropertyRelative("enabled").boolValue = device.FindPropertyRelative("manifestName").stringValue == Device;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            quest.OnEnable(); // marks the known ones as known again: that mark is not stored
            quest.AddTargetDevice(Device, "Quest 3", true);
        }

        private static void Need(bool there, string what)
        {
            if (!there)
            {
                throw new InvalidOperationException($"{what} not found: has the OpenXR package changed?");
            }
        }

        // Which Android SDK the image has (docs/unity-v4-vr.md, The build on GitHub).
        private static void LogSdk()
        {
            var tools = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None), "SDK");
            foreach (var part in new[] { "platforms", "build-tools" })
            {
                var folder = Path.Combine(tools, part);
                var found = Directory.Exists(folder) ? Directory.GetDirectories(folder).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal) : null;
                Debug.Log($"[Quest] Android SDK {part}: {(found != null ? string.Join(", ", found) : "none in " + folder)}");
            }
        }
    }
}

using System.Linq;
using System.IO;
using Unity.XR.PXR;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;

namespace RiftRivet.Editor
{
    public static class PicoBuild
    {
        const BuildTargetGroup Android = BuildTargetGroup.Android;

        [MenuItem("RiftRivet/PICO 4/配置 XR")]
        public static void Configure()
        {
            if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
            if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(XRGeneralSettings.settingsKey, out var targets))
            {
                targets = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(targets, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, targets, true);
            }
            if (!targets.HasManagerSettingsForBuildTarget(Android)) targets.CreateDefaultManagerSettingsForBuildTarget(Android);
            var general = targets.SettingsForBuildTarget(Android);
            general.InitManagerOnStart = true;
            if (!general.Manager.activeLoaders.Any(loader => loader is PXR_Loader) &&
                !XRPackageMetadataStore.AssignLoader(general.Manager, typeof(PXR_Loader).FullName, Android))
                throw new BuildFailedException("PICO loader unavailable");
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);
            EditorUtility.SetDirty(targets);
            var debugger = Unity.XR.PXR.Debugger.PXR_PicoDebuggerSO.Instance;
            if (debugger) { debugger.isOpen = false; EditorUtility.SetDirty(debugger); }
            var config = PXR_ProjectSetting.GetProjectConfig();
            config.handTracking = true;
            config.handTrackingSupportType = HandTrackingSupport.ControllersAndHands;
            config.videoSeeThrough = true;
            config.openMRC = false;
            EditorUtility.SetDirty(config);
            var settings = PXR_Settings.GetSettings();
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<PXR_Settings>();
                AssetDatabase.CreateAsset(settings, "Assets/XR/PicoSettings.asset");
                EditorBuildSettings.AddConfigObject("Unity.XR.PXR.Settings",settings,true);
            }
            settings.stereoRenderingModeAndroid = PXR_Settings.StereoRenderingModeAndroid.Multiview;
            settings.systemDisplayFrequency = PXR_Settings.SystemDisplayFrequency.RefreshRate72;
            EditorUtility.SetDirty(settings);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.riftrivet.voyage");
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            AssetDatabase.SaveAssets();
        }

        [MenuItem("RiftRivet/PICO 4/构建 APK")]
        public static void Build()
        {
            Configure();
            Directory.CreateDirectory("Builds/Pico");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/RivetHangar.unity" },
                target = BuildTarget.Android, locationPathName = "Builds/Pico/RiftRivet.apk"
            });
            if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException(report.summary.result.ToString());
        }
    }
}

using System.Linq;
using System.IO;
using Unity.XR.PXR;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;

namespace RiftRivet.Editor
{
    public static class PicoBuild
    {
        const BuildTargetGroup Android = BuildTargetGroup.Android;

        public static void CheckStereo()
        {
            var general=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(Android);
            var settings=PXR_Settings.GetSettings();
            if(!general || !general.InitManagerOnStart || !general.Manager ||
               !general.Manager.activeLoaders.Any(loader=>loader is PXR_Loader) ||
               !settings || settings.stereoRenderingModeAndroid!=PXR_Settings.StereoRenderingModeAndroid.Multiview ||
               PlayerSettings.GetGraphicsAPIs(BuildTarget.Android).FirstOrDefault()!=UnityEngine.Rendering.GraphicsDeviceType.Vulkan)
                throw new BuildFailedException("PICO XR requires startup loading, Vulkan and Multiview");
        }

        [MenuItem("RiftRivet/PICO 4/验证双眼着色器")]
        public static void CheckStereoShaders()
        {
            CheckStereo();
            int count=0;
            foreach(var guid in AssetDatabase.FindAssets("t:Shader",new[]{"Assets/RiftRivet/Resources"}))
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if(!shader || !shader.name.StartsWith("RiftRivet/")) continue;
                var pass=ShaderUtil.GetShaderData(shader).GetSubshader(0).GetPass(0);
                foreach(var mode in new[]{"STEREO_MULTIVIEW_ON","STEREO_INSTANCING_ON"})
                foreach(bool outline in shader.name=="RiftRivet/StereoText"?new[]{false,true}:new[]{false})
                {
                    var keywords=outline?new[]{mode,"_OUTLINE"}:new[]{mode};
                    foreach(var stage in new[]{ShaderType.Vertex,ShaderType.Fragment})
                    {
                        var variant=pass.CompileVariant(stage,keywords,ShaderCompilerPlatform.Vulkan,BuildTarget.Android);
                        // Vulkan returns the combined program on the vertex request.
                        if(!variant.Success || (stage==ShaderType.Vertex && variant.ShaderData.Length==0))
                            throw new BuildFailedException(shader.name+" "+mode+" "+stage+" "+
                                string.Join("\n",variant.Messages.Select(m=>m.message)));
                    }
                    count++;
                }
            }
            if(count==0) throw new BuildFailedException("No RiftRivet shaders found");
            Debug.Log($"RiftRivet Android Vulkan stereo shader variants passed: {count}");
        }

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
            CheckStereo();
            Directory.CreateDirectory("Builds/Pico");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/RivetHangar.unity" },
                target = BuildTarget.Android, locationPathName = "Builds/Pico/RiftRivet.apk"
            });
            if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException(report.summary.result.ToString());
        }
    }
}

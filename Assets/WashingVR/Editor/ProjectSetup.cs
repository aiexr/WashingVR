using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace WashingVR.Editor
{
    // Generate package-owned serialized objects through their supported APIs.
    public static class ProjectSetup
    {
        const string SettingsFolder = "Assets/WashingVR/Settings";
        const string PipelinePath = SettingsFolder + "/Pipeline.asset";
        const string ManagerPath = SettingsFolder + "/Providers.asset";

        [InitializeOnLoadMethod]
        static void FirstImport()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (GraphicsSettings.defaultRenderPipeline == null ||
                    !EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
                        XRGeneralSettings.k_SettingsKey, out _))
                    Configure();
            };
        }

        [MenuItem("WashingVR/Configure project")]
        public static void Configure()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder))
                AssetDatabase.CreateFolder("Assets/WashingVR", "Settings");
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (!pipeline)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, SettingsFolder + "/Renderer.asset");
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.msaaSampleCount = 4;
                pipeline.supportsHDR = false;
                pipeline.useSRPBatcher = true;
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;

            if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
                    XRGeneralSettings.k_SettingsKey, out var providers))
            {
                providers = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(ManagerPath);
                if (!providers)
                {
                    providers = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(providers, ManagerPath);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, providers, true);
            }

            ConfigureTarget(providers, BuildTargetGroup.Standalone);
            ConfigureTarget(providers, BuildTargetGroup.Android);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            EditorUtility.SetDirty(providers);
            AssetDatabase.SaveAssets();
        }

        static void ConfigureTarget(XRGeneralSettingsPerBuildTarget providers, BuildTargetGroup group)
        {
            if (!providers.HasManagerSettingsForBuildTarget(group))
                providers.CreateDefaultManagerSettingsForBuildTarget(group);
            var manager = providers.ManagerSettingsForBuildTarget(group);
            if (!manager.activeLoaders.Any(loader => loader is OpenXRLoader))
                XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, group);
            if (!manager.activeLoaders.Any(loader => loader is OpenXRLoader))
                throw new BuildFailedException($"OpenXR loader unavailable for {group}. Check platform modules.");

            FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.latencyOptimization = OpenXRSettings.LatencyOptimization.PrioritizeInputPolling;
            Enable<OculusTouchControllerProfile>(settings);
            if (group == BuildTargetGroup.Android)
                Enable<MetaQuestFeature>(settings);
            else
            {
                Enable<ValveIndexControllerProfile>(settings);
                Enable<HTCViveControllerProfile>(settings);
            }
            EditorUtility.SetDirty(settings);
        }

        static void Enable<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (!feature) throw new BuildFailedException($"Missing OpenXR feature {typeof(T).Name}.");
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }
    }
}

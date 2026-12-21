using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Hands.OpenXR;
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
        const string RendererPath = SettingsFolder + "/Renderer.asset";
        const string ManagerPath = SettingsFolder + "/Providers.asset";

        [InitializeOnLoadMethod]
        static void FirstImport()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                var assigned = GraphicsSettings.defaultRenderPipeline;
                if (assigned is UniversalRenderPipelineAsset pipeline && pipeline)
                    ValidateRendererReferences(pipeline);

                if (!assigned)
                {
                    Configure();
                    return;
                }

                if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
                        XRGeneralSettings.k_SettingsKey, out var providers) || !providers)
                {
                    providers = LoadExisting<XRGeneralSettingsPerBuildTarget>(ManagerPath);
                    if (!providers)
                    {
                        if (!AssetDatabase.IsValidFolder(SettingsFolder))
                            AssetDatabase.CreateFolder("Assets/WashingVR", "Settings");
                        providers = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                        AssetDatabase.CreateAsset(providers, ManagerPath);
                    }
                    EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, providers, true);
                }

                var repairStandalone = !IsTargetConfigured(providers, BuildTargetGroup.Standalone);
                var repairAndroid = !IsTargetConfigured(providers, BuildTargetGroup.Android);
                if (!repairStandalone && !repairAndroid) return;

                if (repairStandalone) ConfigureTarget(providers, BuildTargetGroup.Standalone);
                if (repairAndroid) ConfigureTarget(providers, BuildTargetGroup.Android);
                EditorUtility.SetDirty(providers);
                AssetDatabase.SaveAssets();
            };
        }

        static T LoadExisting<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset && AssetDatabase.AssetPathExists(path))
                throw new BuildFailedException(
                    $"Cannot load {typeof(T).Name} at {path}. Existing asset preserved. " +
                    "Check import errors and restore the expected asset or move the conflicting asset before retrying setup.");
            return asset;
        }

        static void ValidateRendererReferences(UniversalRenderPipelineAsset pipeline)
        {
            // Inspect references without constructing renderers or rewriting URP-owned data.
            using var serialized = new SerializedObject(pipeline);
            var renderers = serialized.FindProperty("m_RendererDataList");
            var defaultIndex = serialized.FindProperty("m_DefaultRendererIndex");
            var path = AssetDatabase.GetAssetPath(pipeline);
            if (renderers == null || !renderers.isArray || defaultIndex == null)
                throw new BuildFailedException(
                    $"Cannot inspect the renderer list for {path}. Check the installed URP package and pipeline import errors.");

            if (defaultIndex.intValue < 0 || defaultIndex.intValue >= renderers.arraySize)
                throw new BuildFailedException(
                    $"No valid default renderer in {path}. Assign a renderer and select it as default in the pipeline Inspector, then retry setup.");

            for (var i = 0; i < renderers.arraySize; i++)
            {
                if (!renderers.GetArrayElementAtIndex(i).objectReferenceValue)
                    throw new BuildFailedException(
                        $"Missing renderer reference at index {i} in {path}. Restore the renderer asset or repair the Renderer List in the pipeline Inspector, then retry setup.");
            }
        }

        static bool IsTargetConfigured(XRGeneralSettingsPerBuildTarget providers, BuildTargetGroup group)
        {
            if (!providers.HasManagerSettingsForBuildTarget(group) ||
                !HasOpenXRLoader(providers.ManagerSettingsForBuildTarget(group)))
                return false;

            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (!settings || !IsEnabled<OculusTouchControllerProfile>(settings))
                return false;
            return group == BuildTargetGroup.Android
                ? IsEnabled<MetaQuestFeature>(settings) && IsEnabled<HandTracking>(settings)
                : IsEnabled<ValveIndexControllerProfile>(settings) &&
                  IsEnabled<HTCViveControllerProfile>(settings);
        }

        static bool HasOpenXRLoader(XRManagerSettings manager) =>
            manager && manager.activeLoaders.Any(loader => loader is OpenXRLoader);

        static bool IsEnabled<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            return feature && feature.enabled;
        }

        [MenuItem("WashingVR/Configure project")]
        public static void Configure()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder))
                AssetDatabase.CreateFolder("Assets/WashingVR", "Settings");

            var pipeline = LoadExisting<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline)
                ValidateRendererReferences(pipeline);

            var registerProviders = !EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
                XRGeneralSettings.k_SettingsKey, out var providers) || !providers;
            if (registerProviders)
                providers = LoadExisting<XRGeneralSettingsPerBuildTarget>(ManagerPath);

            if (!pipeline)
            {
                var renderer = LoadExisting<UniversalRendererData>(RendererPath);
                if (!renderer)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.msaaSampleCount = 4;
                pipeline.supportsHDR = false;
                pipeline.useSRPBatcher = true;
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;

            if (registerProviders)
            {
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
            if (!HasOpenXRLoader(manager))
                XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, group);
            if (!HasOpenXRLoader(manager))
                throw new BuildFailedException($"OpenXR loader unavailable for {group}. Check platform modules.");

            FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (!settings)
                throw new BuildFailedException($"OpenXR settings unavailable for {group}. Check package resolution and platform modules.");
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.latencyOptimization = OpenXRSettings.LatencyOptimization.PrioritizeInputPolling;
            Enable<OculusTouchControllerProfile>(settings);
            if (group == BuildTargetGroup.Android)
            {
                Enable<MetaQuestFeature>(settings);
                Enable<HandTracking>(settings);
            }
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

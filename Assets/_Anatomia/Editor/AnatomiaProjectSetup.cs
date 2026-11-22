using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Idempotent project configuration for Android (ARCore) and iOS (ARKit):
    /// player settings, Input System, URP asset with the AR background renderer feature,
    /// and XR plug-in loaders. Safe to re-run; only Anatomia-relevant settings are touched.
    /// </summary>
    public static class AnatomiaProjectSetup
    {
        public const string SettingsRoot = "Assets/_Anatomia/Settings";
        public const string UrpAssetPath = SettingsRoot + "/Anatomia_URP.asset";
        public const string UrpRendererPath = SettingsRoot + "/Anatomia_URP_Renderer.asset";
        public const string BundleId = "com.anatomia.ar";

        [MenuItem("Anatomia/Setup/Configure Project (Player, URP, XR, Input)", priority = 0)]
        public static void ConfigureAll()
        {
            ConfigurePlayer();
            ConfigureInputSystem();
            ConfigureUrp();
            ConfigureXR();
            AssetDatabase.SaveAssets();
            Debug.Log("[Anatomia] Project configured for Android (ARCore) and iOS (ARKit).");
        }

        public const string CameraUsage =
            "Anatomia AR utilise la caméra pour afficher le modèle anatomique dans ta pièce (réalité augmentée) ou par-dessus l'image de ta webcam. Aucune image n'est enregistrée.";

        public static void ConfigurePlayer()
        {
            // Desktop: run in a resizable window, keep running when unfocused (webcam keeps streaming).
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.companyName = "Anatomia";
            PlayerSettings.productName = "Anatomia AR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Orientation: phones and tablets, portrait and landscape.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Android / ARCore: IL2CPP + ARM64 (Play Store requirement), GLES3 (most widely supported by ARCore).
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)25; // Unity 6.3 minimum (ARCore needs >= 24)
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);

            // iOS / ARKit.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.cameraUsageDescription = CameraUsage;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.Low);
        }

        public static void ConfigureInputSystem()
        {
            // 1 = Input System package only. Takes effect after an editor restart.
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue != 1)
            {
                prop.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[Anatomia] Active Input Handling set to 'Input System Package (New)'. Restart the editor to apply.");
            }
        }

        public static UniversalRenderPipelineAsset ConfigureUrp()
        {
            AnatomiaContentSeeder.EnsureFolder(SettingsRoot);
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
            }

            bool hasArFeature = false;
            foreach (var f in rendererData.rendererFeatures) if (f is ARBackgroundRendererFeature) hasArFeature = true;
            if (!hasArFeature)
            {
                var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                feature.name = "ARBackgroundRendererFeature";
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId))
                {
                    var so = new SerializedObject(rendererData);
                    var map = so.FindProperty("m_RendererFeatureMap");
                    if (map != null)
                    {
                        map.arraySize++;
                        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                EditorUtility.SetDirty(rendererData);
            }

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(asset, UrpAssetPath);
            }
            // Mobile AR friendly defaults: no HDR (camera feed is LDR), 2x MSAA, no shadows.
            asset.supportsHDR = false;
            asset.msaaSampleCount = 2;
            asset.renderScale = 1f;
            asset.shadowDistance = 0f;
            EditorUtility.SetDirty(asset);

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            return asset;
        }

        public static void ConfigureXR()
        {
            AnatomiaContentSeeder.EnsureFolder("Assets/XR");
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            Assign(perTarget, BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            Assign(perTarget, BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
            // Desktop headset VR: OpenXR, started manually by the VR scene only (never at launch),
            // so the desktop 3D and webcam modes run without any XR runtime.
            Assign(perTarget, BuildTargetGroup.Standalone, "UnityEngine.XR.OpenXR.OpenXRLoader", initOnStart: false);
            ConfigureOpenXR();

            // AR is optional: devices without ARCore/ARKit still get the 3D mode.
            var arcore = UnityEditor.XR.ARCore.ARCoreSettings.GetOrCreateSettings();
            arcore.requirement = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Optional;
            EditorUtility.SetDirty(arcore);
            var arkit = UnityEditor.XR.ARKit.ARKitSettings.GetOrCreateSettings();
            arkit.requirement = UnityEditor.XR.ARKit.ARKitSettings.Requirement.Optional;
            arkit.faceTracking = false; // not used; avoids TrueDepth API review questions
            EditorUtility.SetDirty(arkit);
        }

        /// <summary>Enables the common controller interaction profiles for desktop OpenXR runtimes.</summary>
        public static void ConfigureOpenXR()
        {
            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(BuildTargetGroup.Standalone);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            if (settings == null) { Debug.LogWarning("[Anatomia] OpenXR settings not found for Standalone."); return; }
            var wanted = new System.Type[]
            {
                typeof(OculusTouchControllerProfile), typeof(ValveIndexControllerProfile), typeof(HTCViveControllerProfile),
                typeof(MicrosoftMotionControllerProfile), typeof(KHRSimpleControllerProfile)
            };
            foreach (var f in settings.GetFeatures<OpenXRInteractionFeature>())
                if (System.Array.IndexOf(wanted, f.GetType()) >= 0 && !f.enabled) { f.enabled = true; EditorUtility.SetDirty(f); }
            EditorUtility.SetDirty(settings);
        }

        static void Assign(XRGeneralSettingsPerBuildTarget perTarget, BuildTargetGroup group, string loaderType, bool initOnStart = true)
        {
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            var settings = perTarget.SettingsForBuildTarget(group);
            settings.InitManagerOnStart = initOnStart;
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            var manager = perTarget.ManagerSettingsForBuildTarget(group);
            bool ok = XRPackageMetadataStore.AssignLoader(manager, loaderType, group);
            if (!ok) Debug.LogWarning($"[Anatomia] Could not assign {loaderType} for {group} (is the build module installed?).");
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(perTarget);
        }

        public static void SetBuildScenes(params string[] scenes)
        {
            var list = new EditorBuildSettingsScene[scenes.Length];
            for (int i = 0; i < scenes.Length; i++) list[i] = new EditorBuildSettingsScene(scenes[i], true);
            EditorBuildSettings.scenes = list;
        }

        public static bool FileExists(string path) => File.Exists(path);
    }
}

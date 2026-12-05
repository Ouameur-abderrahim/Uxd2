using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Command-line entry points (Unity -batchmode -executeMethod ...). Each exits with code 0 on
    /// success and 1 on failure so they can be used in CI. See docs/build-android.md / build-ios.md.
    /// </summary>
    public static class AnatomiaBatch
    {
        /// <summary>Configure the project, (re)build generated assets and validate.</summary>
        public static void SetupAll()
        {
            Run(() =>
            {
                AnatomiaProjectSetup.ConfigureAll();
                AnatomiaSceneBuilder.BuildEverything();
                var issues = AnatomiaValidator.ValidateAll();
                foreach (var i in issues) Debug.LogError("[Anatomia][Validation] " + i);
                if (issues.Count > 0) throw new Exception($"{issues.Count} validation issue(s)");
                Debug.Log("[Anatomia][Validation] OK — 0 issues");
            });
        }

        public static void Validate()
        {
            Run(() =>
            {
                var issues = AnatomiaValidator.ValidateAll();
                foreach (var i in issues) Debug.LogError("[Anatomia][Validation] " + i);
                if (issues.Count > 0) throw new Exception($"{issues.Count} validation issue(s)");
                Debug.Log("[Anatomia][Validation] OK — 0 issues");
            });
        }

        /// <summary>Unity Remote 5 on an iPad/iPhone over USB (touch input + Game view streaming, no AR).</summary>
        [MenuItem("Anatomia/Setup/Use Unity Remote (iOS device)", priority = 5)]
        public static void ConfigureUnityRemoteIOS()
        {
            EditorSettings.unityRemoteDevice = "Any iOS Device";
            EditorSettings.unityRemoteCompression = "JPEG";
            EditorSettings.unityRemoteResolution = "Normal";
            AssetDatabase.SaveAssets();
            Debug.Log($"[Anatomia] Unity Remote device: {EditorSettings.unityRemoteDevice}, compression {EditorSettings.unityRemoteCompression}, resolution {EditorSettings.unityRemoteResolution}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Anatomia/Build/Android APK", priority = 60)]
        public static void BuildAndroid() => Build(BuildTarget.Android, "Builds/Android/AnatomiaAR.apk");

        [MenuItem("Anatomia/Build/iOS Xcode Project", priority = 61)]
        public static void BuildIOS() => Build(BuildTarget.iOS, "Builds/iOS");

        [MenuItem("Anatomia/Build/macOS Desktop (3D, Webcam XR, VR simulation)", priority = 62)]
        public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "Builds/macOS/AnatomiaAR.app");

        [MenuItem("Anatomia/Build/Windows Desktop (3D, Webcam XR, OpenXR VR)", priority = 63)]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/AnatomiaAR.exe");

        static bool IsDesktop(BuildTarget t) => t == BuildTarget.StandaloneOSX || t == BuildTarget.StandaloneWindows64 || t == BuildTarget.StandaloneLinux64;

        static void Build(BuildTarget target, string output)
        {
            Run(() =>
            {
                if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
                    throw new Exception($"Build support for {target} is not installed (Unity Hub ▸ Installs ▸ Add modules).");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)) ?? ".");
                var options = new BuildPlayerOptions
                {
                    // The headset VR scene is only shipped in desktop builds.
                    scenes = IsDesktop(target) ? new[] { AnatomiaSceneBuilder.ScenePath, VRSceneBuilder.VRScenePath } : new[] { AnatomiaSceneBuilder.ScenePath },
                    locationPathName = output,
                    target = target,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(options);
                var s = report.summary;
                Debug.Log($"[Anatomia][Build] {target}: {s.result}, {s.totalErrors} errors, {s.totalWarnings} warnings, size {s.totalSize / (1024 * 1024)} MB, {s.totalTime}");
                if (s.result != BuildResult.Succeeded) throw new Exception($"Build {target} failed: {s.result}");
            }, Application.isBatchMode);
        }

        static void Run(Action action, bool exit = true)
        {
            try
            {
                action();
                if (Application.isBatchMode && exit) EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[Anatomia] " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}

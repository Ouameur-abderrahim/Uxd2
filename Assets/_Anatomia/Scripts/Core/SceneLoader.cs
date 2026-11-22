using UnityEngine;
using UnityEngine.SceneManagement;

namespace Anatomia.Core
{
    /// <summary>Scene switching between the main app (mobile AR / desktop / webcam) and the headset VR scene.</summary>
    public static class SceneLoader
    {
        public const string MainScene = "Main";
        public const string VRScene = "VR";

        public static bool IsInBuild(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                var path = SceneUtility.GetScenePathByBuildIndex(i);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == sceneName) return true;
            }
            return false;
        }

        public static bool LoadVR()
        {
            if (!IsInBuild(VRScene)) { Debug.LogWarning("[Anatomia] VR scene is not in the build settings."); return false; }
            SceneManager.LoadScene(VRScene, LoadSceneMode.Single);
            return true;
        }

        /// <summary>Set when the main scene is reloaded from VR: the app opens straight on Home, without replaying the splash.</summary>
        public static bool SkipSplash { get; private set; }

        /// <summary>Returns the flag and clears it (read once by the main scene at start).</summary>
        public static bool ConsumeSkipSplash() { bool v = SkipSplash; SkipSplash = false; return v; }

        public static void LoadMain() { SkipSplash = true; SceneManager.LoadScene(MainScene, LoadSceneMode.Single); }
    }
}

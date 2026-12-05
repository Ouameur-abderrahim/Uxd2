using UnityEditor;
using UnityEditor.SceneManagement;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Play in the editor always starts like the real app: splash animation, then the Home page
    /// (Scenes/Main.unity), whatever scene is open (e.g. VR.unity while it is being edited).
    /// Toggle with Anatomia ▸ Play From Home.
    /// </summary>
    [InitializeOnLoad]
    static class PlayFromHome
    {
        const string Menu = "Anatomia/Play From Home";
        const string Pref = "Anatomia.PlayFromHome";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(Pref, true);
            set => EditorPrefs.SetBool(Pref, value);
        }

        static PlayFromHome()
        {
            EditorApplication.delayCall += Apply;
            // a one-off "play <scene>" request (PlayModeRequest) clears it: restore after Play
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) Apply(); };
        }

        static void Apply()
        {
            EditorSceneManager.playModeStartScene = Enabled
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>(AnatomiaSceneBuilder.Root + "/Scenes/Main.unity")
                : null;
        }

        [MenuItem(Menu, priority = 200)]
        static void Toggle() { Enabled = !Enabled; Apply(); }

        [MenuItem(Menu, true)]
        static bool ToggleValidate() { UnityEditor.Menu.SetChecked(Menu, Enabled); return true; }
    }
}

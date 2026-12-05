using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nailers.Menu.EditorTools
{
    // Makes "Title Screen" the game's first scene, automatically, whenever Unity loads or recompiles:
    //   - in builds: it's kept at the top of the build list (File > Build Profiles), which is the scene
    //     a built game opens with. The other scenes keep their order.
    //   - in the editor: pressing Play starts from the title screen, whichever scene is open; stopping
    //     Play returns you to the scene you were editing.
    // Nailers > Start Play From Title Screen (a check mark) switches the editor part off, e.g. to test one
    // level on its own; the choice is remembered on this computer. The build list part always applies.
    [InitializeOnLoad]
    public static class StartFromTitleScreen
    {
        const string MenuPath = "Nailers/Start Play From Title Screen";
        const string PrefKey = "Nailers.StartPlayFromTitleScreen";

        static StartFromTitleScreen() => EditorApplication.delayCall += Apply;

        static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath, false, 0)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
            Debug.Log(Enabled ? "Play now starts from the title screen." : "Play now starts from the open scene.");
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        static void Apply()
        {
            var title = AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScreenSetupMenu.TitleScene);
            if (title == null)
            {
                EditorSceneManager.playModeStartScene = null; // no title scene (renamed or moved): plain Play
                return;
            }
            EditorSceneManager.playModeStartScene = Enabled ? title : null;
            MakeFirstInBuild(TitleScreenSetupMenu.TitleScene);
        }

        // Moves (or adds) the scene to the top of the build list, leaving the rest in their order.
        static void MakeFirstInBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length > 0 && scenes[0].path == path && scenes[0].enabled) return;
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("Title Screen is now the first scene in the build list (the scene the game opens with).");
        }
    }
}

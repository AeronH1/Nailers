using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/***************************************************************
*file: OpenTitleScreenOnStartup.cs
*author: Aaron Hamm
*class: CS 4700 – Game Development
*assignment: Semester Project
*date last modified: 12/5/2026
*
*purpose: Editor-only script that opens the Title Screen scene when
Unity starts up on an empty "Untitled" scene, which is what anyone
opening the project for the first time (e.g. a fresh clone) sees.
*
****************************************************************/

namespace Nailers.Menu.EditorTools
{
    // Runs once each time the Unity editor starts (not after every script recompile). If the editor
    // opened on an empty, unsaved "Untitled" scene, it opens Assets/Scenes/Title Screen.unity instead.
    // If Unity reopened the scene you were last working on, that scene is left alone.
    [InitializeOnLoad]
    public static class OpenTitleScreenOnStartup
    {
        // SessionState is cleared when the editor quits, so this is "once per editor startup".
        const string DoneKey = "Nailers.OpenedTitleScreenOnStartup";

        static OpenTitleScreenOnStartup()
        {
            if (SessionState.GetBool(DoneKey, false)) return;
            SessionState.SetBool(DoneKey, true);
            // Wait until the editor has finished loading its starting scene.
            EditorApplication.delayCall += OpenIfUntitled;
        }

        static void OpenIfUntitled()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.sceneCount != 1) return;
            Scene scene = SceneManager.GetActiveScene();
            bool untitled = string.IsNullOrEmpty(scene.path) && !scene.isDirty;
            if (!untitled) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScreenSetupMenu.TitleScene) == null) return;
            EditorSceneManager.OpenScene(TitleScreenSetupMenu.TitleScene, OpenSceneMode.Single);
        }
    }
}

using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Nailers.Levels.EditorTools.RoomLevelSetup;

namespace Nailers.Menu.EditorTools
{
    // Nailers > Set Up Title Screen
    // Adds the title menu (TitleScreenMenu: "NAILERS", Play / Tutorial / Settings) to the open scene, gives the
    // camera the levels' near-black background, and puts the title screen first in the build list so the
    // game starts there (then the tutorial, Level 1, Anger, Depression, the final boss). Safe to run more than once.
    public static class TitleScreenSetupMenu
    {
        public const string TitleScene = "Assets/Scenes/Title Screen.unity";

        [MenuItem("Nailers/Set Up Title Screen")]
        public static void SetUp()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TitleScene && !EditorUtility.DisplayDialog("Set Up Title Screen",
                    "The open scene is '" + scene.name + "', not 'Title Screen'. Add the title menu to it anyway?", "Set up", "Cancel"))
                return;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Title Screen");
            int undoGroup = Undo.GetCurrentGroup();
            var report = new StringBuilder("Title screen setup:\n");

            TitleScreenMenu menu = null;
            foreach (Transform t in AllTransforms(scene))
                if ((menu = t.GetComponent<TitleScreenMenu>()) != null) break;
            if (menu == null)
            {
                var go = new GameObject("Title screen menu");
                Undo.RegisterCreatedObjectUndo(go, "Add title menu");
                menu = go.AddComponent<TitleScreenMenu>();
                report.Append("  Added 'Title screen menu' (NAILERS, Play / Tutorial / Settings).\n");
            }
            else report.Append("  The title menu is already here.\n");

            Camera camera = null;
            foreach (Transform t in AllTransforms(scene))
            {
                var c = t.GetComponent<Camera>();
                if (c != null && (camera == null || c.CompareTag("MainCamera"))) camera = c;
            }
            if (camera != null)
            {
                Undo.RecordObject(camera, "Title camera");
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = CameraBackground;
                report.Append("  Camera: near-black background, like the levels.\n");
            }
            else report.Append("  No camera in the scene: add one (the menu draws on any camera).\n");

            Undo.CollapseUndoOperations(undoGroup);
            PutScenesFirstInBuild(report, GameOrder);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeObject = menu.gameObject;
            report.Append("Save the scene and press Play.");
            Debug.Log(report.ToString());
        }

        // The whole game, in order: the title screen first (the game starts with it).
        public static readonly string[] GameOrder =
        {
            TitleScene,
            "Assets/Scenes/TutorialLevel.unity",
            "Assets/Scenes/Level1.unity",
            "Assets/Scenes/Anger_Tutorial.unity",
            "Assets/Scenes/DepressionLevel.unity",
            "Assets/Scenes/AcceptanceLevel.unity",
        };
    }
}

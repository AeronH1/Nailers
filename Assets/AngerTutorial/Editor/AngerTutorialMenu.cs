using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nailers.Anger.Editor
{
    public static class AngerTutorialMenu
    {
        [MenuItem("Nailers/Open Anger Tutorial")]
        public static void OpenTutorial()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene("Assets/Scenes/Anger_Tutorial.unity");
        }

        [MenuItem("Nailers/Check tutorial links")]
        public static void CheckLinks()
        {
            var director = Object.FindFirstObjectByType<AngerTutorialDirector>();
            bool good = director != null && director.playerActor != null && director.bossActor != null && director.playerCamera != null
                && director.roomGates != null && director.roomGates.Length == 5
                && director.surfaceMaterial != null && director.projectileVisual != null
                && director.firstRoomEnemies != null && director.firstRoomEnemies.Length == 2
                && director.secondRoomEnemies != null && director.secondRoomEnemies.Length == 4
                && director.shopCounter != null && director.shopUsePoint != null && director.exitUsePoint != null
                && director.gunVisualPrefab != null
                && director.backgroundMusic != null && director.droneShotClip != null;
            if (good)
                foreach (var gate in director.roomGates) good &= gate != null;
            Debug.Log(good ? "Anger Tutorial: scene links are assigned. Press Play to test the tutorial." : "Anger Tutorial: open the combined scene and inspect the director's scene links.");
        }
    }
}

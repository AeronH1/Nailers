using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nailers.Depression.EditorTools
{
    public static class DepressionBossMenu
    {
        // Adds (or re-links) the "Game director" in the open scene and fills in everything it can find.
        [MenuItem("Nailers/Set Up Depression Boss Test")]
        public static void SetUp()
        {
            var director = Object.FindFirstObjectByType<DepressionBossDirector>();
            if (director == null)
            {
                var go = new GameObject("Game director");
                Undo.RegisterCreatedObjectUndo(go, "Create depression boss director");
                director = go.AddComponent<DepressionBossDirector>();
            }
            Undo.RecordObject(director, "Link depression boss director");

            if (director.bossActor == null) director.bossActor = GameObject.Find("WeepingStatue");
            if (director.playerCamera == null) director.playerCamera = Camera.main;
            if (director.playerActor == null && director.playerPrefab == null)
                director.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Player.prefab");
            if (director.gunVisualPrefab == null)
                director.gunVisualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/NailGun.obj");
            if (director.nailVisualPrefab == null)
                director.nailVisualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nail.obj");

            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            Selection.activeObject = director.gameObject;

            if (director.bossActor == null)
                Debug.LogWarning("Depression boss test: couldn't find an object named WeepingStatue. Drag your angel into the director's Boss Actor field.");
            else if (director.playerCamera == null)
                Debug.LogWarning("Depression boss test: no camera tagged MainCamera. Drag your camera into Player Camera.");
            else
                Debug.Log("Depression boss test: director is set up. Save the scene and press Play.");
        }
    }
}

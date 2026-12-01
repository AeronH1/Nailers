using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Nailers.Anger;

namespace Nailers.Depression.EditorTools
{
    public static class DepressionLevelMenu
    {
        // Turns the copied Anger "Game director" into a Depression level director:
        // copies its links (camera, light, shop, exit, models, music), removes the Anger director,
        // and fills in everything else it can find by name.
        [MenuItem("Nailers/Set Up Depression Level")]
        public static void SetUp()
        {
            var anger = Object.FindAnyObjectByType<AngerTutorialDirector>();
            var director = Object.FindAnyObjectByType<DepressionLevelDirector>();
            if (director == null)
            {
                GameObject host = anger != null ? anger.gameObject : GameObject.Find("Game director");
                if (host == null)
                {
                    host = new GameObject("Game director");
                    Undo.RegisterCreatedObjectUndo(host, "Create Depression level director");
                }
                director = Undo.AddComponent<DepressionLevelDirector>(host);
            }
            Undo.RecordObject(director, "Link Depression level director");

            if (anger != null)
            {
                if (director.playerActor == null) director.playerActor = anger.playerActor;
                if (director.playerCamera == null) director.playerCamera = anger.playerCamera;
                if (director.sunlight == null) director.sunlight = anger.sunlight;
                if (director.shopCounter == null) director.shopCounter = anger.shopCounter;
                if (director.exitUsePoint == null) director.exitUsePoint = anger.exitUsePoint;
                if (director.nailVisualPrefab == null) director.nailVisualPrefab = anger.projectileVisual;
                if (director.gunVisualPrefab == null) director.gunVisualPrefab = anger.gunVisualPrefab;
                if (director.coinVisualPrefab == null) director.coinVisualPrefab = anger.coinVisualPrefab;
                if (director.droneBoltVisual == null) director.droneBoltVisual = anger.droneBoltVisual;
                if (director.backgroundMusic == null) director.backgroundMusic = anger.backgroundMusic;
                if (director.droneShotClip == null) director.droneShotClip = anger.droneShotClip;
                director.musicVolume = anger.musicVolume;
                director.droneVolume = anger.droneVolume;
                Undo.DestroyObjectImmediate(anger);
            }

            if (director.playerActor == null) director.playerActor = GameObject.Find("Kid");
            if (director.bossActor == null) director.bossActor = DepressionLevelDirector.FindBossObject();
            if (director.playerCamera == null)
            {
                var systems = GameObject.Find("Camera and game systems");
                if (systems != null) director.playerCamera = systems.GetComponentInChildren<Camera>();
                if (director.playerCamera == null) director.playerCamera = Camera.main;
            }
            if (director.shopCounter == null) { var s = GameObject.Find("Shop"); if (s != null) director.shopCounter = s.transform; }
            if (director.exitUsePoint == null) { var e = GameObject.Find("Exit use point"); if (e != null) director.exitUsePoint = e.transform; }
            if (director.nailVisualPrefab == null) director.nailVisualPrefab = Load("Assets/Models/Nail.obj");
            if (director.gunVisualPrefab == null) director.gunVisualPrefab = Load("Assets/Models/NailGun.obj");
            if (director.coinVisualPrefab == null) director.coinVisualPrefab = Load("Assets/Models/Coin.obj");
            if (director.droneBoltVisual == null) director.droneBoltVisual = Load("Assets/Models/LaserRed.obj");
            if (director.teardropVisualPrefab == null) director.teardropVisualPrefab = Load("Assets/Prefabs/Characters/Teardrop.prefab");

            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            Selection.activeObject = director.gameObject;

            var missing = new System.Text.StringBuilder();
            if (director.playerActor == null) missing.Append(" Player Actor (expected 'Kid'),");
            if (director.playerCamera == null) missing.Append(" Player Camera,");
            if (director.bossActor == null) missing.Append(" Boss Actor (the WeepingStatue),");
            if (director.shopCounter == null) missing.Append(" Shop Counter (expected 'Shop'),");
            if (missing.Length > 0)
                Debug.LogWarning("Depression level: set up, but drag these in on Game director:" + missing.ToString().TrimEnd(','));
            else
                Debug.Log("Depression level: director is set up" + (anger != null ? " (replaced the copied Anger director)" : "")
                    + ". Save the scene and press Play — the Console will list the rooms, gates and enemies it found.");
        }

        static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
}

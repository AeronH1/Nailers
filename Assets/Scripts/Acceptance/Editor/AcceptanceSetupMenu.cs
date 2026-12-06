using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Nailers.Levels.EditorTools.RoomLevelSetup;

/***************************************************************
*file: AcceptanceSetupMenu.cs
*author: Aaron Hamm
*class: CS 4700 – Game Development
*assignment: Semester Project
*date last modified: 12/5/2026
*
*purpose: Editor menu (Nailers > Set Up Final Boss) that builds the
final boss scene, AcceptanceLevel: an arena of floor tiles and walls,
the player, the Evil Kid boss, the camera and lighting, and the game
director with its enemy waves. It also puts the scene in the build
list after the Depression level.
*
****************************************************************/

namespace Nailers.Acceptance.EditorTools
{
    // Nailers > Set Up Final Boss
    // Creates Assets/Scenes/AcceptanceLevel.unity (or opens it) and fills in whatever it's missing:
    //  - "Arena": a 9 x 9 square of Floor tiles with Walls around it
    //  - the player ("Kid", from Player.prefab) near the south wall, the Evil Kid (PlayerEvil.prefab) near the north
    //  - camera, light and an AcceptanceDirector ("Game director") with its three enemy waves:
    //    Level 1's (workers, drone), Anger's (angry workers, angry drone), Depression's (Sad workers, Tears)
    //  - the build list: ... DepressionLevel, AcceptanceLevel (Depression's exit loads it)
    // Safe to run more than once: anything already there is left alone. The scene is saved at the end.
    public static class AcceptanceSetupMenu
    {
        public const string ScenePath = "Assets/Scenes/AcceptanceLevel.unity";
        const int ArenaWidth = 9, ArenaDepth = 9;
        const float Cell = 2.2f;
        const float EvilKidScale = .85f; // well above the player's .5, so it reads as the boss

        [MenuItem("Nailers/Set Up Final Boss")]
        public static void SetUp()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                    ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            var report = new StringBuilder("Final boss setup:\n");

            // 1. Arena and floors
            BuildArena(scene, report);
            AddFloorColliders(scene, out List<Tile> tiles);
            if (tiles.Count == 0)
            {
                Debug.LogError("Final boss setup: no floor tiles (is Assets/Prefabs/Structures/Floor.prefab there?). Nothing else was set up.");
                return;
            }

            // 2. Systems, player, camera, light
            Transform systems = FindOrCreateRoot(scene, "Camera and game systems", Vector3.zero);
            PlacePlayer(scene, report);
            GameObject kid = SetUpKid(scene, tiles, report);
            Camera camera = SetUpCamera(scene, systems, report);
            Transform sun = MatchLighting(scene, systems, camera, report);
            if (kid == null)
            {
                Debug.LogError("Final boss setup: couldn't create the player (is Assets/Prefabs/Characters/Player.prefab there?).\n" + report);
                return;
            }

            // 3. Boss and director
            GameObject boss = SetUpEvilKid(scene, tiles, report);
            var director = FindOrCreateDirector<AcceptanceDirector>(scene, systems);
            LinkDirector(director, scene, kid, boss, camera, null, null, sun);
            FillWaves(director, report);

            // 4. Save, then the build order (title ... Depression, final boss)
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("Final boss setup: couldn't save the scene to " + ScenePath + ".\n" + report);
                return;
            }
            PutScenesFirstInBuild(report, Nailers.Menu.EditorTools.TitleScreenSetupMenu.GameOrder);
            Selection.activeObject = director.gameObject;
            report.Append("Saved as " + ScenePath + ". Press Play (or finish the Depression level) to fight the Evil Kid.");
            Debug.Log(report.ToString());
        }

        // ------------------------------------------------------------------ arena

        // A square of Floor tiles (2.2 m apart, like the other levels) with a Wall along every edge tile.
        static void BuildArena(Scene scene, StringBuilder report)
        {
            if (FindRootNamed(scene, "Arena") != null) { report.Append("  Arena: already built.\n"); return; }
            var floorPrefab = Load<GameObject>(PrefabsRoot + "Structures/Floor.prefab");
            var wallPrefab = Load<GameObject>(PrefabsRoot + "Structures/Wall.prefab");
            if (floorPrefab == null) { report.Append("  Arena: Floor.prefab not found.\n"); return; }

            Transform arena = FindOrCreateRoot(scene, "Arena", Vector3.zero);
            Transform floor = Child(arena, "Arena Floor"), walls = Child(arena, "Arena Walls");
            float halfW = (ArenaWidth - 1) * Cell * .5f, halfD = (ArenaDepth - 1) * Cell * .5f;
            for (int x = 0; x < ArenaWidth; x++)
                for (int z = 0; z < ArenaDepth; z++)
                    Place(floorPrefab, floor, "Floor", new Vector3(-halfW + x * Cell, 0, -halfD + z * Cell), 0, scene);

            if (wallPrefab != null)
            {
                for (int x = 0; x < ArenaWidth; x++)
                {
                    float px = -halfW + x * Cell;
                    Place(wallPrefab, walls, "Wall", new Vector3(px, 0, halfD + Cell * .5f), 0, scene);
                    Place(wallPrefab, walls, "Wall", new Vector3(px, 0, -halfD - Cell * .5f), 0, scene);
                }
                for (int z = 0; z < ArenaDepth; z++)
                {
                    float pz = -halfD + z * Cell;
                    Place(wallPrefab, walls, "Wall", new Vector3(halfW + Cell * .5f, 0, pz), 90, scene);
                    Place(wallPrefab, walls, "Wall", new Vector3(-halfW - Cell * .5f, 0, pz), 90, scene);
                }
            }
            report.Append($"  Arena: {ArenaWidth} x {ArenaDepth} floor tiles" + (wallPrefab != null ? " with walls around them.\n" : " (Wall.prefab not found, so no walls).\n"));
        }

        static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Place(GameObject prefab, Transform parent, string name, Vector3 position, float yaw, Scene scene)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(go, "Place " + name);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            return go;
        }

        static float SouthEdge => -(ArenaDepth - 1) * Cell * .5f;
        static float NorthEdge => (ArenaDepth - 1) * Cell * .5f;

        // ------------------------------------------------------------------ characters

        // A Player.prefab near the south wall (SetUpKid then turns it into "Kid"), unless one is there already.
        static void PlacePlayer(Scene scene, StringBuilder report)
        {
            if (FindRootNamed(scene, "Kid") != null) return;
            foreach (Transform t in AllTransforms(scene)) if (IsInstanceOf(t, "Characters/Player.prefab")) return;
            var prefab = Load<GameObject>(PrefabsRoot + "Characters/Player.prefab");
            if (prefab == null) return;
            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(player, "Place player");
            player.name = "Player";
            player.transform.position = new Vector3(0, .25f, SouthEdge + Cell * 1.5f);
            report.Append("  Player: placed near the south wall.\n");
        }

        // The Evil Kid: PlayerEvil.prefab inside an "Evil Kid" actor near the north wall, facing the player.
        static GameObject SetUpEvilKid(Scene scene, List<Tile> tiles, StringBuilder report)
        {
            Transform existing = FindRootNamed(scene, "Evil Kid");
            if (existing != null) { report.Append("  Boss: 'Evil Kid' already set up.\n"); return existing.gameObject; }
            var prefab = Load<GameObject>(PrefabsRoot + "Characters/PlayerEvil.prefab");
            if (prefab == null) { report.Append("  Boss: PlayerEvil.prefab not found. Add an object named 'Evil Kid' and run this again.\n"); return null; }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(model, "Place Evil Kid");
            Vector3 at = new Vector3(0, 0, NorthEdge - Cell * 1.5f);
            model.transform.position = at;
            GameObject boss = Wrap(model.transform, "Evil Kid", "Evil Kid visual", EvilKidScale, 0f, GroundAt(tiles, at) + .03f);
            // PlayerEvil's parts face backwards inside the prefab; turn the model so its face points along the
            // actor's forward, and turn the actor to face the player (south).
            Undo.RecordObject(model.transform, "Turn Evil Kid");
            model.transform.localRotation = Quaternion.Euler(0, 180, 0);
            Undo.RecordObject(boss.transform, "Turn Evil Kid");
            boss.transform.rotation = Quaternion.Euler(0, 180, 0);
            report.Append($"  Boss: 'Evil Kid' (PlayerEvil, scale {EvilKidScale}) near the north wall.\n");
            return boss;
        }

        // ------------------------------------------------------------------ waves

        // The three waves, in the order the game meets them. Waves already filled in are left alone.
        static void FillWaves(AcceptanceDirector director, StringBuilder report)
        {
            Undo.RecordObject(director, "Fill enemy waves");
            if (director.waves == null || director.waves.Length < 3)
                director.waves = new[]
                {
                    new AcceptanceDirector.Wave {label = "Level 1", atHealth = .75f},
                    new AcceptanceDirector.Wave {label = "Anger", atHealth = .5f},
                    new AcceptanceDirector.Wave {label = "Depression", atHealth = .25f},
                };
            string[][] defaults =
            {
                new[] {"ConstructionWorker", "ConstructionWorker", "Drone"},
                new[] {"ConstructionWorkerAnger", "ConstructionWorkerAnger", "DroneAnger"},
                new[] {"ConstructionWorkerSad", "ConstructionWorkerSad", "Teardrop", "Teardrop", "Teardrop"},
            };
            int filled = 0;
            for (int i = 0; i < defaults.Length; i++)
            {
                var wave = director.waves[i];
                if (wave.enemies != null && wave.enemies.Length > 0) continue;
                var list = new List<GameObject>();
                foreach (var name in defaults[i])
                {
                    var prefab = Load<GameObject>(PrefabsRoot + "Characters/" + name + ".prefab");
                    if (prefab != null) list.Add(prefab);
                }
                wave.enemies = list.ToArray();
                filled++;
            }
            EditorUtility.SetDirty(director);
            report.Append(filled > 0 ? $"  Waves: filled in {filled} (75%: Level 1's, 50%: Anger's, 25%: Depression's enemies).\n"
                                     : "  Waves: already filled in.\n");
        }
    }
}

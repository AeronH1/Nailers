using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Nailers.Levels.EditorTools.RoomLevelSetup;

namespace Nailers.Level1.EditorTools
{
    // Nailers > Set Up Level 1
    // Turns the Level 1 layout into a level that plays like the Anger tutorial and the Depression level.
    // Level 1's own steps are here; the shared ones (floors, Kid, camera, lighting, gates, shop, exit,
    // director links) are in Assets/Scripts/RoomLevel/Editor/RoomLevelSetup.cs.
    //  - the boss room grows by two columns of floor on its east side (the east wall moves out)
    //  - the Boss (the Foreman's model) is replaced by the Big Drone: a large default Drone
    //  - angry enemies are swapped for the default ones (ConstructionWorker, Drone)
    //  - a Level1Director (Game director) runs it all, with the Big Drone fight in the boss room; its exit
    //    carries coins and upgrades on to the Anger level
    //  - the build order: Title Screen, TutorialLevel, Level1, Anger_Tutorial, DepressionLevel first
    // Safe to run more than once: anything already set up is left alone. Edit > Undo reverts the whole run.
    public static class Level1SetupMenu
    {
        // The Big Drone: a Drone 2.5x the size of the room drones (.65 in the Anger scene), hovering higher.
        const float BigDroneScale = 1.6f, BigDroneHover = 1.2f;

        [MenuItem("Nailers/Set Up Level 1")]
        public static void SetUp()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "Level1" && !EditorUtility.DisplayDialog("Set Up Level 1",
                    "The open scene is '" + scene.name + "', not Level1. Set it up as a Level 1 style level anyway?", "Set up", "Cancel"))
                return;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Level 1");
            int undoGroup = Undo.GetCurrentGroup();
            var report = new StringBuilder("Level 1 setup:\n");

            // 1. Boss room size, then floors
            EnlargeBossRoom(scene, report);
            int added = AddFloorColliders(scene, out List<Tile> tiles);
            report.Append($"  Floor tiles: {tiles.Count} found, {added} given a collider.\n");
            if (tiles.Count == 0)
            {
                Debug.LogError("Level 1 setup: no floor tiles found (objects named 'Floor...'). Nothing was changed.");
                return;
            }

            // 2. Systems root, player, camera
            Transform systems = FindOrCreateRoot(scene, "Camera and game systems", Vector3.zero);
            GameObject kid = SetUpKid(scene, tiles, report);
            Camera camera = SetUpCamera(scene, systems, report);
            Transform sun = MatchLighting(scene, systems, camera, report);
            PutKidOnFloor(scene, kid, tiles, report);
            if (kid == null)
            {
                Debug.LogError("Level 1 setup: couldn't find the player (an object named 'Player' or 'Kid'). " +
                               "The floors were fixed; Edit > Undo reverts them.\n" + report);
                Undo.CollapseUndoOperations(undoGroup);
                return;
            }

            DisableOldScripts(scene, report);

            // 3. Boss and enemies
            GameObject boss = SetUpBigDrone(scene, tiles, report);
            int calmed = CalmEnemies(scene);
            if (calmed > 0) report.Append($"  Enemies: {calmed} angry enemies swapped for the default ones.\n");
            int wrapped = WrapEnemies(scene, tiles);
            report.Append($"  Enemies: {wrapped} wrapped and resized to the Anger tutorial's sizes.\n");

            // 4. Gates, shop, exit
            List<Transform> doors = FindDoors(scene);
            int posts = AddDoorColliders(doors);
            int gates = AddGates(scene, doors, tiles, kid.transform.position);
            report.Append($"  Doors: {doors.Count} found, {gates} new gates" + (posts > 0 ? $", {posts} frame(s) given post colliders.\n" : ".\n"));
            Transform shop = SetUpShop(scene, tiles, report);
            Transform exit = SetUpExit(systems, boss != null ? boss.transform.position : (Vector3?)null,
                "the Big Drone is destroyed", doors, tiles, report);

            // 5. Director
            var director = FindOrCreateDirector<Level1Director>(scene, systems);
            LinkDirector(director, scene, kid, boss, camera, shop, exit, sun);
            // Scenes set up while the boss was the Foreman still hold his name and text.
            if (director.bossName == "THE FOREMAN") { director.bossName = "THE BIG DRONE"; if (Mathf.Approximately(director.bossMaxHealth, 18)) director.bossMaxHealth = 24; }
            if (director.bossDefeatedTitle == "FOREMAN DEFEATED") director.bossDefeatedTitle = "BIG DRONE DESTROYED";

            Undo.CollapseUndoOperations(undoGroup);
            // The game's order: title screen -> tutorial -> Level 1 -> Anger -> Depression (each exit loads the next).
            PutScenesFirstInBuild(report, Nailers.Menu.EditorTools.TitleScreenSetupMenu.GameOrder);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeObject = director.gameObject;
            report.Append("Save the scene and press Play. The Console then lists the rooms, gates and enemies the director found.");
            Debug.Log(report.ToString());
        }

        // ------------------------------------------------------------------ boss room size

        const int BossRoomExtraColumns = 2;
        const string ExtensionTag = " (boss room extension)";

        // Grows the boss room ("Boss Room Floor") east by two tile columns: copies its east column of floor,
        // moves its east wall out, and extends its north and south walls to match. Done once (the copies
        // are tagged "(boss room extension)"). The space east of the boss room is empty in Level 1.
        static void EnlargeBossRoom(Scene scene, StringBuilder report)
        {
            foreach (Transform t in AllTransforms(scene))
                if (t.name.EndsWith(ExtensionTag)) { report.Append("  Boss room: already enlarged.\n"); return; }
            Transform floorGroup = FindRootNamed(scene, "Boss Room Floor");
            if (floorGroup == null) { report.Append("  Boss room: no 'Boss Room Floor' found, so its size wasn't changed.\n"); return; }

            var floor = new List<Transform>();
            foreach (Transform child in floorGroup)
                if (child.name.StartsWith("Floor") && child.GetComponentInChildren<Renderer>() != null) floor.Add(child);
            if (floor.Count < 4) { report.Append("  Boss room: too few floor tiles under 'Boss Room Floor'; size unchanged.\n"); return; }

            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var f in floor)
            {
                Vector3 p = f.position;
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            float cell = TileSpacing(floor);
            float half = cell * .5f;

            // What's there now: the east column of floor, the east wall, and the north / south wall pieces
            // above and below the east column (copied outward).
            var eastColumn = new List<Transform>();
            foreach (var f in floor) if (Mathf.Abs(f.position.x - maxX) < .4f) eastColumn.Add(f);
            var eastWall = new List<Transform>();
            Transform northEnd = null, southEnd = null;
            foreach (Transform t in AllTransforms(scene))
            {
                if (!IsWallPiece(t)) continue;
                Vector3 p = t.position;
                if (Mathf.Abs(p.x - (maxX + half)) < .5f && p.z > minZ - half - .4f && p.z < maxZ + half + .4f) eastWall.Add(t);
                else if (Mathf.Abs(p.z - (maxZ + half)) < .5f && Mathf.Abs(p.x - maxX) < .6f) northEnd = t;
                else if (Mathf.Abs(p.z - (minZ - half)) < .5f && Mathf.Abs(p.x - maxX) < .6f) southEnd = t;
            }
            if (eastWall.Count == 0)
            {
                report.Append("  Boss room: couldn't find its east wall, so its size wasn't changed.\n");
                return;
            }

            Vector3 step = new Vector3(cell, 0, 0);
            int copies = 0;
            for (int k = 1; k <= BossRoomExtraColumns; k++)
            {
                foreach (var tile in eastColumn) { Duplicate(tile, tile.position + step * k, "Floor" + ExtensionTag); copies++; }
                if (northEnd != null) { Duplicate(northEnd, northEnd.position + step * k, northEnd.name + ExtensionTag); copies++; }
                if (southEnd != null) { Duplicate(southEnd, southEnd.position + step * k, southEnd.name + ExtensionTag); copies++; }
            }
            foreach (var w in eastWall)
            {
                Undo.RecordObject(w, "Enlarge boss room");
                w.position += step * BossRoomExtraColumns;
            }
            report.Append($"  Boss room: {BossRoomExtraColumns} columns wider ({copies} floor / wall pieces added, east wall moved out " +
                          $"{cell * BossRoomExtraColumns:0.0} m)." + (northEnd == null || southEnd == null ? " Check the new corners: a north or south wall piece wasn't found to copy." : "") + "\n");
        }

        // Level 1's boss is the Big Drone. It goes where the Boss prefab (the Foreman model) stands, which it
        // replaces; a Foreman set up by an earlier run of this tool is replaced the same way.
        static GameObject SetUpBigDrone(Scene scene, List<Tile> tiles, StringBuilder report)
        {
            Transform existing = FindRootNamed(scene, "Big Drone");
            if (existing != null) { report.Append("  Boss: 'Big Drone' already set up.\n"); return existing.gameObject; }

            Transform old = FindRootNamed(scene, "The Foreman");
            if (old == null)
                foreach (Transform t in AllTransforms(scene))
                    if (IsInstanceOf(t, "Characters/Boss.prefab")) { old = t; break; }
            var droneAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Characters/Drone.prefab");
            if (old == null || droneAsset == null)
            {
                report.Append(old == null ? "  Boss: no Boss prefab in the scene, so there's no boss fight.\n"
                                          : "  Boss: Drone.prefab is missing, so the boss wasn't changed.\n");
                return null;
            }

            Vector3 at = old.position; at.y = GroundAt(tiles, old.position) + .03f;
            var root = new GameObject("Big Drone");
            Undo.RegisterCreatedObjectUndo(root, "Create Big Drone");
            Undo.SetTransformParent(root.transform, old.parent, "Create Big Drone");
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, Mathf.Round(old.eulerAngles.y / 90f) * 90f, 0));
            root.transform.SetSiblingIndex(old.GetSiblingIndex());

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(droneAsset, root.transform);
            Undo.RegisterCreatedObjectUndo(visual, "Create Big Drone");
            visual.name = "Big Drone visual";
            visual.transform.localPosition = new Vector3(0, BigDroneHover, 0);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * BigDroneScale;

            string replaced = old.name;
            Undo.DestroyObjectImmediate(old.gameObject);
            report.Append($"  Boss: '{replaced}' replaced by the 'Big Drone' (a Drone at scale {BigDroneScale}).\n");
            return root;
        }
    }
}

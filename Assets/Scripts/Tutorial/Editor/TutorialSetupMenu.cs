using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Nailers.Levels.EditorTools.RoomLevelSetup;

namespace Nailers.Tutorial.EditorTools
{
    // Nailers > Set Up Tutorial
    // Turns TutorialLevel.unity (two rooms joined by a door) into the tutorial:
    //  - the start room is the one away from the exit door (the door frame with floor on one side only);
    //    the fight room is the one with the exit door
    //  - the shared room-level steps: floor colliders, Kid (added from Player.prefab if the scene has no player;
    //    moved into the start room if he's outside it), camera, Anger / Depression lighting, old scripts off,
    //    a gate in each door frame, the shop (a ShopWall + counter go in the start room if there's none)
    //  - a worker and a drone (default enemies) in the second room - the tutorial fights them one at a time
    //  - the exit point just inside the second room's outer door
    //  - a TutorialDirector (Game director) that runs the step-by-step prompts and then loads Level 1
    //  - the build order: Title Screen, TutorialLevel, Level1, Anger_Tutorial, DepressionLevel first
    // Safe to run more than once: anything already set up is left alone. Edit > Undo reverts the whole run
    // (except the build order, which is a project setting).
    public static class TutorialSetupMenu
    {
        const string TutorialScene = "Assets/Scenes/TutorialLevel.unity";
        const string NextScene = "Assets/Scenes/Level1.unity";

        [MenuItem("Nailers/Set Up Tutorial")]
        public static void SetUp()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "TutorialLevel" && !EditorUtility.DisplayDialog("Set Up Tutorial",
                    "The open scene is '" + scene.name + "', not TutorialLevel. Set it up as the tutorial anyway?", "Set up", "Cancel"))
                return;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Tutorial");
            int undoGroup = Undo.GetCurrentGroup();
            var report = new StringBuilder("Tutorial setup:\n");

            // 1. Floors
            int added = AddFloorColliders(scene, out List<Tile> tiles);
            report.Append($"  Floor tiles: {tiles.Count} found, {added} given a collider.\n");
            if (tiles.Count == 0)
            {
                Debug.LogError("Tutorial setup: no floor tiles found (objects named 'Floor...'). Nothing was changed.");
                return;
            }

            // 2. Which room is which: the fight room has the exit door, the start room is the other one.
            List<Transform> doors = FindDoors(scene);
            var rooms = TileGroups(scene);
            if (rooms.Count < 2)
            {
                Debug.LogError("Tutorial setup: found " + rooms.Count + " room(s); it needs two (floor tiles grouped under " +
                               "two parents, e.g. 'Room' and 'Room (1)'). Only the floors were changed.\n" + report);
                Undo.CollapseUndoOperations(undoGroup);
                return;
            }
            Transform exitDoor = FindExitDoor(doors, tiles);
            Vector3 existingPlayer;
            bool hasPlayer = TryFindPlayer(scene, out existingPlayer);
            Vector3 start = hasPlayer ? NearestCenter(rooms, existingPlayer)
                          : exitDoor != null ? FarthestCenter(rooms, exitDoor.position) : rooms[0];
            Vector3 fight = exitDoor != null ? NearestCenter(rooms, exitDoor.position) : FarthestCenter(rooms, start);
            if (FlatDistance(fight, start) < .5f) fight = FarthestCenter(rooms, start);

            // 3. Systems root, player, camera, lighting, leftovers
            Transform systems = FindOrCreateRoot(scene, "Camera and game systems", Vector3.zero);
            if (!hasPlayer) SpawnPlayer(start, tiles, report);
            GameObject kid = SetUpKid(scene, tiles, report);
            PutKidOnFloor(scene, kid, tiles, report);
            Camera camera = SetUpCamera(scene, systems, report);
            Transform sun = MatchLighting(scene, systems, camera, report);
            DisableOldScripts(scene, report);
            if (kid == null)
            {
                Debug.LogError("Tutorial setup: couldn't find the player (an object named 'Player' or 'Kid'). " +
                               "Edit > Undo reverts what was done.\n" + report);
                Undo.CollapseUndoOperations(undoGroup);
                return;
            }

            // 4. The fight room's worker and drone
            Vector3? fightRoom = PlaceTutorialEnemies(scene, fight, kid.transform.position, tiles, report);
            int wrapped = WrapEnemies(scene, tiles);
            if (wrapped > 0) report.Append($"  Enemies: {wrapped} wrapped and sized like the Anger tutorial's.\n");

            // 5. Gates, shop, exit
            int posts = AddDoorColliders(doors);
            int gates = AddGates(scene, doors, tiles, kid.transform.position);
            report.Append($"  Doors: {doors.Count} found, {gates} new gates" + (posts > 0 ? $", {posts} frame(s) given post colliders.\n" : ".\n"));
            if (!HasShop(scene)) PlaceShopWall(start, rooms, doors, tiles, report);
            Transform shop = SetUpShop(scene, tiles, report);
            Transform exit = SetUpExit(systems, fightRoom, "the tutorial's last step comes up", doors, tiles, report);

            // 6. Director
            var director = FindOrCreateDirector<TutorialDirector>(scene, systems);
            LinkDirector(director, scene, kid, null, camera, shop, exit, sun);

            Undo.CollapseUndoOperations(undoGroup);
            PutScenesFirstInBuild(report, Nailers.Menu.EditorTools.TitleScreenSetupMenu.GameOrder);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeObject = director.gameObject;
            report.Append("Save the scene and press Play. The Console then lists the rooms, gates and enemies the director found.");
            Debug.Log(report.ToString());
        }

        // A ConstructionWorker and a Drone (the default enemies) in the fight room: the worker in the middle,
        // the drone toward the back. Skipped if that room already has enemies. Returns the fight room's middle.
        static Vector3? PlaceTutorialEnemies(Scene scene, Vector3 fightCenter, Vector3 kid, List<Tile> tiles, StringBuilder report)
        {
            foreach (Transform t in AllTransforms(scene))
            {
                string n = t.name.ToLowerInvariant();
                if ((n.Contains("worker") || n.Contains("drone")) && OnFloor(tiles, t.position) && FlatDistance(t.position, fightCenter) < 6f)
                {
                    report.Append("  Enemies: the fight room already has enemies, so none were added.\n");
                    return fightCenter;
                }
            }
            Vector3 away = Flat(fightCenter - kid).normalized;            // deeper into the room
            if (away.sqrMagnitude < .01f) away = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            Vector3 workerAt = fightCenter, droneAt = fightCenter + away * 2.2f + side * 2.2f;
            if (!OnFloor(tiles, droneAt)) droneAt = fightCenter + away * 2.2f;
            if (!OnFloor(tiles, droneAt)) droneAt = fightCenter + side * 2.2f;
            Place(scene, "ConstructionWorker", "Tutorial worker", workerAt, -away, tiles);
            Place(scene, "Drone", "Tutorial drone", droneAt, -away, tiles);
            report.Append("  Enemies: a worker and a drone added to the fight room (fought one at a time).\n");
            return fightCenter;
        }

        // ------------------------------------------------------------------ rooms, player, shop

        // The middle of each room: floor tiles grouped by their parent object.
        static List<Vector3> TileGroups(Scene scene)
        {
            var groups = new Dictionary<Transform, List<Vector3>>();
            foreach (Transform t in AllTransforms(scene))
            {
                if (!t.name.StartsWith("Floor") || t.parent == null || !TryRendererBounds(t.gameObject, out Bounds b)) continue;
                if (b.size.x > 3f || b.size.z > 3f || b.size.x < 1.6f) continue;
                if (!groups.TryGetValue(t.parent, out var list)) groups[t.parent] = list = new List<Vector3>();
                list.Add(t.position);
            }
            var centers = new List<Vector3>();
            foreach (var list in groups.Values)
            {
                Vector3 c = Vector3.zero;
                foreach (var p in list) c += p;
                centers.Add(c / list.Count);
            }
            return centers;
        }

        static Vector3 NearestCenter(List<Vector3> centers, Vector3 p)
        {
            Vector3 best = centers[0];
            foreach (var c in centers) if (FlatDistance(c, p) < FlatDistance(best, p)) best = c;
            return best;
        }

        static Vector3 FarthestCenter(List<Vector3> centers, Vector3 p)
        {
            Vector3 best = centers[0];
            foreach (var c in centers) if (FlatDistance(c, p) > FlatDistance(best, p)) best = c;
            return best;
        }

        // The door frame with floor on one side only.
        static Transform FindExitDoor(List<Transform> doors, List<Tile> tiles)
        {
            foreach (var d in doors)
            {
                Vector3 f = Flat(d.forward).normalized;
                if (OnFloor(tiles, d.position + f * 1.3f) != OnFloor(tiles, d.position - f * 1.3f)) return d;
            }
            return null;
        }

        static bool TryFindPlayer(Scene scene, out Vector3 at)
        {
            foreach (Transform t in AllTransforms(scene))
                if (t.name == "Kid" || IsInstanceOf(t, "Characters/Player.prefab")) { at = t.position; return true; }
            at = default;
            return false;
        }

        // No player in the scene: add one from Player.prefab in the middle of the start room
        // (SetUpKid then turns it into "Kid" / "Kid visual").
        static void SpawnPlayer(Vector3 at, List<Tile> tiles, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Characters/Player.prefab");
            if (asset == null) { report.Append("  Player: Player.prefab is missing, so no player was added.\n"); return; }
            var player = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            Undo.RegisterCreatedObjectUndo(player, "Add player");
            player.name = "Player";
            at.y = GroundAt(tiles, at) + .05f;
            player.transform.SetPositionAndRotation(at, Quaternion.identity);
            report.Append("  Player: the scene had no player, so one was added from Player.prefab in the start room.\n");
        }

        static bool HasShop(Scene scene)
        {
            foreach (Transform t in AllTransforms(scene))
                if (t.gameObject.activeInHierarchy && (t.name == "Shop" || t.name.StartsWith("ShopWall") || IsInstanceOf(t, "Structures/Shop.prefab")))
                    return true;
            return false;
        }

        // No shop in the scene: a ShopWall (SetUpShop then puts the counter in front of it) against the start
        // room's wall farthest from its doorway, facing into the room.
        static void PlaceShopWall(Vector3 start, List<Vector3> rooms, List<Transform> doors, List<Tile> tiles, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Structures/ShopWall.prefab");
            if (asset == null) return;
            Transform door = null;
            foreach (var d in doors) if (door == null || FlatDistance(d.position, start) < FlatDistance(door.position, start)) door = d;
            Vector3 toDoor = door != null ? Flat(door.position - start) : Vector3.forward;
            toDoor = Mathf.Abs(toDoor.x) > Mathf.Abs(toDoor.z) ? new Vector3(Mathf.Sign(toDoor.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toDoor.z));
            // The start room's last row of tiles away from the door, then 0.9 further (0.2 in from the wall).
            float farthest = 0;
            foreach (var tile in tiles)
                if (NearestCenter(rooms, tile.center) == start)
                    farthest = Mathf.Max(farthest, Vector3.Dot(Flat(tile.center - start), -toDoor));
            Vector3 edge = start - toDoor * farthest;
            Vector3 at = edge - toDoor * .9f;
            at.y = GroundAt(tiles, edge);
            var wall = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            Undo.RegisterCreatedObjectUndo(wall, "Add shop");
            wall.name = "ShopWall";
            wall.transform.SetPositionAndRotation(at, Quaternion.LookRotation(toDoor));
            report.Append("  Shop: the scene had no shop, so a ShopWall and counter were added to the start room.\n");
        }

        static void Place(Scene scene, string prefab, string name, Vector3 at, Vector3 facing, List<Tile> tiles)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Characters/" + prefab + ".prefab");
            if (asset == null) { Debug.LogWarning("Tutorial setup: missing " + prefab + ".prefab"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            Undo.RegisterCreatedObjectUndo(go, "Add tutorial enemy");
            go.name = name;
            at.y = GroundAt(tiles, at) + .03f;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
        }
    }
}

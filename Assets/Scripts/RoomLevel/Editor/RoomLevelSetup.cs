using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nailers.Levels.EditorTools
{
    // The setup steps shared by the room levels' "Nailers > Set Up ..." menus (Level 1, the tutorial).
    // Each step works on the open scene, records Undo, and is safe to run again (it skips what's done).
    //  - AddFloorColliders: every floor tile gets a collider, so the director can find the rooms
    //  - SetUpKid / PutKidOnFloor: "Player" becomes "Kid" (+ "Kid visual"); old movement / gun / stats scripts come off
    //  - SetUpCamera, MatchLighting: camera under "Camera and game systems"; Anger / Depression lighting
    //  - DisableOldScripts: stray old NailThrower guns and old Shop scripts are switched off / removed
    //  - CalmEnemies, WrapEnemies, Wrap: default enemies, wrapped and sized like the Anger scene's actors
    //  - FindDoors, AddDoorColliders, AddGates: a road-barrier gate ("Room N Gate") in every door frame
    //  - SetUpShop: a shop counter in front of the ShopWall (a ShopWall is added to the shop room if missing)
    //  - SetUpExit: the exit point just inside the exit door (the door frame with floor on one side only)
    //  - FindOrCreateDirector, LinkDirector: the "Game director" and its links, visuals and audio
    //  - PutScenesFirstInBuild: the build order
    public static class RoomLevelSetup
    {
        public const string PrefabsRoot = "Assets/Prefabs/";
        public const float KidScale = .5f, DroneHover = .85f;

        // Visual sizes used for these characters in Anger_Tutorial.unity.
        public static readonly Dictionary<string, float> EnemyScales = new Dictionary<string, float>
        {
            {"ConstructionWorker", 1.55f},
            {"ConstructionWorkerAnger", .72f},
            {"ConstructionWorkerSad", .72f},
            {"Drone", .65f},
            {"DroneAnger", .65f},
        };

        // Each angry enemy's default version (CalmEnemies).
        public static readonly Dictionary<string, string> CalmVersions = new Dictionary<string, string>
        {
            {"ConstructionWorkerAnger", "ConstructionWorker"},
            {"DroneAnger", "Drone"},
        };

        // The Anger tutorial's / Depression level's light and camera background.
        public static readonly Color SiteLightColor = new Color(1f, .84f, .72f);
        public static readonly Color CameraBackground = new Color(.02f, .03f, .04f, 1f);

        public static readonly Regex GateName = new Regex(@"^\s*room\s*(\d+)\b.*\bgate\b", RegexOptions.IgnoreCase);

        public struct Tile { public Vector3 center; public float top; }

        // Typical gap between neighbouring tiles (2.2 in this project).
        public static float TileSpacing(List<Transform> floor)
        {
            var gaps = new List<float>();
            foreach (var a in floor)
            {
                float best = float.MaxValue;
                foreach (var b in floor)
                {
                    float d = FlatDistance(a.position, b.position);
                    if (d > .5f && d < best) best = d;
                }
                if (best < float.MaxValue) gaps.Add(best);
            }
            if (gaps.Count == 0) return 2.2f;
            gaps.Sort();
            return gaps[gaps.Count / 2];
        }

        public static bool IsWallPiece(Transform t)
        {
            if (!t.gameObject.activeInHierarchy || !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) return false;
            string file = Path.GetFileNameWithoutExtension(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) ?? "");
            return file.StartsWith("Wall");
        }

        // A copy of a scene piece that keeps its prefab link and the box colliders added to it in the scene.
        public static GameObject Duplicate(Transform template, Vector3 position, string name)
        {
            GameObject copy = null;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(template.gameObject);
            if (source != null && PrefabUtility.IsOutermostPrefabInstanceRoot(template.gameObject))
                copy = PrefabUtility.InstantiatePrefab(source, template.parent) as GameObject;
            if (copy == null) copy = Object.Instantiate(template.gameObject, template.parent);
            Undo.RegisterCreatedObjectUndo(copy, "Enlarge boss room");
            copy.name = name;
            copy.transform.localRotation = template.localRotation;
            copy.transform.localScale = template.localScale;
            copy.transform.position = position;

            var from = template.GetComponents<BoxCollider>();
            var to = new List<BoxCollider>(copy.GetComponents<BoxCollider>());
            for (int i = 0; i < from.Length; i++)
            {
                if (i >= to.Count) to.Add(copy.AddComponent<BoxCollider>());
                to[i].size = from[i].size; to[i].center = from[i].center;
                to[i].isTrigger = from[i].isTrigger; to[i].enabled = from[i].enabled;
            }
            for (int i = from.Length; i < to.Count; i++) to[i].enabled = false;
            return copy;
        }

        // ------------------------------------------------------------------ floors

        // Most of Level 1's tiles only have a disabled 1x1 collider, so the director can't see them.
        // Each tile gets one box, 0.2 thick, flush with the tile's top (same as the tiles that already work).
        public static int AddFloorColliders(Scene scene, out List<Tile> tiles)
        {
            tiles = new List<Tile>();
            int added = 0;
            foreach (Transform t in AllTransforms(scene))
            {
                if (!t.name.Trim().StartsWith("Floor", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (!t.gameObject.activeInHierarchy || !TryRendererBounds(t.gameObject, out Bounds b)) continue;
                if (b.size.x < 1.6f || b.size.z < 1.6f || b.size.x > 3f || b.size.z > 3f || b.size.y > 1f) continue;
                if (IsInsideOtherTile(t, tiles)) continue;
                tiles.Add(new Tile {center = b.center, top = b.max.y});
                if (HasTileCollider(t)) continue;

                var box = Undo.AddComponent<BoxCollider>(t.gameObject);
                box.center = t.InverseTransformPoint(new Vector3(b.center.x, b.max.y - .1f, b.center.z));
                Vector3 size = t.InverseTransformVector(new Vector3(b.size.x, .2f, b.size.z));
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                added++;
            }
            return added;
        }

        // A tile whose parent is also a tile (shouldn't happen, but don't double count it).
        public static bool IsInsideOtherTile(Transform t, List<Tile> tiles)
        {
            for (var p = t.parent; p != null; p = p.parent)
                if (p.name.Trim().StartsWith("Floor", System.StringComparison.OrdinalIgnoreCase) && TryRendererBounds(p.gameObject, out Bounds pb)
                    && pb.size.x < 3f && pb.size.z < 3f) return true;
            return false;
        }

        public static bool HasTileCollider(Transform t)
        {
            foreach (var box in t.GetComponents<BoxCollider>())
            {
                if (!box.enabled) continue;
                Vector3 s = Vector3.Scale(box.size, t.lossyScale);
                if (Mathf.Abs(s.x) >= 1f && Mathf.Abs(s.z) >= 1f) return true;
            }
            return false;
        }

        public static float GroundAt(List<Tile> tiles, Vector3 p)
        {
            float best = float.MaxValue, y = p.y;
            foreach (var tile in tiles)
            {
                float d = FlatDistance(tile.center, p);
                if (d < best) { best = d; y = tile.top; }
            }
            return y;
        }

        public static bool OnFloor(List<Tile> tiles, Vector3 p)
        {
            foreach (var tile in tiles) if (FlatDistance(tile.center, p) < 1.3f) return true;
            return false;
        }

        // ------------------------------------------------------------------ player and camera

        public static GameObject SetUpKid(Scene scene, List<Tile> tiles, StringBuilder report)
        {
            Transform existing = FindRootNamed(scene, "Kid");
            if (existing != null)
            {
                report.Append("  Player: 'Kid' already set up.\n");
                return existing.gameObject;
            }
            Transform player = null;
            foreach (Transform t in AllTransforms(scene))
                if (IsInstanceOf(t, "Characters/Player.prefab") && (player == null || t.name == "Player")) player = t;
            if (player == null) player = FindRootNamed(scene, "Player");
            if (player == null) return null;

            Vector3 at = player.position;
            at.y = GroundAt(tiles, at) + .05f;
            var kid = new GameObject("Kid");
            Undo.RegisterCreatedObjectUndo(kid, "Create Kid");
            kid.transform.SetPositionAndRotation(at, Quaternion.identity);
            Undo.SetTransformParent(kid.transform, player.parent, "Create Kid");
            kid.transform.SetSiblingIndex(player.GetSiblingIndex());

            // The old Level 1 scripts would fight the director's own player controller and stats.
            int removed = 0;
            foreach (var script in player.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (script == null) continue;
                if (script is PlayerMovement || script is NailThrower || script is PlayerStats || script is LegacyPlayerMovement || script is PlayerHearts)
                    removed += RemoveComponent(script) ? 1 : 0;
            }
            foreach (var body in player.GetComponentsInChildren<CharacterController>(true)) removed += RemoveComponent(body) ? 1 : 0;
            foreach (var body in player.GetComponentsInChildren<Rigidbody>(true)) removed += RemoveComponent(body) ? 1 : 0;

            // The director builds the held nail gun itself.
            foreach (Transform child in player.GetComponentsInChildren<Transform>(true))
                if (child != player && child.name.ToLowerInvariant().Contains("nailgun") && child.gameObject.activeSelf)
                {
                    Undo.RecordObject(child.gameObject, "Hide old nail gun");
                    child.gameObject.SetActive(false);
                }

            Undo.SetTransformParent(player, kid.transform, "Create Kid");
            Undo.RecordObject(player, "Create Kid");
            Undo.RecordObject(player.gameObject, "Create Kid");
            player.name = "Kid visual";
            player.localPosition = Vector3.zero;
            player.localRotation = Quaternion.identity;
            player.localScale = Vector3.one * KidScale;
            report.Append($"  Player: 'Player' is now 'Kid' / 'Kid visual' (scale {KidScale}); removed {removed} old player script(s), hid the old nail gun.\n");
            return kid;
        }

        public static Camera SetUpCamera(Scene scene, Transform systems, StringBuilder report)
        {
            Camera camera = systems.GetComponentInChildren<Camera>(true);
            if (camera == null)
            {
                foreach (Transform t in AllTransforms(scene))
                {
                    var c = t.GetComponent<Camera>();
                    if (c != null && (camera == null || c.CompareTag("MainCamera"))) camera = c;
                }
                if (camera == null)
                {
                    var go = new GameObject("Main Camera");
                    Undo.RegisterCreatedObjectUndo(go, "Create camera");
                    go.tag = "MainCamera";
                    camera = go.AddComponent<Camera>();
                    go.AddComponent<AudioListener>();
                }
                Undo.SetTransformParent(camera.transform, systems, "Move camera");
                Undo.RecordObject(camera.transform, "Move camera");
                camera.transform.localScale = Vector3.one;
            }
            // The director moves the camera itself (same angle as the Anger tutorial).
            int removed = 0;
            foreach (var follow in camera.GetComponents<HadesCamera>()) removed += RemoveComponent(follow) ? 1 : 0;
            report.Append($"  Camera: '{camera.name}' is under '{systems.name}'" + (removed > 0 ? ", HadesCamera removed.\n" : ".\n"));
            return camera;
        }

        // ------------------------------------------------------------------ lighting

        // Same look as Anger_Tutorial / DepressionLevel: one warm directional "Site light" with no shadows,
        // a near-black camera background, and no scene post-processing (Level 1 had the sample Bloom /
        // Vignette / Tonemapping volume). The director sets the sun angle and ambient colour at Play.
        public static Transform MatchLighting(Scene scene, Transform systems, Camera camera, StringBuilder report)
        {
            Light site = null;
            foreach (Transform t in AllTransforms(scene))
            {
                var l = t.GetComponent<Light>();
                if (l == null || l.type != LightType.Directional) continue;
                if (site == null || t.name == "Site light") site = l;
            }
            if (site == null)
            {
                var go = new GameObject("Site light");
                Undo.RegisterCreatedObjectUndo(go, "Create site light");
                site = go.AddComponent<Light>();
                site.type = LightType.Directional;
            }
            if (site.transform.parent != systems) Undo.SetTransformParent(site.transform, systems, "Move site light");
            Undo.RecordObject(site, "Match lighting");
            Undo.RecordObject(site.transform, "Match lighting");
            Undo.RecordObject(site.gameObject, "Match lighting");
            site.gameObject.name = "Site light";
            site.transform.localPosition = new Vector3(0, 12, 0);
            site.transform.localScale = Vector3.one;
            site.color = SiteLightColor;
            site.intensity = 1f;
            site.shadows = LightShadows.None;
            site.enabled = true;
            // Any other directional light would double the lighting.
            foreach (Transform t in AllTransforms(scene))
            {
                var l = t.GetComponent<Light>();
                if (l == null || l == site || l.type != LightType.Directional || !t.gameObject.activeSelf) continue;
                Undo.RecordObject(t.gameObject, "Match lighting");
                t.gameObject.SetActive(false);
            }

            if (camera != null)
            {
                Undo.RecordObject(camera, "Match lighting");
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = CameraBackground;
            }

            // Post-processing volumes (URP "Volume" components): neither Anger nor Depression has one.
            int volumes = 0;
            foreach (Transform t in AllTransforms(scene))
            {
                if (!t.gameObject.activeSelf) continue;
                foreach (var c in t.GetComponents<Component>())
                    if (c != null && c.GetType().Name == "Volume")
                    {
                        Undo.RecordObject(t.gameObject, "Match lighting");
                        t.gameObject.SetActive(false);
                        volumes++;
                        break;
                    }
            }
            report.Append("  Lighting: warm 'Site light' (no shadows), dark camera background" +
                          (volumes > 0 ? $", {volumes} post-processing volume(s) switched off.\n" : ".\n"));
            return site.transform;
        }

        // ------------------------------------------------------------------ boss and enemies

        // Replaces each angry enemy with its default prefab in the same place (keeping a wrapper's size).
        public static int CalmEnemies(Scene scene)
        {
            var found = new List<(Transform t, string calm)>();
            foreach (Transform t in AllTransforms(scene))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                if (string.IsNullOrEmpty(path) || !path.StartsWith(PrefabsRoot + "Characters/")) continue;
                if (CalmVersions.TryGetValue(Path.GetFileNameWithoutExtension(path), out string calm)) found.Add((t, calm));
            }
            int swapped = 0;
            foreach (var e in found)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Characters/" + e.calm + ".prefab");
                if (asset == null) { Debug.LogWarning("Level 1 setup: missing prefab " + e.calm + ".prefab"); continue; }
                Transform old = e.t;
                var calm = (GameObject)PrefabUtility.InstantiatePrefab(asset, old.parent);
                Undo.RegisterCreatedObjectUndo(calm, "Use default enemies");
                calm.transform.SetPositionAndRotation(old.position, old.rotation);
                calm.transform.SetSiblingIndex(old.GetSiblingIndex());
                bool visual = old.name.EndsWith(" visual"); // already inside an actor wrapper from an earlier run
                calm.transform.localScale = visual && EnemyScales.TryGetValue(e.calm, out float s) ? Vector3.one * s : old.localScale;
                calm.name = WithoutAnger(old.name);
                if (visual && old.parent != null && old.parent.name.Contains("Anger"))
                {
                    Undo.RecordObject(old.parent.gameObject, "Use default enemies");
                    old.parent.name = WithoutAnger(old.parent.name);
                }
                Undo.DestroyObjectImmediate(old.gameObject);
                swapped++;
            }
            return swapped;
        }

        public static string WithoutAnger(string name)
        {
            string n = Regex.Replace(name, "anger", "", RegexOptions.IgnoreCase).Replace("  ", " ").Trim();
            return n.Length > 0 ? n : name;
        }


        public static int WrapEnemies(Scene scene, List<Tile> tiles)
        {
            var found = new List<(Transform t, float scale, bool drone)>();
            foreach (Transform t in AllTransforms(scene))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                if (string.IsNullOrEmpty(path) || !path.StartsWith(PrefabsRoot + "Characters/")) continue;
                if (!EnemyScales.TryGetValue(Path.GetFileNameWithoutExtension(path), out float scale)) continue;
                if (t.name.EndsWith(" visual")) continue; // already wrapped
                found.Add((t, scale, path.Contains("Drone")));
            }
            foreach (var e in found)
                Wrap(e.t, e.t.name, e.t.name + " visual", e.scale, e.drone ? DroneHover : 0f, GroundAt(tiles, e.t.position) + .03f);
            return found.Count;
        }

        // An empty "actor" on the floor holding the model, like the Anger scene's actors: the director
        // puts its CharacterController on the actor, so the model can be any size without changing the body.
        public static GameObject Wrap(Transform model, string rootName, string visualName, float scale, float hover, float groundY)
        {
            var root = new GameObject(rootName);
            Undo.RegisterCreatedObjectUndo(root, "Wrap " + rootName);
            Vector3 at = model.position; at.y = groundY;
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, Mathf.Round(model.eulerAngles.y / 90f) * 90f, 0));
            Undo.SetTransformParent(root.transform, model.parent, "Wrap " + rootName);
            root.transform.SetSiblingIndex(model.GetSiblingIndex());
            Undo.SetTransformParent(model, root.transform, "Wrap " + rootName);
            Undo.RecordObject(model, "Wrap " + rootName);
            Undo.RecordObject(model.gameObject, "Wrap " + rootName);
            model.name = visualName;
            model.localPosition = new Vector3(0, hover, 0);
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one * scale;
            return root;
        }

        // ------------------------------------------------------------------ doors and gates

        public static List<Transform> FindDoors(Scene scene)
        {
            var doors = new List<Transform>();
            foreach (Transform t in AllTransforms(scene))
            {
                if (!t.gameObject.activeInHierarchy || !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                string file = Path.GetFileNameWithoutExtension(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) ?? "");
                if (file == "Door") doors.Add(t);
            }
            return doors;
        }

        // A door frame dragged in straight from Models/Door.obj has no colliders: give it the Door prefab's
        // two posts and lintel, so you can't walk through the frame and the rooms stay separate.
        public static int AddDoorColliders(List<Transform> doors)
        {
            int fixedFrames = 0;
            foreach (var door in doors)
            {
                bool hasCollider = false;
                foreach (var c in door.GetComponentsInChildren<Collider>()) if (c.enabled) { hasCollider = true; break; }
                if (hasCollider) continue;
                AddBox(door.gameObject, new Vector3(.5f, 2.5f, .2f), new Vector3(.85f, 1.25f, 0));
                AddBox(door.gameObject, new Vector3(.5f, 2.5f, .2f), new Vector3(-.85f, 1.25f, 0));
                AddBox(door.gameObject, new Vector3(2.2f, .715f, .2f), new Vector3(0, 2.15f, 0));
                fixedFrames++;
            }
            return fixedFrames;
        }

        public static void AddBox(GameObject go, Vector3 size, Vector3 center)
        {
            var box = Undo.AddComponent<BoxCollider>(go);
            box.size = size;
            box.center = center;
        }

        // One road-barrier gate per door frame, the same object the Depression level uses
        // (empty + 1.2 x 2 box + RoadBlock child). The director works out which room owns it.
        public static int AddGates(Scene scene, List<Transform> doors, List<Tile> tiles, Vector3 start)
        {
            var existing = new List<Transform>();
            int highest = 0;
            foreach (Transform t in AllTransforms(scene))
            {
                var m = GateName.Match(t.name);
                if (!m.Success) continue;
                existing.Add(t);
                highest = Mathf.Max(highest, int.Parse(m.Groups[1].Value));
            }
            var todo = new List<Transform>();
            foreach (var door in doors)
            {
                bool done = false;
                foreach (var g in existing) if (FlatDistance(g.position, door.position) < 1f) { done = true; break; }
                if (!done) todo.Add(door);
            }
            // Numbered from the start outward (the number only names the room in the Console log).
            todo.Sort((a, b) => FlatDistance(a.position, start).CompareTo(FlatDistance(b.position, start)));
            if (todo.Count == 0) return 0;

            Transform parent = FindOrCreateRoot(scene, "Doors and gates", Vector3.zero);
            var barrier = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Decoration/RoadBlock.prefab");
            foreach (var door in todo)
            {
                var gate = new GameObject($"Room {++highest} Gate");
                Undo.RegisterCreatedObjectUndo(gate, "Create gate");
                Undo.SetTransformParent(gate.transform, parent, "Create gate");
                Vector3 at = door.position; at.y = GroundAt(tiles, door.position);
                // Door frames stand across the doorway, so the frame's forward is the way through.
                gate.transform.SetPositionAndRotation(at, Quaternion.Euler(0, Mathf.Round(door.eulerAngles.y / 90f) * 90f, 0));
                var box = gate.AddComponent<BoxCollider>();
                box.size = new Vector3(1.2f, 2f, .22f);
                box.center = new Vector3(0, 1f, 0);
                if (barrier != null)
                {
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(barrier, gate.transform);
                    visual.name = "Road barrier";
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity;
                    visual.transform.localScale = new Vector3(.5f, 1f, 1f);
                }
            }
            return todo.Count;
        }

        // ------------------------------------------------------------------ shop and exit

        public static Transform SetUpShop(Scene scene, List<Tile> tiles, StringBuilder report)
        {
            foreach (Transform t in AllTransforms(scene))
                if (t.name == "Shop" && t.gameObject.activeInHierarchy) { report.Append("  Shop: 'Shop' already set up.\n"); return t; }

            Transform wall = null;
            foreach (Transform t in AllTransforms(scene))
                if (IsInstanceOf(t, "Structures/ShopWall.prefab") || (wall == null && t.name.StartsWith("ShopWall") && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)))
                    wall = t;
            var counterAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Structures/Shop.prefab");
            if (wall == null && counterAsset != null) wall = AddShopWall(scene, report);
            if (wall == null || counterAsset == null)
            {
                report.Append("  Shop: no ShopWall found, so no shop counter was added (drop a Shop prefab in and name its parent 'Shop').\n");
                return null;
            }
            // In front of the wall = the side with floor (in Anger the counter sits 0.8 in front of the back wall).
            Vector3 forward = Flat(wall.forward).normalized;
            if (!OnFloor(tiles, wall.position + forward * 1.5f) && OnFloor(tiles, wall.position - forward * 1.5f)) forward = -forward;
            Vector3 at = wall.position + forward * .8f; at.y = GroundAt(tiles, at);

            var shop = new GameObject("Shop");
            Undo.RegisterCreatedObjectUndo(shop, "Create shop");
            Undo.SetTransformParent(shop.transform, wall.parent, "Create shop");
            shop.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
            var counter = (GameObject)PrefabUtility.InstantiatePrefab(counterAsset, shop.transform);
            counter.name = "Shop counter";
            counter.transform.localPosition = Vector3.zero;
            counter.transform.localRotation = Quaternion.identity;
            var use = new GameObject("Shop use point");
            Undo.RegisterCreatedObjectUndo(use, "Create shop");
            use.transform.SetParent(shop.transform, false);
            use.transform.localPosition = new Vector3(0, .03f, 1.25f);
            report.Append("  Shop: counter added in front of the ShopWall.\n");
            return shop.transform;
        }

        // No ShopWall in the scene: put one (with the counter in front of it) against the far wall of the shop
        // room - the floor under an object whose name contains "Shop" - facing the room's door.
        public static Transform AddShopWall(Scene scene, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "Structures/ShopWall.prefab");
            if (asset == null) return null;
            var shopFloor = new List<Transform>();
            foreach (Transform t in AllTransforms(scene))
            {
                if (!t.name.StartsWith("Floor") || t.GetComponentInChildren<Renderer>() == null) continue;
                for (var p = t.parent; p != null; p = p.parent)
                    if (p.name.ToLowerInvariant().Contains("shop")) { shopFloor.Add(t); break; }
            }
            if (shopFloor.Count == 0) return null;
            Vector3 min = shopFloor[0].position, max = min;
            foreach (var f in shopFloor) { min = Vector3.Min(min, f.position); max = Vector3.Max(max, f.position); }
            Vector3 center = (min + max) * .5f;

            // The room's way in is its nearest door frame; the shop goes against the opposite wall.
            Transform door = null;
            foreach (var d in FindDoors(scene)) if (door == null || FlatDistance(d.position, center) < FlatDistance(door.position, center)) door = d;
            Vector3 toDoor = door != null ? Flat(door.position - center) : Vector3.forward;
            toDoor = Mathf.Abs(toDoor.x) > Mathf.Abs(toDoor.z) ? new Vector3(Mathf.Sign(toDoor.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toDoor.z));
            Vector3 farRow = toDoor.x != 0 ? new Vector3(toDoor.x > 0 ? min.x : max.x, 0, center.z) : new Vector3(center.x, 0, toDoor.z > 0 ? min.z : max.z);
            // Against the back wall (0.2 in from it, like Level 1's original ShopWall), clear of the far row of
            // tiles so the director doesn't mistake it for a wall splitting the room.
            Vector3 at = farRow - toDoor * (TileSpacing(shopFloor) * .5f - .2f);
            at.y = shopFloor[0].position.y;

            var wall = (GameObject)PrefabUtility.InstantiatePrefab(asset, shopFloor[0].parent != null ? shopFloor[0].parent.parent : null);
            Undo.RegisterCreatedObjectUndo(wall, "Create shop");
            wall.name = "ShopWall";
            wall.transform.SetPositionAndRotation(at, Quaternion.LookRotation(toDoor));
            report.Append("  Shop: no ShopWall was in the scene, so one was added to the shop room.\n");
            return wall.transform;
        }

        // An invisible wall just outside the exit door, like the Anger scene's exit boundary (so the open
        // gate doesn't let the player wander off the level).
        public static void AddExitBackstop(Transform exitDoor, Vector3 inward, List<Tile> tiles)
        {
            Transform parent = exitDoor.parent;
            Vector3 at = exitDoor.position - inward * 1.2f;
            at.y = GroundAt(tiles, exitDoor.position);
            foreach (var root in exitDoor.gameObject.scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Exit backstop" && FlatDistance(t.position, at) < 1f) return;
            var go = new GameObject("Exit backstop");
            Undo.RegisterCreatedObjectUndo(go, "Create exit backstop");
            Undo.SetTransformParent(go.transform, parent, "Create exit backstop");
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(inward));
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(2.6f, 3f, .3f);
            box.center = new Vector3(0, 1.5f, 0);
        }

        // ------------------------------------------------------------------ helpers

        public static IEnumerable<Transform> AllTransforms(Scene scene)
        {
            var list = new List<Transform>();
            foreach (var root in scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<Transform>(true));
            return list;
        }

        public static Transform FindRootNamed(Scene scene, string name)
        {
            foreach (Transform t in AllTransforms(scene)) if (t.name == name) return t;
            return null;
        }

        public static Transform FindOrCreateRoot(Scene scene, string name, Vector3 position)
        {
            foreach (var root in scene.GetRootGameObjects()) if (root.name == name) return root.transform;
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.position = position;
            return go.transform;
        }

        public static bool IsInstanceOf(Transform t, string pathEnd)
        {
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) return false;
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
            return !string.IsNullOrEmpty(path) && path.EndsWith(pathEnd);
        }

        public static bool TryRendererBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return true;
        }

        // Removes a component (undoable). Returns false, with a warning, if Unity won't allow it
        // (e.g. it's part of the prefab asset itself rather than added in this scene).
        public static bool RemoveComponent(Component c)
        {
            string label = c.GetType().Name + " on '" + c.gameObject.name + "'";
            var go = c.gameObject;
            try { Undo.DestroyObjectImmediate(c); }
            catch (System.Exception e) { Debug.LogWarning("Level 1 setup: " + e.Message, go); }
            if (c == null) return true;
            if (c is Behaviour b) { Undo.RecordObject(b, "Disable " + label); b.enabled = false; }
            Debug.LogWarning("Level 1 setup: couldn't remove " + label + " (it's part of the prefab). Remove it from the prefab by hand.", go);
            return false;
        }

        public static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
        public static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        public static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

        // ------------------------------------------------------------------ exit

        // The exit point goes just inside the exit door nearest `near` (the boss, or the last fight room):
        // a door frame with floor on one side only. Its gate opens once that room is cleared; press E there.
        // An invisible backstop outside the door keeps the player in. With no exit door, the point goes on
        // the far side of `near` from the nearest door.
        public static Transform SetUpExit(Transform systems, Vector3? near, string clearedBy, List<Transform> doors, List<Tile> tiles, StringBuilder report)
        {
            Transform existing = systems.Find("Exit use point");
            if (near == null) return existing;
            Vector3 focus = near.Value;

            Transform exitDoor = null;
            Vector3 inward = Vector3.zero;
            float best = 9f; // the exit door must be in or by that room
            foreach (var d in doors)
            {
                Vector3 f = Flat(d.forward).normalized;
                bool front = OnFloor(tiles, d.position + f * 1.3f), back = OnFloor(tiles, d.position - f * 1.3f);
                if (front == back) continue; // floor on both sides = a door between rooms
                float dist = FlatDistance(d.position, focus);
                if (dist < best) { best = dist; exitDoor = d; inward = front ? f : -f; }
            }

            Vector3 at;
            string where;
            if (exitDoor != null)
            {
                at = exitDoor.position + inward * 1.1f;
                where = $"just inside the exit door '{exitDoor.name}'";
                AddExitBackstop(exitDoor, inward, tiles);
            }
            else
            {
                Transform entry = null;
                foreach (var d in doors) if (entry == null || FlatDistance(d.position, focus) < FlatDistance(entry.position, focus)) entry = d;
                Vector3 away = entry != null ? Flat(focus - entry.position).normalized : Vector3.forward;
                at = focus;
                for (float step = 2.6f; step > .5f; step -= .4f)
                    if (OnFloor(tiles, focus + away * step)) { at = focus + away * step; break; }
                where = "in the last room (no exit door found: a door frame with floor on one side only)";
            }
            at.y = GroundAt(tiles, at) + .03f;

            Transform exit = existing;
            if (exit == null)
            {
                var go = new GameObject("Exit use point");
                Undo.RegisterCreatedObjectUndo(go, "Create exit");
                Undo.SetTransformParent(go.transform, systems, "Create exit");
                exit = go.transform;
            }
            Undo.RecordObject(exit, "Place exit");
            exit.position = at;
            report.Append($"  Exit: 'Exit use point' {where}; press E there once {clearedBy}.\n");
            return exit;
        }

        // ------------------------------------------------------------------ director

        public static T FindOrCreateDirector<T>(Scene scene, Transform systems) where T : RoomLevelDirector
        {
            foreach (Transform t in AllTransforms(scene))
            {
                var found = t.GetComponent<T>();
                if (found != null) return found;
            }
            var go = new GameObject("Game director");
            Undo.RegisterCreatedObjectUndo(go, "Create director");
            Undo.SetTransformParent(go.transform, systems, "Create director");
            go.transform.localPosition = Vector3.zero;
            return go.AddComponent<T>();
        }

        // Links the scene objects and fills in the shared visuals / audio (the Anger tutorial's).
        public static void LinkDirector(RoomLevelDirector director, Scene scene, GameObject kid, GameObject boss,
            Camera camera, Transform shop, Transform exit, Transform sun)
        {
            Undo.RecordObject(director, "Link director");
            director.playerActor = kid;
            director.bossActor = boss;
            director.playerCamera = camera;
            director.shopCounter = shop;
            director.exitUsePoint = exit;
            if (sun != null) director.sunlight = sun;
            if (director.sunlight == null)
                foreach (Transform t in AllTransforms(scene))
                {
                    var light = t.GetComponent<Light>();
                    if (light != null && light.type == LightType.Directional && t.gameObject.activeInHierarchy) { director.sunlight = t; break; }
                }
            if (director.nailVisualPrefab == null) director.nailVisualPrefab = Load<GameObject>("Assets/Models/Nail.obj");
            if (director.gunVisualPrefab == null) director.gunVisualPrefab = Load<GameObject>("Assets/Models/NailGun.obj");
            if (director.coinVisualPrefab == null) director.coinVisualPrefab = Load<GameObject>("Assets/Models/Coin.obj");
            if (director.droneBoltVisual == null) director.droneBoltVisual = Load<GameObject>("Assets/Models/LaserRed.obj");
            if (director.backgroundMusic == null) director.backgroundMusic = Load<AudioClip>("Assets/AngerTutorial/Audio/ConstructionTheme.mp3");
            if (director.droneShotClip == null) director.droneShotClip = Load<AudioClip>("Assets/AngerTutorial/Audio/DroneShot.wav");
            EditorUtility.SetDirty(director);
        }

        // ------------------------------------------------------------------ extra steps

        // A Kid standing off the floor (e.g. placed outside the rooms) moves to the middle of the nearest room:
        // the floor tiles that share a parent with the tile nearest to him.
        public static void PutKidOnFloor(Scene scene, GameObject kid, List<Tile> tiles, StringBuilder report)
        {
            if (kid == null || OnFloor(tiles, kid.transform.position)) return;
            Transform nearest = null;
            foreach (Transform t in AllTransforms(scene))
            {
                if (!t.name.StartsWith("Floor") || !TryRendererBounds(t.gameObject, out Bounds b) || b.size.x > 3f || b.size.z > 3f) continue;
                if (nearest == null || FlatDistance(t.position, kid.transform.position) < FlatDistance(nearest.position, kid.transform.position)) nearest = t;
            }
            if (nearest == null) return;
            Vector3 sum = Vector3.zero; int count = 0;
            foreach (Transform t in nearest.parent != null ? (IEnumerable<Transform>)nearest.parent.GetComponentsInChildren<Transform>() : new[] {nearest})
                if (t.name.StartsWith("Floor") && TryRendererBounds(t.gameObject, out Bounds b) && b.size.x < 3f && b.size.z < 3f) { sum += t.position; count++; }
            Vector3 at = count > 0 ? sum / count : nearest.position;
            at.y = GroundAt(tiles, at) + .05f;
            Undo.RecordObject(kid.transform, "Move Kid onto the floor");
            kid.transform.position = at;
            report.Append($"  Player: Kid was off the floor, so he now starts in the middle of '{(nearest.parent != null ? nearest.parent.name : nearest.name)}'.\n");
        }

        // Old-system leftovers that would act on their own: a loose NailThrower gun fires nails wherever it
        // stands when you click, and the old Shop script fights the director's shop. Neither is used any more.
        public static void DisableOldScripts(Scene scene, StringBuilder report)
        {
            int guns = 0, shops = 0;
            foreach (Transform t in AllTransforms(scene))
            {
                foreach (var thrower in t.GetComponents<NailThrower>())
                {
                    if (thrower == null || !t.gameObject.activeSelf) continue;
                    Undo.RecordObject(t.gameObject, "Switch off old nail gun");
                    t.gameObject.SetActive(false);
                    guns++;
                }
                foreach (var oldShop in t.GetComponents<Shop>())
                    if (oldShop != null && RemoveComponent(oldShop)) shops++;
            }
            if (guns + shops > 0)
                report.Append($"  Old scripts: {guns} loose NailThrower gun(s) switched off, {shops} old Shop script(s) removed.\n");
        }

        // Puts these scenes at the top of File > Build Profiles' scene list, in this order (the first one is
        // what the game starts with), adding any that are missing and keeping the rest after them.
        public static void PutScenesFirstInBuild(StringBuilder report, params string[] paths)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var first = new List<EditorBuildSettingsScene>();
            foreach (var path in paths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                list.RemoveAll(s => s.path == path);
                first.Add(new EditorBuildSettingsScene(path, true));
            }
            first.AddRange(list);
            EditorBuildSettings.scenes = first.ToArray();
            report.Append("  Build order: " + string.Join(", ", paths) + " first (the game starts with the first).\n");
        }
    }
}

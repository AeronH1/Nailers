using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using Nailers.Anger;
using Nailers.Depression;

namespace Nailers.Levels
{
    // Shared base for the room-by-room levels (Level 1, Depression). Runs the Anger tutorial's mechanics,
    // worked out from the scene itself:
    //  - Rooms are found from the floor tiles and the walls/doors/gates between them.
    //  - A gate named "Room N ... Gate" belongs to the room nearer the start: it opens once that room's
    //    enemies are dead. Walking into a room that still has enemies closes every gate around it.
    //  - Enemies are the children of "Enemies" plus anything named like the level's enemy names.
    //  - The boss room runs the level's boss fight: each level's subclass fills in the boss hooks
    //    (see "boss hooks" below). Everything else - player, gates, shop, coins, respawns, camera, HUD - is here.
    // The player controller and fired nails are the shared ones from the Depression scripts (IDepressionHost).
    public abstract partial class RoomLevelDirector : MonoBehaviour, IDepressionHost
    {
        [Header("Scene links (the level's Nailers > Set Up menu fills these)")]
        public GameObject playerActor;
        public GameObject bossActor;
        public Camera playerCamera;
        public Transform sunlight, shopCounter, exitUsePoint;
        [Tooltip("Extra enemies that aren't under 'Enemies' and aren't named like an enemy.")]
        public GameObject[] extraEnemies;

        [Header("Visuals and audio (copied from the Anger tutorial)")]
        public GameObject nailVisualPrefab;
        public GameObject gunVisualPrefab;
        public GameObject coinVisualPrefab;
        public GameObject droneBoltVisual;
        public AudioClip backgroundMusic, droneShotClip;
        [Range(0, 1)] public float musicVolume = .25f;
        [Range(0, 1)] public float droneVolume = .45f;

        [Header("Player")]
        public float playerMaxHealth = 4;

        [Header("Testing")]
        [Tooltip("Logs the rooms, gates and enemies it found when you press Play.")]
        public bool logLayout = true;
        [Tooltip("During the boss fight: K kills the boss (some bosses add more keys).")]
        public bool debugKeys = false;

        // ---------------------------------------------------------------- data

        public sealed class Room
        {
            public int Index;
            public string Label = "Side room";
            public Bounds Area;
            public readonly List<Vector3> Cells = new List<Vector3>();
            public readonly List<Gate> Gates = new List<Gate>();
            public readonly List<LevelEnemy> Enemies = new List<LevelEnemy>();
            public bool HasBoss, Cleared, Visited;
            public int Depth = int.MaxValue;
        }

        public sealed class Gate
        {
            public string Name;
            public TutorialGate Mover;
            public Vector3 Position, Through;
            public Room Owner, Other;
        }

        protected enum BossState { Waiting, Countdown, Fighting, Dead }

        public Transform PlayerTransform => playerActor.transform;
        public Damageable PlayerHealth => playerHealth;
        public float GroundY => groundY;
        public bool Running => bossState == BossState.Fighting && Live;
        public bool CanCollect => !paused && !respawning && !shopOpen && !finished;
        protected bool Live => !paused && !respawning && !shopOpen && !finished;
        public bool EncounterRunning(Room room) => Live && room != null && room == activeRoom;
        bool CanUseShop => Live && activeRoom == null && shopCounter != null && FlatDistanceToBounds(PlayerTransform.position, shopBounds) < 1.65f;
        bool CanUseExit => Live && exitUsePoint != null && ExitReady && ExitAllowed && FlatDistance(PlayerTransform.position, exitUsePoint.position) < 1.55f;
        bool AllCleared { get { foreach (var r in rooms) if (!r.Cleared) return false; return true; } }
        // The exit opens once the boss is beaten (optional side rooms don't have to be cleared).
        bool ExitReady => bossRoom != null ? bossRoom.Cleared : AllCleared;

        DepressionPlayerController player;
        PlayerStats stats;
        // For level subclasses (e.g. the tutorial's step checks).
        protected DepressionPlayerController Player => player;
        protected PlayerStats Stats => stats;
        protected bool ShopOpen => shopOpen;
        protected bool Finished => finished;
        protected Room ActiveRoom => activeRoom;
        protected Room CurrentRoom => currentRoom;
        protected IReadOnlyList<Room> Rooms => rooms;
        protected IReadOnlyList<Gate> Gates => gates;
        Damageable playerHealth;
        protected Damageable bossHealth;
        protected Collider bossHitbox;
        Shop shop;
        Upgrade damageUpgrade, healthUpgrade;
        readonly List<Room> rooms = new List<Room>();
        readonly List<Gate> gates = new List<Gate>();
        readonly List<LevelEnemy> enemies = new List<LevelEnemy>();
        Room activeRoom, currentRoom;
        protected Room bossRoom;
        protected BossState bossState;
        Bounds shopBounds;
        Vector3 checkpoint;
        protected Vector3 bossCenter;
        float cellSize = 2.2f;
        protected float groundY, bossClearRadius, bossHeight;
        float elapsed, hitMarkerUntil, previousHealth, bossDefeatedAt = -99, countdownEndsAt, fightStartedAt = -99;
        protected int retries;
        int checkpointMoney;
        bool paused, shopOpen, respawning, finished;

        // ---------------------------------------------------------------- setup

        // Start (not Awake) so every object and collider in the scene is ready before rooms are scanned.
        void Start()
        {
            Time.timeScale = 1;
            FindLinks();
            if (playerActor == null || playerCamera == null)
            {
                Debug.LogError(LevelLabel + ": couldn't find the player (Kid) or the camera. Run " + SetupMenuName + ".");
                enabled = false; return;
            }
            SetupPresentation();
            BuildRooms();
            SetupPlayer();
            SetupGates();
            SetupBoss();
            SetupEnemies();
            SetupShop();
            // Coins and upgrades carried in from the previous level (nothing at the start of a playthrough).
            if (CarriesRunProgress)
            {
                previousHealth = 0; // starting on carried-over health isn't "getting hit"
                RunProgress.Apply(stats, damageUpgrade, healthUpgrade);
                previousHealth = playerHealth.CurrentHealth;
            }

            foreach (var room in rooms) room.Cleared = !AnyAlive(room);
            currentRoom = RoomAt(PlayerTransform.position);
            RefreshGates();
            SaveCheckpoint();
            MoveCamera(true);
            if (logLayout) LogLayout();
            OnLevelReady();
        }

        void FindLinks()
        {
            if (playerActor == null) playerActor = GameObject.Find("Kid");
            if (playerCamera == null)
            {
                var systems = GameObject.Find("Camera and game systems");
                if (systems != null) playerCamera = systems.GetComponentInChildren<Camera>();
                if (playerCamera == null) playerCamera = Camera.main;
            }
            if (bossActor == null) bossActor = FindDefaultBoss();
            // If the link points at the boss's inner model, use the boss's outer object instead.
            if (bossActor != null)
                for (var p = bossActor.transform.parent; p != null; p = p.parent)
                    if (IsBossObjectName(p.name)) bossActor = p.gameObject;
            if (shopCounter == null) { var s = GameObject.Find("Shop"); if (s != null) shopCounter = s.transform; }
            if (exitUsePoint == null) { var e = GameObject.Find("Exit use point"); if (e != null) exitUsePoint = e.transform; }
            if (sunlight == null)
                foreach (var light in FindObjectsByType<Light>())
                    if (light.type == LightType.Directional) { sunlight = light.transform; break; }

            // Only one camera should render (a copied scene may have a spare one).
            foreach (var cam in FindObjectsByType<Camera>())
                if (cam != playerCamera)
                {
                    cam.enabled = false;
                    var listener = cam.GetComponent<AudioListener>();
                    if (listener != null) listener.enabled = false;
                }
        }

        // ---- rooms: floor tiles joined unless a wall, door frame or gate sits between them

        void BuildRooms()
        {
            var cells = new List<Vector3>();
            foreach (var col in FindObjectsByType<Collider>())
            {
                if (!col.enabled || col.isTrigger || !NamedLike(col.transform, 3, "floor")) continue;
                Bounds b = col.bounds;
                if (b.size.x < 1f || b.size.z < 1f || b.size.x > 4.5f || b.size.z > 4.5f) continue;
                var c = new Vector3(b.center.x, b.max.y, b.center.z);
                bool duplicate = false;
                foreach (var other in cells) if (FlatDistance(other, c) < .3f) { duplicate = true; break; }
                if (!duplicate) cells.Add(c);
            }
            if (cells.Count == 0)
            {
                Debug.LogWarning(LevelLabel + ": no floor tiles found (objects named 'Floor' with colliders). Treating the whole level as one room.");
                var only = new Room {Index = 0, Area = new Bounds(PlayerTransform.position, new Vector3(200, 6, 200))};
                only.Cells.Add(PlayerTransform.position);
                rooms.Add(only);
                groundY = PlayerTransform.position.y;
                return;
            }

            // Typical tile spacing.
            var nearest = new List<float>();
            foreach (var a in cells)
            {
                float best = float.MaxValue;
                foreach (var b in cells) { float d = FlatDistance(a, b); if (d > .3f && d < best) best = d; }
                if (best < float.MaxValue) nearest.Add(best);
            }
            nearest.Sort();
            if (nearest.Count > 0) cellSize = nearest[nearest.Count / 2];

            var gateMarkers = FindGateObjects();
            int[] parent = new int[cells.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;

            for (int i = 0; i < cells.Count; i++)
                for (int j = i + 1; j < cells.Count; j++)
                {
                    Vector3 d = cells[j] - cells[i]; d.y = 0;
                    float along = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)), across = Mathf.Min(Mathf.Abs(d.x), Mathf.Abs(d.z));
                    if (along < cellSize * .7f || along > cellSize * 1.35f || across > cellSize * .35f) continue;
                    if (EdgeBlocked(cells[i], cells[j], gateMarkers)) continue;
                    parent[Root(parent, i)] = Root(parent, j);
                }

            var byRoot = new Dictionary<int, Room>();
            for (int i = 0; i < cells.Count; i++)
            {
                int root = Root(parent, i);
                if (!byRoot.TryGetValue(root, out Room room))
                {
                    room = new Room {Index = rooms.Count};
                    byRoot[root] = room; rooms.Add(room);
                }
                room.Cells.Add(cells[i]);
            }
            float half = cellSize * .5f;
            foreach (var room in rooms)
            {
                var b = new Bounds(room.Cells[0], Vector3.zero);
                foreach (var c in room.Cells) { b.Encapsulate(c + new Vector3(half, 0, half)); b.Encapsulate(c - new Vector3(half, 0, half)); }
                b.SetMinMax(new Vector3(b.min.x, b.min.y, b.min.z), new Vector3(b.max.x, b.max.y + 3, b.max.z));
                room.Area = b;
            }

            // Floor height = top of the floor tile nearest the player.
            Vector3 start = PlayerTransform.position;
            groundY = start.y;
            float closest = float.MaxValue;
            foreach (var c in cells) { float d = FlatDistance(c, start); if (d < closest) { closest = d; groundY = c.y; } }
        }

        static int Root(int[] parent, int x)
        {
            while (parent[x] != x) x = parent[x] = parent[parent[x]];
            return x;
        }

        List<Transform> FindGateObjects()
        {
            var result = new List<Transform>();
            foreach (var t in FindObjectsByType<Transform>())
                if (GateName.IsMatch(t.name)) result.Add(t);
            return result;
        }

        static readonly Regex GateName = new Regex(@"^\s*room\s*(\d+)\b.*\bgate\b", RegexOptions.IgnoreCase);
        static readonly string[] DividerWords = {"wall", "divider", "door", "gate", "barrier", "boundary"};

        bool EdgeBlocked(Vector3 a, Vector3 b, List<Transform> gateMarkers)
        {
            Vector3 dir = b - a; dir.y = 0;
            float length = dir.magnitude; dir /= length;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            foreach (float offset in new[] {-.3f, 0f, .3f})
                foreach (float height in new[] {.5f, 1.2f})
                {
                    Vector3 from = a + side * (offset * cellSize) + Vector3.up * height;
                    foreach (var hit in Physics.RaycastAll(from, dir, length, ~0, QueryTriggerInteraction.Ignore))
                        if (IsDivider(hit.collider)) return true;
                }
            // Gates always count as closed for working out rooms.
            foreach (var g in gateMarkers)
            {
                Vector3 through = Flat(g.forward);
                if (through.sqrMagnitude < .01f) continue;
                float da = Vector3.Dot(Flat(a - g.position), through), db = Vector3.Dot(Flat(b - g.position), through);
                if (da * db >= 0 || Mathf.Abs(Vector3.Dot(dir, through)) < .7f) continue;
                Vector3 across = Vector3.Cross(Vector3.up, through);
                if (Mathf.Abs(Vector3.Dot(Flat((a + b) * .5f - g.position), across)) < cellSize * .75f) return true;
            }
            return false;
        }

        static bool IsDivider(Collider c)
        {
            if (NamedLike(c.transform, 4, "floor")) return false;
            foreach (var word in DividerWords) if (NamedLike(c.transform, 4, word)) return true;
            return false;
        }

        static bool NamedLike(Transform t, int levels, string word)
        {
            for (int i = 0; t != null && i < levels; i++, t = t.parent)
                if (t.name.ToLowerInvariant().Contains(word)) return true;
            return false;
        }

        public Room RoomAt(Vector3 p)
        {
            Room best = null; float bestDistance = cellSize * .8f;
            foreach (var room in rooms)
            {
                if (p.x < room.Area.min.x - cellSize || p.x > room.Area.max.x + cellSize
                    || p.z < room.Area.min.z - cellSize || p.z > room.Area.max.z + cellSize) continue;
                foreach (var c in room.Cells)
                {
                    float d = FlatDistance(p, c);
                    if (d < bestDistance) { bestDistance = d; best = room; }
                }
            }
            return best;
        }

        protected Room NearestRoom(Vector3 p)
        {
            Room best = null; float bestDistance = float.MaxValue;
            foreach (var room in rooms)
                foreach (var c in room.Cells)
                {
                    float d = FlatDistance(p, c);
                    if (d < bestDistance) { bestDistance = d; best = room; }
                }
            return best;
        }

        // ---- gates

        void SetupGates()
        {
            foreach (var t in FindGateObjects())
            {
                Vector3 through = Flat(t.forward);
                if (through.sqrMagnitude < .01f) through = Vector3.forward;
                through.Normalize();
                Room a = RoomAt(t.position + through * cellSize * .6f);
                Room b = RoomAt(t.position - through * cellSize * .6f);
                if (a == null && b == null)
                {
                    Vector3 across = Vector3.Cross(Vector3.up, through);
                    a = RoomAt(t.position + across * cellSize * .6f);
                    b = RoomAt(t.position - across * cellSize * .6f);
                    through = across;
                }
                if (a == b) b = null;
                var gate = new Gate {Name = t.name, Position = t.position, Through = through, Owner = a, Other = b};
                gate.Mover = t.GetComponent<TutorialGate>();
                if (gate.Mover == null) gate.Mover = t.gameObject.AddComponent<TutorialGate>();
                gates.Add(gate);
                if (a != null) a.Gates.Add(gate);
                if (b != null) b.Gates.Add(gate);
            }

            // Depth of each room from the start room, walking through gates.
            Room startRoom = RoomAt(PlayerTransform.position) ?? NearestRoom(PlayerTransform.position);
            if (startRoom != null)
            {
                var queue = new Queue<Room>();
                startRoom.Depth = 0; queue.Enqueue(startRoom);
                while (queue.Count > 0)
                {
                    var room = queue.Dequeue();
                    foreach (var g in room.Gates)
                    {
                        Room next = g.Owner == room ? g.Other : g.Owner;
                        if (next != null && next.Depth == int.MaxValue) { next.Depth = room.Depth + 1; queue.Enqueue(next); }
                    }
                }
            }

            // A gate belongs to the room nearer the start (you clear a room, then its way onward opens).
            foreach (var g in gates)
            {
                if (g.Owner == null) { g.Owner = g.Other; g.Other = null; }
                else if (g.Other != null && g.Other.Depth < g.Owner.Depth) { var swap = g.Owner; g.Owner = g.Other; g.Other = swap; }
                var number = GateName.Match(g.Name);
                if (g.Owner != null && number.Success && g.Owner.Label == "Side room") g.Owner.Label = "Room " + number.Groups[1].Value;
            }
            gates.RemoveAll(g => g.Owner == null);
        }

        protected void RefreshGates()
        {
            foreach (var g in gates)
            {
                bool touchesFight = activeRoom != null && (g.Owner == activeRoom || g.Other == activeRoom);
                // Optional one-way boss room: once you've gone in, the way back stays shut
                // (gates owned by the boss room itself, like its exit, still open when it's cleared).
                bool sealedBehind = SealBossRoomBehindPlayer && bossRoom != null && bossRoom.Visited
                    && g.Owner != bossRoom && g.Other == bossRoom;
                g.Mover.SetOpen(g.Owner.Cleared && !touchesFight && !sealedBehind && GateMayOpen(g));
            }
        }

        // ---- player (same as the Anger tutorial)

        void SetupPlayer()
        {
            DisableColliders(playerActor);
            var controller = Ensure<CharacterController>(playerActor);
            controller.height = 1.7f; controller.radius = .3f; controller.center = new Vector3(0, .86f, 0);
            controller.stepOffset = .22f; controller.skinWidth = .035f;
            playerHealth = Ensure<Damageable>(playerActor);
            playerHealth.ConfigureHealth(playerMaxHealth); playerHealth.DestroyOnDeath = false;
            previousHealth = playerHealth.CurrentHealth;
            stats = Ensure<PlayerStats>(playerActor);
            stats.BindHealth(playerHealth);

            if (playerActor.transform.childCount > 0) playerActor.transform.GetChild(0).localRotation = Quaternion.identity;
            var handGrip = new GameObject("Nailgun hand grip").transform;
            handGrip.SetParent(playerActor.transform, false);
            handGrip.localPosition = new Vector3(.35f, .62f, .13f);
            Transform muzzle;
            if (gunVisualPrefab != null)
            {
                var gun = Instantiate(gunVisualPrefab, handGrip);
                gun.name = "Held nail gun";
                gun.transform.localPosition = new Vector3(.016f, -.128f, -.032f);
                gun.transform.localRotation = Quaternion.identity;
                gun.transform.localScale = Vector3.one * .32f;
                DisableColliders(gun);
                muzzle = new GameObject("Muzzle - nailgun barrel tip").transform;
                muzzle.SetParent(gun.transform, false);
                muzzle.localPosition = new Vector3(-.05f, 1.15f, 1.27f);
            }
            else
            {
                muzzle = new GameObject("Muzzle - hand fallback").transform;
                muzzle.SetParent(handGrip, false);
                muzzle.localPosition = new Vector3(0, .24f, .375f);
            }
            player = Ensure<DepressionPlayerController>(playerActor);
            player.Director = this; player.View = playerCamera; player.Health = playerHealth;
            player.Stats = stats; player.Muzzle = muzzle;
            var hearts = Ensure<PlayerHearts>(playerActor);
            hearts.playerHealth = playerHealth;
            playerHealth.Died += PlayerFell;
            playerHealth.HealthChanged += (current, maximum) =>
            {
                if (current < previousHealth) player.GiveGrace(.8f);
                previousHealth = current;
            };
        }

        // ---- enemies

        static readonly Regex DefaultEnemyName = new Regex(@"worker|drone|enemy", RegexOptions.IgnoreCase);
        Regex EnemyName => EnemyNamePattern ?? DefaultEnemyName;
        static readonly Regex NotEnemyName = new Regex(@"merchant|shop", RegexOptions.IgnoreCase);

        void SetupEnemies()
        {
            var picked = new List<Transform>();

            foreach (var t in FindObjectsByType<Transform>())
                if (t.name.Trim().Equals("Enemies", StringComparison.OrdinalIgnoreCase))
                    foreach (Transform child in t) PickEnemy(child, picked);
            if (extraEnemies != null) foreach (var go in extraEnemies) if (go != null) PickEnemy(go.transform, picked);
            foreach (var t in FindObjectsByType<Transform>())
            {
                if (!EnemyName.IsMatch(t.name)) continue;
                bool ancestorMatches = false;
                for (var p = t.parent; p != null; p = p.parent) if (EnemyName.IsMatch(p.name)) { ancestorMatches = true; break; }
                if (!ancestorMatches) PickEnemy(t, picked);
            }

            foreach (var t in picked)
            {
                Repivot(t);
                Room room = RoomAt(t.position) ?? NearestRoom(t.position);
                if (room == null) continue;
                string lower = t.name.ToLowerInvariant();
                // The wrapper's name counts too (e.g. "Construction Sad 5" around a ConstructionWorkerSad).
                if (t.parent != null) lower += " " + t.parent.name.ToLowerInvariant();
                var kind = ChooseEnemyKind(lower);
                var enemy = t.gameObject.AddComponent<LevelEnemy>();
                enemy.Configure(this, kind, room);
                room.Enemies.Add(enemy);
                enemies.Add(enemy);
            }
        }

        void PickEnemy(Transform t, List<Transform> picked)
        {
            if (t == null || t.GetComponentInChildren<Renderer>() == null) return;
            if (t.IsChildOf(PlayerTransform)) return;
            // Never the boss, anything inside it, or a wrapper holding it.
            if (bossActor != null && (t.IsChildOf(bossActor.transform) || bossActor.transform.IsChildOf(t))) return;
            if (shopCounter != null && t.IsChildOf(shopCounter)) return;
            for (var p = t; p != null; p = p.parent) if (NotEnemyName.IsMatch(p.name)) return;
            foreach (var p in picked) if (t.IsChildOf(p) || p.IsChildOf(t)) return;
            picked.Add(t);
        }

        // Some enemies sit inside a wrapper whose pivot is far from the model. Move the pivot onto
        // the model (children keep their world positions) so movement and room checks line up.
        static void Repivot(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            Vector3 target = new Vector3(b.center.x, root.position.y, b.center.z);
            Vector3 delta = target - root.position;
            if (delta.sqrMagnitude < .0004f) return;
            var children = new List<Transform>();
            foreach (Transform child in root) children.Add(child);
            root.position = target;
            foreach (var child in children) child.position -= delta;
        }

        // Adds an enemy during play (e.g. a boss summoning help): an actor on the floor holding the model,
        // set up like the scene's enemies and already fighting if its room's fight is on.
        protected LevelEnemy SpawnEnemy(GameObject model, Vector3 at, LevelEnemy.Kind kind, float scale, float hover, Room room)
        {
            if (model == null || room == null) return null;
            var actor = new GameObject(model.name + " (summoned)");
            at.y = groundY + .03f;
            actor.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(PlayerTransform.position - at).sqrMagnitude > .01f
                ? Flat(PlayerTransform.position - at) : Vector3.back));
            var visual = Instantiate(model, actor.transform);
            visual.name = model.name + " visual";
            visual.transform.localPosition = new Vector3(0, hover, 0);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * scale; // the same sizes the scenes use (e.g. .72 for a Sad worker)
            var enemy = actor.AddComponent<LevelEnemy>();
            enemy.Configure(this, kind, room);
            room.Enemies.Add(enemy);
            enemies.Add(enemy);
            if (activeRoom == room) enemy.BeginFight();
            return enemy;
        }

        // Takes an enemy out of the level entirely (no coins, it no longer counts for clearing its room).
        protected void RemoveEnemy(LevelEnemy enemy)
        {
            if (enemy == null) return;
            if (enemy.Room != null) enemy.Room.Enemies.Remove(enemy);
            enemies.Remove(enemy);
            Destroy(enemy.gameObject);
        }

        bool AnyAlive(Room room)
        {
            foreach (var e in room.Enemies) if (!e.Defeated) return true;
            return room.HasBoss && bossState != BossState.Dead;
        }

        public Vector3 ClampToRoom(Room room, Vector3 p, float margin)
        {
            if (room == null) return p;
            Bounds a = room.Area;
            p.x = ClampAxis(p.x, a.min.x + margin, a.max.x - margin);
            p.z = ClampAxis(p.z, a.min.z + margin, a.max.z - margin);
            return p;
        }

        static float ClampAxis(float v, float lo, float hi) => lo > hi ? (lo + hi) * .5f : Mathf.Clamp(v, lo, hi);

        // ---- shop (same items as the Anger tutorial)

        void SetupShop()
        {
            if (shopCounter != null)
            {
                var renderers = shopCounter.GetComponentsInChildren<Renderer>();
                shopBounds = new Bounds(shopCounter.position, Vector3.one);
                if (renderers.Length > 0) { shopBounds = renderers[0].bounds; foreach (var r in renderers) shopBounds.Encapsulate(r.bounds); }
            }
            shop = new GameObject("Shop transactions").AddComponent<Shop>();
            shop.transform.SetParent(transform, false);
            var damage = new GameObject("Nail damage"); damage.transform.SetParent(transform, false);
            damage.AddComponent<StatUpgradeEffect>().Configure(UpgradeStat.Damage, UpgradeOperation.Add, 1);
            damageUpgrade = damage.AddComponent<Upgrade>(); damageUpgrade.Configure("Nail damage", "+1 damage", 4);
            var healing = new GameObject("Health purchase"); healing.transform.SetParent(transform, false);
            healing.AddComponent<RestoreHealthEffect>();
            healthUpgrade = healing.AddComponent<Upgrade>();
            healthUpgrade.Configure("Health", "Refill four hearts", 3, true);
        }

        // ---------------------------------------------------------------- loop

        void Update()
        {
            if (TutorialInput.RestartPressed) { Restart(); return; }
            if (shopOpen && TutorialInput.InteractPressed) { SetShop(false); return; }
            if (TutorialInput.PausePressed)
            {
                if (shopOpen) SetShop(false);
                else if (!finished) TogglePause();
            }
            OnLevelUpdate();
            if (!Live) return;
            elapsed += Time.deltaTime;

            Room here = RoomAt(PlayerTransform.position);
            if (here != null) currentRoom = here;
            if (activeRoom == null && here != null && !here.Cleared && WellInside(here)) BeginRoom(here);
            if (activeRoom != null && activeRoom == bossRoom) UpdateBoss();
            if (TutorialInput.InteractPressed) Interact();
        }

        // Past the doorway, so the gate doesn't close on the player.
        bool WellInside(Room room)
        {
            foreach (var g in room.Gates) if (FlatDistance(PlayerTransform.position, g.Position) < 1.8f) return false;
            return true;
        }

        void BeginRoom(Room room)
        {
            activeRoom = room; room.Visited = true;
            RefreshGates();
            SaveCheckpoint();
            foreach (var e in room.Enemies) e.BeginFight();
            if (room.HasBoss && bossState == BossState.Waiting) BeginBossFight(); // straight in (or a countdown, if the level has one)
            CheckRoomCleared(room);
        }

        void SaveCheckpoint()
        {
            checkpoint = PlayerTransform.position + Vector3.up * .05f;
            checkpointMoney = stats.TotalMoney;
        }

        public void EnemyDefeated(LevelEnemy enemy)
        {
            DropCoins(enemy.transform.position, enemy.Room);
            OnEnemyDefeated(enemy);
            CheckRoomCleared(enemy.Room);
        }

        void CheckRoomCleared(Room room)
        {
            if (room == null || AnyAlive(room)) return;
            room.Cleared = true;
            if (activeRoom == room) { activeRoom = null; SaveCheckpoint(); }
            RefreshGates();
            if (room == bossRoom && exitUsePoint == null) StartCoroutine(FinishAfter(3f));
        }

        void Interact()
        {
            if (CanUseShop) { SetShop(true); return; }
            if (CanUseExit) Finish();
        }

        IEnumerator FinishAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Finish();
        }

        void Finish()
        {
            finished = true; player.CanControl = false;
            var hearts = playerActor.GetComponent<PlayerHearts>();
            if (hearts != null) hearts.enabled = false;
            OnFinished();
        }

        public void PlayerFell() { if (!respawning && !finished) StartCoroutine(Respawn()); }

        IEnumerator Respawn()
        {
            respawning = true; retries++;
            player.CanControl = false; playerHealth.Invulnerable = true;
            foreach (var e in enemies) e.Suspend();
            if (bossHealth != null && bossState != BossState.Dead) { bossHealth.Invulnerable = true; PauseBossFight(); }
            yield return new WaitForSeconds(.85f);
            ClearProjectiles();
            ClearBossProjectiles();
            Room room = activeRoom;
            bool restartBoss = false;
            if (room != null)
                foreach (var coin in FindObjectsByType<LevelCoin>())
                    if (coin.Room == room) Destroy(coin.gameObject);
            stats.RestoreCheckpointMoney(checkpointMoney);
            player.Teleport(checkpoint); playerHealth.RestoreHealth();
            previousHealth = playerHealth.CurrentHealth;
            if (room != null)
            {
                foreach (var e in room.Enemies) e.ResetEncounter();
                OnRoomReset(room);
                if (room.HasBoss && bossState != BossState.Dead) { ResetBossFight(); bossHealth.RestoreHealth(); restartBoss = true; }
            }
            player.CanControl = true; respawning = false; MoveCamera(true);
            if (restartBoss) BeginBossFight();
        }

        void ClearProjectiles()
        {
            foreach (var nail in FindObjectsByType<PlayerNail>()) Destroy(nail.gameObject);
            foreach (var bolt in FindObjectsByType<LevelBolt>()) Destroy(bolt.gameObject);
        }

        void DropCoins(Vector3 at, Room room)
        {
            var root = new GameObject("Coins"); root.transform.position = at + Vector3.up * .25f;
            if (coinVisualPrefab != null)
            {
                var visual = Instantiate(coinVisualPrefab, root.transform);
                visual.transform.localPosition = Vector3.zero; visual.transform.localScale = Vector3.one * .3f;
                DisableColliders(visual);
            }
            var coin = root.AddComponent<LevelCoin>(); coin.Director = this; coin.Room = room;
        }

        public void CollectCoins(int value) { stats.AddMoney(value); }

        void SetShop(bool value)
        {
            shopOpen = value; player.CanControl = !value;
            Time.timeScale = value || paused ? 0 : 1;
        }

        void TogglePause() { paused = !paused; Time.timeScale = paused ? 0 : 1; }

        void Restart()
        {
            Time.timeScale = 1;
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            // Works even if the scene isn't in Build Settings yet.
            if (scene.buildIndex < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.name);
        }

        // ---------------------------------------------------------------- shooting (same as the Anger tutorial)

        public void Fire(Vector3 shoulder, Vector3 muzzle, Vector3 direction)
        {
            if (!CanCollect || !player.CanControl) return;
            OnPlayerFired();
            float damage = (1 + stats.BonusDamage) * stats.DamageMultiplier;
            Vector3 offset = muzzle - shoulder;
            if (offset.sqrMagnitude > .0001f)
            {
                var blockers = Physics.RaycastAll(shoulder, offset.normalized, offset.magnitude, ~0, QueryTriggerInteraction.Ignore);
                Array.Sort(blockers, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var hit in blockers)
                {
                    if (hit.transform == PlayerTransform || hit.transform.IsChildOf(PlayerTransform)) continue;
                    Damageable health = hit.collider.GetComponentInParent<Damageable>();
                    if (health != null && health.CurrentHealth > 0 && !health.Invulnerable) { health.TakeDamage(damage); RegisterHit(); }
                    return;
                }
            }
            var root = new GameObject("Nail - fired from front muzzle");
            root.transform.SetPositionAndRotation(muzzle, Quaternion.LookRotation(direction));
            if (nailVisualPrefab != null)
            {
                var visual = Instantiate(nailVisualPrefab, root.transform);
                visual.transform.localPosition = new Vector3(0, -.21f * stats.NailSizeMultiplier, 0);
                visual.transform.localRotation = Quaternion.Euler(0, 180, 0);
                visual.transform.localScale = Vector3.one * .2f * stats.NailSizeMultiplier;
                DisableColliders(visual);
            }
            var nail = root.AddComponent<PlayerNail>();
            nail.Director = this; nail.Owner = PlayerTransform; nail.Direction = direction;
            nail.Damage = damage;
            nail.Radius = .095f * stats.NailSizeMultiplier;
        }

        public void RegisterHit() { hitMarkerUntil = Time.time + .13f; }

        public void FireEnemyBolt(Vector3 at, Vector3 direction, Transform owner, bool blue = false)
        {
            var root = new GameObject("Telegraphed drone bolt");
            root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(direction));
            if (droneBoltVisual != null)
            {
                var visual = Instantiate(droneBoltVisual, root.transform);
                visual.transform.localPosition = new Vector3(0, -.1f, 0);
                visual.transform.localRotation = Quaternion.Euler(0, -90, 0);
                DisableColliders(visual);
                if (blue) Tint(visual, SpecialShotColor);
            }
            var bolt = root.AddComponent<LevelBolt>();
            bolt.Director = this; bolt.Owner = owner; bolt.Direction = direction;
            var enemy = owner != null ? owner.GetComponent<LevelEnemy>() : null;
            bolt.Room = enemy != null ? enemy.Room : activeRoom;
            PlayDroneShot();
        }

        // ---------------------------------------------------------------- boss hooks (filled in by each level)

        protected abstract string LevelLabel { get; }        // "Level 1", "Depression level" (Console messages)
        protected abstract string SetupMenuName { get; }     // the menu that sets the scene up
        protected abstract string ClearedTitle { get; }      // end screen
        protected abstract string BossDefeatedTitle { get; } // shown when the boss falls
        protected abstract string BossName { get; }          // above the boss health bar
        protected abstract float BossMaxHealth { get; }
        protected virtual Color BossColor => Red;            // health bar and map marker
        protected virtual Color SpecialShotColor => Red;     // enemies that fire "blue" shots (Sad workers)
        protected virtual Regex EnemyNamePattern => null;    // null = worker / drone / enemy
        protected virtual bool SealBossRoomBehindPlayer => false; // true: no going back once in the boss room

        // ---------------------------------------------------------------- level hooks (tutorial and friends)

        protected virtual bool HasBossFight => true;        // false: no "No boss found" note in the layout log
        protected virtual bool ExitAllowed => true;          // false: E at the exit does nothing yet
        protected virtual bool GateMayOpen(Gate gate) => true; // false keeps a gate shut (call RefreshGates after changing)
        protected virtual void OnLevelReady() { }            // end of Start: rooms, gates, enemies all set up
        protected virtual void OnLevelUpdate() { }           // every frame, even with the shop open (check Live / ShopOpen / Finished)
        protected virtual void OnPlayerFired() { }           // the player pulled the trigger
        protected virtual void OnEnemyDefeated(LevelEnemy enemy) { } // before the room-cleared check
        protected virtual void OnRoomReset(Room room) { }    // the player respawned; this room's enemies were reset
        protected virtual void OnFinished() { }              // the end screen is showing
        protected virtual void DrawLevelOverlay() { }        // extra HUD, drawn in the 1600 x 900 GUI space
        protected virtual bool CarriesRunProgress => true;   // false: ignore coins / upgrades from earlier levels
        protected virtual Color LightingTint => Color.white; // multiplies the sun and ambient light (LevelLighting)

        // Remember this level's coins and upgrades for the next one (RunProgress).
        protected void SaveRunProgress() => RunProgress.Save(stats, new[] {damageUpgrade, healthUpgrade});

        // Loads the next scene after a pause (the end screen shows meanwhile). In the editor this also
        // works when the scene isn't in the build list yet.
        protected IEnumerator LoadSceneAfter(float seconds, string sceneName, string scenePath) =>
            LevelLoader.LoadAfter(seconds, sceneName, scenePath);

        // Finds the boss when Boss Actor isn't linked; and which names count as "the boss object".
        protected abstract GameObject FindDefaultBoss();
        protected abstract bool IsBossObjectName(string name);

        // lowerNames = the enemy's name plus its parent's, lower case.
        protected virtual LevelEnemy.Kind ChooseEnemyKind(string lowerNames) =>
            lowerNames.Contains("drone") ? LevelEnemy.Kind.Drone : LevelEnemy.Kind.Melee;

        // The thing nails hit. Default: a box around the boss's model.
        protected virtual Collider CreateBossHitbox(Bounds b)
        {
            var hitbox = new GameObject("Boss hitbox");
            hitbox.transform.SetParent(bossActor.transform, true);
            hitbox.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            var box = hitbox.AddComponent<BoxCollider>();
            Vector3 s = hitbox.transform.lossyScale;
            box.size = new Vector3(b.size.x / SafeScale(s.x), b.size.y / SafeScale(s.y), b.size.z / SafeScale(s.z));
            return box;
        }

        protected virtual void SetupBossFight() { }        // after the boss's health and room are known
        protected virtual void OnBossFightStarted() { }    // the player walked in (or respawned): the fight is on
        protected virtual void UpdateBossFight() { }       // every frame while fighting
        protected virtual void PauseBossFight() { }        // intro, or the player is respawning
        protected virtual void ResetBossFight() { }        // the player respawned in the boss room
        protected virtual void ClearBossProjectiles() { }  // respawn and boss defeat
        protected virtual void BossDebugKeys(int key) { }  // 1 / 2 / 3 pressed (K is handled here)
        protected virtual void DrawBossBarExtras() { }     // e.g. phase marks
        protected virtual void OnBossDefeated() { }        // the boss just fell (before the room-cleared check)
        protected virtual float FightCountdown => 0f;      // seconds of "3, 2, 1" before the boss fight (0 = none)

        // IDepressionHost (used by the shared player controller, nails and teardrops).
        public virtual Vector3 ClampToArena(Vector3 p) => bossRoom != null ? ClampToRoom(bossRoom, p, .7f) : p;
        public virtual Vector3 KeepInArena(Vector3 p) => p;
        public virtual void RemoveTear(Teardrop tear) { }

        // ---------------------------------------------------------------- boss (shared state machine)

        void SetupBoss()
        {
            if (bossActor == null) return;
            DisableColliders(bossActor);
            Bounds b = RendererBounds(bossActor);
            bossCenter = new Vector3(b.center.x, groundY, b.center.z);
            bossHeight = Mathf.Max(1f, b.max.y - groundY);
            bossClearRadius = Mathf.Max(b.extents.x, b.extents.z) + .35f;
            bossHitbox = CreateBossHitbox(b);

            bossHealth = Ensure<Damageable>(bossActor);
            bossHealth.ConfigureHealth(BossMaxHealth);
            bossHealth.DestroyOnDeath = false;
            bossHealth.Invulnerable = true;
            bossHealth.Died += BossDefeated;

            bossRoom = RoomAt(bossCenter) ?? NearestRoom(bossCenter);
            if (bossRoom != null) bossRoom.HasBoss = true;
            bossState = BossState.Waiting;
            SetupBossFight();
        }

        // Entering the boss room (or respawning in it): straight into the fight, or first a countdown
        // when the level has one (FightCountdown), with the player and boss frozen until it ends.
        void BeginBossFight()
        {
            if (FightCountdown <= 0) { StartBossFight(); return; }
            bossState = BossState.Countdown;
            countdownEndsAt = Time.time + FightCountdown;
            bossHealth.Invulnerable = true;
            player.CanControl = false;
            PauseBossFight();
        }

        // The fight starts the moment the player is in the boss room (and again right after a respawn).
        void StartBossFight()
        {
            bossState = BossState.Fighting;
            bossHealth.Invulnerable = false;
            OnBossFightStarted();
        }

        void UpdateBoss()
        {
            if (bossHealth == null) return;
            if (bossState == BossState.Countdown && Time.time >= countdownEndsAt)
            {
                player.CanControl = true;
                fightStartedAt = Time.time;
                StartBossFight();
            }
            if (bossState != BossState.Fighting) return;
            if (debugKeys) DebugKeys();
            if (bossState != BossState.Fighting) return;
            UpdateBossFight();
        }

        void BossDefeated()
        {
            if (bossState != BossState.Fighting) return;
            bossState = BossState.Dead;
            bossDefeatedAt = Time.time;
            PauseBossFight();
            ClearBossProjectiles();
            OnBossDefeated();
            StartCoroutine(SinkBoss());
            CheckRoomCleared(bossRoom);
        }

        IEnumerator SinkBoss()
        {
            if (bossHitbox != null) bossHitbox.enabled = false;
            Vector3 from = bossActor.transform.position, to = from + Vector3.down * (bossHeight + .3f);
            for (float t = 0; t < 1; t += Time.deltaTime / 2.5f)
            {
                bossActor.transform.position = Vector3.Lerp(from, to, t * t);
                yield return null;
            }
            bossActor.SetActive(false);
        }

        void DebugKeys()
        {
            int key = 0;
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame) key = 1;
                else if (k.digit2Key.wasPressedThisFrame) key = 2;
                else if (k.digit3Key.wasPressedThisFrame) key = 3;
                else if (k.kKey.wasPressedThisFrame) key = 4;
            }
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) key = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) key = 2;
            else if (Input.GetKeyDown(KeyCode.Alpha3)) key = 3;
            else if (Input.GetKeyDown(KeyCode.K)) key = 4;
#endif
            if (key == 0) return;
            if (key == 4) { bossHealth.TakeDamage(bossHealth.CurrentHealth); return; }
            BossDebugKeys(key);
        }

        // ---------------------------------------------------------------- helpers

        void LogLayout()
        {
            var text = new System.Text.StringBuilder(LevelLabel + " layout:\n");
            foreach (var room in rooms)
            {
                text.Append($"  {room.Label} (#{room.Index}, {room.Cells.Count} tiles, depth {(room.Depth == int.MaxValue ? "-" : room.Depth.ToString())})");
                text.Append($" enemies {room.Enemies.Count}{(room.HasBoss ? " + BOSS" : "")}, gates: ");
                foreach (var g in room.Gates) text.Append(g.Name + (g.Owner == room ? " (its own), " : ", "));
                text.Append('\n');
            }
            if (bossActor == null && HasBossFight) text.Append("  No boss found (drag it into the director's Boss Actor, or run " + SetupMenuName + ").\n");
            if (shopCounter == null) text.Append("  No shop found (expected an object named 'Shop').\n");
            Debug.Log(text.ToString());
        }

        protected static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        protected static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
        static float FlatDistanceToBounds(Vector3 p, Bounds b)
        {
            float dx = Mathf.Max(b.min.x - p.x, 0, p.x - b.max.x);
            float dz = Mathf.Max(b.min.z - p.z, 0, p.z - b.max.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
        protected static float SafeScale(float s) => Mathf.Max(.0001f, Mathf.Abs(s));

        protected static Bounds RendererBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position + Vector3.up, Vector3.one * 2);
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        // Recolours a model (its own material copies), including any glow. MagicaVoxel models get their
        // colour from a palette texture, so the texture is removed; otherwise the tint only darkens it.
        static void Tint(GameObject go, Color color)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                foreach (var m in r.materials)
                {
                    foreach (var map in new[] {"_BaseMap", "_MainTex", "_EmissionMap"})
                        if (m.HasProperty(map)) m.SetTexture(map, null);
                    m.color = color;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", color * .8f);
                    }
                }
        }

        protected static void DisableColliders(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        protected static T Ensure<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        void OnDestroy() { Time.timeScale = 1; DisposePresentation(); }
    }
}

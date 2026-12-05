using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nailers.Anger
{
    public sealed partial class AngerTutorialDirector : MonoBehaviour
    {
        [Header("Authored scene links")]
        public GameObject playerActor, bossActor;
        public Camera playerCamera;
        public Transform sunlight, shopCounter, shopUsePoint, exitUsePoint;
        public Transform[] roomGates;
        public GameObject[] firstRoomEnemies, secondRoomEnemies;
        public GameObject projectileVisual, gunVisualPrefab, coinVisualPrefab, droneBoltVisual;
        public Material surfaceMaterial;
        public AudioClip backgroundMusic, droneShotClip;
        [Range(0, 1)] public float musicVolume = .25f;
        [Range(0, 1)] public float droneVolume = .45f;
        [Tooltip("Multiplies the sun and ambient light: a slight red for the Anger level. White = no tint.")]
        public Color lightingTint = new Color(1f, .86f, .84f);
        [Header("After the Anger level")]
        public string nextSceneName = "DepressionLevel";
        [Tooltip("Used in the editor when the next scene isn't in the build list yet.")]
        public string nextScenePath = "Assets/Scenes/DepressionLevel.unity";
        public float nextSceneDelay = 3f;
        public int Stage { get; private set; }
        public Transform PlayerTransform => playerActor.transform;
        public Damageable PlayerHealth => playerHealth;
        public bool EncounterRunning => !paused && !respawning && !shopOpen && (Stage == 4 || Stage == 7 || Stage == 9);
        public bool CanCollect => !paused && !respawning && !shopOpen && Stage < 11;
        public bool CanUseShop => !paused && !respawning && !shopOpen && Stage >= 6 && Stage <= 8
            && CurrentRoom() == 2 && Near(shopUsePoint, 1.65f);
        public bool CanUseExit => !paused && !respawning && !shopOpen && Stage == 10 && Near(exitUsePoint, 1.55f);

        AngerPlayerController player;
        PlayerStats stats;
        Damageable playerHealth, bossHealth;
        BossAttack boss;
        TutorialGate[] gates;
        TutorialEnemy[][] waves;
        Shop shop;
        Upgrade damageUpgrade, healthUpgrade;
        Vector3 checkpoint = new Vector3(0, .06f, -28.8f);
        int checkpointStage = 3, checkpointMoney, retries;
        bool paused, shopOpen, respawning;
        float elapsed, hurtUntil, hitMarkerUntil;
        float previousHealth = 4;

        void Awake()
        {
            Time.timeScale = 1;
            if (!LinksAssigned())
            {
                Debug.LogError("Anger tutorial: open Assets/Scenes/Anger_Tutorial.unity and check the director links.");
                enabled = false; return;
            }
            SetupPresentation();
            SetupPlayer(); SetupBoss();
            gates = new TutorialGate[roomGates.Length];
            for (int i = 0; i < gates.Length; i++) gates[i] = roomGates[i].gameObject.AddComponent<TutorialGate>();
            waves = new[] {CreateWave(firstRoomEnemies, 0), CreateWave(secondRoomEnemies, 1)};
            SetupShop();
            // Coins and upgrades carried in from Level 1 (nothing when the game starts here).
            previousHealth = 0; // starting on carried-over health isn't "getting hit"
            RunProgress.Apply(stats, damageUpgrade, healthUpgrade);
            checkpointMoney = stats.TotalMoney;
            previousHealth = playerHealth.CurrentHealth;
            Stage = 3;
            gates[0].SetOpen(true);
            gates[2].SetOpen(true);
            MoveCamera(true);
        }
        bool LinksAssigned()
        {
            if (playerActor == null || bossActor == null || playerCamera == null || surfaceMaterial == null
                || sunlight == null || shopCounter == null || shopUsePoint == null || exitUsePoint == null
                || backgroundMusic == null || droneShotClip == null
                || roomGates == null || roomGates.Length != 5
                || firstRoomEnemies == null || firstRoomEnemies.Length != 2 || secondRoomEnemies == null || secondRoomEnemies.Length != 4) return false;
            foreach (var gate in roomGates) if (gate == null) return false;
            foreach (var actor in firstRoomEnemies) if (actor == null) return false;
            foreach (var actor in secondRoomEnemies) if (actor == null) return false;
            return true;
        }
        static void DisableVisualColliders(GameObject actor)
        {
            foreach (Collider collider in actor.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }
        void SetupPlayer()
        {
            DisableVisualColliders(playerActor);
            var controller = playerActor.AddComponent<CharacterController>();
            controller.height = 1.7f; controller.radius = .3f; controller.center = new Vector3(0, .86f, 0);
            controller.stepOffset = .22f; controller.skinWidth = .035f;
            playerHealth = playerActor.AddComponent<Damageable>();
            playerHealth.ConfigureHealth(4); playerHealth.DestroyOnDeath = false;
            stats = playerActor.AddComponent<PlayerStats>();
            stats.BindHealth(playerHealth);

            // +Z is forward for the logical actor, body, held gun and muzzle.
            // The v1 body had a conflicting 180-degree local rotation.
            if (playerActor.transform.childCount > 0) playerActor.transform.GetChild(0).localRotation = Quaternion.identity;
            var handGrip = new GameObject("Nailgun hand grip").transform;
            handGrip.SetParent(playerActor.transform, false);
            handGrip.localPosition = new Vector3(.35f, .62f, .13f);
            Transform muzzle;
            if (gunVisualPrefab != null)
            {
                var gun = Instantiate(gunVisualPrefab, handGrip);
                gun.name = "Held nail gun";
                // The source mesh's handle center is (-.05, .4, .1).
                // Offset that handle onto the Kid's hand, not the shoulder.
                gun.transform.localPosition = new Vector3(.016f, -.128f, -.032f);
                gun.transform.localRotation = Quaternion.identity;
                gun.transform.localScale = Vector3.one * .32f;
                foreach (Collider c in gun.GetComponentsInChildren<Collider>()) c.enabled = false;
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
            player = playerActor.AddComponent<AngerPlayerController>();
            player.Director = this; player.View = playerCamera; player.Health = playerHealth;
            player.Stats = stats; player.Muzzle = muzzle;
            var hearts = playerActor.AddComponent<PlayerHearts>();
            hearts.playerHealth = playerHealth;
            playerHealth.Died += PlayerFell;
            playerHealth.HealthChanged += (current, maximum) =>
            {
                if (current < previousHealth) { hurtUntil = Time.unscaledTime + .23f; player.GiveGrace(.8f); PlayCue(5); }
                previousHealth = current;
            };
        }
        void SetupBoss()
        {
            DisableVisualColliders(bossActor);
            var controller = bossActor.AddComponent<CharacterController>();
            controller.height = 2.42f; controller.radius = .53f; controller.center = new Vector3(0, 1.22f, 0);
            controller.skinWidth = .04f; controller.stepOffset = .18f;
            bossHealth = bossActor.AddComponent<Damageable>();
            bossHealth.ConfigureHealth(18); bossHealth.DestroyOnDeath = false; bossHealth.Invulnerable = true;
            bossHealth.Died += BossDefeated;
            boss = bossActor.AddComponent<BossAttack>();
            boss.player = PlayerTransform; boss.shieldAnimator = bossActor.GetComponentInChildren<Animator>();
            boss.moveSpeed = 2.2f; boss.attackDistance = 1.85f; boss.attackCooldown = 1.35f;
            boss.constrainToArena = true; boss.zLimits = new Vector2(18.8f, 29.4f);
            boss.Engaged = false;
            boss.WindupStarted += () => { PlayCue(4); Telegraph(bossActor.transform.position, -bossActor.transform.forward, false, 2.15f, .68f); };
        }
        TutorialEnemy[] CreateWave(GameObject[] actors, int index)
        {
            var result = new TutorialEnemy[actors.Length];
            for (int i = 0; i < actors.Length; i++)
            {
                result[i] = actors[i].AddComponent<TutorialEnemy>();
                result[i].Configure(this, actors[i].name.ToLowerInvariant().Contains("drone"), index);
            }
            return result;
        }
        void SetupShop()
        {
            shop = new GameObject("Shop transactions").AddComponent<Shop>();
            shop.transform.SetParent(transform, false);
            damageUpgrade = MakeUpgrade("Nail damage", "+1 damage", UpgradeStat.Damage, UpgradeOperation.Add, 1);
            var healing = new GameObject("Health purchase"); healing.transform.SetParent(transform, false);
            healing.AddComponent<RestoreHealthEffect>();
            healthUpgrade = healing.AddComponent<Upgrade>();
            healthUpgrade.Configure("Health", "Refill four hearts", 3, true);
        }
        Upgrade MakeUpgrade(string title, string copy, UpgradeStat stat, UpgradeOperation operation, float value)
        {
            var go = new GameObject(title); go.transform.SetParent(transform, false);
            var effect = go.AddComponent<StatUpgradeEffect>(); effect.Configure(stat, operation, value);
            var upgrade = go.AddComponent<Upgrade>(); upgrade.Configure(title, copy, 4);
            return upgrade;
        }

        void Update()
        {
            if (TutorialInput.RestartPressed) { Restart(); return; }
            if (shopOpen && TutorialInput.InteractPressed) { SetShop(false); return; }
            if (TutorialInput.PausePressed)
            {
                if (shopOpen) SetShop(false);
                else if (Stage < 11) TogglePause();
            }
            if (paused || shopOpen || respawning || Stage == 11) return;
            elapsed += Time.deltaTime;
            Vector3 p = PlayerTransform.position;
            if (Stage == 3 && p.z > -15.6f) BeginWave(0);
            else if (Stage == 6 && p.z > 6.4f) BeginWave(1);
            else if (Stage == 8 && p.z > 19.5f)
            {
                SaveCheckpoint(new Vector3(0, .06f, 20), 9);
                gates[3].SetOpen(false);
                bossHealth.Invulnerable = false; boss.ResetAttack(); boss.Engaged = true;
                Stage = 9;
            }
            if (TutorialInput.InteractPressed) Interact();
        }
        void BeginWave(int index)
        {
            int stage = index == 0 ? 4 : 7;
            gates[index == 0 ? 0 : 2].SetOpen(false);
            SaveCheckpoint(new Vector3(0, .06f, index == 0 ? -14.8f : 6.8f), stage);
            foreach (var enemy in waves[index]) enemy.BeginFight();
            Stage = stage;
        }
        void SaveCheckpoint(Vector3 at, int stage) { checkpoint = at; checkpointStage = stage; checkpointMoney = stats.TotalMoney; }
        void Interact()
        {
            if (CanUseShop) { SetShop(true); return; }
            if (CanUseExit)
            {
                Stage = 11; player.CanControl = false;
                playerActor.GetComponent<PlayerHearts>().enabled = false;
                // Carry coins, health and upgrades on to the Depression level, then load it.
                RunProgress.Save(stats, new[] {damageUpgrade, healthUpgrade});
                StartCoroutine(LevelLoader.LoadAfter(nextSceneDelay, nextSceneName, nextScenePath));
            }
        }
        public void EnemyDefeated(TutorialEnemy enemy)
        {
            Impact(enemy.transform.position + Vector3.up, true);
            DropCoins(enemy.transform.position, enemy.Wave);
            if (Remaining(enemy.Wave) > 0) return;
            if (enemy.Wave == 0 && Stage == 4)
            {
                gates[0].SetOpen(true); gates[1].SetOpen(true);
                gates[2].SetOpen(true);
                Stage = 6;
                SaveCheckpoint(new Vector3(0, .06f, -1.9f), 6);
            }
            else if (enemy.Wave == 1 && Stage == 7)
            {
                gates[2].SetOpen(true); gates[3].SetOpen(true);
                Stage = 8;
                SaveCheckpoint(new Vector3(0, .06f, 14.5f), 8);
            }
        }
        int Remaining(int wave)
        {
            int count = 0; foreach (var enemy in waves[wave]) if (!enemy.Defeated) count++;
            return count;
        }
        void BossDefeated()
        {
            if (Stage != 9) return;
            boss.Engaged = false; boss.ResetAttack();
            foreach (Collider c in bossActor.GetComponentsInChildren<Collider>()) c.enabled = false;
            for (int i = 0; i < 12; i++) Impact(bossActor.transform.position + Vector3.up, true);
            bossActor.SetActive(false); gates[3].SetOpen(true); gates[4].SetOpen(true);
            Stage = 10;
        }
        public void PlayerFell() { if (!respawning && Stage < 11) StartCoroutine(Respawn()); }
        IEnumerator Respawn()
        {
            respawning = true; retries++;
            player.CanControl = false; playerHealth.Invulnerable = true; boss.Engaged = false;
            foreach (var wave in waves) foreach (var enemy in wave) enemy.Suspend();
            yield return new WaitForSeconds(.85f);
            ClearProjectiles();
            int resetWave = checkpointStage == 4 ? 0 : checkpointStage == 7 ? 1 : -1;
            foreach (var pickup in FindObjectsByType<CoinPickup>(FindObjectsSortMode.None))
                if (pickup.Wave == resetWave && resetWave >= 0) Destroy(pickup.gameObject);
            stats.RestoreCheckpointMoney(checkpointMoney);
            Stage = checkpointStage; player.Teleport(checkpoint); playerHealth.RestoreHealth();
            if (resetWave >= 0) foreach (var enemy in waves[resetWave]) enemy.ResetEncounter();
            if (checkpointStage == 9)
            {
                var c = bossActor.GetComponent<CharacterController>(); c.enabled = false;
                bossActor.transform.SetPositionAndRotation(new Vector3(0, .02f, 25.5f), Quaternion.identity); c.enabled = true;
                bossHealth.RestoreHealth(); boss.ResetAttack(); boss.Engaged = true;
            }
            player.CanControl = true; respawning = false; MoveCamera(true);
        }
        void ClearProjectiles()
        {
            foreach (var projectile in FindObjectsByType<TutorialProjectile>(FindObjectsSortMode.None)) Destroy(projectile.gameObject);
            foreach (var bolt in FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None)) Destroy(bolt.gameObject);
        }
        void DropCoins(Vector3 at, int wave)
        {
            var root = new GameObject("Coins"); root.transform.position = at + Vector3.up * .25f;
            if (coinVisualPrefab != null)
            {
                var visual = Instantiate(coinVisualPrefab, root.transform);
                visual.transform.localPosition = Vector3.zero; visual.transform.localScale = Vector3.one * .3f;
                foreach (Collider c in visual.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            var pickup = root.AddComponent<CoinPickup>(); pickup.Director = this; pickup.Wave = wave;
        }
        public void CollectCoins(int value) { stats.AddMoney(value); }
        void SetShop(bool value)
        {
            shopOpen = value; player.CanControl = !value;
            Time.timeScale = value || paused ? 0 : 1;
        }
        void Purchase(Upgrade upgrade)
        {
            shop.BuyUpgrade(upgrade);
        }
        bool Near(Transform item, float radius) => FlatDistance(PlayerTransform.position, item.position) < radius;
        static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
        void TogglePause() { paused = !paused; Time.timeScale = paused ? 0 : 1; }
        void Restart() { Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().name); }

        public void Fire(Vector3 shoulder, Vector3 muzzle, Vector3 direction)
        {
            if (!CanCollect || !player.CanControl) return;
            // Sweep to the front muzzle first, so a close wall cannot be skipped.
            Vector3 offset = muzzle - shoulder;
            var blockers = Physics.RaycastAll(shoulder, offset.normalized, offset.magnitude, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(blockers, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in blockers)
            {
                if (hit.transform == PlayerTransform || hit.transform.IsChildOf(PlayerTransform)) continue;
                Damageable health = hit.collider.GetComponentInParent<Damageable>();
                bool damaging = health != null && health.CurrentHealth > 0 && !health.Invulnerable;
                if (damaging) { health.TakeDamage((1 + stats.BonusDamage) * stats.DamageMultiplier); RegisterHit(); }
                Impact(hit.point, damaging); return;
            }
            var root = new GameObject("Nail - fired from front muzzle");
            root.transform.SetPositionAndRotation(muzzle, Quaternion.LookRotation(direction));
            if (projectileVisual != null)
            {
                var visual = Instantiate(projectileVisual, root.transform);
                visual.transform.localPosition = new Vector3(0, -.21f * stats.NailSizeMultiplier, 0);
                // The OBJ's tip points down local -Z; flight remains logical +Z.
                visual.transform.localRotation = Quaternion.Euler(0, 180, 0);
                visual.transform.localScale = Vector3.one * .2f * stats.NailSizeMultiplier;
                foreach (Collider c in visual.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            var projectile = root.AddComponent<TutorialProjectile>();
            projectile.Director = this; projectile.Owner = PlayerTransform; projectile.Direction = direction;
            projectile.Damage = (1 + stats.BonusDamage) * stats.DamageMultiplier;
            projectile.Radius = .095f * stats.NailSizeMultiplier;
            Impact(muzzle, true);
        }
        public void RegisterHit() { hitMarkerUntil = Time.time + .13f; }
        public void FireEnemyBolt(Vector3 at, Vector3 direction, Transform owner)
        {
            var root = new GameObject("Telegraphed drone bolt"); root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(direction));
            if (droneBoltVisual != null)
            {
                var visual = Instantiate(droneBoltVisual, root.transform);
                visual.transform.localPosition = new Vector3(0, -.1f, 0);
                visual.transform.localRotation = Quaternion.Euler(0, -90, 0);
                foreach (Collider c in visual.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            var bolt = root.AddComponent<EnemyBolt>(); bolt.Director = this; bolt.Owner = owner; bolt.Direction = direction;
            PlayDroneShot();
        }
        void OnDestroy() { Time.timeScale = 1; DisposePresentation(); }
    }
}

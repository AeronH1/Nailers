using UnityEngine;
using Nailers.Levels;

namespace Nailers.Level1
{
    // Level 1: a room level (RoomLevelDirector does rooms, gates, shop, coins, respawns, camera, HUD)
    // whose boss room holds the Big Drone: a large default drone that keeps its distance, strafes,
    // and fires drone bolts after a red prediction line for each one - one bolt, then a 3-bolt spread,
    // then a 5-bolt fan as its health drops. Once you're in the boss room the way back stays shut;
    // the exit door opens when the drone is destroyed. Enemies are default melee workers and drones.
    // Finishing the level carries the player's coins and upgrades on to the Anger level (RunProgress).
    // Put this on the "Game director" object (Nailers > Set Up Level 1 does it for you).
    public sealed class Level1Director : RoomLevelDirector
    {
        [Header("After Level 1")]
        public string nextSceneName = "Anger_Tutorial";
        [Tooltip("Used in the editor when the next scene isn't in the build list yet.")]
        public string nextScenePath = "Assets/Scenes/Anger_Tutorial.unity";
        public float nextSceneDelay = 3f;

        [Header("Level text")]
        public string clearedTitle = "LEVEL 1 CLEARED";
        public string bossDefeatedTitle = "BIG DRONE DESTROYED";

        [Header("Boss: the Big Drone")]
        public string bossName = "THE BIG DRONE";
        public float bossMaxHealth = 24;
        [Tooltip("How fast it drifts around the room.")]
        public float moveSpeed = 2f;
        [Tooltip("It backs off when closer than the first number and closes in when farther than the second.")]
        public Vector2 keepDistance = new Vector2(4f, 7f);
        [Tooltip("Seconds between shots: above 2/3 health, above 1/3, and below 1/3.")]
        public float[] fireInterval = {1.6f, 1.25f, 1f};
        [Tooltip("Bolts per shot in each of those health ranges (fanned out evenly).")]
        public int[] boltsPerShot = {1, 3, 5};
        [Tooltip("Degrees between neighbouring bolts in a spread.")]
        public float spreadAngle = 16f;
        [Tooltip("Seconds the red prediction lines show before the bolts fire (the room drones use 0.55). It holds still meanwhile.")]
        public float windupTime = .6f;

        Vector3 droneSpawn;
        Quaternion droneSpawnRotation;
        bool engaged, winding;
        float nextShot, fireAt, strafeSeed;
        Vector3 lockedAim;
        int lockedCount;

        protected override string LevelLabel => "Level 1";
        protected override string SetupMenuName => "Nailers > Set Up Level 1";
        protected override string ClearedTitle => clearedTitle;
        protected override string BossDefeatedTitle => bossDefeatedTitle;
        protected override string BossName => bossName;
        protected override float BossMaxHealth => bossMaxHealth;
        protected override bool SealBossRoomBehindPlayer => true;

        // Level cleared: carry the coins and upgrades over, then on to the Anger level.
        protected override void OnFinished()
        {
            SaveRunProgress();
            StartCoroutine(LoadSceneAfter(nextSceneDelay, nextSceneName, nextScenePath));
        }

        // Scenes set up while Level 1's boss was the Foreman still hold his name and text: switch them over.
        void OnValidate() => ReplaceForemanText();
        void ReplaceForemanText()
        {
            if (bossName == "THE FOREMAN") { bossName = "THE BIG DRONE"; if (Mathf.Approximately(bossMaxHealth, 18)) bossMaxHealth = 24; }
            if (bossDefeatedTitle == "FOREMAN DEFEATED") bossDefeatedTitle = "BIG DRONE DESTROYED";
        }

        // ---------------------------------------------------------------- finding the Big Drone

        protected override bool IsBossObjectName(string name)
        {
            string n = name.Trim().ToLowerInvariant();
            return n == "big drone" || n == "boss";
        }

        // The outermost object named "Big Drone" or "Boss" (never the model inside it).
        protected override GameObject FindDefaultBoss()
        {
            foreach (var t in FindObjectsByType<Transform>())
            {
                if (!IsBossObjectName(t.name)) continue;
                bool ancestorIsBoss = false;
                for (var p = t.parent; p != null; p = p.parent) if (IsBossObjectName(p.name)) { ancestorIsBoss = true; break; }
                if (!ancestorIsBoss) return t.gameObject;
            }
            return null;
        }

        // ---------------------------------------------------------------- the fight

        // The drone hovers, so its hit box reaches down to the floor: nails fly at chest height.
        protected override Collider CreateBossHitbox(Bounds model)
        {
            var hitbox = new GameObject("Boss hitbox");
            hitbox.transform.SetParent(bossActor.transform, false);
            var box = hitbox.AddComponent<BoxCollider>();
            Vector3 s = hitbox.transform.lossyScale;
            float width = Mathf.Max(model.size.x, model.size.z) * .8f;
            float height = Mathf.Max(1.8f, model.max.y - groundY);
            float bottom = groundY - bossActor.transform.position.y;
            box.size = new Vector3(width / SafeScale(s.x), height / SafeScale(s.y), width / SafeScale(s.z));
            box.center = new Vector3(0, (bottom + height * .5f) / SafeScale(s.y), 0);
            return box;
        }

        protected override void SetupBossFight()
        {
            droneSpawn = bossActor.transform.position;
            droneSpawnRotation = bossActor.transform.rotation;
            strafeSeed = Random.value * 10f;
            engaged = false;
            ReplaceForemanText();
        }

        protected override void OnBossFightStarted()
        {
            engaged = true; winding = false;
            nextShot = Time.time + .8f;
        }

        protected override void PauseBossFight() { engaged = false; winding = false; }

        // The player respawned in the boss room: back to where it started.
        protected override void ResetBossFight()
        {
            engaged = false; winding = false;
            bossActor.transform.SetPositionAndRotation(droneSpawn, droneSpawnRotation);
        }

        int Phase
        {
            get
            {
                float ratio = bossHealth.CurrentHealth / Mathf.Max(1f, bossHealth.MaxHealth);
                return ratio > 2f / 3f ? 0 : ratio > 1f / 3f ? 1 : 2;
            }
        }
        float Pick(float[] values, float fallback) => values != null && values.Length > 0 ? values[Mathf.Min(Phase, values.Length - 1)] : fallback;
        int Pick(int[] values, int fallback) => values != null && values.Length > 0 ? values[Mathf.Min(Phase, values.Length - 1)] : fallback;

        protected override void UpdateBossFight()
        {
            if (!engaged || bossActor == null) return;
            Transform drone = bossActor.transform;
            Vector3 delta = Flat(PlayerTransform.position - drone.position);
            float distance = delta.magnitude;
            Vector3 toPlayer = distance > .01f ? delta / distance : Flat(drone.forward).normalized;

            // Winding up: hold still behind the prediction lines, then fire along them.
            if (winding)
            {
                if (Time.time >= fireAt)
                {
                    winding = false;
                    Shoot(lockedAim, lockedCount);
                    nextShot = Time.time + Pick(fireInterval, 1.5f);
                }
                return;
            }

            // Keep a middle distance and drift side to side, like the room drones (only bigger and slower).
            float approach = distance > keepDistance.y ? 1f : distance < keepDistance.x ? -1f : 0f;
            Vector3 strafe = Vector3.Cross(toPlayer, Vector3.up) * Mathf.Sin(Time.time * .9f + strafeSeed) * .8f;
            Vector3 move = Vector3.ClampMagnitude(toPlayer * approach + strafe, 1f);
            Vector3 next = drone.position + move * moveSpeed * Time.deltaTime;
            if (bossRoom != null) next = ClampToRoom(bossRoom, next, 1.4f);
            next.y = drone.position.y;
            drone.position = next;
            drone.rotation = Quaternion.Slerp(drone.rotation, Quaternion.LookRotation(toPlayer), 6f * Time.deltaTime);

            if (Time.time >= nextShot)
            {
                // Aim now and show a red line for every bolt, like the room drones do.
                winding = true;
                lockedAim = toPlayer;
                lockedCount = Mathf.Max(1, Pick(boltsPerShot, 1)); // same number of bolts as lines shown
                fireAt = Time.time + windupTime;
                Vector3 floor = Muzzle(lockedAim); floor.y = groundY;
                foreach (var direction in Spread(lockedAim, lockedCount))
                    Telegraph(floor, direction, true, duration: windupTime);
            }
        }

        // Ordinary drone bolts (same speed and damage), along the prediction lines.
        void Shoot(Vector3 aim, int count)
        {
            Vector3 origin = Muzzle(aim);
            foreach (var direction in Spread(aim, count))
                FireEnemyBolt(origin, direction, bossActor.transform);
        }

        // Just in front of the drone, at chest height like the room drones' shots.
        Vector3 Muzzle(Vector3 aim)
        {
            Vector3 origin = bossActor.transform.position + aim * .9f;
            origin.y = groundY + 1.13f;
            return origin;
        }

        // One direction per bolt, fanned out evenly around the aim.
        System.Collections.Generic.IEnumerable<Vector3> Spread(Vector3 aim, int count)
        {
            for (int i = 0; i < count; i++)
                yield return Quaternion.Euler(0, (i - (count - 1) * .5f) * spreadAngle, 0) * aim;
        }
    }
}

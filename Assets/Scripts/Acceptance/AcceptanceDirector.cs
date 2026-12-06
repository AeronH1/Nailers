using System;
using System.Collections.Generic;
using UnityEngine;
using Nailers.Levels;

/***************************************************************
*file: AcceptanceDirector.cs
*author: Aaron Hamm
*class: CS 4700 – Game Development
*assignment: Semester Project
*date last modified: 12/5/2026
*
*purpose: Controls the final boss fight (Acceptance). The script is
attached to the "Game director" object in the AcceptanceLevel scene.
It counts down 3, 2, 1 before the fight, runs the attacks of Grief, the final boss
(nail volleys and dashes, each shown first with red warning lines),
and summons waves of enemies as the boss's health drops: Level 1's,
then Anger's, then Depression's. The boss can't be hurt while it is
summoning. When the boss falls, the game goes on
to the next scene (the title screen for now).
*
****************************************************************/

namespace Nailers.Acceptance
{
    // The final level: one arena (RoomLevelDirector does the player, HUD, respawns, camera and lighting)
    // holding Grief, the player's evil counterpart.
    //  - the fight starts after a 3, 2, 1 countdown (and again after a respawn)
    //  - it keeps its distance and strafes like the player would, then either fires a volley of nails
    //    (red lines first, one per nail) or dashes at the player (one red line along the dash)
    //  - at 75%, 50% and 25% health it stops to summon an enemy wave, in the order the game met them:
    //    Level 1's workers and drones, Anger's, then Depression's Sad workers and Tears. Nails don't hurt it
    //    while it summons (a white ring around it shows this)
    //  - each wave also makes it attack a little faster with more nails
    // Put this on the "Game director" object (Nailers > Set Up Final Boss does it for you).
    public sealed class AcceptanceDirector : RoomLevelDirector
    {
        [Serializable]
        public class Wave
        {
            public string label;
            [Tooltip("The wave is summoned when the boss's health drops to this fraction (0.75 = 75%).")]
            [UnityEngine.Range(0, 1)] public float atHealth;
            [Tooltip("Enemy prefabs to summon (workers, drones, Sad workers, Teardrops).")]
            public GameObject[] enemies;
        }

        [Header("After the fight")]
        public string nextSceneName = "Title Screen";
        [Tooltip("Used in the editor when the next scene isn't in the build list yet.")]
        public string nextScenePath = "Assets/Scenes/Title Screen.unity";
        public float nextSceneDelay = 6f;

        [Header("Level text")]
        public string clearedTitle = "ACCEPTANCE";
        public string bossDefeatedTitle = "GRIEF DEFEATED";
        public string bossName = "GRIEF";
        [Tooltip("Multiplies the sun and ambient light: a soft warm light for Acceptance. White = no tint.")]
        public Color lightingTint = new Color(1f, .95f, .86f);

        [Header("Boss")]
        public float bossMaxHealth = 50;
        [Tooltip("Seconds of 3, 2, 1 before the fight starts.")]
        public float countdownSeconds = 3f;
        public float moveSpeed = 3f;
        [Tooltip("Stays between these distances from the player when it isn't attacking.")]
        public Vector2 keepDistance = new Vector2(3.5f, 6.5f);
        [Tooltip("Seconds between attacks: before any wave, then after each wave.")]
        public float[] attackInterval = {1.7f, 1.45f, 1.25f, 1.05f};
        [Tooltip("Nails per volley: before any wave, then after each wave.")]
        public int[] nailsPerVolley = {1, 3, 3, 5};
        public float spreadAngle = 14f;
        [Tooltip("How long the red lines show before the nails fly.")]
        public float volleyWindup = .6f;
        [UnityEngine.Range(0, 1)] public float dashChance = .35f;
        [Tooltip("How long the red line shows before it dashes.")]
        public float dashWindup = .65f;
        public float dashSpeed = 14f;
        public float dashTime = .5f;

        [Header("Enemy waves (in order)")]
        public Wave[] waves =
        {
            new Wave {label = "Level 1", atHealth = .75f},
            new Wave {label = "Anger", atHealth = .5f},
            new Wave {label = "Depression", atHealth = .25f},
        };
        [Tooltip("How long it stops to summon (the spots where enemies will appear are marked meanwhile).")]
        public float summonTime = 1.2f;
        [Tooltip("Attacks come this much slower while summoned enemies are alive.")]
        public float slowerWithEnemies = 1.3f;

        enum Move { Roaming, AimingNails, AimingDash, Dashing, Summoning }

        readonly List<LevelEnemy> summoned = new List<LevelEnemy>();
        readonly List<Vector3> summonSpots = new List<Vector3>();
        Vector3 spawnPosition, lockedAim;
        Quaternion spawnRotation;
        Move move;
        bool engaged, dashHit;
        float nextAttack, moveEndsAt, strafeSeed;
        int lockedCount, nextWave, summoningWave;

        // ---------------------------------------------------------------- level settings

        protected override string LevelLabel => "Final boss (Acceptance)";
        protected override string SetupMenuName => "Nailers > Set Up Final Boss";
        protected override string ClearedTitle => clearedTitle;
        protected override string BossDefeatedTitle => bossDefeatedTitle;
        protected override string BossName => bossName;
        protected override float BossMaxHealth => bossMaxHealth;
        protected override float FightCountdown => countdownSeconds;
        protected override Color LightingTint => lightingTint;

        protected override void OnFinished() => StartCoroutine(LoadSceneAfter(nextSceneDelay, nextSceneName, nextScenePath));

        // The boss used to be called the Evil Kid: scenes saved then still hold that name and text.
        void OnValidate()
        {
            if (bossName == "EVIL KID") bossName = "GRIEF";
            if (bossDefeatedTitle == "EVIL KID DEFEATED") bossDefeatedTitle = "GRIEF DEFEATED";
        }

        // ---------------------------------------------------------------- finding Grief

        protected override bool IsBossObjectName(string name)
        {
            string n = name.Trim().ToLowerInvariant();
            return n == "grief" || n.Contains("evil") || n == "boss";
        }

        // The outermost object named "Grief" (or like "Evil Kid", or "Boss"), never the model inside it.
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

        protected override void SetupBossFight()
        {
            spawnPosition = bossActor.transform.position;
            spawnRotation = bossActor.transform.rotation;
            strafeSeed = UnityEngine.Random.value * 10f;
            engaged = false;
        }

        protected override void OnBossFightStarted()
        {
            engaged = true; move = Move.Roaming;
            nextAttack = Time.time + 1f;
        }

        // The countdown, or the player is respawning (a summon in progress is called off).
        protected override void PauseBossFight() { engaged = false; move = Move.Roaming; }

        // The player respawned: the boss goes back to its spot, summoned enemies vanish and the waves start over
        // (the boss's health is refilled by the shared code).
        protected override void ResetBossFight()
        {
            engaged = false; move = Move.Roaming;
            RemoveSummoned();
            nextWave = 0;
            bossActor.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        }

        // Its summoned enemies go with it, so the arena counts as cleared.
        protected override void OnBossDefeated() => RemoveSummoned();

        void RemoveSummoned()
        {
            foreach (var enemy in summoned) RemoveEnemy(enemy);
            summoned.Clear();
            summonSpots.Clear();
        }

        float HealthRatio => bossHealth.CurrentHealth / Mathf.Max(1f, bossHealth.MaxHealth);
        float Pick(float[] values, float fallback) => values != null && values.Length > 0 ? values[Mathf.Min(nextWave, values.Length - 1)] : fallback;
        int Pick(int[] values, int fallback) => values != null && values.Length > 0 ? values[Mathf.Min(nextWave, values.Length - 1)] : fallback;
        bool EnemiesAlive { get { foreach (var e in summoned) if (e != null && !e.Defeated) return true; return false; } }

        protected override void UpdateBossFight()
        {
            if (!engaged || bossActor == null) return;
            summoned.RemoveAll(e => e == null);
            Transform boss = bossActor.transform;
            Vector3 delta = Flat(PlayerTransform.position - boss.position);
            float distance = delta.magnitude;
            Vector3 toPlayer = distance > .01f ? delta / distance : Flat(boss.forward).normalized;

            switch (move)
            {
                case Move.Summoning:
                    Face(toPlayer);
                    if (Time.time >= moveEndsAt)
                    {
                        SummonWave(summoningWave);
                        bossHealth.Invulnerable = false; // can be hurt again once the enemies are out
                        move = Move.Roaming; nextAttack = Time.time + .9f;
                    }
                    return;

                case Move.AimingNails:
                    if (Time.time >= moveEndsAt) { FireNails(lockedAim, lockedCount); EndAttack(); }
                    return;

                case Move.AimingDash:
                    if (Time.time >= moveEndsAt) { move = Move.Dashing; moveEndsAt = Time.time + dashTime; dashHit = false; }
                    return;

                case Move.Dashing:
                    Dash();
                    return;
            }

            // A health threshold passed: stop and summon the next wave.
            if (nextWave < waves.Length && HealthRatio <= waves[nextWave].atHealth)
            {
                BeginSummon(nextWave);
                nextWave++;
                return;
            }

            // Roam: keep a middle distance and drift side to side.
            float approach = distance > keepDistance.y ? 1f : distance < keepDistance.x ? -1f : 0f;
            Vector3 strafe = Vector3.Cross(toPlayer, Vector3.up) * Mathf.Sin(Time.time * 1.1f + strafeSeed);
            Vector3 step = Vector3.ClampMagnitude(toPlayer * approach + strafe, 1f) * moveSpeed * Time.deltaTime;
            MoveBossTo(boss.position + step);
            Face(toPlayer);

            if (Time.time >= nextAttack)
            {
                lockedAim = toPlayer;
                if (distance > 2.5f && UnityEngine.Random.value < dashChance)
                {
                    move = Move.AimingDash;
                    moveEndsAt = Time.time + dashWindup;
                    Telegraph(OnFloor(boss.position), lockedAim, true, duration: dashWindup);
                }
                else
                {
                    move = Move.AimingNails;
                    lockedCount = Mathf.Max(1, Pick(nailsPerVolley, 1));
                    moveEndsAt = Time.time + volleyWindup;
                    Vector3 from = OnFloor(boss.position + lockedAim * .6f);
                    foreach (var direction in Spread(lockedAim, lockedCount))
                        Telegraph(from, direction, true, duration: volleyWindup);
                }
            }
        }

        void EndAttack()
        {
            move = Move.Roaming;
            nextAttack = Time.time + Pick(attackInterval, 1.4f) * (EnemiesAlive ? slowerWithEnemies : 1f);
        }

        // Rushes along the red line; hits the player once if it runs into them (a dash dodges it).
        void Dash()
        {
            Transform boss = bossActor.transform;
            Vector3 wanted = boss.position + lockedAim * dashSpeed * Time.deltaTime;
            bool blocked = !MoveBossTo(wanted);
            if (!dashHit && FlatDistance(boss.position, PlayerTransform.position) < .95f)
            {
                dashHit = true;
                PlayerHealth.TakeDamage(1);
            }
            if (blocked || Time.time >= moveEndsAt) EndAttack();
        }

        // Moves the boss, kept inside the arena. Returns false when a wall stopped it.
        bool MoveBossTo(Vector3 wanted)
        {
            Transform boss = bossActor.transform;
            Vector3 next = bossRoom != null ? ClampToRoom(bossRoom, wanted, .9f) : wanted;
            next.y = boss.position.y;
            bool free = FlatDistance(next, wanted) < .01f;
            boss.position = next;
            return free;
        }

        void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude < .01f) return;
            Transform boss = bossActor.transform;
            boss.rotation = Quaternion.Slerp(boss.rotation, Quaternion.LookRotation(direction), 10f * Time.deltaTime);
        }

        Vector3 OnFloor(Vector3 p) { p.y = groundY; return p; }

        IEnumerable<Vector3> Spread(Vector3 aim, int count)
        {
            for (int i = 0; i < count; i++)
                yield return Quaternion.Euler(0, (i - (count - 1) * .5f) * spreadAngle, 0) * aim;
        }

        // Nails like the player's, flying along the red lines (same speed and damage as drone bolts).
        void FireNails(Vector3 aim, int count)
        {
            Vector3 origin = bossActor.transform.position + aim * .6f;
            origin.y = groundY + .9f;
            foreach (var direction in Spread(aim, count))
            {
                var root = new GameObject("Grief nail");
                root.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
                if (nailVisualPrefab != null)
                {
                    var visual = Instantiate(nailVisualPrefab, root.transform);
                    visual.transform.localPosition = new Vector3(0, -.21f, 0);
                    visual.transform.localRotation = Quaternion.Euler(0, 180, 0);
                    visual.transform.localScale = Vector3.one * .2f;
                    DisableColliders(visual);
                }
                var bolt = root.AddComponent<LevelBolt>();
                bolt.Director = this; bolt.Owner = bossActor.transform; bolt.Direction = direction; bolt.Room = bossRoom;
            }
            PlayDroneShot();
        }

        // ---------------------------------------------------------------- enemy waves

        // Picks where this wave's enemies will appear (away from the player) and marks the spots.
        void BeginSummon(int wave)
        {
            move = Move.Summoning;
            bossHealth.Invulnerable = true; // nails don't hurt it while it summons (a white ring shows this)
            summoningWave = wave;
            moveEndsAt = Time.time + summonTime;
            summonSpots.Clear();
            var enemies = waves[wave].enemies;
            int count = enemies != null ? enemies.Length : 0;
            var cells = new List<Vector3>(bossRoom != null ? bossRoom.Cells : new List<Vector3>());
            for (int i = cells.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); var swap = cells[i]; cells[i] = cells[j]; cells[j] = swap; }
            Vector3 boss = bossActor.transform.position;
            foreach (float minDistance in new[] {4.5f, 3f, 0f})
                foreach (var cell in cells)
                {
                    if (summonSpots.Count >= count) break;
                    if (FlatDistance(cell, PlayerTransform.position) < minDistance || FlatDistance(cell, boss) < 1.5f) continue;
                    bool taken = false;
                    foreach (var s in summonSpots) if (FlatDistance(s, cell) < 1.5f) { taken = true; break; }
                    if (!taken) summonSpots.Add(OnFloor(cell));
                }
            foreach (var spot in summonSpots)
                DrawCircle("Summon warning", spot + Vector3.up * .04f, .75f, BossColor, .05f, 32, summonTime);
            DrawCircle("Summon shield", OnFloor(bossActor.transform.position) + Vector3.up * .05f, 1.2f, Color.white, .06f, 40, summonTime);
        }

        void SummonWave(int wave)
        {
            var enemies = waves[wave].enemies;
            if (enemies == null) return;
            for (int i = 0; i < enemies.Length && i < summonSpots.Count; i++)
            {
                GameObject prefab = enemies[i];
                if (prefab == null) continue;
                SizeFor(prefab.name, out LevelEnemy.Kind kind, out float scale, out float hover);
                var enemy = SpawnEnemy(prefab, summonSpots[i], kind, scale, hover, bossRoom);
                if (enemy != null) summoned.Add(enemy);
            }
        }

        // How each enemy fights and the size it has in the other levels' scenes.
        static void SizeFor(string prefabName, out LevelEnemy.Kind kind, out float scale, out float hover)
        {
            string n = prefabName.ToLowerInvariant();
            hover = 0f;
            if (n.Contains("drone")) { kind = LevelEnemy.Kind.Drone; scale = .65f; hover = .85f; }
            else if (n.Contains("tear")) { kind = LevelEnemy.Kind.Tear; scale = .5f; }
            else if (n.Contains("sad")) { kind = LevelEnemy.Kind.SadShooter; scale = .72f; }
            else if (n.Contains("anger")) { kind = LevelEnemy.Kind.Melee; scale = .72f; }
            else { kind = LevelEnemy.Kind.Melee; scale = 1.55f; }
        }

        protected override Color SpecialShotColor => new Color(.1f, .25f, .7f); // Sad workers' blue, as in Depression

        // ---------------------------------------------------------------- HUD and testing

        // Marks on the health bar where each wave is summoned.
        protected override void DrawBossBarExtras()
        {
            foreach (var wave in waves)
                Fill(new Rect(580 + 440 * Mathf.Clamp01(wave.atHealth), 66, 2, 15), new Color(1, 1, 1, .5f));
        }

        // With Debug Keys on: 1 / 2 / 3 drop the boss to just under that wave's threshold (K kills it).
        protected override void BossDebugKeys(int key)
        {
            if (key < 1 || key > waves.Length) return;
            float target = waves[key - 1].atHealth * bossHealth.MaxHealth - .01f;
            if (bossHealth.CurrentHealth > target) bossHealth.TakeDamage(bossHealth.CurrentHealth - Mathf.Max(.5f, target));
        }
    }
}

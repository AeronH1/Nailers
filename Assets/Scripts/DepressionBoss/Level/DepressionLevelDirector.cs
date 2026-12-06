using System;
using System.Text.RegularExpressions;
using UnityEngine;
using Nailers.Levels;

/***************************************************************
*file: DepressionLevelDirector.cs
*author: Aaron Hamm
*class: CS 4700 – Game Development
*assignment: Semester Project
*date last modified: 12/5/2026
*
*purpose: Controls the gameplay logic for the Depression level. 
The script is attached to the "Game director" object in the scene. 
It handles the Weeping Statue boss fight, including teardrop projectiles,
phases, and enemy behavior. When the level is cleared it carries the
player's coins, upgrades and health on to the final boss (Acceptance).
*
****************************************************************/

namespace Nailers.Depression
{
    // The Depression level: a room level (RoomLevelDirector does rooms, gates, shop, coins, respawns, camera, HUD)
    // whose boss room runs the Weeping Statue fight from the Depression Boss test scene:
    //  - the statue cries teardrops that arc out, land on a warning circle, then slide toward the player
    //  - three phases (2/3 and 1/3 health): faster volleys, more tears, and a ring of tears in the last phase
    //  - Construction Worker Sad enemies fire blue shots; "tear" enemies are small, quick melee
    // Put this on the "Game director" object (Nailers > Set Up Depression Level does it for you).
    public sealed partial class DepressionLevelDirector : RoomLevelDirector
    {
        [Header("Depression visuals")]
        [Tooltip("Colour of the Construction Worker Sad's shots and their warning line.")]
        public Color sadShotColor = DarkerSadBlue;
        static readonly Color DarkerSadBlue = new Color(.1f, .25f, .7f);
        static readonly Color OldSadBlue = new Color(.3f, .6f, 1f);

        // Moves directors still holding the first, lighter default blue to the darker one
        // (a colour picked by hand is left alone).
        void OnValidate()
        {
            if (Mathf.Abs(sadShotColor.r - OldSadBlue.r) < .01f && Mathf.Abs(sadShotColor.g - OldSadBlue.g) < .01f
                && Mathf.Abs(sadShotColor.b - OldSadBlue.b) < .01f)
                sadShotColor = DarkerSadBlue;
        }
        public GameObject teardropVisualPrefab;
        [Tooltip("Multiplies the sun and ambient light: a slight blue for the Depression level. White = no tint.")]
        public Color lightingTint = new Color(.72f, .82f, 1f);

        [Header("Next level")]
        [Tooltip("Loaded when the level is cleared: the final boss fight.")]
        public string nextSceneName = "AcceptanceLevel";
        [Tooltip("Used in the editor when the next scene isn't in the build list yet.")]
        public string nextScenePath = "Assets/Scenes/AcceptanceLevel.unity";
        public float nextSceneDelay = 3f;

        [Header("Boss (same settings as the Depression Boss scene)")]
        public string bossName = "THE WEEPING STATUE";
        public float bossMaxHealth = 60;
        public float[] volleyInterval = {3f, 2.4f, 1.8f};
        public int[] tearsPerVolley = {1, 2};
        public float[] tearSpeed = {2.2f, 2.7f, 3.3f};
        public int ringEveryNthVolley = 3;
        public int ringSize = 5;
        public float tearHealth = 1;
        public int maxTears = 10;
        public float tearFlightTime = .8f;
        public float tearLifetime = 12f;

        public const float TearHover = .4f;
        static readonly Color TearBlue = new Color(.4f, .65f, 1f);
        static readonly Regex DepressionEnemyName = new Regex(@"worker|drone|tear\s*drop|enemy", RegexOptions.IgnoreCase);

        readonly System.Collections.Generic.List<Teardrop> tears = new System.Collections.Generic.List<Teardrop>();
        float nextVolley;
        int volleyCount;

        // ---------------------------------------------------------------- level settings

        protected override string LevelLabel => "Depression level";
        protected override string SetupMenuName => "Nailers > Set Up Depression Level";
        protected override string ClearedTitle => "DEPRESSION CLEARED";
        protected override string BossDefeatedTitle => "WEEPING STATUE DEFEATED";
        protected override string BossName => bossName;
        protected override float BossMaxHealth => bossMaxHealth;
        protected override Color BossColor => TearBlue;
        protected override Color SpecialShotColor => sadShotColor;
        protected override Color LightingTint => lightingTint;
        protected override Regex EnemyNamePattern => DepressionEnemyName;

        // Level cleared: carry the coins, upgrades and health over, then straight into the final boss fight.
        protected override void OnFinished()
        {
            SaveRunProgress();
            StartCoroutine(LoadSceneAfter(nextSceneDelay, nextSceneName, nextScenePath));
        }

        // "drone" = ranged drone, "tear" = small fast melee, "sad" = Sad worker (blue shots), else melee worker.
        protected override LevelEnemy.Kind ChooseEnemyKind(string lower) =>
            lower.Contains("drone") ? LevelEnemy.Kind.Drone
            : lower.Contains("tear") ? LevelEnemy.Kind.Tear
            : lower.Contains("sad") ? LevelEnemy.Kind.SadShooter : LevelEnemy.Kind.Melee;

        // ---------------------------------------------------------------- finding the statue

        protected override GameObject FindDefaultBoss() => FindBossObject();
        protected override bool IsBossObjectName(string name) => IsBossName(name);

        // The boss is the outermost object named "Boss" or containing "Weeping" (the statue prefab's root,
        // never its inner model). Shared with the setup menu.
        public static GameObject FindBossObject()
        {
            GameObject best = null;
            foreach (var t in FindObjectsByType<Transform>())
            {
                if (!IsBossName(t.name)) continue;
                bool ancestorIsBoss = false;
                for (var p = t.parent; p != null; p = p.parent) if (IsBossName(p.name)) { ancestorIsBoss = true; break; }
                if (!ancestorIsBoss && (best == null || t.name.Trim().Equals("Boss", StringComparison.OrdinalIgnoreCase))) best = t.gameObject;
            }
            return best;
        }

        static bool IsBossName(string name)
        {
            string n = name.Trim().ToLowerInvariant();
            return n == "boss" || n.Contains("weeping");
        }

        // ---------------------------------------------------------------- the fight

        int Phase
        {
            get
            {
                if (bossHealth == null) return 0;
                float ratio = bossHealth.CurrentHealth / Mathf.Max(1f, bossHealth.MaxHealth);
                return ratio > 2f / 3f ? 0 : ratio > 1f / 3f ? 1 : 2;
            }
        }
        float Pick(float[] values, float fallback) => values != null && values.Length > 0 ? values[Mathf.Min(Phase, values.Length - 1)] : fallback;
        int Pick(int[] values, int fallback) => values != null && values.Length > 0 ? values[Mathf.Min(Phase, values.Length - 1)] : fallback;

        protected override void OnBossFightStarted()
        {
            volleyCount = 0; nextVolley = Time.time + .6f;
        }

        protected override void UpdateBossFight()
        {
            tears.RemoveAll(t => t == null);
            if (Time.time >= nextVolley)
            {
                Volley();
                nextVolley = Time.time + Pick(volleyInterval, 3f);
            }
        }

        void Volley()
        {
            volleyCount++;
            int count = Pick(tearsPerVolley, 1);
            for (int i = 0; i < count && tears.Count < maxTears; i++) SpawnTear(PickLandingPoint(i));
            if (Phase == 2 && ringEveryNthVolley > 0 && volleyCount % ringEveryNthVolley == 0)
            {
                float start = UnityEngine.Random.value * 360f;
                for (int i = 0; i < ringSize && tears.Count < maxTears; i++)
                {
                    float a = (start + i * 360f / ringSize) * Mathf.Deg2Rad;
                    SpawnTear(ClampToArena(PlayerTransform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.5f));
                }
            }
        }

        Vector3 PickLandingPoint(int index)
        {
            if (index % 2 == 0)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2;
                return ClampToArena(PlayerTransform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * UnityEngine.Random.Range(1.6f, 3f));
            }
            for (int tries = 0; tries < 12; tries++)
            {
                Vector3 c = bossRoom.Cells[UnityEngine.Random.Range(0, bossRoom.Cells.Count)];
                if (FlatDistance(c, bossCenter) > bossClearRadius + 1f) return ClampToArena(c);
            }
            return ClampToArena(PlayerTransform.position);
        }

        void SpawnTear(Vector3 land)
        {
            Vector3 outward = Flat(land - bossCenter);
            outward = outward.sqrMagnitude > .001f ? outward.normalized : Vector3.back;
            Vector3 eyes = bossCenter + Vector3.up * (bossHeight * .8f) + outward * (bossClearRadius * .6f);
            var root = new GameObject("Teardrop");
            root.transform.position = eyes;
            var tear = root.AddComponent<Teardrop>();
            tear.Launch(this, eyes, land + Vector3.up * TearHover, Pick(tearSpeed, 2.5f), tearHealth,
                tearFlightTime, tearLifetime, teardropVisualPrefab);
            tears.Add(tear);
            DrawCircle("Tear warning", land + Vector3.up * .04f, .55f, TearBlue, .045f, 32, tearFlightTime);
        }

        public override void RemoveTear(Teardrop tear) => tears.Remove(tear);

        // Keeps a teardrop inside the statue's room and outside the statue.
        public override Vector3 ClampToArena(Vector3 p)
        {
            if (bossRoom != null) p = ClampToRoom(bossRoom, p, .7f);
            Vector3 flat = Flat(p - bossCenter);
            float d = flat.magnitude;
            if (d < bossClearRadius + .4f)
            {
                flat = d > .001f ? flat / d : Vector3.back;
                p = bossCenter + flat * (bossClearRadius + .4f);
            }
            p.y = groundY;
            return p;
        }

        protected override void ClearBossProjectiles()
        {
            foreach (var tear in tears) if (tear != null) Destroy(tear.gameObject);
            tears.Clear();
        }

        // 1 / 2 / 3 jump to each phase (K, handled by the base, kills the boss).
        protected override void BossDebugKeys(int key)
        {
            float target = key == 1 ? 1f : key == 2 ? .65f : .32f;
            bossHealth.RestoreHealth();
            float damage = bossHealth.MaxHealth * (1 - target);
            if (damage > 0) bossHealth.TakeDamage(damage);
        }
    }
}

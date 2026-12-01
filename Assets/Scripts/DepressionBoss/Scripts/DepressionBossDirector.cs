using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Nailers.Anger;

namespace Nailers.Depression
{
    // Test-only boss fight: a stationary weeping angel that cries teardrops which hunt the player.
    // Works like the Anger tutorial: put this on ONE empty GameObject, link the boss and camera,
    // and everything else (player, health, hitbox, teardrops, camera, UI) is built at Play time.
    // Quickest setup: Nailers > Set Up Depression Boss Test.
    public sealed class DepressionBossDirector : MonoBehaviour, IDepressionHost
    {
        [Header("Scene links (Nailers > Set Up Depression Boss Test fills these)")]
        public GameObject bossActor;
        public Camera playerCamera;
        [Tooltip("A player already placed in the scene. Leave empty to spawn Player Prefab instead.")]
        public GameObject playerActor;
        [Tooltip("Spawned when Player Actor is empty. Leave both empty for a placeholder capsule.")]
        public GameObject playerPrefab;
        [Tooltip("Optional. Defaults to 7 units in front (-Z) of the boss.")]
        public Transform playerSpawn;

        [Header("Camera")]
        [Tooltip("Orthographic size: half the visible height in world units. Smaller = closer. The Anger tutorial uses about 8.2.")]
        [Range(3f, 12f)] public float cameraZoom = 6f;
        [Tooltip("How much the camera leans from the player toward the boss (0 = centred on player).")]
        [Range(0f, 1f)] public float cameraLeanTowardBoss = .3f;

        [Header("Lighting")]
        [Tooltip("Use the Anger tutorial's sun angle, colours, ambient light and dark background.")]
        public bool matchAngerLighting = true;
        [Tooltip("Optional. Defaults to the first Directional Light in the scene.")]
        public Light sunlight;

        [Header("Visuals (optional)")]
        public GameObject gunVisualPrefab;
        public GameObject nailVisualPrefab;
        [Tooltip("Your teardrop model. Leave empty for a placeholder blue drop.")]
        public GameObject teardropVisualPrefab;
        public AudioClip backgroundMusic;
        [Range(0, 1)] public float musicVolume = .25f;

        [Header("Boss")]
        public string bossName = "THE WEEPING ANGEL";
        public float bossMaxHealth = 40;
        [Tooltip("The player and teardrops are kept inside this radius around the boss.")]
        public float arenaRadius = 11f;
        public float introDelay = 1.5f;

        [Header("Player")]
        public float playerMaxHealth = 4;

        [Header("Teardrops (index 0 = above 2/3 boss health, 1 = above 1/3, 2 = final third)")]
        public float[] volleyInterval = {3f, 2.4f, 1.8f};
        public int[] tearsPerVolley = {1, 1, 1};
        public float[] tearSpeed = {2.2f, 2.7f, 3.3f};
        [Tooltip("In the final phase, every Nth volley also drops a ring of tears around the player. 0 = off.")]
        public int ringEveryNthVolley = 0;
        public int ringSize = 6;
        public float tearHealth = 2;
        public int maxTears = 10;
        public float tearFlightTime = .8f;
        public float tearLifetime = 12f;

        [Header("Testing")]
        [Tooltip("1 / 2 / 3 jump the boss to each phase, K kills the boss.")]
        public bool debugKeys = true;

        public const float TearHover = .4f;

        enum FightState { Intro, Fighting, Respawning, Won }

        public Transform PlayerTransform => playerActor.transform;
        public Damageable PlayerHealth => playerHealth;
        public bool Running => state == FightState.Fighting && !paused;
        public float GroundY => groundY;

        DepressionPlayerController player;
        PlayerStats stats;
        Damageable playerHealth, bossHealth;
        Collider bossHitbox;
        readonly List<Teardrop> tears = new List<Teardrop>();
        FightState state;
        Vector3 bossCenter, bossStartPosition, spawnPoint, cameraFocus;
        float groundY, bossClearRadius, bossHeight, fightStartsAt, nextVolley, elapsed, hitMarkerUntil, previousHealth;
        int volleyCount, retries;
        bool paused;
        Material lineMaterial;
        [System.NonSerialized] GUIStyle small, heading, centered, title;

        static readonly Color Red = new Color(.94f, .27f, .2f);
        static readonly Color TearBlue = new Color(.4f, .65f, 1f);

        // ---------------------------------------------------------------- setup

        void Awake()
        {
            Time.timeScale = 1;
            if (bossActor == null) bossActor = GameObject.Find("WeepingStatue");
            if (playerCamera == null) playerCamera = Camera.main;
            if (bossActor == null || playerCamera == null)
            {
                Debug.LogError("Depression boss test: assign Boss Actor and Player Camera on the director, or run Nailers > Set Up Depression Boss Test.");
                enabled = false; return;
            }
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            if (matchAngerLighting) ApplyAngerLighting(sunlight, playerCamera);
            SetupArena();
            SetupBoss();
            SetupPlayer();
            if (backgroundMusic != null)
            {
                var music = gameObject.AddComponent<AudioSource>();
                music.clip = backgroundMusic; music.loop = true; music.spatialBlend = 0; music.volume = musicVolume;
                music.Play();
            }
            BeginIntro(introDelay);
            MoveCamera(true);
        }

        void SetupArena()
        {
            DisableColliders(bossActor);
            Bounds b = RendererBounds(bossActor);
            groundY = b.min.y;
            // Use the real floor height if the floor has colliders.
            if (Physics.Raycast(new Vector3(b.center.x, b.min.y + .5f, b.center.z), Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                groundY = hit.point.y;
            bossCenter = new Vector3(b.center.x, groundY, b.center.z);
            bossHeight = Mathf.Max(1f, b.max.y - groundY);
            bossClearRadius = Mathf.Max(b.extents.x, b.extents.z) + .35f;

            // Invisible test floor, so the fight works even if the floor models have no colliders.
            var ground = new GameObject("Arena ground (test collider)");
            ground.transform.position = new Vector3(bossCenter.x, groundY - .25f, bossCenter.z);
            var box = ground.AddComponent<BoxCollider>();
            box.size = new Vector3(arenaRadius * 2 + 8, .5f, arenaRadius * 2 + 8);

            DrawCircle("Arena edge", bossCenter + Vector3.up * .03f, arenaRadius, new Color(1, 1, 1, .18f), .05f, 96, 0);
        }

        void SetupBoss()
        {
            bossStartPosition = bossActor.transform.position;
            Bounds b = RendererBounds(bossActor);
            var hitbox = new GameObject("Boss hitbox");
            hitbox.transform.SetParent(bossActor.transform, true);
            hitbox.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            var box = hitbox.AddComponent<BoxCollider>();
            Vector3 s = hitbox.transform.lossyScale;
            box.size = new Vector3(b.size.x / SafeScale(s.x), b.size.y / SafeScale(s.y), b.size.z / SafeScale(s.z));
            bossHitbox = box;

            bossHealth = Ensure<Damageable>(bossActor);
            bossHealth.ConfigureHealth(bossMaxHealth);
            bossHealth.DestroyOnDeath = false;
            bossHealth.Invulnerable = true;
            bossHealth.Died += BossDefeated;
        }

        void SetupPlayer()
        {
            bool spawnedFromPrefab = false;
            if (playerActor == null)
            {
                if (playerPrefab != null)
                {
                    playerActor = Instantiate(playerPrefab);
                    playerActor.name = "Player";
                    spawnedFromPrefab = true;
                }
                else
                {
                    playerActor = new GameObject("Player (placeholder)");
                    var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    DestroyImmediate(body.GetComponent<Collider>());
                    body.transform.SetParent(playerActor.transform, false);
                    body.transform.localPosition = new Vector3(0, .86f, 0);
                    body.transform.localScale = new Vector3(.6f, .86f, .6f);
                    body.GetComponent<Renderer>().material.color = new Color(.95f, .75f, .3f);
                }
            }

            spawnPoint = playerSpawn != null
                ? playerSpawn.position
                : bossCenter + Vector3.back * Mathf.Min(arenaRadius - 1.5f, 7f);
            spawnPoint.y = groundY + .05f;
            playerActor.transform.SetPositionAndRotation(spawnPoint, Quaternion.identity);

            DisableColliders(playerActor);
            // Same fix as the Anger tutorial: the Player model's body had a 180-degree local rotation.
            if (spawnedFromPrefab && playerActor.transform.childCount > 0)
                playerActor.transform.GetChild(0).localRotation = Quaternion.identity;

            var controller = Ensure<CharacterController>(playerActor);
            controller.height = 1.7f; controller.radius = .3f; controller.center = new Vector3(0, .86f, 0);
            controller.stepOffset = .22f; controller.skinWidth = .035f;

            playerHealth = Ensure<Damageable>(playerActor);
            playerHealth.ConfigureHealth(playerMaxHealth);
            playerHealth.DestroyOnDeath = false;
            previousHealth = playerHealth.CurrentHealth;
            stats = Ensure<PlayerStats>(playerActor);
            stats.BindHealth(playerHealth);

            // Held nail gun and muzzle, using the same offsets as the Anger tutorial.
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
                muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(gun.transform, false);
                muzzle.localPosition = new Vector3(-.05f, 1.15f, 1.27f);
            }
            else
            {
                muzzle = new GameObject("Muzzle").transform;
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

        // ---------------------------------------------------------------- fight loop

        void Update()
        {
            if (TutorialInput.RestartPressed) { ResetFight(false); return; }
            if (TutorialInput.PausePressed && state != FightState.Won) TogglePause();
            if (paused || state == FightState.Won) return;
            if (state != FightState.Respawning) elapsed += Time.deltaTime;
            if (state == FightState.Intro && Time.time >= fightStartsAt) StartFight();
            if (state != FightState.Fighting) return;
            if (debugKeys) DebugKeys();
            if (state != FightState.Fighting) return; // K may have just won the fight
            tears.RemoveAll(t => t == null);
            if (Time.time >= nextVolley)
            {
                Volley();
                nextVolley = Time.time + Pick(volleyInterval, 3f);
            }
        }

        void LateUpdate()
        {
            if (playerActor != null && playerCamera != null) MoveCamera(false);
        }

        void BeginIntro(float delay)
        {
            state = FightState.Intro;
            fightStartsAt = Time.time + delay;
            bossHealth.Invulnerable = true;
        }

        void StartFight()
        {
            state = FightState.Fighting;
            bossHealth.Invulnerable = false;
            volleyCount = 0;
            nextVolley = Time.time + .6f;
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

        void Volley()
        {
            volleyCount++;
            int count = Pick(tearsPerVolley, 1);
            for (int i = 0; i < count && tears.Count < maxTears; i++) SpawnTear(PickLandingPoint(i));

            if (Phase == 2 && ringEveryNthVolley > 0 && volleyCount % ringEveryNthVolley == 0)
            {
                float start = Random.value * 360f;
                for (int i = 0; i < ringSize && tears.Count < maxTears; i++)
                {
                    float a = (start + i * 360f / ringSize) * Mathf.Deg2Rad;
                    SpawnTear(ClampToArena(PlayerTransform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.5f));
                }
            }
        }

        Vector3 PickLandingPoint(int index)
        {
            float a = Random.value * Mathf.PI * 2;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            // Alternate: one tear lands near the player, the next somewhere in the arena.
            Vector3 p = index % 2 == 0
                ? PlayerTransform.position + dir * Random.Range(1.6f, 3f)
                : bossCenter + dir * Random.Range(bossClearRadius + 1f, arenaRadius - 1f);
            return ClampToArena(p);
        }

        void SpawnTear(Vector3 land)
        {
            Vector3 outward = land - bossCenter; outward.y = 0;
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

        public void RemoveTear(Teardrop tear) => tears.Remove(tear);

        // Keeps a point inside the arena ring and outside the boss.
        public Vector3 ClampToArena(Vector3 p)
        {
            Vector3 flat = p - bossCenter; flat.y = 0;
            float d = flat.magnitude;
            if (d < .001f) { flat = Vector3.back; d = 0; }
            flat = flat.normalized * Mathf.Clamp(d, bossClearRadius + .4f, arenaRadius - .4f);
            return new Vector3(bossCenter.x + flat.x, groundY, bossCenter.z + flat.z);
        }

        // Only pulls the player back from the outer edge; the boss hitbox blocks the inside.
        public Vector3 KeepInArena(Vector3 p)
        {
            Vector3 flat = p - bossCenter; flat.y = 0;
            if (flat.magnitude <= arenaRadius) return p;
            flat = flat.normalized * arenaRadius;
            return new Vector3(bossCenter.x + flat.x, p.y, bossCenter.z + flat.z);
        }

        void BossDefeated()
        {
            if (state != FightState.Fighting) return;
            state = FightState.Won;
            ClearTears(); ClearNails();
            player.CanControl = false;
            StartCoroutine(SinkBoss());
        }

        IEnumerator SinkBoss()
        {
            bossHitbox.enabled = false;
            Vector3 from = bossActor.transform.position, to = from + Vector3.down * (bossHeight + .3f);
            for (float t = 0; t < 1; t += Time.deltaTime / 2.5f)
            {
                bossActor.transform.position = Vector3.Lerp(from, to, t * t);
                yield return null;
            }
            bossActor.SetActive(false);
        }

        public void PlayerFell()
        {
            if (state == FightState.Fighting || state == FightState.Intro) StartCoroutine(Respawn());
        }

        IEnumerator Respawn()
        {
            state = FightState.Respawning;
            player.CanControl = false;
            playerHealth.Invulnerable = true;
            bossHealth.Invulnerable = true;
            yield return new WaitForSeconds(.9f);
            ResetFight(true);
        }

        // R (or dying) puts everything back to the start of the fight. No scene reload,
        // so the test scene doesn't need to be in Build Settings.
        void ResetFight(bool countRetry)
        {
            StopAllCoroutines();
            if (countRetry) retries++;
            else { retries = 0; elapsed = 0; }
            ClearTears(); ClearNails();
            bossActor.SetActive(true);
            bossActor.transform.position = bossStartPosition;
            bossHitbox.enabled = true;
            bossHealth.RestoreHealth();
            player.Teleport(spawnPoint);
            playerHealth.RestoreHealth();
            previousHealth = playerHealth.CurrentHealth;
            player.CanControl = true;
            paused = false; Time.timeScale = 1;
            BeginIntro(countRetry ? 1f : introDelay);
            MoveCamera(true);
        }

        void ClearTears()
        {
            foreach (var tear in tears) if (tear != null) Destroy(tear.gameObject);
            tears.Clear();
        }

        void ClearNails()
        {
            foreach (var nail in FindObjectsByType<PlayerNail>()) Destroy(nail.gameObject);
        }

        void TogglePause() { paused = !paused; Time.timeScale = paused ? 0 : 1; }

        // ---------------------------------------------------------------- shooting

        public void Fire(Vector3 shoulder, Vector3 muzzle, Vector3 direction)
        {
            if (paused || state == FightState.Respawning || state == FightState.Won || !player.CanControl) return;
            float damage = (1 + stats.BonusDamage) * stats.DamageMultiplier;

            // Check the gap between shoulder and muzzle first, so point-blank shots still land.
            Vector3 offset = muzzle - shoulder;
            if (offset.sqrMagnitude > .0001f)
            {
                var blockers = Physics.RaycastAll(shoulder, offset.normalized, offset.magnitude, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(blockers, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var hit in blockers)
                {
                    if (hit.transform == PlayerTransform || hit.transform.IsChildOf(PlayerTransform)) continue;
                    Damageable health = hit.collider.GetComponentInParent<Damageable>();
                    if (health != null && health.CurrentHealth > 0 && !health.Invulnerable) { health.TakeDamage(damage); RegisterHit(); }
                    return;
                }
            }

            var root = new GameObject("Nail");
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

        // ---------------------------------------------------------------- testing keys

        void DebugKeys()
        {
            int key = DebugKeyPressed();
            if (key == 0) return;
            if (key == 4) { bossHealth.TakeDamage(bossHealth.CurrentHealth); return; }
            float target = key == 1 ? 1f : key == 2 ? .65f : .32f;
            bossHealth.RestoreHealth();
            float damage = bossHealth.MaxHealth * (1 - target);
            if (damage > 0) bossHealth.TakeDamage(damage);
            nextVolley = Time.time + .4f;
        }

        static int DebugKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return 0;
            if (k.digit1Key.wasPressedThisFrame) return 1;
            if (k.digit2Key.wasPressedThisFrame) return 2;
            if (k.digit3Key.wasPressedThisFrame) return 3;
            if (k.kKey.wasPressedThisFrame) return 4;
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha2)) return 2;
            if (Input.GetKeyDown(KeyCode.Alpha3)) return 3;
            if (Input.GetKeyDown(KeyCode.K)) return 4;
#endif
            return 0;
        }

        // ---------------------------------------------------------------- lighting

        // The Anger tutorial's look: part is set in its director's code, part is saved on its
        // Directional Light and camera. Also used by Nailers > Set Up Depression Boss Test so the
        // Scene view matches Play mode.
        public static void ApplyAngerLighting(Light sun, Camera camera)
        {
            if (sun == null)
                foreach (var light in FindObjectsByType<Light>())
                    if (light.type == LightType.Directional) { sun = light; break; }
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(52, -32, 0);
                sun.color = new Color(1f, .84f, .72f);
                sun.intensity = 1f;
                sun.shadows = LightShadows.None;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.49f, .54f, .6f);
            RenderSettings.fog = false;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.02f, .03f, .04f, 1f);
            }
        }

        // ---------------------------------------------------------------- camera and helpers

        void MoveCamera(bool snap)
        {
            // Follow the player, leaning a little toward the boss so both stay in view.
            Vector3 desired = Vector3.Lerp(PlayerTransform.position, bossCenter, cameraLeanTowardBoss);
            desired.y = groundY + .45f;
            cameraFocus = snap ? desired : Vector3.Lerp(cameraFocus, desired, 1 - Mathf.Exp(-7 * Time.deltaTime));
            Vector3 offset = new Vector3(10, 15, -11.5f);
            playerCamera.transform.SetPositionAndRotation(cameraFocus + offset, Quaternion.LookRotation(-offset));
            playerCamera.orthographic = true;
            // Zoom out a little on narrow (portrait-ish) Game views so the sides don't get cut off.
            playerCamera.orthographicSize = cameraZoom * Mathf.Max(1f, 1.4f / Mathf.Max(.5f, playerCamera.aspect));
        }

        GameObject DrawCircle(string name, Vector3 center, float radius, Color color, float width, int segments, float lifetime)
        {
            var go = new GameObject(name);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true; line.loop = true;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = color;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius));
            }
            if (lifetime > 0) Destroy(go, lifetime);
            return go;
        }

        static Bounds RendererBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position + Vector3.up, Vector3.one * 2);
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        static void DisableColliders(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        static T Ensure<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        static float SafeScale(float s) => Mathf.Max(.0001f, Mathf.Abs(s));

        void OnDestroy()
        {
            Time.timeScale = 1;
            if (lineMaterial != null) Destroy(lineMaterial);
        }

        // ---------------------------------------------------------------- UI (same style as the Anger tutorial)

        void Styles()
        {
            // Rebuilt every draw so a recompile while playing can't leave plain default text.
            small = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16, fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft,
                wordWrap = false, clipping = TextClipping.Overflow
            };
            small.normal.textColor = new Color(1, 1, 1, .9f);
            heading = new GUIStyle(small) {fontSize = 23, fontStyle = FontStyle.Bold};
            centered = new GUIStyle(heading) {alignment = TextAnchor.MiddleCenter};
            title = new GUIStyle(centered) {fontSize = 37};
        }

        static void Fill(Rect r, Color color)
        {
            Color old = GUI.color; GUI.color = color; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
        }

        static void Label(Rect r, string text, GUIStyle style, Color color)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, .42f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            style.normal.textColor = color; GUI.Label(r, text, style); style.normal.textColor = old;
        }

        void OnGUI()
        {
            if (!enabled || player == null) return;
            Styles();
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1600f, Screen.height / 900f, 1));

            if (state == FightState.Won)
            {
                Label(new Rect(450, 340, 700, 62), "WEEPING STATUE DEFEATED", title, Color.white);
                var style = new GUIStyle(small) {alignment = TextAnchor.MiddleCenter};
                Label(new Rect(500, 428, 600, 30), "Time  " + FormatTime(elapsed), style, Color.white);
                Label(new Rect(500, 462, 600, 30), "Retries  " + retries, style, Color.white);
                Label(new Rect(500, 506, 600, 30), "R to fight again", style, new Color(1, 1, 1, .7f));
                GUI.matrix = saved; return;
            }

            // Boss bar with phase markers.
            Label(new Rect(500, 26, 600, 34), bossName, centered, Color.white);
            Fill(new Rect(580, 69, 440, 9), new Color(1, 1, 1, .16f));
            Fill(new Rect(580, 69, 440 * Mathf.Clamp01(bossHealth.CurrentHealth / bossHealth.MaxHealth), 9), TearBlue);
            Fill(new Rect(580 + 440 / 3f, 66, 2, 15), new Color(1, 1, 1, .5f));
            Fill(new Rect(580 + 880 / 3f, 66, 2, 15), new Color(1, 1, 1, .5f));
            var phaseStyle = new GUIStyle(small) {alignment = TextAnchor.MiddleCenter, fontSize = 14};
            Label(new Rect(580, 82, 440, 20), "Phase " + (Phase + 1) + "   ·   Tears " + tears.Count + " / " + maxTears, phaseStyle, new Color(1, 1, 1, .6f));

            if (state == FightState.Intro)
                Label(new Rect(500, 380, 600, 50), retries > 0 ? "Again..." : "Get ready", centered, new Color(1, 1, 1, .85f));

            // Controls.
            string[] rows = {"WASD / Arrows   Move", "Mouse   Aim", "LMB / F   Fire", "Space / RMB   Dash", "Esc   Pause   |   R   Reset fight"};
            float x = 1320, y = 712;
            for (int i = 0; i < rows.Length; i++) Label(new Rect(x, y + i * 28, 270, 24), rows[i], small, new Color(1, 1, 1, .84f));
            Fill(new Rect(x + 2, 864, 230, 3), new Color(1, 1, 1, .12f));
            Fill(new Rect(x + 2, 864, 230 * player.DashReady, 3), new Color(.75f, .9f, .87f, .65f));
            if (debugKeys) Label(new Rect(20, 864, 500, 24), "Test keys:  1 / 2 / 3  boss phase   ·   K  kill boss", small, new Color(1, 1, 1, .55f));

            // Crosshair.
            if (!paused && state != FightState.Respawning)
            {
                Vector2 pointer = TutorialInput.Pointer;
                float px = pointer.x * 1600 / Screen.width, py = (Screen.height - pointer.y) * 900 / Screen.height;
                Color c = Time.time < hitMarkerUntil ? Red : new Color(1, 1, 1, .7f);
                Fill(new Rect(px - 6, py, 4, 1), c); Fill(new Rect(px + 3, py, 4, 1), c);
                Fill(new Rect(px, py - 6, 1, 4), c); Fill(new Rect(px, py + 3, 1, 4), c);
            }

            if (paused)
            {
                Label(new Rect(600, 350, 400, 60), "PAUSED", title, Color.white);
                if (GUI.Button(new Rect(700, 438, 200, 40), "Resume")) TogglePause();
            }
            GUI.matrix = saved;
        }

        static string FormatTime(float seconds) => ((int)seconds / 60).ToString("00") + ":" + ((int)seconds % 60).ToString("00");
    }
}

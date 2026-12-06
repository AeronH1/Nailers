using UnityEngine;
using Nailers.Anger;

namespace Nailers.Levels
{
    // Lighting, camera, warnings and UI shared by the room levels: the Anger tutorial's look on any room layout.
    public abstract partial class RoomLevelDirector
    {
        AudioSource musicSource, droneSource;
        Material lineMaterial;
        Vector3 cameraFocus;
        // Never saved or carried over: rebuilt on every draw (see Styles).
        [System.NonSerialized] protected GUIStyle small, heading, title, button, centered;
        protected static readonly Color Red = new Color(.94f, .27f, .2f);
        static readonly Color Amber = new Color(1, .76f, .34f);
        static readonly Color Teal = new Color(.3f, .87f, .75f);

        void SetupPresentation()
        {
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            LevelLighting.Apply(sunlight, playerCamera, LightingTint); // the shared lighting, with this level's tint
            if (backgroundMusic != null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.clip = backgroundMusic; musicSource.loop = true;
                musicSource.spatialBlend = 0; musicSource.volume = musicVolume;
                musicSource.Play();
            }
            droneSource = gameObject.AddComponent<AudioSource>();
            droneSource.spatialBlend = 0; droneSource.volume = droneVolume;
        }

        protected void PlayDroneShot() { if (droneSource != null && droneShotClip != null) droneSource.PlayOneShot(droneShotClip); }

        void LateUpdate() { if (playerActor != null && playerCamera != null && rooms.Count > 0) MoveCamera(false); }

        // Same camera as the Anger tutorial: fixed isometric angle, orthographic, follows the player
        // a little ahead, and stays inside the current room (Anger's margins: 5.35 sideways, 5 / 4.8 along).
        void MoveCamera(bool snap)
        {
            Room room = currentRoom ?? RoomAt(PlayerTransform.position);
            Vector3 desired = PlayerTransform.position + Vector3.forward * 1.6f;
            if (room != null)
            {
                Bounds a = room.Area;
                desired.x = ClampAxis(desired.x, a.min.x + 5.35f, a.max.x - 5.35f);
                desired.z = ClampAxis(desired.z, a.min.z + 5f, a.max.z - 4.8f);
            }
            desired.y = groundY + .45f;
            cameraFocus = snap ? desired : Vector3.Lerp(cameraFocus, desired, 1 - Mathf.Exp(-7 * Time.deltaTime));
            Vector3 offset = new Vector3(10, 15, -11.5f);
            playerCamera.transform.SetPositionAndRotation(cameraFocus + offset, Quaternion.LookRotation(-offset));
            playerCamera.orthographic = true;
            playerCamera.orthographicSize = Mathf.Max(8.2f, 11.8f / Mathf.Max(.5f, playerCamera.aspect));
        }

        // Red warning before an enemy attacks (circle for melee, line for drones).
        public void Telegraph(Vector3 at, Vector3 direction, bool ranged, float radius = 1.35f, float duration = .5f, bool blue = false)
        {
            var root = new GameObject("Attack warning");
            var line = root.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.startColor = line.endColor = blue ? SpecialShotColor : Red;
            line.useWorldSpace = true; line.startWidth = line.endWidth = .035f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (ranged)
            {
                line.positionCount = 2;
                line.SetPosition(0, at + Vector3.up * .04f); line.SetPosition(1, at + direction * 7 + Vector3.up * .04f);
            }
            else
            {
                line.loop = true; line.positionCount = 48;
                for (int i = 0; i < 48; i++)
                {
                    float angle = i * Mathf.PI * 2 / 48;
                    line.SetPosition(i, at + new Vector3(Mathf.Cos(angle) * radius, .04f, Mathf.Sin(angle) * radius));
                }
            }
            root.AddComponent<TutorialEffect>().lifetime = duration;
        }

        protected void DrawCircle(string name, Vector3 center, float radius, Color color, float width, int segments, float lifetime)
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
        }

        // ---------------------------------------------------------------- UI

        // Same sizes as the Anger tutorial's UI. Rebuilt every draw with every setting spelled out, so a
        // script recompiling while the game runs can't leave the menu with plain default text.
        void Styles()
        {
            small = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16, fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft,
                wordWrap = false, clipping = TextClipping.Overflow
            };
            small.normal.textColor = new Color(1, 1, 1, .9f);
            heading = new GUIStyle(small) {fontSize = 23, fontStyle = FontStyle.Bold};
            centered = new GUIStyle(heading) {alignment = TextAnchor.MiddleCenter};
            title = new GUIStyle(centered) {fontSize = 37};
            // Unity's standard button at 17 pt, the same as the Anger tutorial's shop and pause buttons.
            button = new GUIStyle(GUI.skin.button) {fontSize = 17};
        }

        // Unity's standard button (rounded, hover highlight, greyed out when it can't be used), the same as
        // the Anger tutorial's. The style is rebuilt every frame (Styles), so it never loses its look.
        bool Button(Rect r, string text, bool enabled = true)
        {
            bool old = GUI.enabled;
            GUI.enabled = enabled;
            bool clicked = GUI.Button(r, text, button);
            GUI.enabled = old;
            return clicked && enabled;
        }

        protected static void Fill(Rect r, Color color)
        {
            Color old = GUI.color; GUI.color = color; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
        }

        protected static void Label(Rect r, string text, GUIStyle style, Color color)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, .42f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            style.normal.textColor = color; GUI.Label(r, text, style); style.normal.textColor = old;
        }

        void OnGUI()
        {
            if (!enabled || player == null) return;
            Styles(); Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1600f, Screen.height / 900f, 1));
            if (finished) { DrawCleared(); GUI.matrix = saved; return; }

            DrawMap(); DrawControls();
            if (!paused) DrawLevelOverlay();
            if (CanUseShop) DrawUsePrompt(new Vector3(shopBounds.center.x, shopBounds.max.y + .3f, shopBounds.center.z), "E to use shop");
            else if (CanUseExit) DrawUsePrompt(exitUsePoint.position + Vector3.up * 1.8f, "E to exit");

            if (bossHealth != null && activeRoom == bossRoom && (bossState == BossState.Fighting || bossState == BossState.Countdown) && !shopOpen && !paused)
            {
                Label(new Rect(500, 26, 600, 34), BossName, centered, Color.white);
                Fill(new Rect(580, 69, 440, 9), new Color(1, 1, 1, .16f));
                Fill(new Rect(580, 69, 440 * Mathf.Clamp01(bossHealth.CurrentHealth / bossHealth.MaxHealth), 9), BossColor);
                DrawBossBarExtras();
            }
            if (Time.time - bossDefeatedAt < 3.5f)
                Label(new Rect(400, 300, 800, 62), BossDefeatedTitle, title, Color.white);
            // The countdown before a boss fight (only levels with a FightCountdown): 3, 2, 1, then FIGHT!
            if (!paused && !shopOpen && activeRoom == bossRoom)
            {
                var big = new GUIStyle(title) {fontSize = 96};
                if (bossState == BossState.Countdown)
                    Label(new Rect(500, 330, 600, 130), Mathf.CeilToInt(Mathf.Max(.01f, countdownEndsAt - Time.time)).ToString(), big, Color.white);
                else if (bossState == BossState.Fighting && Time.time - fightStartedAt < .8f)
                    Label(new Rect(400, 330, 800, 130), "FIGHT!", big, BossColor);
            }

            if (!paused && !shopOpen && !respawning)
            {
                Vector2 pointer = TutorialInput.Pointer;
                float x = pointer.x * 1600 / Screen.width, y = (Screen.height - pointer.y) * 900 / Screen.height;
                Color c = Time.time < hitMarkerUntil ? Teal : new Color(1, 1, 1, .7f);
                Fill(new Rect(x - 6, y, 4, 1), c); Fill(new Rect(x + 3, y, 4, 1), c);
                Fill(new Rect(x, y - 6, 1, 4), c); Fill(new Rect(x, y + 3, 1, 4), c);
            }
            if (shopOpen) DrawShop();
            else if (paused)
            {
                Label(new Rect(600, 350, 400, 60), "PAUSED", title, Color.white);
                if (Button(new Rect(700, 438, 200, 40), "Resume")) TogglePause();
            }
            GUI.matrix = saved;
        }

        void DrawControls()
        {
            float x = 1340, y = 685;
            string[] rows = {"WASD / Arrows   Move", "Mouse   Aim", "LMB / F   Fire", "Space / RMB   Dash", "E   Shop / Exit", "Esc   Pause   |   R   Restart"};
            for (int i = 0; i < rows.Length; i++) Label(new Rect(x, y + i * 28, 242, 24), rows[i], small, new Color(1, 1, 1, .84f));
            Fill(new Rect(x + 2, 864, 230, 3), new Color(1, 1, 1, .12f));
            Fill(new Rect(x + 2, 864, 230 * player.DashReady, 3), new Color(.75f, .9f, .87f, .65f));
        }

        void DrawUsePrompt(Vector3 worldPoint, string text)
        {
            Vector3 screen = playerCamera.WorldToScreenPoint(worldPoint);
            if (screen.z <= 0) return;
            float x = screen.x * 1600 / Screen.width;
            float y = (Screen.height - screen.y) * 900 / Screen.height;
            var style = new GUIStyle(small) {alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold};
            Label(new Rect(Mathf.Clamp(x - 120, 8, 1352), Mathf.Clamp(y - 15, 90, 620), 240, 30), text, style, Color.white);
        }

        // Top-down map of the rooms it found (+Z up, +X right), in the Anger tutorial's style.
        void DrawMap()
        {
            if (rooms.Count == 0) return;
            Bounds all = rooms[0].Area;
            foreach (var r in rooms) all.Encapsulate(r.Area);
            const float boxX = 1425, boxY = 22, box = 150;
            float scale = box / Mathf.Max(1f, Mathf.Max(all.size.x, all.size.z));
            float offsetX = boxX + (box - all.size.x * scale) * .5f, offsetY = boxY + (box - all.size.z * scale) * .5f;
            foreach (var r in rooms)
            {
                var rect = new Rect(offsetX + (r.Area.min.x - all.min.x) * scale + 1,
                    offsetY + (all.max.z - r.Area.max.z) * scale + 1,
                    r.Area.size.x * scale - 2, r.Area.size.z * scale - 2);
                Fill(rect, new Color(1, 1, 1, r.Visited || r.Cleared ? .2f : .1f));
                if (r == currentRoom) Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), new Color(.83f, .86f, .82f, .76f));
                if (r.HasBoss && bossState != BossState.Dead)
                    Fill(new Rect(rect.center.x - 3, rect.center.y - 3, 6, 6), BossColor);
            }
            Label(new Rect(1430, boxY + box + 8, 160, 24), "Coins  " + stats.TotalMoney, small, Amber);
        }

        void DrawShop()
        {
            Fill(new Rect(480, 267, 640, 320), new Color(.1f, .12f, .13f, .22f));
            Label(new Rect(510, 285, 580, 40), "SHOP", centered, Color.white);
            Label(new Rect(515, 334, 560, 25), "Coins  " + stats.TotalMoney, small, Amber);
            ShopRow(damageUpgrade, 382);
            ShopRow(healthUpgrade, 454);
            if (Button(new Rect(710, 535, 180, 34), "Close  /  Esc")) SetShop(false);
        }

        void ShopRow(Upgrade upgrade, float y)
        {
            Label(new Rect(515, y, 360, 27), upgrade.UpgradeName, heading, Color.white);
            Label(new Rect(515, y + 30, 360, 24), upgrade.UpgradeDescription, small, new Color(1, 1, 1, .75f));
            bool canBuy = stats.TotalMoney >= upgrade.Cost && upgrade.CanApply(stats, null);
            string caption = upgrade.HasBeenPurchased && !upgrade.Repeatable ? "Bought" : upgrade.Cost + " coins";
            if (Button(new Rect(925, y + 6, 160, 38), caption, canBuy)) shop.BuyUpgrade(upgrade);
        }

        void DrawCleared()
        {
            Label(new Rect(500, 350, 600, 62), ClearedTitle, title, Color.white);
            var style = new GUIStyle(small) {alignment = TextAnchor.MiddleCenter};
            Label(new Rect(500, 438, 600, 30), "Time  " + FormatTime(elapsed), style, Color.white);
            Label(new Rect(500, 477, 600, 30), "Retries  " + retries, style, Color.white);
        }

        static string FormatTime(float seconds) => ((int)seconds / 60).ToString("00") + ":" + ((int)seconds % 60).ToString("00");

        void DisposePresentation() { if (lineMaterial != null) Destroy(lineMaterial); }
    }
}

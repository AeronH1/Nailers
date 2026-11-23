using UnityEngine;

namespace Nailers.Anger
{
    public sealed partial class AngerTutorialDirector
    {
        Material amberMaterial, tealMaterial, redMaterial, whiteMaterial;
        AudioSource musicSource, droneSource;
        Vector3 cameraFocus;
        GUIStyle small, heading, title, button, centered;
        static readonly Color Red = new Color(.94f, .27f, .2f);
        static readonly Color Amber = new Color(1, .76f, .34f);
        static readonly Color Teal = new Color(.3f, .87f, .75f);

        void SetupPresentation()
        {
            amberMaterial = Colored(Amber); tealMaterial = Colored(Teal);
            redMaterial = Colored(Red); whiteMaterial = Colored(Color.white);
            sunlight.rotation = Quaternion.Euler(52, -32, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.49f, .54f, .6f);
            RenderSettings.fog = false;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.clip = backgroundMusic; musicSource.loop = true;
            musicSource.spatialBlend = 0; musicSource.volume = musicVolume;
            musicSource.Play();
            droneSource = gameObject.AddComponent<AudioSource>();
            droneSource.spatialBlend = 0; droneSource.volume = droneVolume;
        }
        Material Colored(Color color)
        {
            var result = new Material(surfaceMaterial); result.SetColor("_BaseColor", color); return result;
        }
        // Gameplay callbacks retain their interface; no synthesized beeps.
        public void PlayCue(int index) { }
        void PlayDroneShot() { if (droneSource != null && droneShotClip != null) droneSource.PlayOneShot(droneShotClip); }
        void LateUpdate() { if (playerActor != null && playerCamera != null) MoveCamera(false); }
        int CurrentRoom()
        {
            float z = PlayerTransform.position.z;
            return z < -17.6f ? 0 : z < -4.4f ? 1 : z < 4.4f ? 2 : z < 17.6f ? 3 : 4;
        }
        void MoveCamera(bool snap)
        {
            int room = CurrentRoom();
            float[] limits = {-30.8f, -17.6f, -4.4f, 4.4f, 17.6f, 30.8f};
            Vector3 desired = PlayerTransform.position + Vector3.forward * 1.6f;
            desired.x = Mathf.Clamp(desired.x, -1.25f, 1.25f); desired.y = .45f;
            desired.z = room == 2 ? 0 : Mathf.Clamp(desired.z, limits[room] + 5, limits[room + 1] - 4.8f);
            cameraFocus = snap ? desired : Vector3.Lerp(cameraFocus, desired, 1 - Mathf.Exp(-7 * Time.deltaTime));
            Vector3 offset = new Vector3(10, 15, -11.5f);
            playerCamera.transform.SetPositionAndRotation(cameraFocus + offset, Quaternion.LookRotation(-offset));
            playerCamera.orthographic = true;
            playerCamera.orthographicSize = Mathf.Max(8.2f, 11.8f / Mathf.Max(.5f, playerCamera.aspect));
        }
        public void Telegraph(Vector3 at, Vector3 direction, bool ranged, float radius = 1.35f, float duration = .5f)
        {
            var root = new GameObject("Attack warning");
            var line = root.AddComponent<LineRenderer>(); line.sharedMaterial = redMaterial;
            line.useWorldSpace = true; line.startWidth = line.endWidth = .035f;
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
            var lifetime = root.AddComponent<TutorialEffect>(); lifetime.lifetime = duration;
        }
        // Keep feedback understated, using the crosshair and existing avatar.
        public void Impact(Vector3 at, bool hit) { }
        public void DashBurst(Vector3 at) { }

        void Styles()
        {
            if (small != null) return;
            small = new GUIStyle(GUI.skin.label) {fontSize = 16, wordWrap = false};
            small.normal.textColor = new Color(1, 1, 1, .9f);
            heading = new GUIStyle(small) {fontSize = 23, fontStyle = FontStyle.Bold};
            centered = new GUIStyle(heading) {alignment = TextAnchor.MiddleCenter};
            title = new GUIStyle(centered) {fontSize = 37};
            button = new GUIStyle(GUI.skin.button) {fontSize = 17};
        }
        static void Fill(Rect r, Color color)
        {
            Color old = GUI.color; GUI.color = color; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
        }
        void Label(Rect r, string text, GUIStyle style, Color color)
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
            if (Stage == 11)
            {
                DrawCleared(); GUI.matrix = saved; return;
            }
            DrawMap(); DrawControls();
            if (CanUseShop)
                DrawUsePrompt(shopCounter.position + new Vector3(0, 1.15f, -.4f), "E to use shop");
            else if (CanUseExit)
                DrawUsePrompt(exitUsePoint.position + Vector3.up * 1.8f, "E to exit");
            if (Stage == 9 && !shopOpen && !paused)
            {
                Label(new Rect(550, 26, 500, 34), "THE FOREMAN", centered, Color.white);
                Fill(new Rect(580, 69, 440, 9), new Color(1, 1, 1, .16f));
                Fill(new Rect(580, 69, 440 * Mathf.Clamp01(bossHealth.CurrentHealth / bossHealth.MaxHealth), 9), Red);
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
                if (GUI.Button(new Rect(700, 438, 200, 40), "Resume", button)) TogglePause();
            }
            GUI.matrix = saved;
        }
        void DrawControls()
        {
            // No opaque backing panels: just subtle text and a small dash line.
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
        void DrawMap()
        {
            for (int i = 0; i < 5; i++)
            {
                float y = 154 - i * 27;
                Fill(new Rect(1482, y, 29, 20), new Color(1, 1, 1, .13f));
                if (CurrentRoom() == i) Fill(new Rect(1485, y + 3, 23, 14), new Color(.83f, .86f, .82f, .76f));
                if (i > 0) Fill(new Rect(1495, y + 21, 3, 6), new Color(1, 1, 1, .25f));
            }
            Label(new Rect(1430, 191, 160, 24), "Coins  " + stats.TotalMoney, small, Amber);
        }
        void DrawShop()
        {
            Fill(new Rect(480, 267, 640, 320), new Color(.1f, .12f, .13f, .22f));
            Label(new Rect(510, 285, 580, 40), "SHOP", centered, Color.white);
            Label(new Rect(515, 334, 560, 25), "Coins  " + stats.TotalMoney, small, Amber);
            ShopRow(damageUpgrade, 382);
            ShopRow(healthUpgrade, 454);
            if (GUI.Button(new Rect(710, 535, 180, 34), "Close  /  Esc", button)) SetShop(false);
        }
        void ShopRow(Upgrade upgrade, float y)
        {
            Label(new Rect(515, y, 360, 27), upgrade.UpgradeName, heading, Color.white);
            Label(new Rect(515, y + 30, 360, 24), upgrade.UpgradeDescription, small, new Color(1, 1, 1, .75f));
            bool old = GUI.enabled;
            GUI.enabled = stats.TotalMoney >= upgrade.Cost && upgrade.CanApply(stats, null);
            string caption = upgrade.HasBeenPurchased ? "Bought" : upgrade.Cost + " coins";
            if (GUI.Button(new Rect(925, y + 6, 160, 38), caption, button)) Purchase(upgrade);
            GUI.enabled = old;
        }
        void DrawCleared()
        {
            Label(new Rect(500, 350, 600, 62), "ANGER CLEARED", title, Color.white);
            var style = new GUIStyle(small) {alignment = TextAnchor.MiddleCenter};
            Label(new Rect(500, 438, 600, 30), "Time  " + FormatTime(elapsed), style, Color.white);
            Label(new Rect(500, 477, 600, 30), "Retries  " + retries, style, Color.white);
        }
        static string FormatTime(float seconds) => ((int)seconds / 60).ToString("00") + ":" + ((int)seconds % 60).ToString("00");
        void DisposePresentation()
        {
            foreach (var m in new[] {amberMaterial, tealMaterial, redMaterial, whiteMaterial}) if (m != null) Destroy(m);
        }
    }
}

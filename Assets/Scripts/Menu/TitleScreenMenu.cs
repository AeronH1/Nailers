using UnityEngine;

// The title screen (Title Screen.unity): the game's name and three buttons.
//   Play      -> a fresh run from Level 1 (no coins or upgrades carried in)
//   Tutorial  -> the tutorial (which then continues into Level 1)
//   Settings  -> master volume and fullscreen (saved between sessions); Esc or Back closes it
// Drawn with Unity's IMGUI in the same 1600 x 900 layout and button look as the levels' HUD and shops.
// Put this on any object in the title scene (Nailers > Set Up Title Screen does it for you).
public sealed class TitleScreenMenu : MonoBehaviour
{
    [Header("Text")]
    public string gameTitle = "NAILERS";

    [Header("Where the buttons go")]
    public string playSceneName = "Level1";
    public string playScenePath = "Assets/Scenes/Level1.unity";
    public string tutorialSceneName = "TutorialLevel";
    public string tutorialScenePath = "Assets/Scenes/TutorialLevel.unity";

    static readonly Color Amber = new Color(1, .76f, .34f);
    static readonly Color Panel = new Color(.1f, .12f, .13f, .5f);

    bool settingsOpen, loading;
    // Rebuilt on every draw, like the levels' HUD, so they never lose their look.
    [System.NonSerialized] GUIStyle titleStyle, buttonStyle, labelStyle, headingStyle, toggleStyle;

    void Start()
    {
        Time.timeScale = 1;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = LevelLighting.Background; // the levels' near-black
        }
    }

    // Esc closes the Settings panel (same keys as the levels' pause).
    void Update()
    {
        if (settingsOpen && Nailers.Anger.TutorialInput.PausePressed) CloseSettings();
    }

    void Styles()
    {
        titleStyle = new GUIStyle(GUI.skin.label) {fontSize = 128, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow};
        headingStyle = new GUIStyle(GUI.skin.label) {fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter};
        labelStyle = new GUIStyle(GUI.skin.label) {fontSize = 20, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow};
        buttonStyle = new GUIStyle(GUI.skin.button) {fontSize = 24};
        toggleStyle = new GUIStyle(GUI.skin.toggle) {fontSize = 20};
    }

    void OnGUI()
    {
        Styles();
        Matrix4x4 saved = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1600f, Screen.height / 900f, 1));

        // Title, with a soft shadow and an amber bar under it.
        Label(new Rect(300, 120, 1000, 170), gameTitle, titleStyle, Color.white, 4);
        Fill(new Rect(640, 292, 320, 5), Amber);

        if (loading) Label(new Rect(600, 470, 400, 50), "Loading...", headingStyle, new Color(1, 1, 1, .8f), 1);
        else if (settingsOpen) DrawSettings();
        else DrawMainButtons();

        GUI.matrix = saved;
    }

    void DrawMainButtons()
    {
        const float x = 640, w = 320, h = 60;
        if (GUI.Button(new Rect(x, 420, w, h), "Play", buttonStyle)) Play();
        if (GUI.Button(new Rect(x, 500, w, h), "Tutorial", buttonStyle)) Tutorial();
        if (GUI.Button(new Rect(x, 580, w, h), "Settings", buttonStyle)) settingsOpen = true;
    }

    void DrawSettings()
    {
        var panel = new Rect(520, 360, 560, 340);
        Fill(panel, Panel);
        Label(new Rect(panel.x, panel.y + 18, panel.width, 44), "SETTINGS", headingStyle, Color.white, 1);

        // Master volume
        float volume = GameSettings.MasterVolume;
        Label(new Rect(panel.x + 40, panel.y + 92, 200, 30), "Master volume", labelStyle, Color.white, 1);
        float next = GUI.HorizontalSlider(new Rect(panel.x + 240, panel.y + 104, 200, 20), volume, 0f, 1f);
        Label(new Rect(panel.x + 456, panel.y + 92, 80, 30), Mathf.RoundToInt(next * 100) + "%", labelStyle, Amber, 1);
        if (!Mathf.Approximately(next, volume)) GameSettings.MasterVolume = next;

        // Fullscreen
        bool full = GameSettings.Fullscreen;
        bool nextFull = GUI.Toggle(new Rect(panel.x + 40, panel.y + 158, 300, 32), full, "  Fullscreen", toggleStyle);
        if (nextFull != full) GameSettings.Fullscreen = nextFull;

        if (GUI.Button(new Rect(panel.x + 180, panel.y + 250, 200, 52), "Back", buttonStyle)) CloseSettings();
    }

    void CloseSettings()
    {
        settingsOpen = false;
        GameSettings.Save();
    }

    void Play()
    {
        RunProgress.Clear(); // a new run: nothing carried in
        Load(playSceneName, playScenePath);
    }

    void Tutorial() => Load(tutorialSceneName, tutorialScenePath);

    void Load(string sceneName, string scenePath)
    {
        loading = true;
        StartCoroutine(LevelLoader.LoadAfter(0f, sceneName, scenePath));
    }

    static void Fill(Rect r, Color color)
    {
        Color old = GUI.color; GUI.color = color; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
    }

    // Text with a dark drop shadow (the levels' HUD look).
    static void Label(Rect r, string text, GUIStyle style, Color color, float shadow)
    {
        Color old = style.normal.textColor;
        style.normal.textColor = new Color(0, 0, 0, .45f);
        GUI.Label(new Rect(r.x + shadow, r.y + shadow, r.width, r.height), text, style);
        style.normal.textColor = color;
        GUI.Label(r, text, style);
        style.normal.textColor = old;
    }
}

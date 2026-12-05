using UnityEngine;

// Player settings from the title screen's Settings panel, saved between sessions (PlayerPrefs).
//   - Master volume: every sound in the game (AudioListener.volume), applied as soon as the game starts
//   - Fullscreen: the game window (Unity remembers this one itself; has no effect in the editor)
public static class GameSettings
{
    const string MasterVolumeKey = "Nailers.MasterVolume";

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
        set
        {
            float v = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterVolumeKey, v);
            AudioListener.volume = v;
        }
    }

    public static bool Fullscreen
    {
        get => Screen.fullScreen;
        set => Screen.fullScreen = value;
    }

    public static void Save() => PlayerPrefs.Save();

    // Whatever scene the game starts in, use the saved volume.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplySaved() => AudioListener.volume = MasterVolume;
}

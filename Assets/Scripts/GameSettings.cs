using UnityEngine;

/***************************************************************
*file: GameSettings.cs
*author: Aaron Hamm
*class: CS 4700 – Game Development
*assignment: Semester Project
*date last modified: 12/4/2026
*
*purpose: Player settings from the title screen's Settings panel. Master volume and fullscreen.
*
****************************************************************/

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

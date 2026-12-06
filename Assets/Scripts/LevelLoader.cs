using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/***************************************************************
*file: LevelLoader.cs
*author: Aaron Hamm
*class: CS 4700 – Game Development
*assignment: Semester Project
*date last modified: 12/4/2026
*
*purpose: Loads levels during gameplay.
*
****************************************************************/

public static class LevelLoader
{
    public static IEnumerator LoadAfter(float seconds, string sceneName, string scenePath)
    {
        yield return new WaitForSecondsRealtime(seconds);
        Time.timeScale = 1;
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(scenePath) && SceneUtility.GetBuildIndexByScenePath(scenePath) < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield break;
        }
#endif
        SceneManager.LoadScene(sceneName);
    }
}

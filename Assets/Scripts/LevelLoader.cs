using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Loads the next level after a pause (the level's end screen shows meanwhile). Used by every level's
// director: tutorial -> Level 1 -> Anger -> Depression. In the editor it also works when the scene
// isn't in the build list yet (by its path).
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

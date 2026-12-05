#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ensures Play Mode in the Unity Editor always starts from MainMenuScene
/// (scene index 0 in Build Settings), regardless of which scene is open in the Hierarchy,
/// while temporarily yielding to Unity Test Runner during PlayMode test runs.
/// </summary>
[InitializeOnLoad]
public static class PlayModeStartSceneSetter
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
    private const string TestRunSessionKey = "FarmBeware_PlayModeTestRunning";
    private const string HadStartSceneKey = "FarmBeware_HadPlayModeStartScene";

    static PlayModeStartSceneSetter()
    {
        if (!SessionState.GetBool(TestRunSessionKey, false))
        {
            ApplyPlayModeStartScene();
        }

        EditorSceneManager.sceneOpened += HandleSceneOpened;
        EditorSceneManager.activeSceneChangedInEditMode += HandleActiveSceneChangedInEditMode;
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    [MenuItem("Tools/Scene Flow/Set Play Mode to MainMenuScene")]
    public static void ApplyPlayModeStartScene()
    {
        var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
        if (sceneAsset != null)
        {
            EditorSceneManager.playModeStartScene = sceneAsset;
        }
    }

    [MenuItem("Tools/Scene Flow/Reset Play Mode to Current Active Scene")]
    public static void ResetPlayModeStartScene()
    {
        EditorSceneManager.playModeStartScene = null;
        Debug.Log("[PlayModeStartSceneSetter] Play Mode Start Scene reset (will run the currently active scene).");
    }

    private static void HandleSceneOpened(Scene scene, OpenSceneMode mode)
    {
        CheckAndYieldForTestScene(scene);
    }

    private static void HandleActiveSceneChangedInEditMode(Scene previousScene, Scene newScene)
    {
        CheckAndYieldForTestScene(newScene);
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            CheckAndYieldForTestScene(SceneManager.GetActiveScene());
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            if (SessionState.GetBool(TestRunSessionKey, false))
            {
                SessionState.SetBool(TestRunSessionKey, false);
                if (SessionState.GetBool(HadStartSceneKey, true))
                {
                    ApplyPlayModeStartScene();
                }
            }
        }
    }

    private static void CheckAndYieldForTestScene(Scene scene)
    {
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.name)) return;
        if (!scene.name.StartsWith("InitTestScene")) return;

        if (!SessionState.GetBool(TestRunSessionKey, false))
        {
            SessionState.SetBool(HadStartSceneKey, EditorSceneManager.playModeStartScene != null);
            SessionState.SetBool(TestRunSessionKey, true);
        }
        EditorSceneManager.playModeStartScene = null;
    }
}
#endif

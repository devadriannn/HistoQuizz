using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class LevelOneScenePreviewBootstrap
{
    private const string TargetSceneName = "Level1";
    private const string ControllerName = "LevelOneSceneController";

    static LevelOneScenePreviewBootstrap()
    {
        EditorApplication.delayCall += EnsureActiveScenePreview;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        EditorApplication.delayCall += EnsureActiveScenePreview;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += EnsureActiveScenePreview;
        }
    }

    private static void EnsureActiveScenePreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        Scene activeScene = EditorSceneManager.GetActiveScene();
        if (!activeScene.IsValid() || !activeScene.isLoaded || activeScene.name != TargetSceneName)
        {
            return;
        }

        LevelOneSceneController controller = FindController(activeScene);
        if (controller == null)
        {
            GameObject controllerObject = new GameObject(ControllerName);
            SceneManager.MoveGameObjectToScene(controllerObject, activeScene);
            controller = controllerObject.AddComponent<LevelOneSceneController>();
        }

        bool upgradedLegacyPreview = ClearHideFlags(controller.gameObject);
        Transform canvasRoot = controller.transform.Find("Level1Canvas");
        if (canvasRoot == null)
        {
            controller.BuildEditorPreview();
            EditorSceneManager.MarkSceneDirty(activeScene);
        }
        else
        {
            bool removedLegacyHeader = RemoveLegacyHeaderObjects(canvasRoot);
            if (upgradedLegacyPreview || removedLegacyHeader)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }
        }
    }

    private static bool RemoveLegacyHeaderObjects(Transform canvasRoot)
    {
        if (canvasRoot == null)
        {
            return false;
        }

        string[] obsoletePaths =
        {
            "SafeArea/Header/ProgressTrack",
            "SafeArea/Header/QuestionCounter",
            "SafeArea/Header/ScoreText"
        };

        bool changed = false;
        for (int i = 0; i < obsoletePaths.Length; i++)
        {
            Transform obsolete = canvasRoot.Find(obsoletePaths[i]);
            if (obsolete == null)
            {
                continue;
            }

            Object.DestroyImmediate(obsolete.gameObject);
            changed = true;
        }

        return changed;
    }

    private static LevelOneSceneController FindController(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            LevelOneSceneController controller = roots[i].GetComponentInChildren<LevelOneSceneController>(true);
            if (controller != null)
            {
                return controller;
            }
        }

        return null;
    }

    [MenuItem("Tools/Level 1/Rebuild Editable Layout")]
    private static void RebuildEditableLayout()
    {
        Scene activeScene = EditorSceneManager.GetActiveScene();
        if (!activeScene.IsValid() || !activeScene.isLoaded || activeScene.name != TargetSceneName)
        {
            Debug.LogWarning("Open the Level1 scene before rebuilding the editable layout.");
            return;
        }

        LevelOneSceneController controller = FindController(activeScene);
        if (controller == null)
        {
            GameObject controllerObject = new GameObject(ControllerName);
            SceneManager.MoveGameObjectToScene(controllerObject, activeScene);
            controller = controllerObject.AddComponent<LevelOneSceneController>();
        }

        Transform canvasRoot = controller.transform.Find("Level1Canvas");
        if (canvasRoot != null)
        {
            Object.DestroyImmediate(canvasRoot.gameObject);
        }

        controller.BuildEditorPreview();
        EditorSceneManager.MarkSceneDirty(activeScene);
    }

    private static bool ClearHideFlags(GameObject root)
    {
        if (root == null)
        {
            return false;
        }

        bool changed = false;
        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i].gameObject.hideFlags != HideFlags.None)
            {
                transforms[i].gameObject.hideFlags = HideFlags.None;
                changed = true;
            }

            Component[] components = transforms[i].GetComponents<Component>();
            for (int j = 0; j < components.Length; j++)
            {
                if (components[j] != null && components[j].hideFlags != HideFlags.None)
                {
                    components[j].hideFlags = HideFlags.None;
                    changed = true;
                }
            }
        }

        return changed;
    }
}

using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    private const string MainMenuSceneName = "Main_Menu";
    private const string LevelOnePointFiveSceneName = "Level1.5";

    public SceneLoader loader;

    private Button wiredPlayButton;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapMainMenu()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!string.Equals(activeScene.name, MainMenuSceneName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        MainMenuUI controller = FindFirstObjectByType<MainMenuUI>(FindObjectsInactive.Include);
        if (controller == null)
        {
            GameObject controllerObject = new GameObject(nameof(MainMenuUI));
            controller = controllerObject.AddComponent<MainMenuUI>();
        }

        controller.TryWirePlayButton();
    }

    private void Awake()
    {
        if (string.Equals(SceneManager.GetActiveScene().name, MainMenuSceneName, StringComparison.OrdinalIgnoreCase))
        {
            TryWirePlayButton();
        }
    }

    public void Play()
    {
        if (loader == null)
        {
            loader = FindFirstObjectByType<SceneLoader>(FindObjectsInactive.Include);
        }

        const string targetScene = LevelOnePointFiveSceneName;
        if (loader != null)
        {
            loader.LoadScene(targetScene);
        }
        else
        {
            SceneManager.LoadScene(targetScene);
        }
    }

    public void Heroes()
    {
        loader.LoadScene("HeroesScene");
    }

    public void Settings()
    {
        loader.LoadScene("SettingsScene");
    }

    public void Leaderboard()
    {
        loader.LoadScene("LeaderboardScene");
    }

    public void About()
    {
        loader.LoadScene("AboutScene");
    }

    private void TryWirePlayButton()
    {
        if (wiredPlayButton != null)
        {
            return;
        }

        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (!string.Equals(buttons[i].gameObject.name, "PlayButton", StringComparison.Ordinal))
            {
                continue;
            }

            wiredPlayButton = buttons[i];
            wiredPlayButton.onClick.RemoveListener(Play);
            wiredPlayButton.onClick.AddListener(Play);
            break;
        }
    }
}

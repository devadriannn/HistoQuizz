using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SettingsUI : MonoBehaviour
{
    public Toggle musicToggle;
    public Toggle sfxToggle;
    public TMP_Dropdown languageDropdown;
    public TMP_Dropdown difficultyDropdown;
    public SceneLoader loader;

    private void Start()
    {
        if (SettingsManager.Instance == null) return;

        musicToggle.isOn = SettingsManager.Instance.musicOn;
        sfxToggle.isOn = SettingsManager.Instance.sfxOn;

        languageDropdown.value = SettingsManager.Instance.language == "Filipino" ? 1 : 0;

        switch (SettingsManager.Instance.difficulty)
        {
            case "Medium":
                difficultyDropdown.value = 1;
                break;
            case "Hard":
                difficultyDropdown.value = 2;
                break;
            default:
                difficultyDropdown.value = 0;
                break;
        }
    }

    public void Save()
    {
        if (SettingsManager.Instance == null) return;

        SettingsManager.Instance.musicOn = musicToggle.isOn;
        SettingsManager.Instance.sfxOn = sfxToggle.isOn;
        SettingsManager.Instance.language = languageDropdown.value == 1 ? "Filipino" : "English";

        switch (difficultyDropdown.value)
        {
            case 1:
                SettingsManager.Instance.difficulty = "Medium";
                break;
            case 2:
                SettingsManager.Instance.difficulty = "Hard";
                break;
            default:
                SettingsManager.Instance.difficulty = "Easy";
                break;
        }

        SettingsManager.Instance.SaveSettings();
    }

    public void Back()
    {
        loader.LoadScene("MainMenuScene");
    }
}
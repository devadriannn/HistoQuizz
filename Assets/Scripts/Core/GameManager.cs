using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public int coins;
    public int stars;
    public string selectedMode = "FourPics";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadMeta();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void AddCoin(int amount)
    {
        coins += amount;
        SaveMeta();
    }

    public void AddStars(int amount)
    {
        stars += amount;
        SaveMeta();
    }

    public void SetMode(string mode)
    {
        selectedMode = mode;
    }

    public void SaveMeta()
    {
        PlayerPrefs.SetInt("Coins", coins);
        PlayerPrefs.SetInt("Stars", stars);
        PlayerPrefs.SetString("SelectedMode", selectedMode);
        PlayerPrefs.Save();
    }

    public void LoadMeta()
    {
        coins = PlayerPrefs.GetInt("Coins", 0);
        stars = PlayerPrefs.GetInt("Stars", 0);
        selectedMode = PlayerPrefs.GetString("SelectedMode", "FourPics");
    }
}
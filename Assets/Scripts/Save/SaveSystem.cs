using UnityEngine;

public static class SaveSystem
{
    public static void SaveHighScore(int score)
    {
        int best = PlayerPrefs.GetInt("HighScore", 0);
        if (score > best)
        {
            PlayerPrefs.SetInt("HighScore", score);
            PlayerPrefs.Save();
        }
    }

    public static int LoadHighScore()
    {
        return PlayerPrefs.GetInt("HighScore", 0);
    }
}
using TMPro;
using UnityEngine;

public class LeaderboardUI : MonoBehaviour
{
    public TMP_Text highScoreText;
    public TMP_Text coinsText;
    public SceneLoader loader;

    private void Start()
    {
        int best = SaveSystem.LoadHighScore();
        if (highScoreText != null)
            highScoreText.text = "Best Score: " + best;

        if (coinsText != null && GameManager.Instance != null)
            coinsText.text = "Coins: " + GameManager.Instance.coins;
    }

    public void Back()
    {
        loader.LoadScene("MainMenuScene");
    }
}
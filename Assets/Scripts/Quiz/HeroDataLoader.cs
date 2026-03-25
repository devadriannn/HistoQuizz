using UnityEngine;

public class HeroDataLoader : MonoBehaviour
{
    public QuestionGenerator generator;

    private void Awake()
    {
        TextAsset jsonFile = Resources.Load<TextAsset>("hero_data");
        if (jsonFile == null)
        {
            Debug.LogError("hero_data.json not found in Resources folder.");
            return;
        }

        HeroCollection data = JsonUtility.FromJson<HeroCollection>(jsonFile.text);
        if (data == null || data.heroes == null || data.heroes.Count == 0)
        {
            Debug.LogError("Failed to parse hero_data.json");
            return;
        }

        generator.heroes = data.heroes;
    }
}
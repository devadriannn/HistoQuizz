using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class QuestionGenerator : MonoBehaviour
{
    public List<HeroData> heroes = new List<HeroData>();

    public List<QuestionData> GenerateQuestionsForSelectedMode(string mode, int count = 40)
    {
        switch (mode)
        {
            case "TrueFalse":
                return GenerateTrueFalse(count);
            case "MultipleChoice":
                return GenerateMultipleChoice(count);
            default:
                return GenerateFourPics(count);
        }
    }

    public List<QuestionData> GenerateAllQuestions()
    {
        List<QuestionData> all = new List<QuestionData>();
        all.AddRange(GenerateFourPics(40));
        all.AddRange(GenerateTrueFalse(40));
        all.AddRange(GenerateMultipleChoice(40));
        return all.OrderBy(q => Random.value).ToList();
    }

    public List<QuestionData> GenerateFourPics(int count)
    {
        List<QuestionData> result = new List<QuestionData>();

        for (int i = 0; i < count; i++)
        {
            HeroData hero = heroes[i % heroes.Count];

            result.Add(new QuestionData
            {
                type = QuestionType.FourPics,
                prompt = "Guess the hero from the 4 clues.",
                clues = hero.clues.Take(4).ToList(),
                correctAnswer = hero.name
            });
        }

        return result.OrderBy(x => Random.value).ToList();
    }

    public List<QuestionData> GenerateTrueFalse(int count)
    {
        List<QuestionData> result = new List<QuestionData>();

        for (int i = 0; i < count; i++)
        {
            HeroData hero = heroes[i % heroes.Count];
            bool makeTrue = i % 2 == 0;

            if (makeTrue)
            {
                string fact = hero.trueFacts[Random.Range(0, hero.trueFacts.Count)];
                result.Add(new QuestionData
                {
                    type = QuestionType.TrueFalse,
                    prompt = fact,
                    correctBool = true,
                    correctAnswer = "True"
                });
            }
            else
            {
                string fact = hero.falseFacts[Random.Range(0, hero.falseFacts.Count)];
                result.Add(new QuestionData
                {
                    type = QuestionType.TrueFalse,
                    prompt = fact,
                    correctBool = false,
                    correctAnswer = "False"
                });
            }
        }

        return result.OrderBy(x => Random.value).ToList();
    }

    public List<QuestionData> GenerateMultipleChoice(int count)
    {
        List<QuestionData> result = new List<QuestionData>();

        for (int i = 0; i < count; i++)
        {
            HeroData hero = heroes[i % heroes.Count];
            List<string> wrongNames = heroes
                .Where(h => h.name != hero.name)
                .OrderBy(h => Random.value)
                .Take(3)
                .Select(h => h.name)
                .ToList();

            List<string> options = new List<string>(wrongNames) { hero.name };
            options = options.OrderBy(x => Random.value).ToList();

            string clue = hero.knownFor[Random.Range(0, hero.knownFor.Count)];

            result.Add(new QuestionData
            {
                type = QuestionType.MultipleChoice,
                prompt = $"Which hero is best associated with: {clue}?",
                options = options,
                correctAnswer = hero.name
            });
        }

        return result.OrderBy(x => Random.value).ToList();
    }
}
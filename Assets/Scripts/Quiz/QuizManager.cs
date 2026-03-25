using System;
using System.Collections.Generic;
using UnityEngine;

public class QuizManager : MonoBehaviour
{
    public QuestionGenerator questionGenerator;
    public QuizUI quizUI;
    public int questionCount = 10;
    public int pointsPerCorrectAnswer = 1;
    public int coinsPerCorrectAnswer;
    public int starsForPerfectRun;

    [HideInInspector] public List<QuestionData> questions = new List<QuestionData>();
    [HideInInspector] public int currentIndex;
    [HideInInspector] public int score;
    [HideInInspector] public bool quizFinished;

    private void Awake()
    {
        ResolveQuestionGenerator();
        ResolveQuizUI();
    }

    private void Start()
    {
        StartQuiz();
    }

    public void StartQuiz()
    {
        ResolveQuestionGenerator();
        EnsureHeroDataLoaded();

        questions = new List<QuestionData>();
        currentIndex = 0;
        score = 0;
        quizFinished = false;

        if (questionGenerator != null && questionGenerator.heroes != null && questionGenerator.heroes.Count > 0)
        {
            string mode = GameManager.Instance != null ? GameManager.Instance.selectedMode : "FourPics";
            questions = questionGenerator.GenerateQuestionsForSelectedMode(mode, questionCount);
        }

        if (questions == null)
        {
            questions = new List<QuestionData>();
        }

        if (questions.Count == 0)
        {
            Debug.LogWarning("QuizManager could not create any questions.");
            quizFinished = true;
        }

        RefreshUi();
    }

    public QuestionData GetCurrentQuestion()
    {
        if (quizFinished || questions == null || currentIndex < 0 || currentIndex >= questions.Count)
        {
            return null;
        }

        return questions[currentIndex];
    }

    public bool SubmitAnswer(string answer)
    {
        QuestionData currentQuestion = GetCurrentQuestion();
        if (currentQuestion == null)
        {
            return false;
        }

        bool isCorrect = IsAnswerCorrect(currentQuestion, answer);
        if (isCorrect)
        {
            score += Mathf.Max(0, pointsPerCorrectAnswer);

            if (coinsPerCorrectAnswer > 0 && GameManager.Instance != null)
            {
                GameManager.Instance.AddCoin(coinsPerCorrectAnswer);
            }
        }

        currentIndex++;

        if (currentIndex >= questions.Count)
        {
            FinishQuiz();
        }
        else
        {
            RefreshUi();
        }

        return isCorrect;
    }

    private void FinishQuiz()
    {
        quizFinished = true;
        SaveSystem.SaveHighScore(score);

        int maxPossibleScore = questions.Count * Mathf.Max(1, pointsPerCorrectAnswer);
        if (starsForPerfectRun > 0 && GameManager.Instance != null && questions.Count > 0 && score >= maxPossibleScore)
        {
            GameManager.Instance.AddStars(starsForPerfectRun);
        }

        RefreshUi();
    }

    private bool IsAnswerCorrect(QuestionData question, string answer)
    {
        string submittedAnswer = (answer ?? string.Empty).Trim();
        return string.Equals(submittedAnswer, question.correctAnswer, StringComparison.OrdinalIgnoreCase);
    }

    private void ResolveQuestionGenerator()
    {
        if (questionGenerator != null)
        {
            return;
        }

        QuestionGenerator[] generators = FindObjectsByType<QuestionGenerator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (generators.Length > 0)
        {
            questionGenerator = generators[0];
            return;
        }

        questionGenerator = GetComponent<QuestionGenerator>();
        if (questionGenerator == null)
        {
            questionGenerator = gameObject.AddComponent<QuestionGenerator>();
        }
    }

    private void ResolveQuizUI()
    {
        if (quizUI != null)
        {
            return;
        }

        QuizUI[] uiInstances = FindObjectsByType<QuizUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (uiInstances.Length > 0)
        {
            quizUI = uiInstances[0];
        }
    }

    private void EnsureHeroDataLoaded()
    {
        if (questionGenerator == null || (questionGenerator.heroes != null && questionGenerator.heroes.Count > 0))
        {
            return;
        }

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

        questionGenerator.heroes = data.heroes;
    }

    private void RefreshUi()
    {
        ResolveQuizUI();

        if (quizUI != null)
        {
            quizUI.Refresh();
        }
    }
}

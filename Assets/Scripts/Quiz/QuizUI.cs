using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class QuizUI : MonoBehaviour
{
    [Header("Managers")]
    public QuizManager quizManager;

    [Header("Common UI")]
    public TMP_Text promptText;
    public TMP_Text scoreText;
    public TMP_Text progressText;
    public TMP_Text resultText;
    public GameObject endPanel;
    public TMP_Text endScoreText;

    [Header("Four Pics")]
    public GameObject fourPicsPanel;
    public TMP_Text[] clueTexts;
    public TMP_InputField fourPicsInput;
    public Button fourPicsSubmitButton;

    [Header("Multiple Choice")]
    public GameObject mcqPanel;
    public Button[] optionButtons;
    public TMP_Text[] optionTexts;

    [Header("True or False")]
    public GameObject tfPanel;
    public Button trueButton;
    public Button falseButton;

    private void Start()
    {
        if (fourPicsSubmitButton != null)
        {
            fourPicsSubmitButton.onClick.AddListener(OnSubmitFourPics);
        }

        Refresh();
    }

    public void Refresh()
    {
        if (quizManager == null) return;

        if (quizManager.quizFinished)
        {
            if (endPanel != null) endPanel.SetActive(true);
            if (endScoreText != null) endScoreText.text = "Final Score: " + quizManager.score;
            HideAllQuestionPanels();
            return;
        }

        QuestionData q = quizManager.GetCurrentQuestion();
        if (q == null) return;

        if (endPanel != null) endPanel.SetActive(false);
        if (promptText != null) promptText.text = q.prompt;
        if (scoreText != null) scoreText.text = "Score: " + quizManager.score;
        if (progressText != null) progressText.text = $"Question {quizManager.currentIndex + 1}/{quizManager.questions.Count}";
        if (resultText != null) resultText.text = "";

        fourPicsPanel.SetActive(q.type == QuestionType.FourPics);
        mcqPanel.SetActive(q.type == QuestionType.MultipleChoice);
        tfPanel.SetActive(q.type == QuestionType.TrueFalse);

        if (q.type == QuestionType.FourPics)
        {
            for (int i = 0; i < clueTexts.Length; i++)
            {
                if (i < q.clues.Count)
                    clueTexts[i].text = q.clues[i];
            }

            if (fourPicsInput != null)
                fourPicsInput.text = "";
        }
        else if (q.type == QuestionType.MultipleChoice)
        {
            for (int i = 0; i < optionButtons.Length; i++)
            {
                if (i < q.options.Count)
                {
                    string answer = q.options[i];
                    optionTexts[i].text = answer;
                    optionButtons[i].onClick.RemoveAllListeners();
                    optionButtons[i].onClick.AddListener(() =>
                    {
                        bool correct = quizManager.SubmitAnswer(answer);
                        if (resultText != null)
                            resultText.text = correct ? "Correct!" : "Wrong!";
                        Refresh();
                    });
                }
            }
        }
        else if (q.type == QuestionType.TrueFalse)
        {
            trueButton.onClick.RemoveAllListeners();
            falseButton.onClick.RemoveAllListeners();

            trueButton.onClick.AddListener(() =>
            {
                bool correct = quizManager.SubmitAnswer("True");
                if (resultText != null)
                    resultText.text = correct ? "Correct!" : "Wrong!";
                Refresh();
            });

            falseButton.onClick.AddListener(() =>
            {
                bool correct = quizManager.SubmitAnswer("False");
                if (resultText != null)
                    resultText.text = correct ? "Correct!" : "Wrong!";
                Refresh();
            });
        }
    }

    public void OnSubmitFourPics()
    {
        if (fourPicsInput == null) return;

        bool correct = quizManager.SubmitAnswer(fourPicsInput.text);
        if (resultText != null)
            resultText.text = correct ? "Correct!" : "Wrong!";
        Refresh();
    }

    private void HideAllQuestionPanels()
    {
        if (fourPicsPanel != null) fourPicsPanel.SetActive(false);
        if (mcqPanel != null) mcqPanel.SetActive(false);
        if (tfPanel != null) tfPanel.SetActive(false);
    }
}
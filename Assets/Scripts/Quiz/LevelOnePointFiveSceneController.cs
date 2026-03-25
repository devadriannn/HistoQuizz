using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class LevelOnePointFiveSceneController : MonoBehaviour
{
    private const string TargetSceneName = "Level1.5";
    private const int StartingWallet = 500;
    private const int RemoveCost = 50;
    private const int RevealCost = 100;
    private const int HintCost = 100;
    private const float DefaultQuestionTimeLimitSeconds = 20f;
    private const float WrongCanvasDelaySeconds = 2f;
    private const string PlayerNameKey = "PlayerName";

    private static readonly Color DefaultOptionColor = Color.white;
    private static readonly Color CorrectOptionColor = new Color(0.40f, 0.78f, 0.44f, 1f);
    private static readonly Color WrongOptionColor = new Color(0.90f, 0.29f, 0.26f, 1f);
    private static readonly Color RevealOptionColor = new Color(0.98f, 0.79f, 0.25f, 1f);
    private static readonly Color HiddenOptionColor = new Color(1f, 1f, 1f, 0f);

    [SerializeField] private float questionTimeLimitSeconds = DefaultQuestionTimeLimitSeconds;

    private sealed class QuestionData
    {
        public string Prompt;
        public string ImageName;
        public string HintText;
        public string FactText;
        public int CorrectIndex;
        public readonly List<string> Options = new List<string>();
    }

    private sealed class OptionView
    {
        public RectTransform Rect;
        public Button Button;
        public Image Background;
        public TMP_Text Label;
        public Vector3 BaseScale;
    }

    private sealed class PowerActionView
    {
        public RectTransform Rect;
        public Button Button;
        public Image Icon;
        public TMP_Text CostText;
    }

    private sealed class QuestionCanvasView
    {
        public Canvas Canvas;
        public RectTransform Root;
        public TMP_Text TitleText;
        public TMP_Text CoinText;
        public TMP_Text PointsText;
        public TMP_Text NameText;
        public Slider TimerSlider;
        public TMP_Text CountdownText;
        public Image QuestionImage;
        public Button TopButton;
        public readonly List<OptionView> Options = new List<OptionView>();
        public PowerActionView RemoveAction;
        public PowerActionView RevealAction;
        public PowerActionView HintAction;
    }

    private sealed class IncorrectCanvasView
    {
        public Canvas Canvas;
        public RectTransform Root;
        public TMP_Text CoinText;
        public TMP_Text PointsText;
        public TMP_Text NameText;
        public Slider TimerSlider;
        public TMP_Text CountdownText;
        public TMP_Text MessageText;
        public Button TopButton;
        public Button NextButton;
    }

    private readonly Dictionary<string, Sprite> spriteLookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private readonly List<QuestionData> questions = new List<QuestionData>();
    private readonly HashSet<int> removedOptionIndices = new HashSet<int>();

    private QuestionCanvasView mainView;
    private QuestionCanvasView wrongView;
    private IncorrectCanvasView incorrectView;

    private GameObject modalOverlayRoot;
    private TMP_Text modalBodyText;
    private Canvas pauseOverlayCanvas;
    private RectTransform pausePanelRoot;
    private Button pausePlayButton;
    private Button pauseSettingsButton;
    private Button pauseMainMenuButton;
    private TMP_Text pauseStatusText;
    private EventSystem activeEventSystem;
    private InputSystemUIInputModule activeInputModule;

    private int walletCoins;
    private int currentQuestionIndex;
    private int correctAnswers;
    private float currentQuestionTimeRemaining;
    private bool inputLocked;
    private bool removeUsedOnQuestion;
    private bool revealUsedOnQuestion;
    private bool hintUsedOnQuestion;
    private bool modalOpen;
    private bool pauseOpen;
    private bool awaitingIncorrectAdvance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!string.Equals(activeScene.name, TargetSceneName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        LevelOnePointFiveSceneController existing = FindFirstObjectByType<LevelOnePointFiveSceneController>(FindObjectsInactive.Include);
        if (existing != null)
        {
            return;
        }

        GameObject controllerObject = new GameObject(nameof(LevelOnePointFiveSceneController));
        controllerObject.AddComponent<LevelOnePointFiveSceneController>();
    }

    private void Awake()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (!string.Equals(gameObject.scene.name, TargetSceneName, StringComparison.OrdinalIgnoreCase))
        {
            Destroy(gameObject);
            return;
        }

        if (HasDuplicateController())
        {
            Destroy(gameObject);
            return;
        }

        LoadSprites();
        BuildQuestions();

        if (!TryBindScene())
        {
            Debug.LogWarning("LevelOnePointFiveSceneController could not bind the Level1.5 scene layout.");
            return;
        }

        EnsureEventSystemReady();
        ConfigureCanvasForRuntime(mainView.Canvas, 0);
        ConfigureCanvasForRuntime(wrongView.Canvas, 10);
        ConfigureCanvasForRuntime(incorrectView.Canvas, 20);

        PrepareText(mainView.TitleText, 38f, 72f, TextAlignmentOptions.Center);
        PrepareText(wrongView.TitleText, 38f, 72f, TextAlignmentOptions.Center);
        PrepareText(incorrectView.MessageText, 34f, 72f, TextAlignmentOptions.Center);
        PrepareText(mainView.CountdownText, 28f, 60f, TextAlignmentOptions.Center);
        PrepareText(incorrectView.CountdownText, 28f, 60f, TextAlignmentOptions.Center);

        HideQuestionPrompts();
        WireButtons();
        EnsureHintModal();
        EnsurePauseOverlay();
        InitializeSession();
        StartCoroutine(RefreshUiInputAfterSceneLoad());
    }

    private void Update()
    {
        if (!Application.isPlaying || inputLocked || modalOpen || pauseOpen || mainView == null || !mainView.Canvas.gameObject.activeSelf)
        {
            return;
        }

        currentQuestionTimeRemaining = Mathf.Max(0f, currentQuestionTimeRemaining - Time.deltaTime);
        UpdateTimerVisuals(mainView, currentQuestionTimeRemaining);

        if (currentQuestionTimeRemaining > 0f)
        {
            return;
        }

        StartCoroutine(ShowWrongThenIncorrect(-1, "Time's up."));
    }

    private bool HasDuplicateController()
    {
        LevelOnePointFiveSceneController[] controllers = FindObjectsByType<LevelOnePointFiveSceneController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != this)
            {
                return true;
            }
        }

        return false;
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
    }

    private void LoadSprites()
    {
        spriteLookup.Clear();

        Texture2D[] textures = Resources.LoadAll<Texture2D>("Level1Assets");
        for (int i = 0; i < textures.Length; i++)
        {
            Texture2D texture = textures[i];
            if (texture == null || spriteLookup.ContainsKey(texture.name))
            {
                continue;
            }

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f);

            sprite.name = texture.name;
            spriteLookup.Add(texture.name, sprite);
        }
    }

    private Sprite GetSprite(string spriteName)
    {
        if (string.IsNullOrWhiteSpace(spriteName))
        {
            return null;
        }

        spriteLookup.TryGetValue(spriteName, out Sprite sprite);
        return sprite;
    }

    private void BuildQuestions()
    {
        questions.Clear();

        questions.Add(new QuestionData
        {
            Prompt = string.Empty,
            ImageName = "gE9KhnxPCxNP8MUG6u3LNlOrg5IHi00UTFkgh5KfMnOnXBW8utJ1ngGGGctOzTTOR_4_ZEVSX67EPuCS2ZYw2gBM8vwUEpbNQIol5lua0O4 1",
            HintText = "Look for the Manila park area associated with the Rizal Monument.",
            FactText = "The correct answer is Luneta. This image points to Manila's historic Rizal Park area.",
            CorrectIndex = 2,
            Options = { "Intramuros", "Binondo", "Luneta", "National Museum" }
        });

        questions.Add(new QuestionData
        {
            Prompt = string.Empty,
            ImageName = "Luneta",
            HintText = "This landmark is the park area best known for the Rizal Monument.",
            FactText = "The correct answer is Luneta. This historic Manila park is widely known today as Rizal Park.",
            CorrectIndex = 1,
            Options = { "Intramuros", "Luneta", "Binondo", "National Museum" }
        });

        questions.Add(new QuestionData
        {
            Prompt = string.Empty,
            ImageName = "Intramuros",
            HintText = "This walled city is one of the oldest historic districts in Manila.",
            FactText = "The correct answer is Intramuros. It is the historic Spanish-era walled city in Manila.",
            CorrectIndex = 0,
            Options = { "Intramuros", "Luneta", "Binondo", "National Museum" }
        });

        questions.Add(new QuestionData
        {
            Prompt = string.Empty,
            ImageName = "Binondo",
            HintText = "This district is famous for Chinese-Filipino culture, food, and trade.",
            FactText = "The correct answer is Binondo. It is known as the oldest Chinatown in the world.",
            CorrectIndex = 2,
            Options = { "Intramuros", "Luneta", "Binondo", "National Museum" }
        });

        questions.Add(new QuestionData
        {
            Prompt = string.Empty,
            ImageName = "National Museum",
            HintText = "This landmark houses important collections of art, anthropology, and natural history.",
            FactText = "The correct answer is National Museum. It is one of Manila's best-known cultural landmarks.",
            CorrectIndex = 3,
            Options = { "Intramuros", "Luneta", "Binondo", "National Museum" }
        });
    }

    private void EnsureEventSystemReady()
    {
        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EventSystem chosenSystem = null;

        for (int i = 0; i < systems.Length; i++)
        {
            EventSystem candidate = systems[i];
            if (candidate == null)
            {
                continue;
            }

            bool belongsToTargetScene = string.Equals(candidate.gameObject.scene.name, TargetSceneName, StringComparison.OrdinalIgnoreCase);
            if (chosenSystem == null && belongsToTargetScene)
            {
                chosenSystem = candidate;
            }
        }

        if (chosenSystem == null && systems.Length > 0)
        {
            chosenSystem = systems[0];
        }

        if (chosenSystem == null)
        {
            GameObject eventSystemObject = new GameObject("EventSystem");
            chosenSystem = eventSystemObject.AddComponent<EventSystem>();
            chosenSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        for (int i = 0; i < systems.Length; i++)
        {
            EventSystem candidate = systems[i];
            if (candidate == null || candidate == chosenSystem)
            {
                continue;
            }

            candidate.enabled = false;
            BaseInputModule candidateModule = candidate.GetComponent<BaseInputModule>();
            if (candidateModule != null)
            {
                candidateModule.enabled = false;
            }
        }

        chosenSystem.gameObject.SetActive(true);
        chosenSystem.enabled = true;

        activeInputModule = chosenSystem.GetComponent<InputSystemUIInputModule>();
        if (activeInputModule == null)
        {
            activeInputModule = chosenSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        activeInputModule.enabled = true;
        EventSystem.current = chosenSystem;
        chosenSystem.SetSelectedGameObject(null);
        chosenSystem.UpdateModules();
        activeEventSystem = chosenSystem;
    }

    private IEnumerator RefreshUiInputAfterSceneLoad()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        EnsureEventSystemReady();

        if (mainView != null)
        {
            for (int i = 0; i < mainView.Options.Count; i++)
            {
                if (mainView.Options[i].Button == null)
                {
                    continue;
                }

                mainView.Options[i].Button.enabled = false;
                mainView.Options[i].Button.enabled = true;
            }
        }

        if (activeInputModule != null)
        {
            activeInputModule.enabled = false;
            activeInputModule.enabled = true;
        }

        if (activeEventSystem != null)
        {
            activeEventSystem.SetSelectedGameObject(null);
            activeEventSystem.UpdateModules();
        }
    }

    private bool TryBindScene()
    {
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Canvas mainCanvas = FindCanvasByName(canvases, "Level1");
        Canvas wrongCanvas = FindCanvasByName(canvases, "Wrong");
        Canvas incorrectCanvas = FindCanvasByName(canvases, "Incorrect");
        if (mainCanvas == null || wrongCanvas == null || incorrectCanvas == null)
        {
            return false;
        }

        mainView = BindQuestionCanvas(mainCanvas, true);
        wrongView = BindQuestionCanvas(wrongCanvas, false);
        incorrectView = BindIncorrectCanvas(incorrectCanvas);
        return mainView != null && wrongView != null && incorrectView != null;
    }

    private Canvas FindCanvasByName(Canvas[] canvases, string name)
    {
        for (int i = 0; i < canvases.Length; i++)
        {
            if (string.Equals(canvases[i].gameObject.name, name, StringComparison.Ordinal))
            {
                return canvases[i];
            }
        }

        return null;
    }

    private QuestionCanvasView BindQuestionCanvas(Canvas canvas, bool includeActions)
    {
        QuestionCanvasView view = new QuestionCanvasView
        {
            Canvas = canvas,
            Root = canvas.GetComponent<RectTransform>(),
            TitleText = canvas.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>(),
            CoinText = canvas.transform.Find("Background/Coin/Text (TMP)")?.GetComponent<TMP_Text>(),
            PointsText = canvas.transform.Find("Background/Profile/Points")?.GetComponent<TMP_Text>(),
            NameText = canvas.transform.Find("Background/Profile/Name")?.GetComponent<TMP_Text>(),
            TimerSlider = canvas.transform.Find("Background/Timer")?.GetComponent<Slider>(),
            CountdownText = canvas.transform.Find("Background/Timer/Countdown")?.GetComponent<TMP_Text>(),
            QuestionImage = canvas.transform.Find("Background/ImagePanel/Image")?.GetComponent<Image>(),
            TopButton = FindFirstButton(canvas.transform, "Background/Pause", "Background/Button")
        };

        Transform buttonPanel = canvas.transform.Find("Background/ButtonPanel");
        if (buttonPanel == null)
        {
            return null;
        }

        List<RectTransform> buttonRects = new List<RectTransform>();
        for (int i = 0; i < buttonPanel.childCount; i++)
        {
            RectTransform child = buttonPanel.GetChild(i) as RectTransform;
            if (child != null && child.GetComponent<Button>() != null)
            {
                buttonRects.Add(child);
            }
        }

        buttonRects.Sort((left, right) =>
        {
            int yCompare = -left.anchoredPosition.y.CompareTo(right.anchoredPosition.y);
            return yCompare != 0 ? yCompare : left.anchoredPosition.x.CompareTo(right.anchoredPosition.x);
        });

        for (int i = 0; i < buttonRects.Count; i++)
        {
            RectTransform rect = buttonRects[i];
            Button button = rect.GetComponent<Button>();
            Image background = button.targetGraphic as Image ?? rect.GetComponent<Image>();
            TMP_Text label = rect.GetComponentInChildren<TMP_Text>(true);
            if (button == null || background == null || label == null)
            {
                continue;
            }

            PrepareText(label, 26f, 46f, TextAlignmentOptions.Center);
            view.Options.Add(new OptionView
            {
                Rect = rect,
                Button = button,
                Background = background,
                Label = label,
                BaseScale = rect.localScale
            });
        }

        if (includeActions)
        {
            view.RemoveAction = BindPowerAction(canvas.transform.Find("Background/Tips/Remove"));
            view.RevealAction = BindPowerAction(canvas.transform.Find("Background/Tips/Answer"));
            view.HintAction = BindPowerAction(canvas.transform.Find("Background/Tips/Hint"));
        }

        return view;
    }

    private IncorrectCanvasView BindIncorrectCanvas(Canvas canvas)
    {
        IncorrectCanvasView view = new IncorrectCanvasView
        {
            Canvas = canvas,
            Root = canvas.GetComponent<RectTransform>(),
            CoinText = canvas.transform.Find("Background/Coin/Text (TMP)")?.GetComponent<TMP_Text>(),
            PointsText = canvas.transform.Find("Background/Profile/Points")?.GetComponent<TMP_Text>(),
            NameText = canvas.transform.Find("Background/Profile/Name")?.GetComponent<TMP_Text>(),
            TimerSlider = canvas.transform.Find("Background/Timer")?.GetComponent<Slider>(),
            CountdownText = canvas.transform.Find("Background/Timer/Countdown")?.GetComponent<TMP_Text>(),
            MessageText = canvas.transform.Find("Background/ImagePanel/Text (TMP)")?.GetComponent<TMP_Text>(),
            TopButton = FindFirstButton(canvas.transform, "Background/Pause", "Background/Button"),
            NextButton = canvas.transform.Find("Background/NextButton")?.GetComponent<Button>()
        };

        return view.MessageText != null && view.NextButton != null ? view : null;
    }

    private Button FindFirstButton(Transform root, params string[] paths)
    {
        if (root == null || paths == null)
        {
            return null;
        }

        for (int i = 0; i < paths.Length; i++)
        {
            Transform target = root.Find(paths[i]);
            if (target == null)
            {
                continue;
            }

            Button button = target.GetComponent<Button>();
            if (button != null)
            {
                return button;
            }
        }

        return null;
    }

    private PowerActionView BindPowerAction(Transform root)
    {
        if (root == null)
        {
            return null;
        }

        Image icon = root.GetComponent<Image>();
        Button button = root.GetComponent<Button>();
        if (button == null)
        {
            button = root.gameObject.AddComponent<Button>();
        }

        if (icon != null)
        {
            button.targetGraphic = icon;
        }

        return new PowerActionView
        {
            Rect = root as RectTransform,
            Button = button,
            Icon = icon,
            CostText = root.GetComponentInChildren<TMP_Text>(true)
        };
    }

    private void PrepareText(TMP_Text text, float minSize, float maxSize, TextAlignmentOptions alignment)
    {
        if (text == null)
        {
            return;
        }

        text.enableAutoSizing = true;
        text.fontSizeMin = minSize;
        text.fontSizeMax = maxSize;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.alignment = alignment;
    }

    private void ConfigureCanvasForRuntime(Canvas canvas, int sortingOrder)
    {
        if (canvas == null)
        {
            return;
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = null;
        canvas.planeDistance = 100f;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 1f;
        }

        RectTransform rootRect = canvas.GetComponent<RectTransform>();
        if (rootRect != null)
        {
            rootRect.localScale = Vector3.one;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = Vector2.zero;
            rootRect.pivot = new Vector2(0.5f, 0.5f);
        }
    }

    private void WireButtons()
    {
        WireButton(mainView.TopButton, OpenPauseOverlay);
        WireButton(wrongView.TopButton, OpenPauseOverlay);
        WireButton(incorrectView.TopButton, OpenPauseOverlay);
        WireButton(incorrectView.NextButton, AdvanceFromIncorrect);

        for (int i = 0; i < mainView.Options.Count; i++)
        {
            int capturedIndex = i;
            WireButton(mainView.Options[i].Button, () => OnOptionSelected(capturedIndex));
        }

        if (mainView.RemoveAction != null)
        {
            WireButton(mainView.RemoveAction.Button, UseRemoveChoice);
        }

        if (mainView.RevealAction != null)
        {
            WireButton(mainView.RevealAction.Button, UseRevealAnswer);
        }

        if (mainView.HintAction != null)
        {
            WireButton(mainView.HintAction.Button, UseHint);
        }
    }

    private void WireButton(Button button, Action action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => action?.Invoke());
    }

    private void OpenPauseOverlay()
    {
        if (pauseOpen)
        {
            return;
        }

        SetPauseState(true);
    }

    private void ClosePauseOverlay()
    {
        if (!pauseOpen)
        {
            return;
        }

        SetPauseState(false);
    }

    private void SetPauseState(bool isPaused)
    {
        pauseOpen = isPaused;
        Time.timeScale = isPaused ? 0f : 1f;

        if (pauseOverlayCanvas != null)
        {
            pauseOverlayCanvas.gameObject.SetActive(isPaused);
        }

        if (pauseStatusText != null)
        {
            pauseStatusText.text = string.Empty;
        }
    }

    private void InitializeSession()
    {
        currentQuestionIndex = 0;
        correctAnswers = 0;
        walletCoins = LoadWallet();
        inputLocked = false;
        modalOpen = false;
        pauseOpen = false;
        awaitingIncorrectAdvance = false;
        currentQuestionTimeRemaining = Mathf.Max(0f, questionTimeLimitSeconds);
        Time.timeScale = 1f;

        SetCanvasVisible(wrongView.Canvas, false);
        SetCanvasVisible(incorrectView.Canvas, false);
        SetCanvasVisible(mainView.Canvas, true);
        HideModal();
        SetPauseState(false);

        ShowQuestion();
    }

    private int LoadWallet()
    {
        if (GameManager.Instance != null && GameManager.Instance.coins > 0)
        {
            return GameManager.Instance.coins;
        }

        int storedCoins = PlayerPrefs.GetInt("Coins", 0);
        return storedCoins > 0 ? storedCoins : StartingWallet;
    }

    private void PersistWallet()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.coins = walletCoins;
            GameManager.Instance.SaveMeta();
        }
        else
        {
            PlayerPrefs.SetInt("Coins", walletCoins);
            PlayerPrefs.Save();
        }
    }

    private void ShowQuestion()
    {
        if (currentQuestionIndex >= questions.Count)
        {
            ShowModal("Level complete. Returning to the menu.");
            StartCoroutine(ReturnToMenuAfterDelay(1.4f));
            return;
        }

        removedOptionIndices.Clear();
        removeUsedOnQuestion = false;
        revealUsedOnQuestion = false;
        hintUsedOnQuestion = false;
        awaitingIncorrectAdvance = false;
        inputLocked = false;
        currentQuestionTimeRemaining = Mathf.Max(0f, questionTimeLimitSeconds);

        SetCanvasVisible(wrongView.Canvas, false);
        SetCanvasVisible(incorrectView.Canvas, false);
        SetCanvasVisible(mainView.Canvas, true);
        HideModal();

        PopulateQuestionCanvas(mainView, questions[currentQuestionIndex], true, -1, false);
        UpdateSharedMeta();
        UpdateTimerVisuals(mainView, currentQuestionTimeRemaining);
        UpdateTimerVisuals(incorrectView, currentQuestionTimeRemaining);
    }

    private void PopulateQuestionCanvas(QuestionCanvasView view, QuestionData question, bool applyCurrentState, int selectedWrongIndex, bool showCorrectAsResolved)
    {
        if (view == null || question == null)
        {
            return;
        }

        SetQuestionPrompt(view.TitleText, question.Prompt);

        if (view.QuestionImage != null)
        {
            view.QuestionImage.sprite = GetSprite(question.ImageName);
            view.QuestionImage.preserveAspect = true;
        }

        for (int i = 0; i < view.Options.Count && i < question.Options.Count; i++)
        {
            OptionView option = view.Options[i];
            option.Rect.gameObject.SetActive(true);
            option.Rect.localScale = option.BaseScale;
            option.Button.interactable = ReferenceEquals(view, mainView) && !inputLocked;
            option.Background.color = DefaultOptionColor;
            option.Label.color = Color.black;
            option.Label.text = question.Options[i];

            if (applyCurrentState && removedOptionIndices.Contains(i))
            {
                HideOption(option);
                continue;
            }

            if (applyCurrentState && revealUsedOnQuestion && i == question.CorrectIndex)
            {
                option.Background.color = RevealOptionColor;
            }

            if (selectedWrongIndex == i)
            {
                option.Background.color = WrongOptionColor;
            }
            else if (showCorrectAsResolved && i == question.CorrectIndex)
            {
                option.Background.color = CorrectOptionColor;
            }
        }
    }

    private void HideOption(OptionView option)
    {
        if (option == null)
        {
            return;
        }

        option.Button.interactable = false;
        option.Background.color = HiddenOptionColor;
        option.Label.text = string.Empty;
        option.Rect.gameObject.SetActive(false);
    }

    private void HideQuestionPrompts()
    {
        SetQuestionPrompt(mainView != null ? mainView.TitleText : null, string.Empty);
        SetQuestionPrompt(wrongView != null ? wrongView.TitleText : null, string.Empty);
    }

    private void SetQuestionPrompt(TMP_Text text, string prompt)
    {
        if (text == null)
        {
            return;
        }

        bool showPrompt = !string.IsNullOrWhiteSpace(prompt);
        text.text = showPrompt ? prompt : string.Empty;
        if (text.gameObject.activeSelf != showPrompt)
        {
            text.gameObject.SetActive(showPrompt);
        }
    }

    private void UpdateSharedMeta()
    {
        string playerName = PlayerPrefs.GetString(PlayerNameKey, "Ken");

        UpdateQuestionCanvasMeta(mainView, playerName);
        UpdateQuestionCanvasMeta(wrongView, playerName);
        UpdateIncorrectCanvasMeta(playerName);
    }

    private void UpdateQuestionCanvasMeta(QuestionCanvasView view, string playerName)
    {
        if (view == null)
        {
            return;
        }

        SetText(view.NameText, string.IsNullOrWhiteSpace(playerName) ? "Ken" : playerName);
        SetText(view.CoinText, " " + walletCoins);
        SetText(view.PointsText, correctAnswers.ToString());
        UpdateTimerVisuals(view, currentQuestionTimeRemaining);
    }

    private void UpdateIncorrectCanvasMeta(string playerName)
    {
        SetText(incorrectView.NameText, string.IsNullOrWhiteSpace(playerName) ? "Ken" : playerName);
        SetText(incorrectView.CoinText, " " + walletCoins);
        SetText(incorrectView.PointsText, correctAnswers.ToString());
        UpdateTimerVisuals(incorrectView, currentQuestionTimeRemaining);
    }

    private void UpdateTimerVisuals(QuestionCanvasView view, float secondsRemaining)
    {
        if (view == null)
        {
            return;
        }

        float safeLimit = Mathf.Max(0.01f, questionTimeLimitSeconds);
        float normalized = Mathf.Clamp01(secondsRemaining / safeLimit);
        if (view.TimerSlider != null)
        {
            view.TimerSlider.value = normalized;
        }

        SetText(view.CountdownText, FormatTimer(secondsRemaining));
    }

    private void UpdateTimerVisuals(IncorrectCanvasView view, float secondsRemaining)
    {
        if (view == null)
        {
            return;
        }

        float safeLimit = Mathf.Max(0.01f, questionTimeLimitSeconds);
        float normalized = Mathf.Clamp01(secondsRemaining / safeLimit);
        if (view.TimerSlider != null)
        {
            view.TimerSlider.value = normalized;
        }

        SetText(view.CountdownText, FormatTimer(secondsRemaining));
    }

    private string FormatTimer(float secondsRemaining)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(secondsRemaining));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes}:{seconds:00}";
    }

    private void OnOptionSelected(int optionIndex)
    {
        if (inputLocked || optionIndex < 0 || optionIndex >= mainView.Options.Count || currentQuestionIndex >= questions.Count)
        {
            return;
        }

        QuestionData question = questions[currentQuestionIndex];
        if (optionIndex == question.CorrectIndex)
        {
            StartCoroutine(HandleCorrectAnswer(optionIndex));
        }
        else
        {
            StartCoroutine(ShowWrongThenIncorrect(optionIndex, "Wrong answer."));
        }
    }

    private IEnumerator HandleCorrectAnswer(int optionIndex)
    {
        inputLocked = true;
        correctAnswers++;
        mainView.Options[optionIndex].Background.color = CorrectOptionColor;
        UpdateSharedMeta();
        yield return Pulse(mainView.Options[optionIndex].Rect, 1.06f, 0.22f);

        currentQuestionIndex++;
        if (currentQuestionIndex >= questions.Count)
        {
            PersistWallet();
        }

        ShowQuestion();
    }

    private IEnumerator ShowWrongThenIncorrect(int wrongOptionIndex, string prefix)
    {
        if (inputLocked)
        {
            yield break;
        }

        inputLocked = true;

        QuestionData question = questions[currentQuestionIndex];
        PopulateQuestionCanvas(mainView, question, true, wrongOptionIndex, revealUsedOnQuestion);
        PopulateQuestionCanvas(wrongView, question, true, wrongOptionIndex, revealUsedOnQuestion);
        UpdateSharedMeta();

        SetCanvasVisible(mainView.Canvas, false);
        SetCanvasVisible(incorrectView.Canvas, false);
        SetCanvasVisible(wrongView.Canvas, true);

        if (wrongOptionIndex >= 0 && wrongOptionIndex < wrongView.Options.Count)
        {
            StartCoroutine(Pulse(wrongView.Options[wrongOptionIndex].Rect, 1.06f, 0.22f));
        }

        yield return new WaitForSeconds(WrongCanvasDelaySeconds);

        ShowIncorrectCanvas(prefix, question);
    }

    private void ShowIncorrectCanvas(string prefix, QuestionData question)
    {
        awaitingIncorrectAdvance = true;
        currentQuestionTimeRemaining = 0f;

        string correctAnswer = question.Options[Mathf.Clamp(question.CorrectIndex, 0, question.Options.Count - 1)];
        string body = $"{prefix}\n\nCorrect answer:\n{correctAnswer}\n\n{question.FactText}";
        SetText(incorrectView.MessageText, body);
        SetText(incorrectView.NextButton.GetComponentInChildren<TMP_Text>(true), currentQuestionIndex >= questions.Count - 1 ? "Finish" : "Next");

        UpdateSharedMeta();
        UpdateTimerVisuals(incorrectView, 0f);

        SetCanvasVisible(wrongView.Canvas, false);
        SetCanvasVisible(mainView.Canvas, false);
        SetCanvasVisible(incorrectView.Canvas, true);
    }

    private void AdvanceFromIncorrect()
    {
        if (!awaitingIncorrectAdvance)
        {
            return;
        }

        awaitingIncorrectAdvance = false;
        currentQuestionIndex++;
        ShowQuestion();
    }

    private void UseRemoveChoice()
    {
        if (inputLocked || removeUsedOnQuestion || currentQuestionIndex >= questions.Count)
        {
            return;
        }

        if (!TrySpendCoins(RemoveCost, "You don't have enough coins to remove a choice."))
        {
            return;
        }

        QuestionData question = questions[currentQuestionIndex];
        List<int> removable = new List<int>();
        for (int i = 0; i < mainView.Options.Count; i++)
        {
            if (i == question.CorrectIndex || removedOptionIndices.Contains(i))
            {
                continue;
            }

            removable.Add(i);
        }

        if (removable.Count == 0)
        {
            walletCoins += RemoveCost;
            PersistWallet();
            UpdateSharedMeta();
            ShowModal("There is no extra wrong choice left to remove.");
            return;
        }

        int removeIndex = removable[UnityEngine.Random.Range(0, removable.Count)];
        removedOptionIndices.Add(removeIndex);
        removeUsedOnQuestion = true;

        PopulateQuestionCanvas(mainView, question, true, -1, false);
        UpdateSharedMeta();
    }

    private void UseRevealAnswer()
    {
        if (inputLocked || revealUsedOnQuestion || currentQuestionIndex >= questions.Count)
        {
            return;
        }

        if (!TrySpendCoins(RevealCost, "You don't have enough coins to use the reveal power."))
        {
            return;
        }

        revealUsedOnQuestion = true;
        QuestionData question = questions[currentQuestionIndex];
        PopulateQuestionCanvas(mainView, question, true, -1, false);
        StartCoroutine(AnimateRevealToOption(question.CorrectIndex));
        UpdateSharedMeta();
    }

    private IEnumerator AnimateRevealToOption(int correctIndex)
    {
        if (mainView.RevealAction == null || mainView.RevealAction.Icon == null || correctIndex < 0 || correctIndex >= mainView.Options.Count)
        {
            yield break;
        }

        RectTransform rootRect = mainView.Canvas.GetComponent<RectTransform>();
        GameObject flyObject = new GameObject("RevealFlyIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        flyObject.transform.SetParent(rootRect, false);

        Image flyImage = flyObject.GetComponent<Image>();
        flyImage.sprite = mainView.RevealAction.Icon.sprite;
        flyImage.preserveAspect = true;
        flyImage.raycastTarget = false;

        RectTransform flyRect = flyObject.GetComponent<RectTransform>();
        flyRect.sizeDelta = mainView.RevealAction.Rect.rect.size;

        Vector2 startPosition = ScreenPointToCanvas(rootRect, RectTransformUtility.WorldToScreenPoint(null, mainView.RevealAction.Rect.position));
        Vector2 endPosition = ScreenPointToCanvas(rootRect, RectTransformUtility.WorldToScreenPoint(null, mainView.Options[correctIndex].Rect.position));
        flyRect.anchoredPosition = startPosition;

        const float duration = 0.45f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            flyRect.anchoredPosition = Vector2.Lerp(startPosition, endPosition, eased);
            flyRect.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.85f, eased);
            yield return null;
        }

        Destroy(flyObject);

        if (correctIndex >= 0 && correctIndex < mainView.Options.Count)
        {
            mainView.Options[correctIndex].Background.color = RevealOptionColor;
            yield return Pulse(mainView.Options[correctIndex].Rect, 1.08f, 0.24f);
        }
    }

    private Vector2 ScreenPointToCanvas(RectTransform canvasRect, Vector2 screenPoint)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out Vector2 localPoint);
        return localPoint;
    }

    private void UseHint()
    {
        if (inputLocked || hintUsedOnQuestion || currentQuestionIndex >= questions.Count)
        {
            return;
        }

        if (!TrySpendCoins(HintCost, "You don't have enough coins to open the hint."))
        {
            return;
        }

        hintUsedOnQuestion = true;
        ShowModal(questions[currentQuestionIndex].HintText);
        UpdateSharedMeta();
    }

    private bool TrySpendCoins(int amount, string failureMessage)
    {
        if (walletCoins < amount)
        {
            ShowModal(failureMessage);
            return false;
        }

        walletCoins -= amount;
        PersistWallet();
        UpdateSharedMeta();
        return true;
    }

    private void EnsureHintModal()
    {
        if (mainView == null || modalOverlayRoot != null)
        {
            return;
        }

        RectTransform canvasRoot = mainView.Canvas.GetComponent<RectTransform>();

        modalOverlayRoot = new GameObject("HintModalOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        modalOverlayRoot.transform.SetParent(canvasRoot, false);

        RectTransform overlayRect = modalOverlayRoot.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image overlayImage = modalOverlayRoot.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.35f);

        Button overlayButton = modalOverlayRoot.GetComponent<Button>();
        overlayButton.onClick.AddListener(HideModal);

        GameObject panelObject = new GameObject("HintModalPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(modalOverlayRoot.transform, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(700f, 330f);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.98f, 0.95f, 0.87f, 1f);
        panelImage.raycastTarget = true;

        GameObject bodyObject = new GameObject("BodyText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        bodyObject.transform.SetParent(panelObject.transform, false);

        RectTransform bodyRect = bodyObject.GetComponent<RectTransform>();
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.offsetMin = new Vector2(48f, 40f);
        bodyRect.offsetMax = new Vector2(-48f, -40f);

        modalBodyText = bodyObject.GetComponent<TextMeshProUGUI>();
        modalBodyText.color = new Color(0.18f, 0.15f, 0.12f, 1f);
        modalBodyText.textWrappingMode = TextWrappingModes.Normal;
        modalBodyText.enableAutoSizing = true;
        modalBodyText.fontSizeMin = 26f;
        modalBodyText.fontSizeMax = 42f;
        modalBodyText.alignment = TextAlignmentOptions.Center;

        modalOverlayRoot.SetActive(false);
    }

    private void EnsurePauseOverlay()
    {
        if (pauseOverlayCanvas != null || mainView == null)
        {
            return;
        }

        GameObject overlayCanvasObject = new GameObject("PauseOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        pauseOverlayCanvas = overlayCanvasObject.GetComponent<Canvas>();
        pauseOverlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        pauseOverlayCanvas.sortingOrder = 100;

        CanvasScaler scaler = overlayCanvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 1f;

        RectTransform overlayRect = overlayCanvasObject.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        overlayRect.localScale = Vector3.one;

        GameObject dimObject = new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        dimObject.transform.SetParent(overlayCanvasObject.transform, false);

        RectTransform dimRect = dimObject.GetComponent<RectTransform>();
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;

        Image dimImage = dimObject.GetComponent<Image>();
        dimImage.color = new Color(0f, 0f, 0f, 0.74f);

        GameObject panelBaseObject = new GameObject("PanelBase", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelBaseObject.transform.SetParent(overlayCanvasObject.transform, false);

        RectTransform panelBaseRect = panelBaseObject.GetComponent<RectTransform>();
        panelBaseRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelBaseRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelBaseRect.anchoredPosition = Vector2.zero;
        panelBaseRect.sizeDelta = new Vector2(760f, 960f);

        Image panelBaseImage = panelBaseObject.GetComponent<Image>();
        panelBaseImage.color = new Color(0.10f, 0.08f, 0.07f, 0.98f);

        GameObject panelObject = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(overlayCanvasObject.transform, false);
        pausePanelRoot = panelObject.GetComponent<RectTransform>();
        pausePanelRoot.anchorMin = new Vector2(0.5f, 0.5f);
        pausePanelRoot.anchorMax = new Vector2(0.5f, 0.5f);
        pausePanelRoot.anchoredPosition = Vector2.zero;
        pausePanelRoot.sizeDelta = new Vector2(780f, 980f);

        Image panelImage = panelObject.GetComponent<Image>();
        Image sourcePanelImage = mainView.Canvas.transform.Find("Background/ButtonPanel")?.GetComponent<Image>();
        if (sourcePanelImage != null)
        {
            panelImage.sprite = sourcePanelImage.sprite;
            panelImage.type = sourcePanelImage.type;
            panelImage.pixelsPerUnitMultiplier = sourcePanelImage.pixelsPerUnitMultiplier;
        }
        panelImage.color = new Color(0.36f, 0.28f, 0.20f, 0.94f);

        TMP_Text titleText = CreatePauseTitle();
        titleText.transform.SetParent(panelObject.transform, false);

        pausePlayButton = CreatePauseMenuButton("PLAY", new Vector2(0f, 180f), ClosePauseOverlay);
        pauseSettingsButton = CreatePauseMenuButton("SETTINGS", new Vector2(0f, -20f), OpenSettingsFromPause);
        pauseMainMenuButton = CreatePauseMenuButton("MAINMENU", new Vector2(0f, -220f), ExitToMainMenu);

        pausePlayButton.transform.SetParent(panelObject.transform, false);
        pauseSettingsButton.transform.SetParent(panelObject.transform, false);
        pauseMainMenuButton.transform.SetParent(panelObject.transform, false);

        pauseStatusText = CreatePauseStatusText();
        pauseStatusText.transform.SetParent(panelObject.transform, false);

        pauseOverlayCanvas.gameObject.SetActive(false);
    }

    private TMP_Text CreatePauseTitle()
    {
        GameObject titleObject = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform titleRect = titleObject.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0f, 360f);
        titleRect.sizeDelta = new Vector2(560f, 110f);

        TMP_Text title = titleObject.GetComponent<TextMeshProUGUI>();
        title.text = "PAUSED";
        title.color = new Color(0.98f, 0.95f, 0.88f, 1f);
        title.enableAutoSizing = true;
        title.fontSizeMin = 44f;
        title.fontSizeMax = 76f;
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.Normal;
        title.alignment = TextAlignmentOptions.Center;
        if (mainView.TitleText != null)
        {
            title.font = mainView.TitleText.font;
        }

        return title;
    }

    private TMP_Text CreatePauseStatusText()
    {
        GameObject statusObject = new GameObject("StatusText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform statusRect = statusObject.GetComponent<RectTransform>();
        statusRect.anchorMin = new Vector2(0.5f, 0.5f);
        statusRect.anchorMax = new Vector2(0.5f, 0.5f);
        statusRect.anchoredPosition = new Vector2(0f, -380f);
        statusRect.sizeDelta = new Vector2(620f, 150f);

        TMP_Text status = statusObject.GetComponent<TextMeshProUGUI>();
        status.text = string.Empty;
        status.color = new Color(0.95f, 0.91f, 0.84f, 1f);
        status.enableAutoSizing = true;
        status.fontSizeMin = 24f;
        status.fontSizeMax = 40f;
        status.textWrappingMode = TextWrappingModes.Normal;
        status.alignment = TextAlignmentOptions.Center;
        if (incorrectView.MessageText != null)
        {
            status.font = incorrectView.MessageText.font;
        }

        return status;
    }

    private Button CreatePauseMenuButton(string label, Vector2 anchoredPosition, Action clickAction)
    {
        Button sourceButton = incorrectView.NextButton != null ? incorrectView.NextButton : mainView.Options[0].Button;
        GameObject buttonObject = Instantiate(sourceButton.gameObject);
        buttonObject.name = label + "Button";

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = anchoredPosition;
        buttonRect.sizeDelta = new Vector2(460f, 170f);
        buttonRect.localScale = Vector3.one * 0.78f;

        TMP_Text labelText = buttonObject.GetComponentInChildren<TMP_Text>(true);
        if (labelText != null)
        {
            labelText.text = label;
            labelText.color = new Color(0f, 0f, 0f, 1f);
            labelText.enableAutoSizing = true;
            labelText.fontSizeMin = 24f;
            labelText.fontSizeMax = 46f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.textWrappingMode = TextWrappingModes.Normal;
            labelText.alignment = TextAlignmentOptions.Center;
        }

        Button button = buttonObject.GetComponent<Button>();
        WireButton(button, clickAction);
        return button;
    }

    private void OpenSettingsFromPause()
    {
        if (Application.CanStreamedLevelBeLoaded("SettingsScene"))
        {
            SetPauseState(false);
            SceneManager.LoadScene("SettingsScene");
            return;
        }

        if (pauseStatusText != null)
        {
            pauseStatusText.text = "Settings scene is not available yet.";
        }
    }

    private void ShowModal(string message)
    {
        if (modalOverlayRoot == null || modalBodyText == null)
        {
            return;
        }

        modalOpen = true;
        modalBodyText.text = message;
        modalOverlayRoot.SetActive(true);
        modalOverlayRoot.transform.SetAsLastSibling();
    }

    private void HideModal()
    {
        modalOpen = false;
        if (modalOverlayRoot != null)
        {
            modalOverlayRoot.SetActive(false);
        }
    }

    private IEnumerator Pulse(RectTransform rect, float peakScale, float duration)
    {
        if (rect == null)
        {
            yield break;
        }

        Vector3 startScale = rect.localScale;
        Vector3 targetScale = rect.localScale * peakScale;
        float halfDuration = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);
            rect.localScale = Vector3.Lerp(startScale, targetScale, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);
            rect.localScale = Vector3.Lerp(targetScale, startScale, t);
            yield return null;
        }

        rect.localScale = startScale;
    }

    private IEnumerator ReturnToMenuAfterDelay(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);
        ExitToMainMenu();
    }

    private void ExitToMainMenu()
    {
        SetPauseState(false);
        string targetScene = Application.CanStreamedLevelBeLoaded("Main_Menu") ? "Main_Menu" : "LoadingScene";
        SceneManager.LoadScene(targetScene);
    }

    private void SetCanvasVisible(Canvas canvas, bool isVisible)
    {
        if (canvas != null)
        {
            canvas.gameObject.SetActive(isVisible);
        }
    }

    private void SetText(TMP_Text text, string value)
    {
        if (text != null)
        {
            text.text = value ?? string.Empty;
        }
    }
}

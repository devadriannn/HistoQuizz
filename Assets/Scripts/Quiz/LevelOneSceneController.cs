using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelOneSceneController : MonoBehaviour
{
    private const string TargetSceneName = "Level1";
    private const string GeneratedCanvasName = "Level1Canvas";
    private const float DefaultQuestionTimeLimitSeconds = 20f;
    private const int StartingWallet = 500;
    private const int EliminateCost = 50;
    private const int RevealCost = 100;
    private const int TextHintCost = 100;
    private const int RewardPerCorrectAnswer = 100;
    private const string PerfectStarKey = "Level1PerfectStarGranted";

    private static readonly Color BackgroundTop = new Color(0.69f, 0.51f, 0.16f, 1f);
    private static readonly Color BackgroundBottom = new Color(0.47f, 0.33f, 0.12f, 1f);
    private static readonly Color FrameColor = new Color(0.52f, 0.45f, 0.28f, 0.98f);
    private static readonly Color PanelColor = new Color(0.38f, 0.32f, 0.21f, 0.98f);
    private static readonly Color ButtonColor = new Color(0.76f, 0.54f, 0.13f, 1f);
    private static readonly Color ButtonDimColor = new Color(0.47f, 0.35f, 0.15f, 0.85f);
    private static readonly Color CorrectColor = new Color(0.30f, 0.60f, 0.37f, 1f);
    private static readonly Color WrongColor = new Color(0.78f, 0.28f, 0.22f, 1f);
    private static readonly Color TextDark = new Color(0.11f, 0.08f, 0.05f, 1f);
    private static readonly Color TextLight = new Color(0.98f, 0.94f, 0.85f, 1f);
    private static readonly Color SubtleLight = new Color(1f, 0.97f, 0.91f, 0.82f);

    private sealed class LevelQuestion
    {
        public string Prompt;
        public string Subtitle;
        public string ImageName;
        public string HintText;
        public string SuccessFact;
        public List<LevelOption> Options = new List<LevelOption>();
        public int CorrectIndex;
    }

    private sealed class LevelOption
    {
        public string Text;
        public string SpriteName;
    }

    private sealed class OptionButtonView
    {
        public RectTransform Rect;
        public Button Button;
        public Image Background;
        public Image LabelSprite;
        public TMP_Text LabelText;
        public CanvasGroup CanvasGroup;
        public Vector3 BaseScale = Vector3.one;
    }

    private sealed class PowerActionView
    {
        public Button Button;
        public Image Icon;
        public Image CostSprite;
        public TMP_Text Caption;
    }

    private readonly Dictionary<string, Sprite> spriteLookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private readonly List<LevelQuestion> questions = new List<LevelQuestion>();
    [SerializeField] private float questionTimeLimitSeconds = DefaultQuestionTimeLimitSeconds;

    private TMP_FontAsset uiFont;
    private RectTransform safeAreaRoot;
    private RectTransform headerRoot;
    private RectTransform progressTrackRect;
    private RectTransform progressKnobRect;
    private Image photoImage;
    private TMP_Text walletText;
    private TMP_Text questionCounterText;
    private TMP_Text timerText;
    private TMP_Text scoreText;
    private TMP_Text questionSubtitleText;
    private TMP_Text promptText;
    private TMP_Text feedbackText;
    private TMP_Text completeTitleText;
    private TMP_Text completeBodyText;
    private TMP_Text completeBestText;
    private Button menuButton;
    private CanvasGroup pauseOverlayGroup;
    private CanvasGroup completeOverlayGroup;
    private OptionButtonView[] optionViews;
    private PowerActionView eliminateView;
    private PowerActionView revealView;
    private PowerActionView textHintView;
    private Button pauseContinueButton;
    private Button pauseRestartButton;
    private Button pauseExitButton;
    private Button completeReplayButton;
    private Button completeExitButton;

    private int walletCoins;
    private int currentQuestionIndex;
    private int correctAnswers;
    private float currentQuestionTimeRemaining;
    private bool eliminateUsedOnQuestion;
    private bool revealUsedOnQuestion;
    private bool textHintUsedOnQuestion;
    private bool inputLocked;
    private bool rewardGranted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!string.Equals(activeScene.name, TargetSceneName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        LevelOneSceneController existing = FindFirstObjectByType<LevelOneSceneController>(FindObjectsInactive.Include);
        if (existing != null)
        {
            return;
        }

        GameObject controllerObject = new GameObject(nameof(LevelOneSceneController));
        controllerObject.AddComponent<LevelOneSceneController>();
    }

    private void Awake()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (!IsTargetScene(gameObject.scene))
        {
            Destroy(gameObject);
            return;
        }

        if (HasDuplicateController())
        {
            Destroy(gameObject);
            return;
        }

        BuildSceneUi(includeEventSystem: true);
    }

    public void BuildEditorPreview()
    {
        if (Application.isPlaying || !IsTargetScene(gameObject.scene))
        {
            return;
        }

        BuildSceneUi(includeEventSystem: false);
    }

    private void BuildSceneUi(bool includeEventSystem)
    {
        uiFont = TMP_Settings.defaultFontAsset != null
            ? TMP_Settings.defaultFontAsset
            : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        LoadSpriteLookup();
        BuildQuestions();

        if (includeEventSystem)
        {
            EnsureEventSystem();
        }

        ResetViewReferences();
        if (!TryBindExistingUi())
        {
            ClearGeneratedUi();
            BuildRuntimeUi();
        }

        WireButtonHandlers();
        InitializeLevel();
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (completeOverlayGroup != null && completeOverlayGroup.blocksRaycasts)
            {
                return;
            }

            SetOverlayVisible(pauseOverlayGroup, pauseOverlayGroup == null || !pauseOverlayGroup.blocksRaycasts);
        }

        UpdateQuestionTimer();
    }

    private void OnRectTransformDimensionsChange()
    {
        ApplySafeArea();
        UpdateProgressVisual();
    }

    private void LoadSpriteLookup()
    {
        spriteLookup.Clear();
        Texture2D[] textures = Resources.LoadAll<Texture2D>("Level1Assets");
        foreach (Texture2D texture in textures)
        {
            if (texture == null || spriteLookup.ContainsKey(texture.name))
            {
                continue;
            }

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                GetSpriteBorder(texture.name));

            sprite.name = texture.name;
            spriteLookup.Add(texture.name, sprite);
        }
    }

    private Vector4 GetSpriteBorder(string spriteName)
    {
        if (spriteName.StartsWith("Rectangle 77", StringComparison.OrdinalIgnoreCase))
        {
            return new Vector4(56f, 56f, 56f, 56f);
        }

        if (spriteName.StartsWith("Rectangle 97", StringComparison.OrdinalIgnoreCase))
        {
            return new Vector4(44f, 44f, 44f, 44f);
        }

        if (spriteName.StartsWith("Rectangle 9", StringComparison.OrdinalIgnoreCase))
        {
            return new Vector4(34f, 34f, 34f, 34f);
        }

        if (spriteName.StartsWith("Group 117", StringComparison.OrdinalIgnoreCase))
        {
            return new Vector4(6f, 4f, 6f, 4f);
        }

        if (spriteName.StartsWith("Rectangle 98", StringComparison.OrdinalIgnoreCase))
        {
            return new Vector4(16f, 10f, 16f, 10f);
        }

        return Vector4.zero;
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

        questions.Add(new LevelQuestion
        {
            Prompt = "Which famous Manila landmark is shown in the photo?",
            Subtitle = "Photo Challenge",
            ImageName = "gE9KhnxPCxNP8MUG6u3LNlOrg5IHi00UTFkgh5KfMnOnXBW8utJ1ngGGGctOzTTOR_4_ZEVSX67EPuCS2ZYw2gBM8vwUEpbNQIol5lua0O4 1",
            HintText = "This landmark is the park and monument area dedicated to Jose Rizal.",
            SuccessFact = "The Rizal Monument stands in Luneta, now widely known as Rizal Park.",
            CorrectIndex = 1,
            Options = new List<LevelOption>
            {
                new LevelOption { SpriteName = "Intramuros", Text = "Intramuros" },
                new LevelOption { SpriteName = "Luneta", Text = "Luneta" },
                new LevelOption { SpriteName = "Binondo", Text = "Binondo" },
                new LevelOption { SpriteName = "National Museum", Text = "National Museum" }
            }
        });

        questions.Add(new LevelQuestion
        {
            Prompt = "The monument at Luneta honors which Filipino hero?",
            Subtitle = "Hero Check",
            ImageName = "gE9KhnxPCxNP8MUG6u3LNlOrg5IHi00UTFkgh5KfMnOnXBW8utJ1ngGGGctOzTTOR_4_ZEVSX67EPuCS2ZYw2gBM8vwUEpbNQIol5lua0O4 1",
            HintText = "Think of the national hero who wrote Noli Me Tangere and El Filibusterismo.",
            SuccessFact = "Jose Rizal's execution in Luneta made the place one of the country's most important memorial sites.",
            CorrectIndex = 0,
            Options = new List<LevelOption>
            {
                new LevelOption { Text = "Jose Rizal" },
                new LevelOption { Text = "Andres Bonifacio" },
                new LevelOption { Text = "Emilio Aguinaldo" },
                new LevelOption { Text = "Apolinario Mabini" }
            }
        });

        questions.Add(new LevelQuestion
        {
            Prompt = "In what year was Jose Rizal executed in Luneta?",
            Subtitle = "History Check",
            ImageName = "gE9KhnxPCxNP8MUG6u3LNlOrg5IHi00UTFkgh5KfMnOnXBW8utJ1ngGGGctOzTTOR_4_ZEVSX67EPuCS2ZYw2gBM8vwUEpbNQIol5lua0O4 1",
            HintText = "It happened two years before Philippine independence was declared in 1898.",
            SuccessFact = "Rizal was executed on December 30, 1896, a date now remembered as Rizal Day.",
            CorrectIndex = 0,
            Options = new List<LevelOption>
            {
                new LevelOption { Text = "1896" },
                new LevelOption { Text = "1898" },
                new LevelOption { Text = "1901" },
                new LevelOption { Text = "1946" }
            }
        });

        questions.Add(new LevelQuestion
        {
            Prompt = "Luneta is more commonly known today as what?",
            Subtitle = "Name Recall",
            ImageName = "gE9KhnxPCxNP8MUG6u3LNlOrg5IHi00UTFkgh5KfMnOnXBW8utJ1ngGGGctOzTTOR_4_ZEVSX67EPuCS2ZYw2gBM8vwUEpbNQIol5lua0O4 1",
            HintText = "Its modern name uses the surname of the hero honored by the monument there.",
            SuccessFact = "The park's modern name is Rizal Park, although many Filipinos still call it Luneta.",
            CorrectIndex = 0,
            Options = new List<LevelOption>
            {
                new LevelOption { Text = "Rizal Park" },
                new LevelOption { Text = "Paco Park" },
                new LevelOption { Text = "Burnham Park" },
                new LevelOption { Text = "Freedom Park" }
            }
        });

        questions.Add(new LevelQuestion
        {
            Prompt = "Which Manila district is known as the world's oldest Chinatown?",
            Subtitle = "Place Knowledge",
            ImageName = "gE9KhnxPCxNP8MUG6u3LNlOrg5IHi00UTFkgh5KfMnOnXBW8utJ1ngGGGctOzTTOR_4_ZEVSX67EPuCS2ZYw2gBM8vwUEpbNQIol5lua0O4 1",
            HintText = "This district is famous for Chinese-Filipino food, trade, and heritage in Manila.",
            SuccessFact = "Binondo, founded in 1594, is recognized as the oldest Chinatown in the world.",
            CorrectIndex = 1,
            Options = new List<LevelOption>
            {
                new LevelOption { SpriteName = "Intramuros", Text = "Intramuros" },
                new LevelOption { SpriteName = "Binondo", Text = "Binondo" },
                new LevelOption { SpriteName = "Luneta", Text = "Luneta" },
                new LevelOption { SpriteName = "National Museum", Text = "National Museum" }
            }
        });
    }

    private void EnsureEventSystem()
    {
        EventSystem existingSystem = FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
        if (existingSystem != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildRuntimeUi()
    {
        Canvas canvas = CreateCanvas();
        safeAreaRoot = CreateRect("SafeArea", canvas.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        ApplySafeArea();

        BuildBackground(safeAreaRoot);
        BuildHeader(safeAreaRoot);
        BuildPhotoCard(safeAreaRoot);
        BuildQuestionPanel(safeAreaRoot);
        BuildPauseOverlay(canvas.transform);
        BuildCompleteOverlay(canvas.transform);
        Canvas.ForceUpdateCanvases();
    }

    private Canvas CreateCanvas()
    {
        GameObject canvasObject = new GameObject(GeneratedCanvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 1f;

        return canvas;
    }

    private bool IsTargetScene(Scene scene)
    {
        return string.Equals(scene.name, TargetSceneName, StringComparison.OrdinalIgnoreCase);
    }

    private bool HasDuplicateController()
    {
        LevelOneSceneController[] controllers = FindObjectsByType<LevelOneSceneController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            LevelOneSceneController controller = controllers[i];
            if (controller == null || controller == this)
            {
                continue;
            }

            if (controller.gameObject.scene == gameObject.scene)
            {
                return true;
            }
        }

        return false;
    }

    private void ClearGeneratedUi()
    {
        Transform generatedCanvas = transform.Find(GeneratedCanvasName);
        if (generatedCanvas != null)
        {
            DestroyObject(generatedCanvas.gameObject);
        }

        ResetViewReferences();
    }

    private void ResetViewReferences()
    {
        safeAreaRoot = null;
        headerRoot = null;
        progressTrackRect = null;
        progressKnobRect = null;
        photoImage = null;
        walletText = null;
        questionCounterText = null;
        timerText = null;
        scoreText = null;
        questionSubtitleText = null;
        promptText = null;
        feedbackText = null;
        completeTitleText = null;
        completeBodyText = null;
        completeBestText = null;
        menuButton = null;
        pauseOverlayGroup = null;
        completeOverlayGroup = null;
        optionViews = null;
        eliminateView = null;
        revealView = null;
        textHintView = null;
        pauseContinueButton = null;
        pauseRestartButton = null;
        pauseExitButton = null;
        completeReplayButton = null;
        completeExitButton = null;
    }

    private bool TryBindExistingUi()
    {
        Transform canvasRoot = transform.Find(GeneratedCanvasName);
        if (canvasRoot == null)
        {
            return false;
        }

        safeAreaRoot = FindRect(canvasRoot, "SafeArea");
        headerRoot = FindRect(canvasRoot, "SafeArea/Header");
        progressTrackRect = FindRect(canvasRoot, "SafeArea/Header/ProgressTrack");
        progressKnobRect = FindRect(canvasRoot, "SafeArea/Header/ProgressTrack/ProgressKnob");
        photoImage = FindImage(canvasRoot, "SafeArea/PhotoCardRoot/PhotoFrame/Photo");
        walletText = FindText(canvasRoot, "SafeArea/Header/WalletRoot/WalletText");
        questionCounterText = FindText(canvasRoot, "SafeArea/Header/QuestionCounter");
        timerText = FindText(canvasRoot, "SafeArea/Header/TimerText");
        scoreText = FindText(canvasRoot, "SafeArea/Header/ScoreText");
        questionSubtitleText = FindText(canvasRoot, "SafeArea/QuestionPanelRoot/QuestionSubtitle");
        promptText = FindText(canvasRoot, "SafeArea/QuestionPanelRoot/PromptText");
        feedbackText = FindText(canvasRoot, "SafeArea/QuestionPanelRoot/FeedbackText");
        completeTitleText = FindText(canvasRoot, "CompleteOverlay/Panel/CompleteTitle");
        completeBodyText = FindText(canvasRoot, "CompleteOverlay/Panel/CompleteBody");
        completeBestText = FindText(canvasRoot, "CompleteOverlay/Panel/CompleteBest");
        menuButton = FindButton(canvasRoot, "SafeArea/Header/MenuButton");
        pauseOverlayGroup = FindCanvasGroup(canvasRoot, "PauseOverlay");
        completeOverlayGroup = FindCanvasGroup(canvasRoot, "CompleteOverlay");
        pauseContinueButton = FindButton(canvasRoot, "PauseOverlay/Panel/ContinueButton");
        pauseRestartButton = FindButton(canvasRoot, "PauseOverlay/Panel/RestartButton");
        pauseExitButton = FindButton(canvasRoot, "PauseOverlay/Panel/ExitButton");
        completeReplayButton = FindButton(canvasRoot, "CompleteOverlay/Panel/ReplayButton");
        completeExitButton = FindButton(canvasRoot, "CompleteOverlay/Panel/ExitButton");
        eliminateView = FindPowerAction(canvasRoot, "SafeArea/QuestionPanelRoot/RemoveAction");
        revealView = FindPowerAction(canvasRoot, "SafeArea/QuestionPanelRoot/RevealAction");
        textHintView = FindPowerAction(canvasRoot, "SafeArea/QuestionPanelRoot/HintAction");

        if (safeAreaRoot == null)
        {
            ResetViewReferences();
            return false;
        }

        optionViews = new OptionButtonView[4];
        for (int i = 0; i < optionViews.Length; i++)
        {
            string optionPath = $"SafeArea/QuestionPanelRoot/Option_{i}";
            RectTransform optionRoot = FindRect(canvasRoot, optionPath);
            Button optionButton = FindButton(canvasRoot, optionPath);
            Image optionBackground = FindImage(canvasRoot, optionPath + "/Background");
            Image optionLabelSprite = FindImage(canvasRoot, optionPath + "/LabelSprite");
            TMP_Text optionLabelText = FindText(canvasRoot, optionPath + "/LabelText");
            CanvasGroup optionGroup = FindComponent<CanvasGroup>(canvasRoot, optionPath);

            if (optionRoot == null || optionButton == null || optionBackground == null ||
                optionLabelSprite == null || optionLabelText == null || optionGroup == null)
            {
                ResetViewReferences();
                return false;
            }

            optionViews[i] = new OptionButtonView
            {
                Rect = optionRoot,
                Button = optionButton,
                Background = optionBackground,
                LabelSprite = optionLabelSprite,
                LabelText = optionLabelText,
                CanvasGroup = optionGroup,
                BaseScale = optionRoot.localScale
            };
        }

        return true;
    }

    private void WireButtonHandlers()
    {
        if (menuButton != null)
        {
            menuButton.onClick.RemoveAllListeners();
            menuButton.onClick.AddListener(OpenPauseOverlay);
        }

        if (optionViews != null)
        {
            for (int i = 0; i < optionViews.Length; i++)
            {
                if (optionViews[i]?.Button == null)
                {
                    continue;
                }

                int optionIndex = i;
                optionViews[i].Button.onClick.RemoveAllListeners();
                optionViews[i].Button.onClick.AddListener(() => OnOptionSelected(optionIndex));
            }
        }

        WireButton(eliminateView != null ? eliminateView.Button : null, UseEliminateChoice);
        WireButton(revealView != null ? revealView.Button : null, UseRevealAnswer);
        WireButton(textHintView != null ? textHintView.Button : null, UseTextHint);
        WireButton(pauseContinueButton, ClosePauseOverlay);
        WireButton(pauseRestartButton, RestartLevel);
        WireButton(pauseExitButton, ExitToMainMenu);
        WireButton(completeReplayButton, RestartLevel);
        WireButton(completeExitButton, ExitToMainMenu);
    }

    private void WireButton(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    private void OpenPauseOverlay()
    {
        SetOverlayVisible(pauseOverlayGroup, true);
    }

    private void ClosePauseOverlay()
    {
        SetOverlayVisible(pauseOverlayGroup, false);
    }

    private PowerActionView FindPowerAction(Transform root, string path)
    {
        RectTransform actionRoot = FindRect(root, path);
        if (actionRoot == null)
        {
            return null;
        }

        Button button = actionRoot.GetComponent<Button>();
        Image icon = FindImage(root, path + "/Icon");
        Image value = FindImage(root, path + "/PriceRow/Value");
        TMP_Text caption = FindText(root, path + "/Caption");
        if (button == null || icon == null || value == null || caption == null)
        {
            return null;
        }

        return new PowerActionView
        {
            Button = button,
            Icon = icon,
            CostSprite = value,
            Caption = caption
        };
    }

    private RectTransform FindRect(Transform root, string path)
    {
        return FindComponent<RectTransform>(root, path);
    }

    private Image FindImage(Transform root, string path)
    {
        return FindComponent<Image>(root, path);
    }

    private TMP_Text FindText(Transform root, string path)
    {
        return FindComponent<TMP_Text>(root, path);
    }

    private Button FindButton(Transform root, string path)
    {
        return FindComponent<Button>(root, path);
    }

    private CanvasGroup FindCanvasGroup(Transform root, string path)
    {
        return FindComponent<CanvasGroup>(root, path);
    }

    private T FindComponent<T>(Transform root, string path) where T : Component
    {
        if (root == null)
        {
            return null;
        }

        Transform child = root.Find(path);
        return child != null ? child.GetComponent<T>() : null;
    }

    private void DestroyObject(UnityEngine.Object target)
    {
        if (target == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(target);
        }
        else
        {
            DestroyImmediate(target);
        }
    }

    private void ApplySafeArea()
    {
        if (safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0)
        {
            return;
        }

        Rect safeArea = Screen.safeArea;
        Vector2 anchorMin = safeArea.position;
        Vector2 anchorMax = safeArea.position + safeArea.size;
        anchorMin.x /= Screen.width;
        anchorMin.y /= Screen.height;
        anchorMax.x /= Screen.width;
        anchorMax.y /= Screen.height;

        safeAreaRoot.anchorMin = anchorMin;
        safeAreaRoot.anchorMax = anchorMax;
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;
    }

    private void BuildBackground(Transform parent)
    {
        Image backdrop = CreateImage("Backdrop", parent, null, BackgroundBottom, false);
        StretchToParent(backdrop.rectTransform);

        Image upperTint = CreateImage("UpperTint", parent, null, BackgroundTop, false);
        upperTint.rectTransform.anchorMin = new Vector2(0f, 0.58f);
        upperTint.rectTransform.anchorMax = new Vector2(1f, 1f);
        upperTint.rectTransform.offsetMin = Vector2.zero;
        upperTint.rectTransform.offsetMax = Vector2.zero;

        Image glowLeft = CreateImage("GlowLeft", parent, GetSprite("Ellipse 14"), new Color(1f, 0.82f, 0.36f, 0.12f), false);
        glowLeft.rectTransform.anchorMin = new Vector2(0f, 1f);
        glowLeft.rectTransform.anchorMax = new Vector2(0f, 1f);
        glowLeft.rectTransform.pivot = new Vector2(0f, 1f);
        glowLeft.rectTransform.anchoredPosition = new Vector2(-120f, 80f);
        glowLeft.rectTransform.sizeDelta = new Vector2(540f, 540f);

        Image glowRight = CreateImage("GlowRight", parent, GetSprite("Ellipse 14"), new Color(0.3f, 0.16f, 0.04f, 0.22f), false);
        glowRight.rectTransform.anchorMin = new Vector2(1f, 0f);
        glowRight.rectTransform.anchorMax = new Vector2(1f, 0f);
        glowRight.rectTransform.pivot = new Vector2(1f, 0f);
        glowRight.rectTransform.anchoredPosition = new Vector2(160f, -120f);
        glowRight.rectTransform.sizeDelta = new Vector2(680f, 680f);
    }

    private void BuildHeader(Transform parent)
    {
        headerRoot = CreateRect("Header", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector2.zero);
        headerRoot.offsetMin = new Vector2(54f, -350f);
        headerRoot.offsetMax = new Vector2(-54f, -36f);

        Image profileCard = CreateImage("ProfileCard", headerRoot, GetSprite("Group 118"), Color.white, false);
        profileCard.preserveAspect = true;
        profileCard.rectTransform.anchorMin = new Vector2(0f, 1f);
        profileCard.rectTransform.anchorMax = new Vector2(0f, 1f);
        profileCard.rectTransform.pivot = new Vector2(0f, 1f);
        profileCard.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        profileCard.rectTransform.sizeDelta = new Vector2(386f, 210f);

        Image logoBadge = CreateImage("LogoBadge", headerRoot, GetSprite("ChatGPT Image Mar 1, 2026, 09_40_29 AM 4"), Color.white, false);
        logoBadge.preserveAspect = true;
        logoBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
        logoBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
        logoBadge.rectTransform.pivot = new Vector2(0f, 1f);
        logoBadge.rectTransform.anchoredPosition = new Vector2(316f, -18f);
        logoBadge.rectTransform.sizeDelta = new Vector2(104f, 70f);

        RectTransform walletRoot = CreateRect("WalletRoot", headerRoot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-122f, -26f));
        walletRoot.sizeDelta = new Vector2(210f, 48f);

        Image walletPill = CreateImage("WalletPill", walletRoot, GetSprite("Rectangle 98"), new Color(0.95f, 0.90f, 0.76f, 0.25f), true);
        StretchToParent(walletPill.rectTransform);

        Image walletIcon = CreateImage("WalletIcon", walletRoot, GetSprite("10692946 1"), Color.white, false);
        walletIcon.preserveAspect = true;
        walletIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        walletIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        walletIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
        walletIcon.rectTransform.anchoredPosition = new Vector2(16f, 0f);
        walletIcon.rectTransform.sizeDelta = new Vector2(36f, 36f);

        walletText = CreateText("WalletText", walletRoot, "500", 28f, FontStyles.Bold, TextLight, TextAlignmentOptions.MidlineLeft);
        walletText.rectTransform.anchorMin = new Vector2(0f, 0f);
        walletText.rectTransform.anchorMax = new Vector2(1f, 1f);
        walletText.rectTransform.offsetMin = new Vector2(64f, 0f);
        walletText.rectTransform.offsetMax = new Vector2(-10f, 0f);

        menuButton = CreateIconButton(headerRoot, "MenuButton", GetSprite("5234126 1"), new Vector2(76f, 76f), new Vector2(-8f, -8f));

        timerText = CreateHeaderTimerText(headerRoot);
    }

    private TMP_Text CreateHeaderTimerText(Transform parent)
    {
        TMP_Text text = CreateText("TimerText", parent, FormatTimerText(questionTimeLimitSeconds), 26f, FontStyles.Bold, TextLight, TextAlignmentOptions.Center);
        text.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        text.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        text.rectTransform.pivot = new Vector2(0.5f, 1f);
        text.rectTransform.anchoredPosition = new Vector2(0f, -182f);
        text.rectTransform.sizeDelta = new Vector2(180f, 34f);
        return text;
    }

    private void BuildPhotoCard(Transform parent)
    {
        RectTransform cardRoot = CreateRect("PhotoCardRoot", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -386f));
        cardRoot.sizeDelta = new Vector2(860f, 720f);

        Image frame = CreateImage("PhotoFrame", cardRoot, GetSprite("Rectangle 77"), FrameColor, true);
        frame.type = Image.Type.Sliced;
        StretchToParent(frame.rectTransform);
        Mask frameMask = frame.gameObject.AddComponent<Mask>();
        frameMask.showMaskGraphic = true;

        photoImage = CreateImage("Photo", frame.transform, GetSprite("gE9KhnxPCxNP8MUG6u3LNlOrg5IHi00UTFkgh5KfMnOnXBW8utJ1ngGGGctOzTTOR_4_ZEVSX67EPuCS2ZYw2gBM8vwUEpbNQIol5lua0O4 1"), Color.white, false);
        photoImage.preserveAspect = true;
        photoImage.rectTransform.anchorMin = new Vector2(0.08f, 0.09f);
        photoImage.rectTransform.anchorMax = new Vector2(0.92f, 0.92f);
        photoImage.rectTransform.offsetMin = Vector2.zero;
        photoImage.rectTransform.offsetMax = Vector2.zero;

        TMP_Text levelLabel = CreateText("LevelLabel", parent, "Level 1", 56f, FontStyles.Bold, TextDark, TextAlignmentOptions.Center);
        levelLabel.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        levelLabel.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        levelLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
        levelLabel.rectTransform.anchoredPosition = new Vector2(0f, -1120f);
        levelLabel.rectTransform.sizeDelta = new Vector2(320f, 64f);

        TMP_Text stageText = CreateText("StageText", parent, "Manila Landmarks", 28f, FontStyles.Bold, new Color(0.21f, 0.14f, 0.06f, 0.82f), TextAlignmentOptions.Center);
        stageText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        stageText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        stageText.rectTransform.pivot = new Vector2(0.5f, 1f);
        stageText.rectTransform.anchoredPosition = new Vector2(0f, -1178f);
        stageText.rectTransform.sizeDelta = new Vector2(420f, 36f);
    }

    private void BuildQuestionPanel(Transform parent)
    {
        RectTransform panelRoot = CreateRect("QuestionPanelRoot", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 32f));
        panelRoot.sizeDelta = new Vector2(930f, 820f);

        Image panel = CreateImage("QuestionPanel", panelRoot, GetSprite("Rectangle 97"), PanelColor, true);
        panel.type = Image.Type.Sliced;
        StretchToParent(panel.rectTransform);

        RectTransform rewardRoot = CreateRect("RewardRoot", panelRoot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -36f));
        rewardRoot.sizeDelta = new Vector2(178f, 50f);

        Image rewardPill = CreateImage("RewardPill", rewardRoot, GetSprite("Rectangle 98"), new Color(0.91f, 0.66f, 0.18f, 0.92f), true);
        rewardPill.type = Image.Type.Sliced;
        StretchToParent(rewardPill.rectTransform);

        Image rewardIcon = CreateImage("RewardIcon", rewardRoot, GetSprite("10692946 1"), Color.white, false);
        rewardIcon.preserveAspect = true;
        rewardIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        rewardIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        rewardIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
        rewardIcon.rectTransform.anchoredPosition = new Vector2(12f, 0f);
        rewardIcon.rectTransform.sizeDelta = new Vector2(34f, 34f);

        Image rewardValue = CreateImage("RewardValue", rewardRoot, GetSprite("500"), Color.white, false);
        rewardValue.preserveAspect = true;
        rewardValue.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        rewardValue.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        rewardValue.rectTransform.pivot = new Vector2(0f, 0.5f);
        rewardValue.rectTransform.anchoredPosition = new Vector2(56f, 0f);
        rewardValue.rectTransform.sizeDelta = new Vector2(62f, 24f);

        questionSubtitleText = CreateText("QuestionSubtitle", panelRoot, "Photo Challenge", 26f, FontStyles.Bold, new Color(1f, 0.94f, 0.83f, 0.92f), TextAlignmentOptions.Center);
        questionSubtitleText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        questionSubtitleText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        questionSubtitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
        questionSubtitleText.rectTransform.anchoredPosition = new Vector2(0f, -42f);
        questionSubtitleText.rectTransform.sizeDelta = new Vector2(500f, 34f);

        promptText = CreateText("PromptText", panelRoot, "Question prompt", 42f, FontStyles.Bold, TextLight, TextAlignmentOptions.Center);
        promptText.textWrappingMode = TextWrappingModes.Normal;
        promptText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        promptText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        promptText.rectTransform.pivot = new Vector2(0.5f, 1f);
        promptText.rectTransform.anchoredPosition = new Vector2(0f, -92f);
        promptText.rectTransform.sizeDelta = new Vector2(760f, 118f);

        optionViews = new OptionButtonView[4];
        string[] backgroundSprites = { "Rectangle 93", "Rectangle 94", "Rectangle 95", "Rectangle 96" };
        Vector2[] optionPositions =
        {
            new Vector2(-190f, -254f),
            new Vector2(190f, -254f),
            new Vector2(-190f, -458f),
            new Vector2(190f, -458f)
        };

        for (int i = 0; i < optionViews.Length; i++)
        {
            RectTransform optionRoot = CreateRect($"Option_{i}", panelRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), optionPositions[i]);
            optionRoot.sizeDelta = new Vector2(316f, 132f);

            Image optionBackground = CreateImage("Background", optionRoot, GetSprite(backgroundSprites[i]), ButtonColor, true);
            optionBackground.type = Image.Type.Sliced;
            StretchToParent(optionBackground.rectTransform);

            Image optionHitGraphic = EnsureButtonGraphic(optionRoot);
            Button optionButton = optionRoot.gameObject.AddComponent<Button>();
            optionButton.targetGraphic = optionHitGraphic;
            ColorBlock colors = optionButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.98f);
            colors.pressedColor = new Color(0.94f, 0.90f, 0.85f, 0.95f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.75f);
            optionButton.colors = colors;

            CanvasGroup optionGroup = optionRoot.gameObject.AddComponent<CanvasGroup>();

            Image optionLabelSprite = CreateImage("LabelSprite", optionRoot, null, Color.white, false);
            optionLabelSprite.preserveAspect = true;
            optionLabelSprite.rectTransform.anchorMin = new Vector2(0.18f, 0.2f);
            optionLabelSprite.rectTransform.anchorMax = new Vector2(0.82f, 0.8f);
            optionLabelSprite.rectTransform.offsetMin = Vector2.zero;
            optionLabelSprite.rectTransform.offsetMax = Vector2.zero;
            optionLabelSprite.gameObject.SetActive(false);

            TMP_Text optionLabelText = CreateText("LabelText", optionRoot, string.Empty, 34f, FontStyles.Bold, TextDark, TextAlignmentOptions.Center);
            optionLabelText.textWrappingMode = TextWrappingModes.Normal;
            optionLabelText.rectTransform.anchorMin = new Vector2(0.08f, 0.12f);
            optionLabelText.rectTransform.anchorMax = new Vector2(0.92f, 0.88f);
            optionLabelText.rectTransform.offsetMin = Vector2.zero;
            optionLabelText.rectTransform.offsetMax = Vector2.zero;

            optionViews[i] = new OptionButtonView
            {
                Rect = optionRoot,
                Button = optionButton,
                Background = optionBackground,
                LabelSprite = optionLabelSprite,
                LabelText = optionLabelText,
                CanvasGroup = optionGroup,
                BaseScale = optionRoot.localScale
            };
        }

        feedbackText = CreateText("FeedbackText", panelRoot, string.Empty, 28f, FontStyles.Bold, TextLight, TextAlignmentOptions.Center);
        feedbackText.textWrappingMode = TextWrappingModes.Normal;
        feedbackText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        feedbackText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        feedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
        feedbackText.rectTransform.anchoredPosition = new Vector2(0f, 172f);
        feedbackText.rectTransform.sizeDelta = new Vector2(760f, 86f);

        eliminateView = BuildPowerAction(panelRoot, "Remove", "9068699 2", "10692946 2", "50", new Vector2(-236f, 84f));
        revealView = BuildPowerAction(panelRoot, "Reveal", "702797 2", "10692946 3", "100", new Vector2(0f, 84f));
        textHintView = BuildPowerAction(panelRoot, "Hint", "17139177 2", "10692946 4", "100-1", new Vector2(236f, 84f));

    }

    private PowerActionView BuildPowerAction(Transform parent, string caption, string iconSprite, string coinSprite, string valueSprite, Vector2 anchoredPosition)
    {
        RectTransform root = CreateRect($"{caption}Action", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), anchoredPosition);
        root.sizeDelta = new Vector2(160f, 124f);

        Image hitBox = CreateImage("HitBox", root, null, new Color(1f, 1f, 1f, 0.02f), false);
        StretchToParent(hitBox.rectTransform);

        Image hitGraphic = EnsureButtonGraphic(root);
        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hitGraphic;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.95f);
        colors.pressedColor = new Color(0.9f, 0.9f, 0.9f, 0.9f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        Image icon = CreateImage("Icon", root, GetSprite(iconSprite), Color.white, false);
        icon.preserveAspect = true;
        icon.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        icon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        icon.rectTransform.pivot = new Vector2(0.5f, 1f);
        icon.rectTransform.anchoredPosition = new Vector2(0f, -6f);
        icon.rectTransform.sizeDelta = new Vector2(72f, 72f);

        RectTransform priceRow = CreateRect("PriceRow", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f));
        priceRow.sizeDelta = new Vector2(98f, 26f);

        Image coin = CreateImage("Coin", priceRow, GetSprite(coinSprite), Color.white, false);
        coin.preserveAspect = true;
        coin.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        coin.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        coin.rectTransform.pivot = new Vector2(0f, 0.5f);
        coin.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        coin.rectTransform.sizeDelta = new Vector2(24f, 24f);

        Image value = CreateImage("Value", priceRow, GetSprite(valueSprite), Color.white, false);
        value.preserveAspect = true;
        value.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        value.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        value.rectTransform.pivot = new Vector2(0f, 0.5f);
        value.rectTransform.anchoredPosition = new Vector2(28f, 0f);
        value.rectTransform.sizeDelta = new Vector2(48f, 20f);

        TMP_Text captionText = CreateText("Caption", root, caption, 20f, FontStyles.Bold, SubtleLight, TextAlignmentOptions.Center);
        captionText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        captionText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        captionText.rectTransform.pivot = new Vector2(0.5f, 0f);
        captionText.rectTransform.anchoredPosition = new Vector2(0f, 34f);
        captionText.rectTransform.sizeDelta = new Vector2(140f, 24f);

        return new PowerActionView
        {
            Button = button,
            Icon = icon,
            CostSprite = value,
            Caption = captionText
        };
    }

    private void BuildPauseOverlay(Transform parent)
    {
        pauseOverlayGroup = BuildOverlay(parent, "PauseOverlay", out RectTransform panelRoot);

        TMP_Text title = CreateText("PauseTitle", panelRoot, "Pause", 74f, FontStyles.Bold, TextDark, TextAlignmentOptions.Center);
        title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -64f);
        title.rectTransform.sizeDelta = new Vector2(260f, 78f);

        pauseContinueButton = BuildOverlayButton(panelRoot, "Continue", new Vector2(0f, -188f));
        pauseRestartButton = BuildOverlayButton(panelRoot, "Restart", new Vector2(0f, -300f));
        pauseExitButton = BuildOverlayButton(panelRoot, "Exit", new Vector2(0f, -412f));
    }

    private void BuildCompleteOverlay(Transform parent)
    {
        completeOverlayGroup = BuildOverlay(parent, "CompleteOverlay", out RectTransform panelRoot);

        completeTitleText = CreateText("CompleteTitle", panelRoot, "Level 1 Cleared", 64f, FontStyles.Bold, TextDark, TextAlignmentOptions.Center);
        completeTitleText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        completeTitleText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        completeTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
        completeTitleText.rectTransform.anchoredPosition = new Vector2(0f, -58f);
        completeTitleText.rectTransform.sizeDelta = new Vector2(540f, 72f);

        completeBodyText = CreateText("CompleteBody", panelRoot, string.Empty, 32f, FontStyles.Bold, TextDark, TextAlignmentOptions.Center);
        completeBodyText.textWrappingMode = TextWrappingModes.Normal;
        completeBodyText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        completeBodyText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        completeBodyText.rectTransform.pivot = new Vector2(0.5f, 1f);
        completeBodyText.rectTransform.anchoredPosition = new Vector2(0f, -178f);
        completeBodyText.rectTransform.sizeDelta = new Vector2(620f, 150f);

        completeBestText = CreateText("CompleteBest", panelRoot, string.Empty, 24f, FontStyles.Bold, new Color(0.18f, 0.12f, 0.08f, 0.75f), TextAlignmentOptions.Center);
        completeBestText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        completeBestText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        completeBestText.rectTransform.pivot = new Vector2(0.5f, 1f);
        completeBestText.rectTransform.anchoredPosition = new Vector2(0f, -326f);
        completeBestText.rectTransform.sizeDelta = new Vector2(440f, 34f);

        completeReplayButton = BuildOverlayButton(panelRoot, "Replay", new Vector2(0f, -438f));
        completeExitButton = BuildOverlayButton(panelRoot, "Exit", new Vector2(0f, -550f));
    }

    private CanvasGroup BuildOverlay(Transform parent, string overlayName, out RectTransform panelRoot)
    {
        RectTransform overlayRoot = CreateRect(overlayName, parent, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero);
        overlayRoot.offsetMin = Vector2.zero;
        overlayRoot.offsetMax = Vector2.zero;

        Image dim = CreateImage("Dim", overlayRoot, null, new Color(0.06f, 0.03f, 0.02f, 0.72f), false);
        StretchToParent(dim.rectTransform);

        panelRoot = CreateRect("Panel", overlayRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        panelRoot.sizeDelta = new Vector2(700f, 740f);

        Image panel = CreateImage("PanelVisual", panelRoot, GetSprite("Rectangle 97"), new Color(0.94f, 0.91f, 0.85f, 0.98f), true);
        panel.type = Image.Type.Sliced;
        StretchToParent(panel.rectTransform);

        CanvasGroup group = overlayRoot.gameObject.AddComponent<CanvasGroup>();
        SetOverlayVisible(group, false);
        return group;
    }

    private Button BuildOverlayButton(Transform parent, string label, Vector2 anchoredPosition)
    {
        RectTransform buttonRoot = CreateRect($"{label}Button", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), anchoredPosition);
        buttonRoot.sizeDelta = new Vector2(292f, 84f);

        Image background = CreateImage("Background", buttonRoot, GetSprite("Rectangle 93"), ButtonColor, true);
        background.type = Image.Type.Sliced;
        StretchToParent(background.rectTransform);

        Image buttonGraphic = EnsureButtonGraphic(buttonRoot);
        Button button = buttonRoot.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonGraphic;
        TMP_Text text = CreateText("Label", buttonRoot, label, 34f, FontStyles.Bold, TextDark, TextAlignmentOptions.Center);
        StretchToParent(text.rectTransform);
        return button;
    }

    private void InitializeLevel()
    {
        currentQuestionIndex = 0;
        correctAnswers = 0;
        currentQuestionTimeRemaining = Mathf.Max(0f, questionTimeLimitSeconds);
        rewardGranted = false;
        inputLocked = false;
        eliminateUsedOnQuestion = false;
        revealUsedOnQuestion = false;
        textHintUsedOnQuestion = false;
        walletCoins = GameManager.Instance != null && GameManager.Instance.coins > 0 ? GameManager.Instance.coins : StartingWallet;

        SetOverlayVisible(pauseOverlayGroup, false);
        SetOverlayVisible(completeOverlayGroup, false);
        ShowQuestion();
    }

    private void RestartLevel()
    {
        SetOverlayVisible(pauseOverlayGroup, false);
        SetOverlayVisible(completeOverlayGroup, false);
        InitializeLevel();
    }

    private void ExitToMainMenu()
    {
        string targetScene = Application.CanStreamedLevelBeLoaded("Main_Menu") ? "Main_Menu" : "LoadingScene";
        SceneManager.LoadScene(targetScene);
    }

    private void ShowQuestion()
    {
        if (currentQuestionIndex < 0 || currentQuestionIndex >= questions.Count)
        {
            CompleteLevel();
            return;
        }

        inputLocked = false;
        eliminateUsedOnQuestion = false;
        revealUsedOnQuestion = false;
        textHintUsedOnQuestion = false;
        currentQuestionTimeRemaining = Mathf.Max(0f, questionTimeLimitSeconds);
        SetText(feedbackText, "Choose the best answer to keep your reward streak alive.");

        LevelQuestion question = questions[currentQuestionIndex];
        SetText(promptText, question.Prompt);
        SetText(questionSubtitleText, question.Subtitle);
        if (photoImage != null)
        {
            photoImage.sprite = GetSprite(question.ImageName);
        }

        for (int i = 0; i < optionViews.Length; i++)
        {
            OptionButtonView view = optionViews[i];
            LevelOption option = question.Options[i];

            view.Button.interactable = true;
            view.CanvasGroup.alpha = 1f;
            view.Background.color = ButtonColor;
            view.Rect.localScale = view.BaseScale;

            Sprite optionSprite = GetSprite(option.SpriteName);
            bool useSprite = optionSprite != null;
            view.LabelSprite.gameObject.SetActive(useSprite);
            view.LabelSprite.sprite = optionSprite;
            view.LabelSprite.color = Color.white;

            view.LabelText.gameObject.SetActive(!useSprite);
            view.LabelText.text = option.Text;
            view.LabelText.color = TextDark;
        }

        UpdateMetaUi();
    }

    private void UpdateMetaUi()
    {
        SetText(walletText, walletCoins.ToString());
        int displayQuestion = Mathf.Clamp(currentQuestionIndex + 1, 1, questions.Count);
        SetText(questionCounterText, $"{displayQuestion} / {questions.Count}");
        SetText(scoreText, $"Score {correctAnswers} / {questions.Count}");
        UpdateProgressVisual();
    }

    private void UpdateProgressVisual()
    {
        float safeTimeLimit = Mathf.Max(0.01f, questionTimeLimitSeconds);
        float progress = Mathf.Clamp01(currentQuestionTimeRemaining / safeTimeLimit);

        if (timerText != null)
        {
            timerText.text = FormatTimerText(currentQuestionTimeRemaining);
        }

        if (progressTrackRect == null || progressKnobRect == null)
        {
            return;
        }

        float width = progressTrackRect.rect.width;
        float padding = progressKnobRect.sizeDelta.x * 0.35f;
        float minX = padding;
        float maxX = Mathf.Max(padding, width - padding);
        progressKnobRect.anchoredPosition = new Vector2(Mathf.Lerp(minX, maxX, Mathf.Clamp01(progress)), 0f);
    }

    private void UpdateQuestionTimer()
    {
        if (questionTimeLimitSeconds <= 0f || inputLocked || IsOverlayVisible(pauseOverlayGroup) || IsOverlayVisible(completeOverlayGroup))
        {
            return;
        }

        if (currentQuestionIndex < 0 || currentQuestionIndex >= questions.Count)
        {
            return;
        }

        currentQuestionTimeRemaining = Mathf.Max(0f, currentQuestionTimeRemaining - Time.deltaTime);
        UpdateProgressVisual();

        if (currentQuestionTimeRemaining > 0f)
        {
            return;
        }

        inputLocked = true;
        StartCoroutine(ResolveTimeout());
    }

    private bool IsOverlayVisible(CanvasGroup group)
    {
        return group != null && group.blocksRaycasts;
    }

    private string FormatTimerText(float secondsRemaining)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(secondsRemaining));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes:00}:{seconds:00}";
    }

    private void OnOptionSelected(int optionIndex)
    {
        if (inputLocked || optionIndex < 0 || optionIndex >= optionViews.Length)
        {
            return;
        }

        StartCoroutine(ResolveAnswer(optionIndex));
    }

    private IEnumerator ResolveAnswer(int optionIndex)
    {
        inputLocked = true;

        LevelQuestion question = questions[currentQuestionIndex];
        bool isCorrect = optionIndex == question.CorrectIndex;

        for (int i = 0; i < optionViews.Length; i++)
        {
            optionViews[i].Button.interactable = false;
        }

        if (isCorrect)
        {
            correctAnswers++;
            SetText(feedbackText, "Correct! " + question.SuccessFact);
            optionViews[optionIndex].Background.color = CorrectColor;
            StartCoroutine(Pulse(optionViews[optionIndex].Rect, 1.06f, 0.18f));
        }
        else
        {
            SetText(feedbackText, "Not quite. " + question.SuccessFact);
            optionViews[optionIndex].Background.color = WrongColor;
            optionViews[question.CorrectIndex].Background.color = CorrectColor;
            StartCoroutine(Pulse(optionViews[question.CorrectIndex].Rect, 1.06f, 0.18f));
        }

        UpdateMetaUi();
        yield return new WaitForSeconds(1.05f);

        currentQuestionIndex++;
        if (currentQuestionIndex >= questions.Count)
        {
            CompleteLevel();
        }
        else
        {
            ShowQuestion();
        }
    }

    private IEnumerator ResolveTimeout()
    {
        LevelQuestion question = questions[currentQuestionIndex];

        for (int i = 0; i < optionViews.Length; i++)
        {
            optionViews[i].Button.interactable = false;
        }

        SetText(feedbackText, "Time's up. " + question.SuccessFact);
        optionViews[question.CorrectIndex].Background.color = CorrectColor;
        StartCoroutine(Pulse(optionViews[question.CorrectIndex].Rect, 1.06f, 0.18f));
        UpdateMetaUi();

        yield return new WaitForSeconds(1.05f);

        currentQuestionIndex++;
        if (currentQuestionIndex >= questions.Count)
        {
            CompleteLevel();
        }
        else
        {
            ShowQuestion();
        }
    }

    private void UseEliminateChoice()
    {
        if (inputLocked || eliminateUsedOnQuestion)
        {
            return;
        }

        LevelQuestion question = questions[currentQuestionIndex];
        List<int> removableIndices = new List<int>();
        for (int i = 0; i < optionViews.Length; i++)
        {
            if (i == question.CorrectIndex || !optionViews[i].Button.interactable)
            {
                continue;
            }

            removableIndices.Add(i);
        }

        if (removableIndices.Count == 0)
        {
            SetText(feedbackText, "No wrong choices are available to remove right now.");
            return;
        }

        if (!SpendCoins(EliminateCost))
        {
            return;
        }

        int removeIndex = removableIndices[UnityEngine.Random.Range(0, removableIndices.Count)];
        DisableOption(removeIndex);
        eliminateUsedOnQuestion = true;
        SetText(feedbackText, "One wrong choice has been removed.");
    }

    private void UseRevealAnswer()
    {
        if (inputLocked || revealUsedOnQuestion || !SpendCoins(RevealCost))
        {
            return;
        }

        int correctIndex = questions[currentQuestionIndex].CorrectIndex;
        optionViews[correctIndex].Background.color = new Color(0.88f, 0.71f, 0.19f, 1f);
        StartCoroutine(Pulse(optionViews[correctIndex].Rect, 1.08f, 0.22f));
        revealUsedOnQuestion = true;
        SetText(feedbackText, "The highlighted choice is the correct answer.");
    }

    private void UseTextHint()
    {
        if (inputLocked || textHintUsedOnQuestion || !SpendCoins(TextHintCost))
        {
            return;
        }

        LevelQuestion question = questions[currentQuestionIndex];
        textHintUsedOnQuestion = true;
        SetText(feedbackText, "Hint: " + question.HintText);
    }

    private bool SpendCoins(int amount)
    {
        if (walletCoins < amount)
        {
            SetText(feedbackText, "Not enough coins for that move.");
            return false;
        }

        walletCoins -= amount;
        PersistWallet();
        UpdateMetaUi();
        return true;
    }

    private void DisableOption(int optionIndex)
    {
        if (optionViews == null || optionIndex < 0 || optionIndex >= optionViews.Length)
        {
            return;
        }

        OptionButtonView view = optionViews[optionIndex];
        view.Button.interactable = false;
        view.CanvasGroup.alpha = 0.35f;
        view.Background.color = ButtonDimColor;
    }

    private void SetText(TMP_Text target, string value)
    {
        if (target != null)
        {
            target.text = value;
        }
    }

    private void CompleteLevel()
    {
        int earnedCoins = correctAnswers * RewardPerCorrectAnswer;
        if (!rewardGranted)
        {
            walletCoins += earnedCoins;
            rewardGranted = true;
            PersistWallet();
        }

        int bestScore = Mathf.Max(SaveSystem.LoadHighScore(), correctAnswers * RewardPerCorrectAnswer);
        SaveSystem.SaveHighScore(correctAnswers * RewardPerCorrectAnswer);

        if (GameManager.Instance != null && correctAnswers == questions.Count && PlayerPrefs.GetInt(PerfectStarKey, 0) == 0)
        {
            GameManager.Instance.AddStars(1);
            PlayerPrefs.SetInt(PerfectStarKey, 1);
            PlayerPrefs.Save();
        }

        UpdateMetaUi();

        SetText(completeTitleText, correctAnswers == questions.Count ? "Level 1 Cleared" : "Stage Complete");
        SetText(completeBodyText, $"You answered {correctAnswers} of {questions.Count} correctly and earned {earnedCoins} coins.");
        SetText(completeBestText, $"Best reward record: {bestScore} coins");
        SetOverlayVisible(completeOverlayGroup, true);
    }

    private void PersistWallet()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.coins = walletCoins;
            GameManager.Instance.SaveMeta();
        }
    }

    private IEnumerator Pulse(RectTransform target, float targetScale, float duration)
    {
        if (target == null)
        {
            yield break;
        }

        Vector3 originalScale = Vector3.one;
        Vector3 expandedScale = new Vector3(targetScale, targetScale, 1f);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            target.localScale = Vector3.Lerp(originalScale, expandedScale, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            target.localScale = Vector3.Lerp(expandedScale, originalScale, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        target.localScale = originalScale;
    }

    private void SetOverlayVisible(CanvasGroup group, bool visible)
    {
        if (group == null)
        {
            return;
        }

        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition)
    {
        GameObject rectObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = rectObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.localScale = Vector3.one;
        return rect;
    }

    private Image CreateImage(string name, Transform parent, Sprite sprite, Color color, bool sliced)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.type = sliced && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        return image;
    }

    private TMP_Text CreateText(string name, Transform parent, string value, float fontSize, FontStyles style, Color color, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = uiFont;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.enableAutoSizing = false;
        text.raycastTarget = false;
        text.margin = new Vector4(8f, 6f, 8f, 6f);
        return text;
    }

    private Image EnsureButtonGraphic(RectTransform rectTransform)
    {
        Image image = rectTransform.GetComponent<Image>();
        if (image == null)
        {
            image = rectTransform.gameObject.AddComponent<Image>();
        }

        image.color = new Color(1f, 1f, 1f, 0.001f);
        image.raycastTarget = true;
        return image;
    }

    private Button CreateIconButton(Transform parent, string name, Sprite iconSprite, Vector2 size, Vector2 anchoredPosition)
    {
        RectTransform root = CreateRect(name, parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), anchoredPosition);
        root.sizeDelta = size;

        Image hitBox = CreateImage("HitBox", root, null, new Color(1f, 1f, 1f, 0.02f), false);
        StretchToParent(hitBox.rectTransform);

        Image hitGraphic = EnsureButtonGraphic(root);
        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hitGraphic;

        Image icon = CreateImage("Icon", root, iconSprite, Color.white, false);
        icon.preserveAspect = true;
        StretchToParent(icon.rectTransform, 14f);

        return button;
    }

    private void StretchToParent(RectTransform rectTransform, float padding = 0f)
    {
        rectTransform.anchorMin = new Vector2(0f, 0f);
        rectTransform.anchorMax = new Vector2(1f, 1f);
        rectTransform.offsetMin = new Vector2(padding, padding);
        rectTransform.offsetMax = new Vector2(-padding, -padding);
    }
}

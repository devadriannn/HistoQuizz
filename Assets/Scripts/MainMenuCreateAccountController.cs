using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuCreateAccountController : MonoBehaviour
{
    private const string OverlayName = "CreateAccountOverlay";
    private const string PlayerNameKey = "PlayerName";
    private const string PlayerAgeKey = "PlayerAge";
    private const int MinimumAge = 5;
    private const int MaximumAge = 100;

    private Canvas menuCanvas;
    private GameObject overlayRoot;
    private InputField nameInput;
    private Dropdown ageDropdown;
    private Text statusText;
    private Font uiFont;

    private Sprite roundedSprite;

    private void Start()
    {
        ResolveCanvas();
        ResolveFont();
    }

    public void OpenCreateAccountPanel()
    {
        ResolveCanvas();
        ResolveFont();

        if (menuCanvas == null)
        {
            Debug.LogWarning("MainMenuCreateAccountController could not find MenuCanvas.");
            return;
        }

        RebuildOverlay();
        PopulateSavedValues();

        overlayRoot.SetActive(true);
        statusText.text = string.Empty;

        nameInput.Select();
        nameInput.ActivateInputField();
    }

    public void CloseCreateAccountPanel()
    {
        if (overlayRoot != null)
        {
            overlayRoot.SetActive(false);
        }
    }

    public void ConfirmAccount()
    {
        if (nameInput == null || ageDropdown == null)
        {
            return;
        }

        string playerName = nameInput.text.Trim();
        if (string.IsNullOrEmpty(playerName))
        {
            SetStatus("Please enter your name.", new Color(0.72f, 0.12f, 0.16f));
            nameInput.Select();
            nameInput.ActivateInputField();
            return;
        }

        if (ageDropdown.value <= 0)
        {
            SetStatus("Please select your age.", new Color(0.72f, 0.12f, 0.16f));
            return;
        }

        int playerAge;
        if (!int.TryParse(ageDropdown.options[ageDropdown.value].text, out playerAge))
        {
            SetStatus("Please select a valid age.", new Color(0.72f, 0.12f, 0.16f));
            return;
        }

        PlayerPrefs.SetString(PlayerNameKey, playerName);
        PlayerPrefs.SetInt(PlayerAgeKey, playerAge);
        PlayerPrefs.Save();

        CloseCreateAccountPanel();
    }

    private void ResolveCanvas()
    {
        if (menuCanvas != null)
        {
            return;
        }

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            if (canvas.name == "MenuCanvas")
            {
                menuCanvas = canvas;
                return;
            }
        }

        if (canvases.Length > 0)
        {
            menuCanvas = canvases[0];
        }
    }

    private void ResolveFont()
    {
        if (uiFont != null)
        {
            return;
        }

        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (uiFont == null)
        {
            uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Tahoma" }, 18);
        }
    }

    private void RebuildOverlay()
    {
        if (overlayRoot != null)
        {
            Destroy(overlayRoot);
            overlayRoot = null;
        }

        Transform existing = menuCanvas.transform.Find(OverlayName);
        if (existing != null)
        {
            Destroy(existing.gameObject);
        }

        BuildOverlay();
    }

    private void BuildOverlay()
    {
        roundedSprite = CreateRoundedSprite(64, 64, 14);

        overlayRoot = CreateUiObject(OverlayName, menuCanvas.transform);
        RectTransform overlayRect = overlayRoot.GetComponent<RectTransform>();
        StretchToParent(overlayRect);

        Image blocker = overlayRoot.AddComponent<Image>();
        blocker.color = new Color(0f, 0f, 0f, 0.58f);
        blocker.raycastTarget = true;

        GameObject panelShadow = CreateUiObject("PanelShadow", overlayRoot.transform);
        RectTransform shadowRect = panelShadow.GetComponent<RectTransform>();
        shadowRect.anchorMin = new Vector2(0.5f, 0.5f);
        shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
        shadowRect.pivot = new Vector2(0.5f, 0.5f);
        shadowRect.sizeDelta = new Vector2(620f, 700f);
        shadowRect.anchoredPosition = new Vector2(10f, -10f);

        Image shadowImage = panelShadow.AddComponent<Image>();
        shadowImage.sprite = roundedSprite;
        shadowImage.type = Image.Type.Sliced;
        shadowImage.color = new Color(0.1f, 0.05f, 0.02f, 0.5f);

        GameObject panel = CreateUiObject("Panel", overlayRoot.transform);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(620f, 700f);

        Image panelImage = panel.AddComponent<Image>();
        panelImage.sprite = roundedSprite;
        panelImage.type = Image.Type.Sliced;
        panelImage.color = new Color(0.86f, 0.86f, 0.89f, 0.98f);
        Outline panelOutline = panel.AddComponent<Outline>();
        panelOutline.effectColor = new Color(0.18f, 0.15f, 0.18f, 0.9f);
        panelOutline.effectDistance = new Vector2(2f, -2f);

        CreateTextElement(
            "Title",
            panel.transform,
            "Create Account",
            46,
            FontStyle.Bold,
            new Color(0.11f, 0.08f, 0.08f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -48f),
            new Vector2(520f, 60f),
            TextAnchor.MiddleCenter);

        CreateTextElement(
            "Subtitle",
            panel.transform,
            "Enter your details before you start playing.",
            22,
            FontStyle.Normal,
            new Color(0.22f, 0.19f, 0.2f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -102f),
            new Vector2(520f, 40f),
            TextAnchor.MiddleCenter);

        CreateTextElement(
            "NameLabel",
            panel.transform,
            "Name",
            26,
            FontStyle.Bold,
            new Color(0.12f, 0.1f, 0.1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(52f, -164f),
            new Vector2(220f, 34f),
            TextAnchor.MiddleLeft);

        nameInput = CreateInputField(
            "NameInput",
            panel.transform,
            "Type your name",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(52f, -206f),
            new Vector2(516f, 78f));
        nameInput.characterLimit = 24;

        CreateTextElement(
            "AgeLabel",
            panel.transform,
            "Age",
            26,
            FontStyle.Bold,
            new Color(0.12f, 0.1f, 0.1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(52f, -320f),
            new Vector2(220f, 34f),
            TextAnchor.MiddleLeft);

        ageDropdown = CreateAgeDropdown(
            "AgeDropdown",
            panel.transform,
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(52f, -362f),
            new Vector2(516f, 78f));

        statusText = CreateTextElement(
            "StatusText",
            panel.transform,
            string.Empty,
            22,
            FontStyle.Normal,
            new Color(0.72f, 0.12f, 0.16f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 132f),
            new Vector2(520f, 40f),
            TextAnchor.MiddleCenter);

        Button cancelButton = CreateButton(
            "CancelButton",
            panel.transform,
            "Cancel",
            new Color(0.97f, 0.97f, 0.98f),
            new Color(0.12f, 0.1f, 0.1f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(-118f, 48f),
            new Vector2(200f, 72f));
        cancelButton.onClick.AddListener(CloseCreateAccountPanel);

        Button confirmButton = CreateButton(
            "ConfirmButton",
            panel.transform,
            "Confirm",
            new Color(0.22f, 0.24f, 0.31f),
            new Color(1f, 1f, 1f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(118f, 48f),
            new Vector2(200f, 72f));
        confirmButton.onClick.AddListener(ConfirmAccount);

        overlayRoot.SetActive(false);
    }

    private void PopulateSavedValues()
    {
        if (nameInput == null || ageDropdown == null)
        {
            return;
        }

        nameInput.text = PlayerPrefs.GetString(PlayerNameKey, string.Empty);

        int savedAge = PlayerPrefs.GetInt(PlayerAgeKey, 0);
        ageDropdown.value = 0;

        if (savedAge >= MinimumAge && savedAge <= MaximumAge)
        {
            string ageText = savedAge.ToString();
            for (int i = 1; i < ageDropdown.options.Count; i++)
            {
                if (ageDropdown.options[i].text == ageText)
                {
                    ageDropdown.value = i;
                    break;
                }
            }
        }

        ageDropdown.RefreshShownValue();
    }

    private void SetStatus(string message, Color color)
    {
        if (statusText == null)
        {
            return;
        }

        statusText.text = message;
        statusText.color = color;
    }

    private InputField CreateInputField(
        string objectName,
        Transform parent,
        string placeholderText,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size)
    {
        GameObject inputObject = CreateUiObject(objectName, parent);
        RectTransform inputRect = inputObject.GetComponent<RectTransform>();
        inputRect.anchorMin = anchorMin;
        inputRect.anchorMax = anchorMax;
        inputRect.pivot = pivot;
        inputRect.anchoredPosition = anchoredPosition;
        inputRect.sizeDelta = size;

        Image background = inputObject.AddComponent<Image>();
        background.sprite = roundedSprite;
        background.type = Image.Type.Sliced;
        background.color = new Color(0.98f, 0.98f, 0.99f, 1f);
        Outline outline = inputObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.36f, 0.32f, 0.3f, 0.75f);
        outline.effectDistance = new Vector2(1f, -1f);

        InputField inputField = inputObject.AddComponent<InputField>();
        inputField.targetGraphic = background;
        inputField.transition = Selectable.Transition.ColorTint;
        inputField.colors = CreateColorBlock(
            new Color(1f, 1f, 1f, 1f),
            new Color(0.98f, 0.97f, 0.95f, 1f),
            new Color(0.93f, 0.92f, 0.9f, 1f));
        inputField.lineType = InputField.LineType.SingleLine;
        inputField.contentType = InputField.ContentType.Standard;
        inputField.selectionColor = new Color(0.96f, 0.73f, 0.36f, 0.45f);
        inputField.customCaretColor = true;
        inputField.caretColor = new Color(0.12f, 0.1f, 0.1f);

        Text placeholder = CreateTextElement(
            "Placeholder",
            inputObject.transform,
            placeholderText,
            24,
            FontStyle.Italic,
            new Color(0.48f, 0.46f, 0.46f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleLeft);
        SetOffsets(placeholder.rectTransform, 22f, 18f, 14f, 14f);

        Text inputText = CreateTextElement(
            "Text",
            inputObject.transform,
            string.Empty,
            26,
            FontStyle.Normal,
            new Color(0.1f, 0.08f, 0.08f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleLeft);
        SetOffsets(inputText.rectTransform, 22f, 18f, 14f, 14f);
        inputText.supportRichText = false;

        inputField.placeholder = placeholder;
        inputField.textComponent = inputText;

        return inputField;
    }

    private Dropdown CreateAgeDropdown(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size)
    {
        GameObject dropdownObject = CreateUiObject(objectName, parent);
        RectTransform dropdownRect = dropdownObject.GetComponent<RectTransform>();
        dropdownRect.anchorMin = anchorMin;
        dropdownRect.anchorMax = anchorMax;
        dropdownRect.pivot = pivot;
        dropdownRect.anchoredPosition = anchoredPosition;
        dropdownRect.sizeDelta = size;

        Image background = dropdownObject.AddComponent<Image>();
        background.sprite = roundedSprite;
        background.type = Image.Type.Sliced;
        background.color = new Color(0.98f, 0.98f, 0.99f, 1f);
        Outline outline = dropdownObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.36f, 0.32f, 0.3f, 0.75f);
        outline.effectDistance = new Vector2(1f, -1f);

        Dropdown dropdown = dropdownObject.AddComponent<Dropdown>();
        dropdown.targetGraphic = background;
        dropdown.transition = Selectable.Transition.ColorTint;
        dropdown.colors = CreateColorBlock(
            new Color(1f, 1f, 1f, 1f),
            new Color(0.98f, 0.97f, 0.95f, 1f),
            new Color(0.93f, 0.92f, 0.9f, 1f));

        Text caption = CreateTextElement(
            "Label",
            dropdownObject.transform,
            "Select age",
            26,
            FontStyle.Normal,
            new Color(0.12f, 0.1f, 0.1f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleLeft);
        SetOffsets(caption.rectTransform, 22f, 60f, 14f, 14f);

        Text arrow = CreateTextElement(
            "Arrow",
            dropdownObject.transform,
            "v",
            28,
            FontStyle.Bold,
            new Color(0.18f, 0.16f, 0.16f),
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(-26f, 0f),
            new Vector2(28f, 28f),
            TextAnchor.MiddleCenter);

        GameObject templateObject = CreateUiObject("Template", dropdownObject.transform);
        RectTransform templateRect = templateObject.GetComponent<RectTransform>();
        templateRect.anchorMin = new Vector2(0f, 0f);
        templateRect.anchorMax = new Vector2(1f, 0f);
        templateRect.pivot = new Vector2(0.5f, 1f);
        templateRect.anchoredPosition = new Vector2(0f, -6f);
        templateRect.sizeDelta = new Vector2(0f, 300f);

        Image templateImage = templateObject.AddComponent<Image>();
        templateImage.sprite = roundedSprite;
        templateImage.type = Image.Type.Sliced;
        templateImage.color = new Color(0.97f, 0.97f, 0.98f, 1f);
        ScrollRect scrollRect = templateObject.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 16f;
        templateObject.SetActive(false);

        GameObject viewportObject = CreateUiObject("Viewport", templateObject.transform);
        RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
        StretchToParent(viewportRect);

        Image viewportImage = viewportObject.AddComponent<Image>();
        viewportImage.color = new Color(1f, 1f, 1f, 0.02f);
        Mask viewportMask = viewportObject.AddComponent<Mask>();
        viewportMask.showMaskGraphic = false;

        GameObject contentObject = CreateUiObject("Content", viewportObject.transform);
        RectTransform contentRect = contentObject.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup layoutGroup = contentObject.AddComponent<VerticalLayoutGroup>();
        layoutGroup.childControlHeight = false;
        layoutGroup.childForceExpandHeight = false;
        layoutGroup.childControlWidth = true;
        layoutGroup.childForceExpandWidth = true;
        layoutGroup.spacing = 2f;

        ContentSizeFitter contentSizeFitter = contentObject.AddComponent<ContentSizeFitter>();
        contentSizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject itemObject = CreateUiObject("Item", contentObject.transform);
        RectTransform itemRect = itemObject.GetComponent<RectTransform>();
        itemRect.sizeDelta = new Vector2(0f, 52f);

        Image itemBackground = itemObject.AddComponent<Image>();
        itemBackground.color = new Color(0.97f, 0.96f, 0.94f, 1f);
        Toggle itemToggle = itemObject.AddComponent<Toggle>();
        itemToggle.targetGraphic = itemBackground;

        GameObject checkmarkObject = CreateUiObject("Item Checkmark", itemObject.transform);
        RectTransform checkmarkRect = checkmarkObject.GetComponent<RectTransform>();
        checkmarkRect.anchorMin = new Vector2(0f, 0.5f);
        checkmarkRect.anchorMax = new Vector2(0f, 0.5f);
        checkmarkRect.pivot = new Vector2(0f, 0.5f);
        checkmarkRect.anchoredPosition = new Vector2(16f, 0f);
        checkmarkRect.sizeDelta = new Vector2(28f, 28f);

        Text checkmark = CreateTextElement(
            "CheckmarkText",
            checkmarkObject.transform,
            "v",
            22,
            FontStyle.Bold,
            new Color(0.94f, 0.57f, 0.18f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleCenter);
        itemToggle.graphic = checkmark;

        Text itemLabel = CreateTextElement(
            "Item Label",
            itemObject.transform,
            "Option",
            24,
            FontStyle.Normal,
            new Color(0.12f, 0.1f, 0.1f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleLeft);
        SetOffsets(itemLabel.rectTransform, 56f, 16f, 0f, 0f);

        scrollRect.viewport = viewportRect;
        scrollRect.content = contentRect;

        dropdown.template = templateRect;
        dropdown.captionText = caption;
        dropdown.itemText = itemLabel;

        List<Dropdown.OptionData> options = new List<Dropdown.OptionData>
        {
            new Dropdown.OptionData("Select age")
        };

        for (int age = MinimumAge; age <= MaximumAge; age++)
        {
            options.Add(new Dropdown.OptionData(age.ToString()));
        }

        dropdown.options = options;
        dropdown.value = 0;
        dropdown.RefreshShownValue();

        return dropdown;
    }

    private Button CreateButton(
        string objectName,
        Transform parent,
        string label,
        Color backgroundColor,
        Color labelColor,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size)
    {
        GameObject buttonObject = CreateUiObject(objectName, parent);
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = anchorMin;
        buttonRect.anchorMax = anchorMax;
        buttonRect.pivot = pivot;
        buttonRect.anchoredPosition = anchoredPosition;
        buttonRect.sizeDelta = size;

        Image background = buttonObject.AddComponent<Image>();
        background.sprite = roundedSprite;
        background.type = Image.Type.Sliced;
        background.color = backgroundColor;

        Outline outline = buttonObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.16f, 0.12f, 0.1f, 0.65f);
        outline.effectDistance = new Vector2(1f, -1f);

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = CreateColorBlock(
            backgroundColor,
            Color.Lerp(backgroundColor, Color.white, 0.06f),
            Color.Lerp(backgroundColor, Color.black, 0.12f));

        CreateTextElement(
            "Label",
            buttonObject.transform,
            label,
            26,
            FontStyle.Bold,
            labelColor,
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleCenter);

        return button;
    }

    private Text CreateTextElement(
        string objectName,
        Transform parent,
        string content,
        int fontSize,
        FontStyle fontStyle,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        TextAnchor alignment)
    {
        GameObject textObject = CreateUiObject(objectName, parent);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = anchorMin;
        textRect.anchorMax = anchorMax;
        textRect.pivot = pivot;
        textRect.anchoredPosition = anchoredPosition;
        textRect.sizeDelta = size;

        Text text = textObject.AddComponent<Text>();
        text.text = content;
        text.font = uiFont;
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;

        return text;
    }

    private GameObject CreateUiObject(string objectName, Transform parent)
    {
        GameObject uiObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer));
        uiObject.transform.SetParent(parent, false);
        return uiObject;
    }

    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
    }

    private static void SetOffsets(RectTransform rectTransform, float left, float right, float top, float bottom)
    {
        rectTransform.offsetMin = new Vector2(left, bottom);
        rectTransform.offsetMax = new Vector2(-right, -top);
    }

    private static ColorBlock CreateColorBlock(Color normal, Color highlighted, Color pressed)
    {
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = normal;
        colors.highlightedColor = highlighted;
        colors.pressedColor = pressed;
        colors.selectedColor = highlighted;
        colors.disabledColor = new Color(normal.r, normal.g, normal.b, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        return colors;
    }

    private static Sprite CreateRoundedSprite(int width, int height, int radius)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "RuntimeRoundedSprite";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[width * height];
        Color32 fill = new Color32(255, 255, 255, 255);
        Color32 clear = new Color32(255, 255, 255, 0);

        float innerLeft = radius;
        float innerRight = width - radius - 1;
        float innerBottom = radius;
        float innerTop = height - radius - 1;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool inside = x >= innerLeft && x <= innerRight;
                inside |= y >= innerBottom && y <= innerTop;

                if (!inside)
                {
                    float cornerX = x < innerLeft ? innerLeft : innerRight;
                    float cornerY = y < innerBottom ? innerBottom : innerTop;
                    float deltaX = x - cornerX;
                    float deltaY = y - cornerY;
                    inside = (deltaX * deltaX) + (deltaY * deltaY) <= radius * radius;
                }

                pixels[y * width + x] = inside ? fill : clear;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
    }
}

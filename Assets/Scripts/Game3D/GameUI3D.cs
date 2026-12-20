using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Builds every screen of the 3D version in code: the HUD (stat bars, day, objective, prompt),
// the event card, the character select screen and the ending screen.
// It reuses the original EventCardUI, CharacterSelectUI and StatBarUI scripts.
public class GameUI3D
{
    public static readonly Color Cream = new Color(0.96f, 0.94f, 0.9f, 0.97f);
    public static readonly Color Dark = new Color(0.17f, 0.18f, 0.23f);
    public static readonly Color ButtonBlue = new Color(0.30f, 0.43f, 0.96f);   // (old style, kept for reference)
    public static readonly Color ButtonFace = new Color(0.995f, 0.985f, 0.96f);
    public const string GainHex = "#1B8F5A";   // dark green, readable on the light buttons
    public const string LossHex = "#C62828";   // dark red

    // Light "paper" button: cream face, dark border, soft drop shadow, warm highlight on hover
    public static void StyleButton(Button btn, Color textColor)
    {
        var img = btn.GetComponent<Image>();
        img.color = ButtonFace;

        var shadow = btn.GetComponent<Shadow>();
        if (shadow == null || shadow is Outline) shadow = btn.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
        shadow.effectDistance = new Vector2(0f, -5f);

        var outline = btn.GetComponent<Outline>();
        if (outline == null) outline = btn.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.17f, 0.18f, 0.23f, 0.85f);
        outline.effectDistance = new Vector2(2f, -2f);

        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.92f, 0.74f);
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.9f, 0.8f, 0.6f);
        colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.6f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;

        var label = btn.GetComponentInChildren<TMP_Text>();
        if (label != null) label.color = textColor;
    }

    public Canvas canvas;
    public GameObject hudRoot;
    public TMP_Text dayText;
    public StatBarUI moneyBar, energyBar, gradeBar, moodBar;
    public GameObject objectiveRoot;
    public TMP_Text objectiveText;
    public GameObject promptRoot;
    public TMP_Text promptText;
    public Button skipButton;
    public TMP_Text skipLabel;
    public TMP_Text bannerText;
    public TMP_Text toastText;

    public EventCardUI cardUI;
    public CampusInteractionUI interactionUI;
    public CharacterSelectUI characterUI;
    public AppearanceUI appearanceUI;
    public PhoneUI phone;
    public CampusMinimap minimap;
    public Button phoneButton;
    public GameObject phoneBadge;
    public TMP_Text phoneBadgeText;
    public TMP_Text scooterHud;
    public TMP_Text weatherHud;
    public GameObject achievementRoot;
    public TMP_Text achievementText;

    public GameObject endingPanel;
    public TMP_Text endingTitle, endingBody, leaderboardText;
    public Button restartButton;

    Button buttonTemplate;

    public static GameUI3D Build()
    {
        var ui = new GameUI3D();
        ui.BuildAll();
        return ui;
    }

    void BuildAll()
    {
        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = canvasGo.transform;

        // button template (kept under an inactive holder so copies come out active)
        var holder = new GameObject("Templates", typeof(RectTransform));
        holder.transform.SetParent(root, false);
        holder.SetActive(false);
        buttonTemplate = MakeButton(holder.transform, "Button");

        BuildHud(root);
        minimap = CampusMinimap.Build(hudRoot.transform);
        BuildCard(root);
        interactionUI = CampusInteractionUI.Build(root);
        BuildCharacterSelect(root);
        appearanceUI = AppearanceUI.Build(root, buttonTemplate);
        phone = PhoneUI.Build(root);
        BuildEnding(root);

        bannerText = Text(root, "Banner", "", 120f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        PlaceAt(bannerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1200f, 200f));
        bannerText.outlineWidth = 0.2f;
        bannerText.outlineColor = new Color32(0, 0, 0, 200);
        bannerText.gameObject.SetActive(false);

        toastText = Text(root, "Toast", "", 40f, new Color(1f, 0.9f, 0.4f), TextAlignmentOptions.Center, FontStyles.Bold);
        PlaceAt(toastText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1400f, 80f));
        toastText.outlineWidth = 0.25f;
        toastText.outlineColor = new Color32(0, 0, 0, 255);
        toastText.gameObject.SetActive(false);

        // "Achievement unlocked!" popup (top middle)
        var ach = Panel(root, "Achievement", new Color(0.1f, 0.11f, 0.15f, 0.92f));
        var art = ach.rectTransform;
        art.anchorMin = art.anchorMax = new Vector2(1f, 1f);     // top right: never covers the ending title
        art.pivot = new Vector2(1f, 1f);
        art.sizeDelta = new Vector2(560f, 136f);
        art.anchoredPosition = new Vector2(-24f, -80f);
        ach.raycastTarget = false;
        var stripe = Panel(ach.transform, "Stripe", new Color(1f, 0.78f, 0.2f));
        var sr = stripe.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(0f, 1f);
        sr.pivot = new Vector2(0f, 0.5f);
        sr.sizeDelta = new Vector2(12f, 0f);
        sr.anchoredPosition = Vector2.zero;
        stripe.raycastTarget = false;
        achievementText = Text(ach.transform, "Text", "", 30f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Stretch(achievementText.rectTransform, 34f, 10f);
        achievementText.richText = true;
        achievementRoot = ach.gameObject;
        achievementRoot.SetActive(false);
    }

    // ------------------------------------------------------------------ HUD

    void BuildHud(Transform root)
    {
        hudRoot = new GameObject("HUD", typeof(RectTransform));
        hudRoot.transform.SetParent(root, false);
        Stretch((RectTransform)hudRoot.transform);

        // top bar
        var top = Panel(hudRoot.transform, "TopBar", new Color(0f, 0f, 0f, 0.5f));
        var trt = top.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.sizeDelta = new Vector2(0f, 64f);
        trt.anchoredPosition = Vector2.zero;

        dayText = Text(top.transform, "DayText", "", 32f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        var drt = dayText.rectTransform;
        drt.anchorMin = new Vector2(0f, 1f);
        drt.anchorMax = new Vector2(1f, 1f);
        drt.pivot = new Vector2(0.5f, 1f);
        drt.sizeDelta = new Vector2(0f, 50f);
        drt.anchoredPosition = new Vector2(0f, -8f);

        var dock = new GameObject("Bottom Right HUD", typeof(RectTransform));
        dock.transform.SetParent(hudRoot.transform, false);
        var dockRect = (RectTransform)dock.transform;
        dockRect.anchorMin = dockRect.anchorMax = new Vector2(1f, 0f);
        dockRect.pivot = new Vector2(1f, 0f);
        dockRect.sizeDelta = new Vector2(420f, 0f);
        dockRect.anchoredPosition = new Vector2(-30f, 30f);
        VLayout(dock, 0, 14f);
        dock.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var bars = Panel(dock.transform, "Status Bars", new Color(0f, 0f, 0f, 0.62f));
        bars.raycastTarget = false;
        var grid = bars.gameObject.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.padding = new RectOffset(18, 18, 14, 14);
        grid.cellSize = new Vector2(184f, 46f);
        grid.spacing = new Vector2(16f, 12f);

        moneyBar = MakeBar(bars.transform, "Money", new Color(0.95f, 0.75f, 0.2f));
        energyBar = MakeBar(bars.transform, "Energy", new Color(0.3f, 0.8f, 0.4f));
        gradeBar = MakeBar(bars.transform, "Grade", new Color(0.35f, 0.6f, 0.95f));
        moodBar = MakeBar(bars.transform, "Mood", new Color(0.9f, 0.45f, 0.7f));

        // objective box (top left)
        var obj = Panel(hudRoot.transform, "Objective", new Color(0f, 0f, 0f, 0.55f));
        objectiveRoot = obj.gameObject;
        var ort = obj.rectTransform;
        ort.anchorMin = ort.anchorMax = new Vector2(0f, 1f);
        ort.pivot = new Vector2(0f, 1f);
        ort.sizeDelta = new Vector2(600f, 170f);
        ort.anchoredPosition = new Vector2(30f, -82f);
        objectiveText = Text(obj.transform, "Text", "", 28f, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        Stretch(objectiveText.rectTransform, 20f, 14f);
        objectiveText.richText = true;

        // interaction prompt (bottom middle)
        var prompt = Panel(hudRoot.transform, "Prompt", new Color(0f, 0f, 0f, 0.6f));
        promptRoot = prompt.gameObject;
        var prt = prompt.rectTransform;
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f);
        prt.pivot = new Vector2(0.5f, 0f);
        prt.sizeDelta = new Vector2(120f, 56f);
        prt.anchoredPosition = new Vector2(0f, 180f);
        promptText = Text(prompt.transform, "Text", "", 27f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(promptText.rectTransform, 16f, 6f);
        promptText.textWrappingMode = TextWrappingModes.NoWrap;
        promptText.overflowMode = TextOverflowModes.Truncate;
        promptText.richText = true;
        promptRoot.SetActive(false);

        // skip button (bottom right)
        skipButton = Object.Instantiate(buttonTemplate, dock.transform);
        skipButton.name = "SkipButton";
        Height(skipButton.gameObject, 120f);
        skipLabel = skipButton.GetComponentInChildren<TMP_Text>();
        skipLabel.richText = true;
        skipButton.gameObject.SetActive(false);

        // controls hint (bottom left)
        var help = Text(hudRoot.transform, "Controls",
            "WASD: move    Shift: run    Right mouse drag: camera    Scroll: zoom    E: interact    F: ride    B: e-bike    N: hide name    Tab: phone    M: map",
            21f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.BottomLeft, FontStyles.Normal);
        var hrt = help.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 0f);
        hrt.pivot = new Vector2(0f, 0f);
        hrt.sizeDelta = new Vector2(1420f, 40f);
        hrt.anchoredPosition = new Vector2(30f, 24f);
        help.outlineWidth = 0.2f;
        help.outlineColor = new Color32(0, 0, 0, 255);

        // phone button with an unread badge (bottom left, above the controls)
        phoneButton = Object.Instantiate(buttonTemplate, hudRoot.transform);
        phoneButton.name = "PhoneButton";
        var pbt = (RectTransform)phoneButton.transform;
        pbt.anchorMin = pbt.anchorMax = new Vector2(0f, 0f);
        pbt.pivot = new Vector2(0f, 0f);
        pbt.sizeDelta = new Vector2(210f, 80f);
        pbt.anchoredPosition = new Vector2(30f, 80f);
        phoneButton.GetComponentInChildren<TMP_Text>().text = "Phone  [Tab]";
        var badgeImg = Panel(phoneButton.transform, "Badge", new Color(0.92f, 0.15f, 0.15f));
        var brt = badgeImg.rectTransform;
        brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f);
        brt.pivot = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(40f, 40f);
        brt.anchoredPosition = new Vector2(-4f, -4f);
        badgeImg.raycastTarget = false;
        phoneBadgeText = Text(badgeImg.transform, "Count", "1", 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(phoneBadgeText.rectTransform);
        phoneBadge = badgeImg.gameObject;
        phoneBadge.SetActive(false);

        // scooter status (fuel), shown while you own one
        scooterHud = Text(hudRoot.transform, "ScooterHud", "", 26f, Color.white, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
        var srt2 = scooterHud.rectTransform;
        srt2.anchorMin = srt2.anchorMax = new Vector2(0f, 0f);
        srt2.pivot = new Vector2(0f, 0f);
        srt2.sizeDelta = new Vector2(600f, 40f);
        srt2.anchoredPosition = new Vector2(260f, 100f);
        scooterHud.outlineWidth = 0.25f;
        scooterHud.outlineColor = new Color32(0, 0, 0, 255);
        scooterHud.richText = true;

        // today's weather (top left, under the objective box)
        weatherHud = Text(hudRoot.transform, "WeatherHud", "", 26f, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        var wrt = weatherHud.rectTransform;
        wrt.anchorMin = wrt.anchorMax = new Vector2(0f, 1f);
        wrt.pivot = new Vector2(0f, 1f);
        wrt.sizeDelta = new Vector2(760f, 40f);
        wrt.anchoredPosition = new Vector2(34f, -262f);
        weatherHud.outlineWidth = 0.25f;
        weatherHud.outlineColor = new Color32(0, 0, 0, 255);
        weatherHud.richText = true;

        hudRoot.SetActive(false);
    }

    StatBarUI MakeBar(Transform parent, string statName, Color fill)
    {
        var go = new GameObject(statName + "Bar", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var label = Text(go.transform, "Label", statName, 22f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        var lrt = label.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0.5f);
        lrt.anchorMax = new Vector2(1f, 1f);
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;

        var sliderGo = new GameObject("Slider", typeof(RectTransform));
        sliderGo.transform.SetParent(go.transform, false);
        var srt = (RectTransform)sliderGo.transform;
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(1f, 0.25f);
        srt.offsetMin = Vector2.zero;
        srt.offsetMax = Vector2.zero;

        var bg = Panel(sliderGo.transform, "Background", new Color(1f, 1f, 1f, 0.18f));
        Stretch(bg.rectTransform);

        var area = new GameObject("Fill Area", typeof(RectTransform));
        area.transform.SetParent(sliderGo.transform, false);
        Stretch((RectTransform)area.transform);

        var fillImg = Panel(area.transform, "Fill", fill);
        fillImg.rectTransform.sizeDelta = Vector2.zero;

        var slider = sliderGo.AddComponent<Slider>();
        slider.fillRect = fillImg.rectTransform;
        slider.handleRect = null;
        slider.targetGraphic = null;
        slider.transition = Selectable.Transition.None;
        slider.interactable = false;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.value = 0f;

        var bar = go.AddComponent<StatBarUI>();
        bar.slider = slider;
        bar.label = label;
        bar.statName = statName;
        return bar;
    }

    // ------------------------------------------------------------------ event card

    void BuildCard(Transform root)
    {
        var panel = Panel(root, "EventCard", Cream);
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1400f, 580f);
        rt.anchoredPosition = new Vector2(0f, -60f);
        VLayout(panel.gameObject, 30, 15f);

        var title = Text(panel.transform, "Title", "", 50f, Dark, TextAlignmentOptions.Center, FontStyles.Bold);
        Height(title.gameObject, 70f);
        var body = Text(panel.transform, "Body", "", 34f, Dark, TextAlignmentOptions.Center, FontStyles.Normal);
        body.richText = true;
        Height(body.gameObject, 210f);

        var choices = new GameObject("Choices", typeof(RectTransform));
        choices.transform.SetParent(panel.transform, false);
        // a grid, so a card with many choices (e.g. work hours) wraps onto two rows instead of shrinking its text
        var grid = choices.AddComponent<GridLayoutGroup>();
        grid.spacing = new Vector2(15f, 15f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.childAlignment = TextAnchor.UpperCenter;
        Height(choices, 170f);

        cardUI = panel.gameObject.AddComponent<EventCardUI>();
        cardUI.titleText = title;
        cardUI.bodyText = body;
        cardUI.choiceContainer = choices.transform;
        cardUI.choiceButtonPrefab = buttonTemplate;
        cardUI.cardRect = rt;
        cardUI.cardBaseHeight = 580f;
        cardUI.choiceAreaWidth = 1400f - 60f;
        cardUI.gainColor = GainHex;   // the buttons are light now, so use the dark preview colours
        cardUI.lossColor = LossHex;
        panel.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ character select

    void BuildCharacterSelect(Transform root)
    {
        var overlay = Panel(root, "CharacterSelect", Color.clear);
        Stretch(overlay.rectTransform);

        Color navy = new Color(0.06f, 0.13f, 0.17f);
        Color ivory = new Color(0.97f, 0.95f, 0.90f);
        Color pale = new Color(0.75f, 0.83f, 0.83f);

        var hero = Panel(overlay.transform, "CampusTitle", new Color(navy.r, navy.g, navy.b, 0.88f));
        Frame(hero.rectTransform, 0.045f, 0.69f, 0.52f, 0.91f);
        var location = Text(hero.transform, "Location", "NATIONAL CHUNG CHENG UNIVERSITY",
            24f, pale, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Frame(location.rectTransform, 0.055f, 0.66f, 0.95f, 0.90f);
        var title = Text(hero.transform, "Title", "Campus Life", 64f, ivory,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Frame(title.rectTransform, 0.055f, 0.12f, 0.95f, 0.65f);

        var panel = Panel(overlay.transform, "ProfilePanel", navy);
        Frame(panel.rectTransform, 0f, 0f, 1f, 0.48f);
        var divider = Panel(panel.transform, "Divider", new Color(0.38f, 0.75f, 0.66f));
        Frame(divider.rectTransform, 0f, 0.989f, 1f, 1f);

        var heading = Text(panel.transform, "Heading", "Choose your character", 40f, ivory,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Frame(heading.rectTransform, 0.045f, 0.79f, 0.59f, 0.96f);
        var nameLabel = Text(panel.transform, "NameLabel", "PLAYER NAME", 22f, pale,
            TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        Frame(nameLabel.rectTransform, 0.59f, 0.79f, 0.748f, 0.96f);
        var input = MakeInputField(panel.transform);
        input.GetComponent<Image>().color = ivory;
        Frame((RectTransform)input.transform, 0.763f, 0.81f, 0.955f, 0.935f);

        var buttons = new GameObject("Profiles", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        buttons.transform.SetParent(panel.transform, false);
        Frame((RectTransform)buttons.transform, 0.045f, 0.08f, 0.955f, 0.77f);
        var layout = buttons.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 22f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;

        characterUI = overlay.gameObject.AddComponent<CharacterSelectUI>();
        characterUI.buttonContainer = buttons.transform;
        characterUI.buttonPrefab = buttonTemplate;
        characterUI.nameInput = input;
        characterUI.styleProfileButton = StyleProfileCard;
        overlay.gameObject.SetActive(false);
    }

    static void StyleProfileCard(Button button, CharacterProfile profile)
    {
        Color accent;
        string detail;
        switch (profile.id)
        {
            case "commuter":
                accent = new Color(0.13f, 0.35f, 0.53f);
                detail = "Free meals at home. Bus fare and the commute cost extra energy.";
                break;
            case "worker":
                accent = new Color(0.51f, 0.28f, 0.12f);
                detail = "Choose a job and work to earn money: NT$" + profile.hourlyWage + " per hour.";
                break;
            default:
                accent = new Color(0.15f, 0.38f, 0.32f);
                detail = "Start with the most cash. Budget for every meal.";
                break;
        }

        button.GetComponent<Outline>().enabled = false;
        button.GetComponent<Image>().color = new Color(0.96f, 0.94f, 0.89f);
        var colors = button.colors;
        colors.highlightedColor = new Color(0.79f, 0.97f, 0.93f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.66f, 0.85f, 0.81f);
        button.colors = colors;

        var strip = Panel(button.transform, "Accent", accent);
        strip.raycastTarget = false;
        Frame(strip.rectTransform, 0f, 0.975f, 1f, 1f);

        var label = button.GetComponentInChildren<TMP_Text>();
        label.text = profile.displayName;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.fontSize = 39f;
        Frame(label.rectTransform, 0.075f, 0.70f, 0.925f, 0.92f);

        var balance = Text(button.transform, "StartingCash", "NT$" + profile.money.ToString("N0") + " starting cash",
            26f, accent, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Frame(balance.rectTransform, 0.075f, 0.55f, 0.925f, 0.70f);

        var description = Text(button.transform, "ProfileDetail", detail, 27f, Dark,
            TextAlignmentOptions.TopLeft, FontStyles.Normal);
        Frame(description.rectTransform, 0.075f, 0.20f, 0.925f, 0.54f);
        // the longest description must still fit on a narrow window: let it shrink further, never spill out
        description.textWrappingMode = TextWrappingModes.Normal;   // wrap onto more lines instead of shrinking to one tiny line
        description.fontSizeMin = 16f;
        description.overflowMode = TextOverflowModes.Ellipsis;

        var next = Text(button.transform, "Action", "Customize  >", 25f, accent,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Frame(next.rectTransform, 0.075f, 0.05f, 0.925f, 0.19f);
    }

    static void Frame(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var text = rect.GetComponent<TMP_Text>();
        if (text == null) return;
        text.enableAutoSizing = true;
        text.fontSizeMin = text.fontSize * 0.6f;
        text.fontSizeMax = text.fontSize;
    }

    TMP_InputField MakeInputField(Transform parent)
    {
        var go = new GameObject("NameInput", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = Color.white;

        var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        area.transform.SetParent(go.transform, false);
        var art = (RectTransform)area.transform;
        Stretch(art, 14f, 6f);

        var placeholder = Text(area.transform, "Placeholder", "Player", 30f, new Color(0.55f, 0.55f, 0.6f), TextAlignmentOptions.MidlineLeft, FontStyles.Italic);
        Stretch(placeholder.rectTransform);
        var text = Text(area.transform, "Text", "", 30f, Dark, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Stretch(text.rectTransform);

        go.SetActive(false); // assign everything before the input field's OnEnable runs
        var input = go.AddComponent<TMP_InputField>();
        input.textViewport = art;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.characterLimit = 12;
        input.targetGraphic = go.GetComponent<Image>();
        go.SetActive(true);
        return input;
    }

    // ------------------------------------------------------------------ ending

    void BuildEnding(Transform root)
    {
        var overlay = Panel(root, "Ending", new Color(0f, 0f, 0f, 0.75f));
        Stretch(overlay.rectTransform);
        endingPanel = overlay.gameObject;

        var panel = Panel(overlay.transform, "Panel", Cream);
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1400f, 990f);
        VLayout(panel.gameObject, 32, 10f);

        endingTitle = Text(panel.transform, "Title", "", 52f, Dark, TextAlignmentOptions.Center, FontStyles.Bold);
        endingTitle.richText = true;
        Height(endingTitle.gameObject, 120f);
        endingBody = Text(panel.transform, "Body", "", 27f, Dark, TextAlignmentOptions.Center, FontStyles.Normal);
        endingBody.richText = true;
        Height(endingBody.gameObject, 470f);
        leaderboardText = Text(panel.transform, "Leaderboard", "", 23f, Dark, TextAlignmentOptions.Center, FontStyles.Normal);
        leaderboardText.richText = true;
        Height(leaderboardText.gameObject, 190f);

        var row = new GameObject("ButtonRow", typeof(RectTransform));
        row.transform.SetParent(panel.transform, false);
        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        Height(row, 100f);

        restartButton = Object.Instantiate(buttonTemplate, row.transform);
        restartButton.name = "RestartButton";
        Width(restartButton.gameObject, 420f);
        restartButton.GetComponentInChildren<TMP_Text>().text = "Play Again";

        endingPanel.SetActive(false);
    }

    // ------------------------------------------------------------------ helpers

    Button MakeButton(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(300f, 120f);
        var img = go.GetComponent<Image>();
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        go.GetComponent<LayoutElement>().minWidth = 80f;

        var label = Text(go.transform, "Text", "Button", 30f, Dark, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(label.rectTransform, 12f, 8f);
        label.richText = true;
        StyleButton(btn, Dark);
        return btn;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
                                       TextAlignmentOptions align, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        return t;
    }

    static Image Panel(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    static void PlaceAt(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    static void VLayout(GameObject go, int padding, float spacing)
    {
        var v = go.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(padding, padding, padding, padding);
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
    }

    static void Height(GameObject go, float h)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredHeight = h;
    }

    static void Width(GameObject go, float w)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredWidth = w;
    }
}

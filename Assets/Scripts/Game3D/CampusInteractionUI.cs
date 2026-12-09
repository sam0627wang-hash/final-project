using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CampusInteractionUI : MonoBehaviour
{
    static readonly Color NotebookPaper = new Color32(255, 253, 248, 255);
    static readonly Color NotebookInk = new Color32(35, 55, 44, 255);
    static readonly Color NotebookGreen = new Color32(49, 114, 78, 255);
    static readonly Color NotebookLine = new Color32(199, 214, 196, 255);
    static readonly Color NotebookRow = new Color32(237, 243, 234, 255);
    static readonly Color MenuPaper = new Color32(255, 244, 217, 255);
    static readonly Color MenuNavy = new Color32(39, 58, 98, 255);
    static readonly Color MenuRed = new Color32(196, 66, 46, 255);
    static readonly Color MenuInk = new Color32(63, 45, 29, 255);
    static readonly Color MenuLine = new Color32(213, 178, 128, 255);
    static readonly Color MenuRow = new Color32(255, 250, 240, 255);

    RectTransform card;
    float cardWidth;
    Texture2D cornerTexture;
    Sprite rounded;

    public static CampusInteractionUI Build(Transform parent)
    {
        var root = MakeRect(parent, "Campus Interactions");
        Stretch(root);
        root.gameObject.AddComponent<Image>().color = new Color32(16, 25, 21, 90);
        var ui = root.gameObject.AddComponent<CampusInteractionUI>();
        root.gameObject.SetActive(false);
        return ui;
    }

    public void ShowDialogue(CampusFriend friend, Action<Choice> onChosen)
    {
        var panel = OpenPanel("Dialogue", NotebookPaper, 970f);
        var layout = Vertical(panel, 36, 12f);
        layout.padding.top = 31;
        layout.padding.bottom = 22;

        var accent = Surface(panel, "Green header edge", NotebookGreen);
        accent.rectTransform.anchorMin = new Vector2(0f, 1f);
        accent.rectTransform.anchorMax = Vector2.one;
        accent.rectTransform.pivot = new Vector2(0.5f, 1f);
        accent.rectTransform.sizeDelta = new Vector2(0f, 7f);
        accent.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var heading = MakeRect(panel, "Speaker");
        Horizontal(heading, 17f);
        var identity = Surface(heading, "Speaker icon", NotebookRow, true);
        Size(identity.rectTransform, width: 74f, height: 74f);
        var icon = Label(identity.rectTransform, "Icon", "♪", 32f, NotebookGreen, TextAlignmentOptions.Center);
        Stretch(icon.rectTransform);

        var name = MakeRect(heading, "Identity");
        Size(name, flex: 1f);
        Vertical(name, 0, 1f);
        Label(name, "Role", DialogueRole(friend.role), 22f, NotebookGreen);
        Label(name, "Name", friend.name, 49f, NotebookInk, style: FontStyles.Bold);
        Label(heading, "Friendship", "好感度  <b>" + friend.friendship + " / 100</b>",
            24f, NotebookInk, TextAlignmentOptions.MidlineRight).richText = true;

        Size(Surface(panel, "Divider", NotebookLine).rectTransform, height: 2f);
        Label(panel, "Greeting", friend.Greeting(), 29f, NotebookInk);
        foreach (var option in friend.options)
        {
            var choice = option.choice;
            string detail = "好感 +" + option.friendship;
            int price = Price(choice);
            if (price > 0) detail += " · NT$" + price;
            int priceSuffix = choice.label.IndexOf(" (NT$", StringComparison.Ordinal);
            string label = priceSuffix < 0 ? choice.label : choice.label.Substring(0, priceSuffix);
            AddOption(panel, choice, label, detail, false, true, onChosen);
        }
        AddDismiss(panel, "晚點再聊", NotebookGreen, onChosen);
    }

    public void ShowMenu(string title, string category, string message, int balance, IReadOnlyList<Choice> options,
                         bool requireBalance, Action<Choice> onChosen)
    {
        var panel = OpenPanel("Food Menu", MenuPaper, 1200f);
        bool compact = panel.rect.width < 780f;
        if (compact)
            Vertical(panel, 0, 0f);
        else
            Horizontal(panel, 0f).childForceExpandHeight = true;

        var sign = Surface(panel, "Shop sign", MenuNavy).rectTransform;
        if (!compact) Size(sign, width: 415f);
        var signLayout = Vertical(sign, compact ? 22 : 33, 9f);
        signLayout.childAlignment = TextAnchor.MiddleLeft;
        var iconRow = MakeRect(sign, "Menu icon row");
        Horizontal(iconRow, 0f);
        var badge = Surface(iconRow, "Menu icon background", MenuPaper, true, 0.7f).rectTransform;
        Size(badge, width: 54f, height: 54f);
        var menuIcon = Label(badge, "Menu icon", "≡", 32f, MenuNavy, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(menuIcon.rectTransform);
        Label(sign, "Menu category", category, 23f, MenuPaper);
        Label(sign, "Shop name", title, compact ? 34f : 45f, MenuPaper, style: FontStyles.Bold);
        Label(sign, "Wallet balance", "錢包  <b>NT$" + balance + "</b>", 24f, MenuPaper).richText = true;

        var trim = Surface(sign, "Red sign edge", MenuRed).rectTransform;
        trim.anchorMin = Vector2.zero;
        trim.anchorMax = new Vector2(1f, 0f);
        trim.pivot = new Vector2(0.5f, 0f);
        trim.sizeDelta = new Vector2(0f, 9f);
        trim.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var list = MakeRect(panel, "Menu items");
        Size(list, flex: 1f);
        Vertical(list, 24, 10f);
        if (!string.IsNullOrEmpty(message))
            Label(list, "Menu description", message, 24f, MenuInk);

        bool purchasable = false;
        foreach (var choice in options)
        {
            int price = Price(choice);
            bool canOrder = !requireBalance || balance > price;
            purchasable |= canOrder;
            string detail = price > 0 ? "NT$" + price : "免費";
            AddOption(list, choice, choice.label, detail + "   +", true, canOrder, onChosen);
        }
        if (!purchasable)
            Label(list, "Insufficient balance", "目前的餘額不足以購買。", 23f, MenuInk);
        AddDismiss(list, "離開", MenuInk, onChosen);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
        if (card == null) return;
        card.gameObject.SetActive(false);
        Destroy(card.gameObject);
        card = null;
    }

    RectTransform OpenPanel(string name, Color paper, float width)
    {
        Hide();
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        var surface = Surface(transform, name, paper, true);
        card = surface.rectTransform;
        cardWidth = width;
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        ResizeCard();
        surface.gameObject.AddComponent<Mask>();
        var fit = surface.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return card;
    }

    void OnRectTransformDimensionsChange()
    {
        if (card != null) ResizeCard();
    }

    void ResizeCard()
    {
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
            Mathf.Min(cardWidth, ((RectTransform)transform).rect.width * 0.9f));
    }

    void AddOption(RectTransform parent, Choice choice, string label, string detail, bool menu, bool enabled, Action<Choice> onChosen)
    {
        Color ink = menu ? MenuInk : NotebookInk;
        var image = Surface(parent, "Choice: " + label, menu ? MenuRow : NotebookRow, true, 2.5f);
        image.raycastTarget = true;
        var outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = menu ? MenuLine : NotebookLine;
        outline.effectDistance = new Vector2(1.3f, 1.3f);
        var row = image.rectTransform;
        var layout = Horizontal(row, 18f);
        layout.padding = new RectOffset(18, 18, 9, 9);
        Size(row, height: 76f);

        var description = MakeRect(row, "Choice description");
        Size(description, flex: 1f);
        Vertical(description, 0, 1f);
        Label(description, "Label", label, 29f, ink, style: FontStyles.Bold);
        var effect = choice.effect;
        string effects = EffectText.Format(new Effect { energy = effect.energy, grade = effect.grade, mood = effect.mood },
            GameUI3D.GainHex, GameUI3D.LossHex);
        if (!string.IsNullOrEmpty(effects))
            Label(description, "Effects", effects, 18f, ink).richText = true;
        Label(row, menu ? "Price" : "Friendship", detail, 23f, ink, TextAlignmentOptions.MidlineRight);

        var button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = menu ? new Color32(255, 235, 190, 255) : new Color32(219, 239, 215, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(224, 222, 208, 255);
        button.colors = colors;
        button.interactable = enabled;
        button.onClick.AddListener(() => onChosen(choice));
    }

    static void AddDismiss(RectTransform parent, string text, Color ink, Action<Choice> onChosen)
    {
        var footer = MakeRect(parent, "Footer");
        var layout = Horizontal(footer, 0f);
        layout.childAlignment = TextAnchor.MiddleRight;
        Size(footer, height: 48f);
        var close = MakeRect(footer, "Dismiss");
        Size(close, width: 164f, height: 48f);
        var label = Label(close, "Dismiss label", text, 24f, ink, TextAlignmentOptions.MidlineRight);
        label.raycastTarget = true;
        Stretch(label.rectTransform);
        var button = close.gameObject.AddComponent<Button>();
        button.targetGraphic = label;
        var colors = button.colors;
        colors.highlightedColor = new Color32(148, 159, 144, 255);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        button.onClick.AddListener(() => onChosen(null));
    }

    static int Price(Choice c) => Mathf.Max(0, -c.effect.money);

    static string DialogueRole(string role)
    {
        switch (role)
        {
            case "Roommate": return "室友";
            case "Senior": return "學長姐";
            case "Classmate": return "同學";
            default: return role;
        }
    }

    Image Surface(Transform parent, string name, Color color, bool corners = false, float scale = 1f)
    {
        var image = MakeRect(parent, name).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (!corners) return image;

        if (rounded == null)
        {
            const int size = 48;
            const int radius = 19;
            cornerTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Interaction card corners",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, radius - Mathf.Min(x + 0.5f, size - x - 0.5f));
                float dy = Mathf.Max(0f, radius - Mathf.Min(y + 0.5f, size - y - 0.5f));
                byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy)));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            cornerTexture.SetPixels32(pixels);
            cornerTexture.Apply(false, true);
            rounded = Sprite.Create(cornerTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
        }
        image.sprite = rounded;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = scale;
        return image;
    }

    void OnDestroy()
    {
        if (rounded != null) Destroy(rounded);
        if (cornerTexture != null) Destroy(cornerTexture);
    }

    static RectTransform MakeRect(Transform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static TMP_Text Label(Transform parent, string name, string text, float size, Color color,
                          TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, FontStyles style = FontStyles.Normal)
    {
        var label = GameUI3D.Text(parent, name, text, size, color, align, style);
        label.richText = false;
        return label;
    }

    static void Size(RectTransform rect, float width = -1f, float height = -1f, float flex = -1f)
    {
        var size = rect.GetComponent<LayoutElement>();
        if (size == null) size = rect.gameObject.AddComponent<LayoutElement>();
        size.preferredWidth = width;
        size.preferredHeight = height;
        size.flexibleWidth = flex;
    }

    static VerticalLayoutGroup Vertical(RectTransform rect, int padding, float spacing)
    {
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    static HorizontalLayoutGroup Horizontal(RectTransform rect, float spacing)
    {
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        return layout;
    }
}

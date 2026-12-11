using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// "Customize Your Look" panel, shown after picking a character.
// One row per option:  Label   <   [swatch] Value   >
// The 3D preview of the player is drawn by the game behind the panel.
public class AppearanceUI : MonoBehaviour
{
    class Row
    {
        public string label;
        public Func<int> get;
        public Action<int> set;
        public int count;
        public string[] names;
        public Color[] colors;   // null = no colour swatch
        public TMP_Text valueText;
        public Image swatch;
    }

    readonly List<Row> rows = new List<Row>();
    PlayerAppearance current;
    Action onChanged, onConfirm, onBack;
    TMP_Text subtitle;
    RectTransform panel;

    public static AppearanceUI Build(Transform canvasRoot, Button buttonTemplate)
    {
        var go = new GameObject("AppearanceUI", typeof(RectTransform));
        go.transform.SetParent(canvasRoot, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var ui = go.AddComponent<AppearanceUI>();
        ui.BuildPanel(buttonTemplate);
        go.SetActive(false);
        return ui;
    }

    void BuildPanel(Button template)
    {
        var bg = NewImage(transform, "Panel", GameUI3D.Cream);
        panel = bg.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(1f, 0.5f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.sizeDelta = new Vector2(720f, 980f);
        panel.anchoredPosition = new Vector2(-50f, 0f);
        var shadow = bg.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -8f);

        var v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(36, 36, 30, 30);
        v.spacing = 10f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        var title = GameUI3D.Text(bg.transform, "Title", "Customize Your Look", 50f, GameUI3D.Dark, TextAlignmentOptions.Center, FontStyles.Bold);
        Height(title.gameObject, 66f);
        subtitle = GameUI3D.Text(bg.transform, "Subtitle", "", 28f, new Color(0.35f, 0.37f, 0.45f), TextAlignmentOptions.Center, FontStyles.Italic);
        Height(subtitle.gameObject, 40f);

        AddRow(bg.transform, template, "Model", () => current.model, x => current.model = x, PlayerAppearance.ModelNames, null);
        AddRow(bg.transform, template, "Skin", () => current.skin, x => current.skin = x, PlayerAppearance.SkinNames, PlayerAppearance.SkinColors);
        AddRow(bg.transform, template, "Hair", () => current.hairStyle, x => current.hairStyle = x, PlayerAppearance.HairStyleNames, null);
        AddRow(bg.transform, template, "Hair Color", () => current.hairColor, x => current.hairColor = x, PlayerAppearance.HairColorNames, PlayerAppearance.HairColors);
        AddRow(bg.transform, template, "Shirt", () => current.shirt, x => current.shirt = x, PlayerAppearance.ShirtNames, PlayerAppearance.ShirtColors);
        AddRow(bg.transform, template, "Pants", () => current.pants, x => current.pants = x, PlayerAppearance.PantsNames, PlayerAppearance.PantsColors);
        AddRow(bg.transform, template, "Body", () => current.body, x => current.body = x, PlayerAppearance.BodyNames, null);
        AddRow(bg.transform, template, "Accessory", () => current.accessory, x => current.accessory = x, PlayerAppearance.AccessoryNames, null);

        var hint = GameUI3D.Text(bg.transform, "Hint", "Drag your character to turn them around.", 24f, new Color(0.4f, 0.42f, 0.5f), TextAlignmentOptions.Center, FontStyles.Italic);
        Height(hint.gameObject, 50f);

        // bottom buttons
        var bottom = new GameObject("Buttons", typeof(RectTransform));
        bottom.transform.SetParent(bg.transform, false);
        var h = bottom.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 18f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        Height(bottom, 100f);

        MakeButton(bottom.transform, template, "Randomize", GameUI3D.Dark, () =>
        {
            current.Randomize();
            Refresh();
            if (onChanged != null) onChanged();
        });
        MakeButton(bottom.transform, template, "Back", GameUI3D.Dark, () => { if (onBack != null) onBack(); });
        var start = MakeButton(bottom.transform, template, "Start!", new Color(0.1f, 0.5f, 0.3f), () => { if (onConfirm != null) onConfirm(); });
        start.GetComponentInChildren<TMP_Text>().fontSize = 36f;
    }

    void AddRow(Transform parent, Button template, string label, Func<int> get, Action<int> set, string[] names, Color[] colors)
    {
        var row = new Row { label = label, get = get, set = set, count = names.Length, names = names, colors = colors };

        var go = new GameObject(label + "Row", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.04f);
        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(16, 10, 8, 8);
        h.spacing = 12f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        Height(go, 72f);

        var l = GameUI3D.Text(go.transform, "Label", label, 30f, GameUI3D.Dark, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Width(l.gameObject, 190f);

        MakeButton(go.transform, template, "<", GameUI3D.Dark, () => Step(row, -1), 70f).GetComponentInChildren<TMP_Text>().richText = false;

        // value with an optional colour swatch
        var valueBox = new GameObject("Value", typeof(RectTransform));
        valueBox.transform.SetParent(go.transform, false);
        var vh = valueBox.AddComponent<HorizontalLayoutGroup>();
        vh.spacing = 12f;
        vh.childAlignment = TextAnchor.MiddleCenter;
        vh.childControlWidth = true;
        vh.childControlHeight = true;
        vh.childForceExpandWidth = false;
        vh.childForceExpandHeight = false;
        var vle = valueBox.AddComponent<LayoutElement>();
        vle.flexibleWidth = 1f;

        if (colors != null)
        {
            row.swatch = NewImage(valueBox.transform, "Swatch", Color.white);
            var sle = row.swatch.gameObject.AddComponent<LayoutElement>();
            sle.preferredWidth = 40f;
            sle.preferredHeight = 40f;
            var o = row.swatch.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.6f);
            o.effectDistance = new Vector2(2f, -2f);
        }
        row.valueText = GameUI3D.Text(valueBox.transform, "Text", "", 30f, GameUI3D.Dark, TextAlignmentOptions.Center, FontStyles.Normal);
        var tle = row.valueText.gameObject.AddComponent<LayoutElement>();
        tle.preferredWidth = 190f;
        tle.preferredHeight = 44f;

        MakeButton(go.transform, template, ">", GameUI3D.Dark, () => Step(row, 1), 70f).GetComponentInChildren<TMP_Text>().richText = false;

        rows.Add(row);
    }

    void Step(Row row, int dir)
    {
        int i = row.get() + dir;
        if (i < 0) i = row.count - 1;
        if (i >= row.count) i = 0;
        row.set(i);
        Refresh();
        if (onChanged != null) onChanged();
    }

    void Refresh()
    {
        foreach (var r in rows)
        {
            int i = Mathf.Clamp(r.get(), 0, r.count - 1);
            r.valueText.text = r.names[i];
            if (r.swatch != null) r.swatch.color = r.colors[i];
        }
    }

    public void Show(PlayerAppearance appearance, string characterName, Action changed, Action confirm, Action back)
    {
        current = appearance;
        onChanged = changed;
        onConfirm = confirm;
        onBack = back;
        subtitle.text = characterName;
        Refresh();
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    // true while the mouse is over the options panel (so dragging there doesn't spin the character)
    public bool PointerOverPanel()
    {
        if (!gameObject.activeInHierarchy || EventSystem.current == null) return false;
        return EventSystem.current.IsPointerOverGameObject();
    }

    // ------------------------------------------------------------------ helpers

    static Button MakeButton(Transform parent, Button template, string text, Color textColor, Action onClick, float width = -1f)
    {
        var b = Instantiate(template, parent);
        b.name = text + "Button";
        var label = b.GetComponentInChildren<TMP_Text>();
        label.text = text;
        label.color = textColor;
        label.fontSize = 30f;
        var le = b.GetComponent<LayoutElement>();
        if (le == null) le = b.gameObject.AddComponent<LayoutElement>();
        if (width > 0f) { le.preferredWidth = width; le.minWidth = width; le.flexibleWidth = 0f; }
        b.onClick.AddListener(() => onClick());
        return b;
    }

    static Image NewImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return img;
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

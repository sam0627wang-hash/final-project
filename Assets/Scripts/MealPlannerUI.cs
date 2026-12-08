using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// "Plan Your Day" screen: breakfast, lunch, dinner (and work hours for the working student)
// are all chosen on ONE page, then confirmed with one button.
//
// This whole screen is built by code when the game starts, so there is nothing to set up in the
// Unity editor. It reuses the ChoiceButton prefab (from EventCardUI) so the buttons match your style.
public class MealPlannerUI : MonoBehaviour
{
    static readonly Color Dark = new Color(0.17f, 0.18f, 0.23f);
    const string GainColor = "#1B8F5A";   // dark green (for the light panel)
    const string LossColor = "#C62828";   // dark red
    const string BtnGain = "#9BFFC9";     // light green (for the blue buttons)
    const string BtnLoss = "#FFB3B3";

    Button optionPrefab;
    Color normalColor = new Color(0.30f, 0.43f, 0.96f);
    readonly Color selectedColor = new Color(0.96f, 0.62f, 0.12f);

    TMP_Text summaryText;
    RectTransform rowsParent;

    List<GameEvent> slots;
    StatsModel stats;
    int[] picks;
    readonly List<List<Image>> optionImages = new List<List<Image>>();
    readonly Dictionary<string, int> memory = new Dictionary<string, int>(); // remembers yesterday's picks
    Action<List<Choice>> onConfirm;

    // Creates the planner under the canvas. 'putBefore' is a sibling (e.g. the ending panel) that must stay on top.
    public static MealPlannerUI Create(Transform canvas, Button prefab, Color panelColor, Transform putBefore)
    {
        var go = new GameObject("MealPlanner", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        if (putBefore != null) go.transform.SetSiblingIndex(putBefore.GetSiblingIndex());

        var ui = go.AddComponent<MealPlannerUI>();
        ui.Build(prefab, panelColor);
        go.SetActive(false);
        return ui;
    }

    void Build(Button prefab, Color panelColor)
    {
        optionPrefab = prefab;
        var prefabImage = prefab.GetComponent<Image>();
        if (prefabImage != null) normalColor = prefabImage.color;

        var rootRt = (RectTransform)transform;
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        // the card-like panel in the middle of the screen (below the top bar)
        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(transform, false);
        var panel = (RectTransform)panelGo.transform;
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(1500f, 820f);
        panel.anchoredPosition = new Vector2(0f, -110f);
        panelGo.GetComponent<Image>().color = panelColor;

        var v = panelGo.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(30, 30, 20, 20);
        v.spacing = 10f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // title
        var title = MakeText(panel, "Title", "Plan Your Day", 52f, FontStyles.Bold, TextAlignmentOptions.Center);
        SetHeight(title.gameObject, 70f);

        // rows (filled in Show)
        var rowsGo = new GameObject("Rows", typeof(RectTransform));
        rowsGo.transform.SetParent(panel, false);
        rowsParent = (RectTransform)rowsGo.transform;
        var rv = rowsGo.AddComponent<VerticalLayoutGroup>();
        rv.spacing = 10f;
        rv.childAlignment = TextAnchor.UpperCenter;
        rv.childControlWidth = true;
        rv.childControlHeight = true;
        rv.childForceExpandWidth = true;
        rv.childForceExpandHeight = false;

        // summary
        summaryText = MakeText(panel, "Summary", "", 32f, FontStyles.Normal, TextAlignmentOptions.Center);
        summaryText.richText = true;
        SetHeight(summaryText.gameObject, 90f);

        // confirm button
        var confirmRow = new GameObject("ConfirmRow", typeof(RectTransform));
        confirmRow.transform.SetParent(panel, false);
        var ch = confirmRow.AddComponent<HorizontalLayoutGroup>();
        ch.childAlignment = TextAnchor.MiddleCenter;
        ch.childControlWidth = true;
        ch.childControlHeight = true;
        ch.childForceExpandWidth = false;
        ch.childForceExpandHeight = true;
        SetHeight(confirmRow, 90f);

        var confirmButton = Instantiate(optionPrefab, confirmRow.transform);
        confirmButton.onClick.RemoveAllListeners();
        var le = confirmButton.gameObject.GetComponent<LayoutElement>();
        if (le == null) le = confirmButton.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 460f;
        var cl = confirmButton.GetComponentInChildren<TMP_Text>();
        cl.text = "Confirm Day";
        cl.enableAutoSizing = true;
        cl.fontSizeMin = 18;
        cl.fontSizeMax = 40;
        confirmButton.onClick.AddListener(Confirm);
    }

    public void Show(List<GameEvent> daySlots, StatsModel currentStats, Action<List<Choice>> callback)
    {
        slots = daySlots;
        stats = currentStats;
        onConfirm = callback;
        picks = new int[slots.Count];

        // clear old rows
        foreach (Transform child in rowsParent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        optionImages.Clear();

        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            int slotIndex = i;
            int n = slot.choices.Length;

            // default pick: yesterday's pick, otherwise the 2nd option (cheap), work row defaults to "Day off"
            int def = slot.id == "work_hours" ? 0 : Mathf.Min(1, n - 1);
            int saved;
            picks[i] = (memory.TryGetValue(slot.id, out saved) && saved < n) ? saved : def;

            var rowGo = new GameObject("Row_" + slot.id, typeof(RectTransform));
            rowGo.transform.SetParent(rowsParent, false);
            var h = rowGo.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            SetHeight(rowGo, 112f);

            var label = MakeText(rowGo.transform, "Label", slot.title, 34f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 34;
            var lle = label.gameObject.AddComponent<LayoutElement>();
            lle.preferredWidth = 200f;
            lle.flexibleWidth = 0f;

            var imgs = new List<Image>();
            for (int j = 0; j < n; j++)
            {
                int choiceIndex = j;
                var btn = Instantiate(optionPrefab, rowGo.transform);
                btn.onClick.RemoveAllListeners();

                var ble = btn.gameObject.GetComponent<LayoutElement>();
                if (ble == null) ble = btn.gameObject.AddComponent<LayoutElement>();
                ble.flexibleWidth = 1f;
                ble.minWidth = 60f;

                var txt = btn.GetComponentInChildren<TMP_Text>();
                txt.richText = true;
                txt.enableAutoSizing = true;
                txt.fontSizeMin = 14;
                txt.fontSizeMax = 30;
                txt.text = OptionLabel(slot.choices[j]);

                btn.onClick.AddListener(() => { picks[slotIndex] = choiceIndex; Refresh(); });
                imgs.Add(btn.GetComponent<Image>());
            }
            optionImages.Add(imgs);
        }

        gameObject.SetActive(true);
        Refresh();
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    string OptionLabel(Choice c)
    {
        string line = EffectText.Format(c.effect, BtnGain, BtnLoss);
        if (line == "") line = "No change";
        return c.label + "\n<size=70%>" + line + "</size>";
    }

    void Refresh()
    {
        var effects = new List<Effect>();
        for (int i = 0; i < slots.Count; i++)
        {
            effects.Add(slots[i].choices[picks[i]].effect);

            var imgs = optionImages[i];
            for (int j = 0; j < imgs.Count; j++)
                if (imgs[j] != null) imgs[j].color = (j == picks[i]) ? selectedColor : normalColor;
        }

        // total change
        string total = EffectText.Format(EffectText.Sum(effects), GainColor, LossColor);
        string line1 = "Today:  " + (total == "" ? "no change" : total);

        // preview the plan on a copy of the stats
        var sim = stats.Clone();
        string fail = null;
        foreach (var e in effects)
        {
            sim.Apply(e);
            fail = sim.CheckFail();
            if (fail != null) break;
        }

        string line2 = "";
        if (fail != null)
        {
            line2 = "<color=" + LossColor + ">WARNING: this plan ends your run. " + fail + "</color>";
        }
        else
        {
            var low = new List<string>();
            if (sim.Energy <= 20) low.Add("Energy " + sim.Energy);
            if (sim.Mood <= 20) low.Add("Mood " + sim.Mood);
            if (sim.Grade <= 20) low.Add("Grade " + sim.Grade);
            if (low.Count > 0)
                line2 = "<color=" + LossColor + ">Careful: " + string.Join(", ", low.ToArray()) + " would be very low.</color>";
        }

        summaryText.text = line1 + "\n" + line2;
    }

    void Confirm()
    {
        var chosen = new List<Choice>();
        for (int i = 0; i < slots.Count; i++)
        {
            chosen.Add(slots[i].choices[picks[i]]);
            memory[slots[i].id] = picks[i];
        }
        Hide();
        if (onConfirm != null) onConfirm(chosen);
    }

    // ---------- small helpers ----------

    static TMP_Text MakeText(Transform parent, string name, string text, float size, FontStyles style, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = Dark;
        t.raycastTarget = false;
        return t;
    }

    static void SetHeight(GameObject go, float height)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
    }
}

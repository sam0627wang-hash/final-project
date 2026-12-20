using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Event card: shows title and body, and spawns one button per choice.
// Each button previews the stat changes (green = gain, red = loss).
// Choices with random outcomes show "+ a surprise?" (or a custom hint, e.g. the exam pass chance).
public class EventCardUI : MonoBehaviour
{
    public TMP_Text titleText;
    public TMP_Text bodyText;
    public Transform choiceContainer; // parent of the buttons (Horizontal Layout Group)
    public Button choiceButtonPrefab; // contains one TMP_Text child

    [Header("Effect preview on buttons (blue buttons)")]
    public bool showEffectPreview = true;
    public string gainColor = "#9BFFC9"; // light green
    public string lossColor = "#FFB3B3"; // light red

    [Header("Effect text inside result messages (on the card background)")]
    public string resultGainColor = "#1B8F5A"; // dark green
    public string resultLossColor = "#C62828"; // dark red

    [Header("Grid layout (3D UI): wrap many choices onto two rows")]
    public RectTransform cardRect;      // the card panel, grown when a second row is needed
    public float cardBaseHeight = 580f; // card height with one row of 170-high buttons
    public float choiceAreaWidth = 1340f;

    Action<Choice> onChosen;

    public void Show(GameEvent ev, Action<Choice> callback, bool preview = true)
    {
        onChosen = callback;
        titleText.text = ev.title;
        bodyText.text = ev.text;

        // remove old buttons
        foreach (Transform child in choiceContainer)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        // create new buttons
        foreach (var choice in ev.choices)
        {
            var c = choice; // avoid closure capturing the loop variable
            var btn = Instantiate(choiceButtonPrefab, choiceContainer);
            var label = btn.GetComponentInChildren<TMP_Text>();

            label.richText = true;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 40;
            label.text = BuildLabel(c, preview && showEffectPreview);

            btn.onClick.AddListener(() => onChosen?.Invoke(c));
        }

        var grid = choiceContainer.GetComponent<GridLayoutGroup>();
        if (grid != null) LayoutGrid(grid, ev.choices.Length);

        gameObject.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(PopIn());
    }

    // Up to 4 choices sit in one row; more wrap onto two rows so the text keeps a readable size.
    void LayoutGrid(GridLayoutGroup grid, int count)
    {
        count = Mathf.Max(1, count);
        int cols = count <= 4 ? count : Mathf.CeilToInt(count / 2f);
        int rows = Mathf.CeilToInt(count / (float)cols);
        float cellH = rows == 1 ? 170f : 165f;
        float cellW = (choiceAreaWidth - (cols - 1) * grid.spacing.x) / cols;
        grid.constraintCount = cols;
        grid.cellSize = new Vector2(cellW, cellH);

        float areaH = rows * cellH + (rows - 1) * grid.spacing.y;
        var le = choiceContainer.GetComponent<LayoutElement>();
        if (le != null) le.preferredHeight = areaH;
        if (cardRect != null) cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x, cardBaseHeight + areaH - 170f);
    }

    // A one-button "Continue" card used for results ("You passed!", "Food poisoning...")
    public void ShowResult(string title, string message, Action onDone)
    {
        var ev = new GameEvent
        {
            id = "result",
            title = title,
            text = message,
            choices = new[] { new Choice { label = "Continue", effect = new Effect() } }
        };
        Show(ev, c => { if (onDone != null) onDone(); }, false);
    }

    string BuildLabel(Choice c, bool preview)
    {
        if (!preview) return c.label;

        string line = EffectText.Format(c.effect, gainColor, lossColor);

        string extra = "";
        if (!string.IsNullOrEmpty(c.hint)) extra = c.hint;
        else if (c.outcomes != null && c.outcomes.Length > 0) extra = "+ a surprise?";

        if (extra != "") line = (line == "") ? extra : line + "   " + extra;
        if (line == "") line = "No change";

        return c.label + "\n<size=70%>" + line + "</size>";
    }

    // simple pop-in scale animation (no plugins needed)
    IEnumerator PopIn()
    {
        float t = 0f;
        const float duration = 0.25f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, k);
            yield return null;
        }
        transform.localScale = Vector3.one;
    }
}

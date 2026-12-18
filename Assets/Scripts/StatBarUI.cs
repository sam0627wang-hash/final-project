using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Goes on every stat bar. Needs a Slider and a TMP_Text label.
// When a stat changes, a "+80" / "-50" floats up above the bar and the bar flashes.
public class StatBarUI : MonoBehaviour
{
    public Slider slider;
    public TMP_Text label;
    public string statName = "Money";
    public float smoothSpeed = 5f;

    [Header("Change feedback")]
    public Color gainColor = new Color(0.45f, 0.95f, 0.6f);
    public Color lossColor = new Color(1f, 0.45f, 0.45f);

    float target;
    Image fillImage;
    Color fillBase;
    bool fillReady;
    Coroutine flashRoutine;

    void Awake()
    {
        CacheFill();
    }

    void CacheFill()
    {
        if (fillReady) return;
        if (slider != null && slider.fillRect != null)
        {
            fillImage = slider.fillRect.GetComponent<Image>();
            if (fillImage != null)
            {
                fillBase = fillImage.color;
                fillReady = true;
            }
        }
    }

    public void SetValue(int value, int max)
    {
        slider.maxValue = max;
        target = value;
        label.text = statName + " " + value;
    }

    // Shows a floating number and flashes the bar. Call with the change (can be negative).
    public void PopDelta(int delta)
    {
        if (delta == 0) return;
        CacheFill();

        StartCoroutine(FloatText(delta));

        if (fillImage != null)
        {
            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
                fillImage.color = fillBase;
            }
            flashRoutine = StartCoroutine(Flash(delta > 0 ? gainColor : lossColor));
        }
    }

    IEnumerator FloatText(int delta)
    {
        var go = new GameObject("Delta", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(240f, 50f);
        rt.anchoredPosition = Vector2.zero;

        var t = go.AddComponent<TextMeshProUGUI>();
        t.raycastTarget = false;
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = 40f;
        t.fontStyle = FontStyles.Bold;
        t.text = (delta > 0 ? "+" : "") + delta;

        Color c = delta > 0 ? gainColor : lossColor;
        float time = 0f;
        const float duration = 1.1f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);
            rt.anchoredPosition = new Vector2(0f, 10f + 70f * k);
            t.color = new Color(c.r, c.g, c.b, 1f - k * k);
            yield return null;
        }
        Destroy(go);
    }

    IEnumerator Flash(Color tint)
    {
        float t = 0f;
        const float duration = 0.5f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Clamp01(t / duration);
            fillImage.color = Color.Lerp(fillBase, tint, k);
            yield return null;
        }
        fillImage.color = fillBase;
        flashRoutine = null;
    }

    // The HUD is hidden during the pool game and other full-screen moments. Hiding it stops these
    // coroutines halfway, which left "+4" / "-170" frozen above the bars afterwards: clear them up.
    void OnDisable()
    {
        StopAllCoroutines();
        flashRoutine = null;
        for (int i = transform.childCount - 1; i >= 0; i--)
            if (transform.GetChild(i).name == "Delta") Destroy(transform.GetChild(i).gameObject);
        if (fillImage != null && fillReady) fillImage.color = fillBase;
    }

    void Update()
    {
        // smooth bar movement
        slider.value = Mathf.Lerp(slider.value, target, Time.deltaTime * smoothSpeed);
    }
}

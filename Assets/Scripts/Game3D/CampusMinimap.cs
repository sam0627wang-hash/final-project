using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The small map in the top-right corner of the HUD: the same campus as the phone's Map app, north up,
// centred on you. Yellow dots are where today's plan wants you; the cyan pin is where you are navigating to
// (chosen in the phone's Map app). Pins that are off the map sit on its edge, pointing the way.
public class CampusMinimap : MonoBehaviour
{
    const float Size = 300f;          // on the 1920x1080 reference canvas
    const float Scale = 1.5f;         // map pixels per metre (shows about 200 m across)

    static readonly Color Land = new Color32(232, 239, 225, 255);
    static readonly Color Road = new Color32(250, 249, 233, 255);
    static readonly Color RoadEdge = new Color32(169, 187, 168, 255);
    static readonly Color Building = new Color32(203, 184, 158, 255);
    static readonly Color TargetColor = new Color32(249, 189, 57, 255);
    static readonly Color NavColor = new Color32(30, 190, 220, 255);
    static readonly Color PlayerColor = new Color32(45, 106, 204, 255);

    RectTransform content, overlay, player;
    readonly List<RectTransform> targetDots = new List<RectTransform>();
    RectTransform navPin;
    TextMeshProUGUI navLabel;
    bool built;

    public static CampusMinimap Build(Transform hud)
    {
        // a dark rim behind the map
        var rim = new GameObject("Minimap rim", typeof(RectTransform), typeof(Image));
        rim.transform.SetParent(hud, false);
        var rimRt = (RectTransform)rim.transform;
        rimRt.anchorMin = rimRt.anchorMax = new Vector2(1f, 1f);
        rimRt.pivot = new Vector2(1f, 1f);
        rimRt.sizeDelta = new Vector2(Size + 8f, Size + 8f);
        rimRt.anchoredPosition = new Vector2(-20f, -78f);
        var rimImg = rim.GetComponent<Image>();
        rimImg.color = new Color(0f, 0f, 0f, 0.55f);
        rimImg.raycastTarget = false;

        var frameGo = new GameObject("Minimap", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        frameGo.transform.SetParent(hud, false);
        var frame = (RectTransform)frameGo.transform;
        frame.anchorMin = frame.anchorMax = new Vector2(1f, 1f);
        frame.pivot = new Vector2(1f, 1f);
        frame.sizeDelta = new Vector2(Size, Size);
        frame.anchoredPosition = new Vector2(-24f, -82f);
        var bg = frameGo.GetComponent<Image>();
        bg.color = Land;
        bg.raycastTarget = false;

        var map = frameGo.AddComponent<CampusMinimap>();
        map.content = NewRect("Campus", frame);
        map.content.anchorMin = map.content.anchorMax = new Vector2(0.5f, 0.5f);
        map.content.sizeDelta = Vector2.zero;
        map.overlay = NewRect("Markers", frame);
        map.overlay.anchorMin = map.overlay.anchorMax = new Vector2(0.5f, 0.5f);
        map.overlay.sizeDelta = Vector2.zero;

        // you: a blue arrow in the middle
        map.player = Dot(map.overlay, "You", PlayerColor, 22f);
        var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        arrow.transform.SetParent(map.player, false);
        arrow.text = "▲";
        arrow.fontSize = 14f;
        arrow.color = Color.white;
        arrow.alignment = TextAlignmentOptions.Center;
        arrow.raycastTarget = false;
        Fill((RectTransform)arrow.transform);

        map.navPin = Dot(map.overlay, "Navigation", NavColor, 20f);
        map.navPin.gameObject.SetActive(false);

        // "N" at the top
        var north = Label(frame, "N", 22f, new Color(0.15f, 0.2f, 0.3f));
        var nrt = north.rectTransform;
        nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 1f);
        nrt.pivot = new Vector2(0.5f, 1f);
        nrt.sizeDelta = new Vector2(40f, 28f);
        nrt.anchoredPosition = new Vector2(0f, -2f);
        north.fontStyle = FontStyles.Bold;

        // navigation line under the map
        var info = new GameObject("Navigation info", typeof(RectTransform), typeof(Image));
        info.transform.SetParent(hud, false);
        var irt = (RectTransform)info.transform;
        irt.anchorMin = irt.anchorMax = new Vector2(1f, 1f);
        irt.pivot = new Vector2(1f, 1f);
        irt.sizeDelta = new Vector2(Size, 44f);
        irt.anchoredPosition = new Vector2(-24f, -82f - Size - 6f);
        var iimg = info.GetComponent<Image>();
        iimg.color = new Color(0f, 0f, 0f, 0.6f);
        iimg.raycastTarget = false;
        map.navLabel = Label(irt, "", 22f, Color.white);
        Fill(map.navLabel.rectTransform);
        map.navLabel.margin = new Vector4(10f, 0f, 10f, 0f);
        map.navLabel.enableAutoSizing = true;
        map.navLabel.fontSizeMin = 14f;
        map.navLabel.fontSizeMax = 22f;
        map.navLabel.textWrappingMode = TextWrappingModes.NoWrap;
        map.navLabel.overflowMode = TextOverflowModes.Ellipsis;
        info.SetActive(false);
        return map;
    }

    // the static campus: built once, from the same data the phone map uses
    public void Setup(IReadOnlyList<Rect> roads, IReadOnlyList<Rect> buildings, IReadOnlyList<Vector3[]> lakes)
    {
        if (built) return;
        built = true;
        var water = new GameObject("Water", typeof(RectTransform), typeof(CanvasRenderer), typeof(CampusMapWater));
        water.transform.SetParent(content, false);
        var wrt = (RectTransform)water.transform;
        wrt.anchorMin = wrt.anchorMax = new Vector2(0.5f, 0.5f);
        wrt.sizeDelta = new Vector2(4000f, 4000f);   // big enough that the mask never culls it; the mesh is drawn from its centre
        var wg = water.GetComponent<CampusMapWater>();
        wg.raycastTarget = false;
        wg.SetOutlines(lakes, Vector2.zero, Scale);

        foreach (var r in roads) Box(r, RoadEdge, 3f);
        foreach (var r in roads) Box(r, Road, 0f);
        foreach (var b in buildings) Box(b, Building, 0f);
    }

    // every frame: move the map under you and place the pins
    public void Refresh(Vector3 playerPos, float yaw, List<Vector3> targets, bool navigating, Vector3 navPos, string navText)
    {
        var me = new Vector2(playerPos.x, playerPos.z);
        content.anchoredPosition = -me * Scale;
        player.localRotation = Quaternion.Euler(0f, 0f, -yaw);

        while (targetDots.Count < targets.Count) targetDots.Add(Dot(overlay, "Target", TargetColor, 16f));
        for (int i = 0; i < targetDots.Count; i++)
        {
            bool on = i < targets.Count;
            if (targetDots[i].gameObject.activeSelf != on) targetDots[i].gameObject.SetActive(on);
            if (on) targetDots[i].anchoredPosition = Clamp((new Vector2(targets[i].x, targets[i].z) - me) * Scale);
        }

        if (navPin.gameObject.activeSelf != navigating) navPin.gameObject.SetActive(navigating);
        if (navigating) navPin.anchoredPosition = Clamp((new Vector2(navPos.x, navPos.z) - me) * Scale);
        navPin.SetAsLastSibling();   // the navigation pin sits on top of the yellow goal dots
        player.SetAsLastSibling();

        var info = navLabel.transform.parent.gameObject;
        if (info.activeSelf != navigating) info.SetActive(navigating);
        if (navigating) navLabel.text = navText;
    }

    // keeps far-away pins on the map's edge, in their direction
    static Vector2 Clamp(Vector2 p)
    {
        float edge = Size * 0.5f - 12f;
        float m = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
        return m > edge ? p * (edge / m) : p;
    }

    void Box(Rect r, Color color, float grow)
    {
        var img = new GameObject("Shape", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(content, false);
        img.color = color;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = r.size * Scale + Vector2.one * grow;
        rt.anchoredPosition = r.center * Scale;
    }

    static RectTransform Dot(RectTransform parent, string name, Color color, float diameter)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.color = color;
        img.raycastTarget = false;
        img.sprite = Circle();
        var o = img.GetComponent<Outline>();
        o.effectColor = Color.white;
        o.effectDistance = new Vector2(1.5f, -1.5f);
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.one * diameter;
        return rt;
    }

    static Sprite circle;
    static Sprite Circle()
    {
        if (circle != null) return circle;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude;
                byte a = (byte)(Mathf.Clamp01(n / 2f - d) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        return circle;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static TextMeshProUGUI Label(Transform parent, string text, float size, Color color)
    {
        var t = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}

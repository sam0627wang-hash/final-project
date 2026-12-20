using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Everything the phone shows, filled in by the game every time the phone refreshes
public class PhoneSnapshot
{
    public string clock = "08:00";
    public string dayLine = "";
    public int money, totalSpent;

    public class Friend { public string name, role; public int friendship; public bool talkedToday; public Color color; }
    public List<Friend> friends = new List<Friend>();

    public List<string> todayPlan = new List<string>();
    public List<string> upcoming = new List<string>();

    public class Pin
    {
        public string name;
        public Vector3 pos;
        public bool target, home, streetVendor, landmark;
        public int labelSide;
    }
    public List<Pin> pins = new List<Pin>();
    public List<Rect> roads = new List<Rect>();
    public List<Rect> buildings = new List<Rect>();
    public List<Vector3[]> lakeOutlines = new List<Vector3[]>();
    public Vector3 playerPos;
    public float playerYaw;
    public string navigatingTo;   // name of the place being navigated to, or null
    public bool hasScooterPos;
    public Vector3 scooterPos;

    public bool hasScooter, riding;
    public float fuel;          // 0..100
    public string scooterWhere = "";

    // weather
    public string weatherTile = "";      // e.g. "31°", shown on the app icon
    public string weatherText = "";
    public bool canOrderUmbrella, canOrderRaincoat;

    // achievements & endings
    public string awardsTile = "";       // e.g. "4/20"
    public List<string> achievements = new List<string>();
    public List<string> endings = new List<string>();
    public string awardsHeader = "";
}

// The in-game phone (Tab). A home screen with app icons, and eight apps:
// Messages, Map, Wallet, Friends, Schedule, Scooter, Weather and Awards.
public class PhoneUI : MonoBehaviour
{
    struct Message { public string from, text, time; public Color color; public bool unread; }
    struct Transaction { public string what, time; public int amount; }

    readonly List<Message> messages = new List<Message>();
    readonly List<Transaction> transactions = new List<Transaction>();
    public int Unread { get; private set; }
    public bool IsOpen { get { return gameObject.activeSelf; } }
    public Action onUnreadChanged;
    public Action onClosed;
    public Func<PhoneSnapshot> provider;
    public Action<string> onOrder;
    public Action<string, Vector3> onNavigate;   // Map app: guide me to this place (null name = stop)     // "umbrella" / "raincoat" from the Weather app

    PhoneSnapshot data = new PhoneSnapshot();
    RectTransform screen;
    TMP_Text statusClock, title;
    GameObject backButton;
    GameObject home;
    readonly Dictionary<string, GameObject> apps = new Dictionary<string, GameObject>();
    string currentApp = "";
    string activeThread;
    readonly Sprite[] appGlyphs = new Sprite[6];
    Sprite roundedSurface;
    TMP_Text badge;
    GameObject badgeRoot;
    float refreshTimer;

    // app contents
    RectTransform messageList, walletList;
    TMP_Text walletBalance, walletSpent, friendsText, scheduleText, scooterText;
    TMP_Text weatherText, weatherTile, awardsTile, awardsHeader;
    GameObject umbrellaButton, raincoatButton;
    RectTransform awardsList;
    bool awardsDirty;
    Image fuelFill;
    RectTransform mapDynamic, playerMarker, scooterMarker, selectionMarker;
    TMP_Text mapPlaceName, mapPlaceInfo;
    Button navButton;
    TMP_Text navButtonText;
    PhoneSnapshot.Pin selectedMapPin;
    bool mapNeedsLayout;

    static readonly Color Bezel = new Color(0.07f, 0.07f, 0.09f);
    static readonly Color ScreenBg = new Color(0.95f, 0.96f, 0.98f);
    static readonly Color Ink = new Color(0.12f, 0.14f, 0.2f);
    static readonly Color Soft = new Color(0.36f, 0.42f, 0.49f);
    static readonly Color ChatAccent = new Color(0.10f, 0.37f, 0.35f);
    static readonly Color ChatSurface = new Color(0.88f, 0.95f, 0.92f);

    const float MapWidth = 424f;
    const float MapHeight = 510f;
    static readonly Rect MapLabelArea = new Rect(-MapWidth * 0.5f + 8f, -MapHeight * 0.5f + 8f, MapWidth - 16f, MapHeight - 16f);
    static readonly Color MapLand = new Color32(232, 239, 225, 255);
    static readonly Color MapTarget = new Color32(249, 189, 57, 255);
    static readonly Color MapPlayer = new Color32(45, 106, 204, 255);
    static readonly Color MapScooter = new Color32(203, 96, 47, 255);
    static float MapScale => Mathf.Min((MapWidth - 32f) / CampusWorld.MapBounds.width,
        (MapHeight - 30f) / CampusWorld.MapBounds.height);

    // ------------------------------------------------------------------ building

    public static PhoneUI Build(Transform canvasRoot)
    {
        var go = new GameObject("Phone", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvasRoot, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(500f, 900f);
        rt.anchoredPosition = new Vector2(-300f, -20f);   // away from the screen edge (the editor's Game view can miss clicks there)
        go.GetComponent<Image>().color = Bezel;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.5f);
        sh.effectDistance = new Vector2(0f, -10f);

        var phone = go.AddComponent<PhoneUI>();
        phone.BuildScreen();
        go.SetActive(false);
        return phone;
    }

    void BuildScreen()
    {
        var scr = Img(transform, "Screen", ScreenBg);
        screen = scr.rectTransform;
        Stretch(screen, 16f, 16f, 16f, 16f);
        scr.gameObject.AddComponent<RectMask2D>();

        // status bar
        var status = Img(screen, "StatusBar", new Color(0.12f, 0.14f, 0.2f));
        Anchor(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 40f));
        statusClock = Txt(status.transform, "08:00", 22f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Stretch(statusClock.rectTransform, 18f, 0f, 18f, 0f);
        var signal = Txt(status.transform, "CCU-WiFi   87%", 20f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        Stretch(signal.rectTransform, 18f, 0f, 18f, 0f);

        // title bar
        var bar = Img(screen, "TitleBar", Color.white);
        Anchor(bar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(0f, 64f));
        title = Txt(bar.transform, "Home", 30f, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(title.rectTransform, 0f, 0f, 0f, 0f);
        var back = Btn(bar.transform, "< Back", Soft, 24f, GoBack);
        back.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        Anchor((RectTransform)back.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(120f, 50f));
        back.GetComponentInChildren<TMP_Text>().richText = false;
        backButton = back.gameObject;
        var close = Btn(bar.transform, "X", Soft, 26f, Close);
        close.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        Anchor((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(56f, 50f));

        LoadIconSprites();
        BuildHome();
        BuildMessages();
        BuildMap();
        BuildWallet();
        apps["Friends"] = TextApp("Friends", out friendsText);
        apps["Schedule"] = TextApp("Schedule", out scheduleText);
        BuildScooterApp();
        BuildWeatherApp();
        BuildAwardsApp();
        ShowApp("");
    }

    RectTransform AppPage(string name)
    {
        var page = new GameObject(name, typeof(RectTransform));
        page.transform.SetParent(screen, false);
        var rt = (RectTransform)page.transform;
        Stretch(rt, 0f, 0f, 0f, 104f);
        apps[name] = page;
        return rt;
    }

    void BuildHome()
    {
        var page = new GameObject("Home", typeof(RectTransform));
        page.transform.SetParent(screen, false);
        var rt = (RectTransform)page.transform;
        Stretch(rt, 0f, 0f, 0f, 104f);
        home = page;

        var appsHeading = Txt(rt, "Campus apps", 30f, Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Anchor(appsHeading.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -21f), new Vector2(-50f, 44f));

        string[] names = { "Messages", "Map", "Wallet", "Friends", "Schedule", "E-bike", "Weather", "Awards" };
        Color[] colors =
        {
            ChatAccent, new Color(0.18f, 0.36f, 0.64f), new Color(0.53f, 0.35f, 0.12f),
            new Color(0.56f, 0.21f, 0.39f), new Color(0.38f, 0.28f, 0.59f), new Color(0.65f, 0.31f, 0.15f),
            new Color(0.12f, 0.52f, 0.78f), new Color(0.80f, 0.56f, 0.05f)
        };
        for (int i = 0; i < names.Length; i++)
        {
            int col = i % 3, row = i / 3;
            string app = names[i];
            var icon = Btn(rt, "", Ink, 22f, () => ShowApp(app));
            var background = icon.GetComponent<Image>();
            ApplyRoundedSurface(background);
            background.color = Color.white;
            var irt = (RectTransform)icon.transform;
            Anchor(irt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2((col - 1) * 142f, -84f - row * 162f), new Vector2(128f, 148f));

            var tile = Img(irt, "Icon tile", Color.Lerp(Color.white, colors[i], 0.16f));
            ApplyRoundedSurface(tile);
            Anchor(tile.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(86f, 86f));
            if (i < appGlyphs.Length && appGlyphs[i] != null)
            {
                var glyph = Img(tile.transform, "App symbol", colors[i]);
                glyph.sprite = appGlyphs[i];
                Stretch(glyph.rectTransform, 13f, 13f, 13f, 13f);
            }
            else if (app == "Weather" || app == "Awards")
            {
                // these two icons show live info instead of a picture: today's temperature / achievements unlocked
                var live = Txt(tile.transform, "", app == "Weather" ? 30f : 24f, colors[i], TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(live.rectTransform, 4f, 4f, 4f, 4f);
                live.textWrappingMode = TextWrappingModes.NoWrap;
                if (app == "Weather") weatherTile = live; else awardsTile = live;
            }
            var label = icon.GetComponentInChildren<TMP_Text>();
            label.text = app;
            Anchor(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 9f), new Vector2(124f, 39f));

            if (app == "Messages")
            {
                var b = Img(irt, "Badge", new Color(0.92f, 0.15f, 0.15f));
                ApplyRoundedSurface(b);
                Anchor(b.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-11f, -9f), new Vector2(33f, 33f));
                badge = Txt(b.transform, "0", 22f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(badge.rectTransform, 0f, 0f, 0f, 0f);
                badgeRoot = b.gameObject;
            }
        }

        var hint = Txt(rt, "Press Tab to close", 20f, Soft, TextAlignmentOptions.Center, FontStyles.Italic);
        Anchor(hint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(0f, 30f));
    }

    void BuildMessages()
    {
        var page = AppPage("Messages");
        messageList = ScrollList(page);
    }

    void BuildWallet()
    {
        var page = AppPage("Wallet");
        var card = Img(page, "Card", new Color(0.13f, 0.18f, 0.32f));
        Anchor(card.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-32f, 150f));
        var l1 = Txt(card.transform, "Balance", 22f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.TopLeft, FontStyles.Normal);
        Stretch(l1.rectTransform, 20f, 16f, 20f, 14f);
        walletBalance = Txt(card.transform, "", 46f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
        Stretch(walletBalance.rectTransform, 20f, 30f, 20f, 40f);
        walletSpent = Txt(card.transform, "", 20f, new Color(1f, 0.85f, 0.5f), TextAlignmentOptions.BottomLeft, FontStyles.Normal);
        Stretch(walletSpent.rectTransform, 20f, 14f, 20f, 14f);

        var listHolder = new GameObject("ListHolder", typeof(RectTransform));
        listHolder.transform.SetParent(page, false);
        var lrt = (RectTransform)listHolder.transform;
        Stretch(lrt, 0f, 0f, 0f, 180f);
        walletList = ScrollList(lrt);
    }

    GameObject TextApp(string name, out TMP_Text text)
    {
        var page = AppPage(name);
        text = Txt(page, "", 24f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        Stretch(text.rectTransform, 22f, 16f, 22f, 16f);
        text.richText = true;
        return page.gameObject;
    }

    void BuildScooterApp()
    {
        var page = AppPage("E-bike");
        var fuelLabel = Txt(page, "Battery", 24f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        Anchor(fuelLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(-44f, 34f));
        var bg = Img(page, "FuelBg", new Color(0.85f, 0.86f, 0.9f));
        Anchor(bg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(-44f, 34f));
        fuelFill = Img(bg.transform, "Fill", new Color(0.95f, 0.55f, 0.15f));
        var frt = fuelFill.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = new Vector2(1f, 1f);
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;
        scooterText = Txt(page, "", 24f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        Stretch(scooterText.rectTransform, 22f, 16f, 22f, 110f);
        scooterText.richText = true;
    }

    void BuildWeatherApp()
    {
        var page = AppPage("Weather");
        weatherText = Txt(page, "", 21f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        Stretch(weatherText.rectTransform, 22f, 150f, 22f, 16f);
        weatherText.richText = true;

        umbrellaButton = OrderButton(page, "Order an umbrella  NT$199", "umbrella", 16f);   // no raincoat: riders hold the umbrella
    }

    GameObject OrderButton(RectTransform page, string label, string item, float y)
    {
        var b = Btn(page, label, Color.white, 22f, () => onOrder?.Invoke(item));
        b.GetComponent<Image>().color = new Color(0.93f, 0.42f, 0.18f);   // online-shop orange
        var colors = b.colors;
        colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f);
        b.colors = colors;
        Anchor((RectTransform)b.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(-44f, 56f));
        return b.gameObject;
    }

    void BuildAwardsApp()
    {
        var page = AppPage("Awards");
        awardsHeader = Txt(page, "", 22f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        Anchor(awardsHeader.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-40f, 64f));
        awardsHeader.richText = true;
        var holder = new GameObject("ListHolder", typeof(RectTransform));
        holder.transform.SetParent(page, false);
        Stretch((RectTransform)holder.transform, 0f, 0f, 0f, 80f);
        awardsList = ScrollList((RectTransform)holder.transform);
    }

    void BuildMap()
    {
        var page = AppPage("Map");
        var frame = Img(page, "Campus map", MapLand);
        ApplyRoundedSurface(frame);
        Anchor(frame.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -14f), new Vector2(MapWidth, MapHeight));
        frame.gameObject.AddComponent<RectMask2D>();

        var layers = new GameObject("Map layers", typeof(RectTransform));
        layers.transform.SetParent(frame.transform, false);
        mapDynamic = (RectTransform)layers.transform;
        Stretch(mapDynamic, 0f, 0f, 0f, 0f);

        var compass = Img(frame.transform, "Compass", new Color32(245, 248, 240, 255));
        ApplyRoundedSurface(compass);
        Anchor(compass.rectTransform, Vector2.one, Vector2.one, Vector2.one,
            new Vector2(-12f, -12f), new Vector2(34f, 52f));
        var north = Txt(compass.transform, "N\n▲", 16f, ChatAccent, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(north.rectTransform, 0f, 0f, 0f, 0f);

        var details = Img(page, "Selected place", Color.white);
        ApplyRoundedSurface(details);
        Anchor(details.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -MapHeight - 26f), new Vector2(MapWidth, 96f));
        mapPlaceName = Txt(details.transform, "", 24f, Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Stretch(mapPlaceName.rectTransform, 16f, 44f, 16f, 7f);
        mapPlaceName.textWrappingMode = TextWrappingModes.NoWrap;
        mapPlaceName.overflowMode = TextOverflowModes.Truncate;
        mapPlaceInfo = Txt(details.transform, "", 18f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Stretch(mapPlaceInfo.rectTransform, 16f, 10f, 150f, 48f);
        Stretch(mapPlaceName.rectTransform, 16f, 44f, 150f, 7f);

        // Navigate: the guide arrow and the corner map lead you to the selected place
        navButton = Btn(details.transform, "Navigate", Color.white, 22f, () =>
        {
            if (selectedMapPin == null) return;
            bool stop = data != null && data.navigatingTo == selectedMapPin.name;
            onNavigate?.Invoke(stop ? null : selectedMapPin.name, selectedMapPin.pos);
        });
        navButton.GetComponent<Image>().color = new Color32(30, 160, 200, 255);
        Anchor((RectTransform)navButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-12f, 0f), new Vector2(128f, 64f));
        navButtonText = navButton.GetComponentInChildren<TMP_Text>();

        AddMapLegend(page, -132f, "You", MapPlayer);
        AddMapLegend(page, 0f, "Goal", MapTarget);
        AddMapLegend(page, 132f, "Parked e-bike", MapScooter);
        var hint = Txt(page, "Tap a place, then Navigate to be guided there", 17f, Soft, TextAlignmentOptions.Center, FontStyles.Normal);
        Anchor(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -MapHeight - 178f), new Vector2(MapWidth, 31f));
    }

    void AddMapLegend(RectTransform page, float x, string text, Color markerColor)
    {
        var entry = new GameObject("Map legend entry", typeof(RectTransform));
        entry.transform.SetParent(page, false);
        var rect = (RectTransform)entry.transform;
        Anchor(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(x, -MapHeight - 134f), new Vector2(122f, 38f));
        var dot = Img(rect, "Legend marker", markerColor);
        ApplyRoundedSurface(dot);
        Anchor(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(5f, 0f), new Vector2(13f, 13f));
        var label = Txt(rect, text, 17f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Stretch(label.rectTransform, 24f, 0f, 0f, 0f);
    }

    // ------------------------------------------------------------------ open / close / apps

    public void Toggle() { if (IsOpen) Close(); else Open(); }

    // M key: open the phone straight on the Map app
    public bool ShowingMap => IsOpen && currentApp == "Map";
    public void OpenMap()
    {
        gameObject.SetActive(true);
        ShowApp("Map");
    }

    public void Open()
    {
        gameObject.SetActive(true);
        ShowApp("");
    }

    public void Close()
    {
        if (!IsOpen) return;
        gameObject.SetActive(false);
        onClosed?.Invoke();
    }

    void GoBack()
    {
        if (activeThread != null) ShowApp("Messages");
        else ShowApp("");
    }

    void ShowApp(string app)
    {
        currentApp = app;
        activeThread = null;
        if (app == "Map") mapNeedsLayout = true;
        home.SetActive(app == "");
        foreach (var kv in apps) kv.Value.SetActive(kv.Key == app);
        backButton.SetActive(app != "");
        title.text = app == "" ? "Home" : app;
        if (app == "Messages")
        {
            FillMessages();
            ScrollMessagesTo(top: true);
        }
        if (app == "Awards") awardsDirty = true;
        Refresh();
    }

    void Update()
    {
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 0.5f;
            Refresh();
        }
    }

    public void Refresh()
    {
        if (provider != null) data = provider() ?? data;
        if (statusClock != null) statusClock.text = data.clock;
        RefreshUnreadBadge();
        switch (currentApp)
        {
            case "Map":
                if (mapNeedsLayout)
                {
                    RebuildMap();
                    mapNeedsLayout = false;
                }
                UpdateMapMarkers();
                break;
            case "Wallet": FillWallet(); break;
            case "Friends": FillFriends(); break;
            case "Schedule": FillSchedule(); break;
            case "E-bike": FillScooter(); break;
            case "Weather": FillWeather(); break;
            case "Awards":
                if (awardsDirty) { FillAwards(); awardsDirty = false; }
                break;
        }
        if (weatherTile != null) weatherTile.text = data.weatherTile;
        if (awardsTile != null) awardsTile.text = data.awardsTile;
    }

    void RefreshUnreadBadge()
    {
        if (badgeRoot == null) return;
        badgeRoot.SetActive(Unread > 0);
        badge.text = Unread > 9 ? "9+" : Unread.ToString();
    }

    // ------------------------------------------------------------------ data from the game

    public void AddMessage(string from, string text, Color color, string time)
    {
        bool readingThread = IsOpen && currentApp == "Messages" && activeThread == from;
        messages.Insert(0, new Message { from = from, text = text, color = color, time = time, unread = !readingThread });
        if (messages.Count > 40) messages.RemoveAt(messages.Count - 1);
        UpdateUnread();
        if (IsOpen && currentApp == "Messages" && (activeThread == null || readingThread))
        {
            FillMessages();
            ScrollMessagesTo(top: activeThread == null);
        }
    }

    public void AddTransaction(string what, int amount, string time)
    {
        transactions.Insert(0, new Transaction { what = what, amount = amount, time = time });
        if (transactions.Count > 60) transactions.RemoveAt(transactions.Count - 1);
    }

    public void ClearAll()
    {
        messages.Clear();
        transactions.Clear();
        activeThread = null;
        UpdateUnread();
    }

    // ------------------------------------------------------------------ filling the apps

    void UpdateUnread()
    {
        int count = 0;
        foreach (var message in messages)
            if (message.unread) count++;
        if (count == Unread) return;
        Unread = count;
        onUnreadChanged?.Invoke();
        RefreshUnreadBadge();
    }

    void OpenThread(string sender)
    {
        activeThread = sender;
        title.text = sender;
        for (int i = 0; i < messages.Count; i++)
        {
            var message = messages[i];
            if (message.from != sender || !message.unread) continue;
            message.unread = false;
            messages[i] = message;
        }
        UpdateUnread();
        FillMessages();
        ScrollMessagesTo(top: false);
    }

    void ScrollMessagesTo(bool top)
    {
        Canvas.ForceUpdateCanvases();
        var scroll = messageList.parent.GetComponent<ScrollRect>();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = top ? 1f : 0f;
    }

    void FillMessages()
    {
        Clear(messageList);
        if (activeThread != null)
        {
            for (int i = messages.Count - 1; i >= 0; i--)
                if (messages[i].from == activeThread) AddChatBubble(messages[i]);
            return;
        }

        if (messages.Count == 0) { Row(messageList, "No messages yet.", 60f, Color.clear); return; }

        var shown = new HashSet<string>();
        foreach (var message in messages)
        {
            if (!shown.Add(message.from)) continue;
            int unread = messages.FindAll(m => m.from == message.from && m.unread).Count;
            AddConversationRow(message, unread);
        }
    }

    void AddConversationRow(Message message, int unread)
    {
        string sender = message.from;
        var button = Btn(messageList, sender, Ink, 23f, () => OpenThread(sender));
        var rect = (RectTransform)button.transform;
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 97f;
        var face = button.GetComponent<Image>();
        face.color = unread > 0 ? ChatSurface : Color.white;
        ApplyRoundedSurface(face);

        var avatar = Img(rect, "Sender initial", Color.Lerp(message.color, Color.white, 0.62f));
        ApplyRoundedSurface(avatar);
        Anchor(avatar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(12f, 0f), new Vector2(55f, 55f));
        var initial = Txt(avatar.transform, string.IsNullOrEmpty(sender) ? "?" : sender.Substring(0, 1),
            25f, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(initial.rectTransform, 0f, 0f, 0f, 0f);

        var name = button.GetComponentInChildren<TMP_Text>();
        name.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(name.rectTransform, 79f, 56f, 128f, 13f);
        name.overflowMode = TextOverflowModes.Truncate;
        name.textWrappingMode = TextWrappingModes.NoWrap;

        var stamp = Txt(rect, message.time, 15f, Soft, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        Stretch(stamp.rectTransform, 0f, 56f, 12f, 13f);
        var preview = Txt(rect, message.text, 19f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Stretch(preview.rectTransform, 79f, 12f, unread > 0 ? 55f : 12f, 55f);
        preview.textWrappingMode = TextWrappingModes.NoWrap;
        preview.overflowMode = TextOverflowModes.Truncate;

        if (unread == 0) return;
        var count = Img(rect, "Unread counter", ChatAccent);
        ApplyRoundedSurface(count);
        Anchor(count.rectTransform, Vector2.right, Vector2.right, Vector2.right, new Vector2(-12f, 16f), new Vector2(31f, 27f));
        var number = Txt(count.transform, unread.ToString(), 16f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(number.rectTransform, 0f, 0f, 0f, 0f);
    }

    void AddChatBubble(Message message)
    {
        var row = new GameObject("Chat message", typeof(RectTransform), typeof(VerticalLayoutGroup));
        var holder = row.transform;
        holder.SetParent(messageList, false);
        var layout = row.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 54, 4, 9);
        layout.spacing = 4f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        Txt(holder, message.time, 16f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        var bubble = Img(holder, "Incoming message", ChatSurface);
        ApplyRoundedSurface(bubble);
        var bubbleLayout = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
        bubbleLayout.padding = new RectOffset(15, 15, 10, 10);
        bubbleLayout.childControlWidth = bubbleLayout.childControlHeight = true;
        bubbleLayout.childForceExpandWidth = true;
        bubbleLayout.childForceExpandHeight = false;
        Txt(bubble.transform, message.text, 22f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Normal);
    }

    void FillWallet()
    {
        walletBalance.text = "NT$ " + data.money.ToString("N0");
        walletSpent.text = "Spent this month: NT$ " + data.totalSpent.ToString("N0");
        Clear(walletList);
        if (transactions.Count == 0) { Row(walletList, "<i>No transactions yet.</i>", 60f, Color.clear); return; }
        foreach (var t in transactions)
        {
            string amt = t.amount > 0 ? "<color=#1B8F5A>+" + t.amount + "</color>" : "<color=#C62828>" + t.amount + "</color>";
            Row(walletList, "<b>" + t.what + "</b>  <size=75%><color=#8A90A0>" + t.time + "</color></size>\n<size=110%>NT$ " + amt + "</size>", 0f, Color.white);
        }
    }

    void FillFriends()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var f in data.friends)
        {
            int bars = Mathf.RoundToInt(f.friendship / 10f);
            string hex = ColorUtility.ToHtmlStringRGB(f.color);
            sb.Append("<b><color=#").Append(hex).Append(">").Append(f.name).Append("</color></b>  <color=#8A90A0>").Append(f.role).Append("</color>\n");
            sb.Append("<color=#").Append(hex).Append(">").Append(new string('|', bars * 2)).Append("</color><color=#D0D3DA>").Append(new string('|', (10 - bars) * 2)).Append("</color>  ")
              .Append(f.friendship).Append(" / 100\n");
            sb.Append(f.talkedToday ? "<color=#1B8F5A>Talked today</color>" : "<color=#C77800>Say hi today!</color>").Append("\n\n");
        }
        sb.Append("<size=85%><color=#8A90A0>Friendship 40 and 80 unlock a reward. It drops if you ignore a friend for 2 days.</color></size>");
        friendsText.text = sb.ToString();
    }

    void FillSchedule()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("<b>").Append(data.dayLine).Append("</b>\n\n<b>Today</b>\n");
        foreach (var line in data.todayPlan) sb.Append(line).Append("\n");
        sb.Append("\n<b>Coming up</b>\n");
        if (data.upcoming.Count == 0) sb.Append("<color=#8A90A0>Nothing special.</color>\n");
        foreach (var line in data.upcoming) sb.Append(line).Append("\n");
        scheduleText.text = sb.ToString();
    }

    void FillScooter()
    {
        fuelFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(data.fuel / 100f), 1f);
        fuelFill.color = data.fuel < 20f ? new Color(0.9f, 0.2f, 0.15f) : new Color(0.95f, 0.55f, 0.15f);
        if (!data.hasScooter)
        {
            fuelFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            scooterText.text = "<b>You don't have an e-bike yet.</b>\n\nBuy one at the <b>E-bike Shop</b> down Big Eat Street, outside the main gate.\n\n" +
                               "An e-bike is much faster than walking. Charge it at the <b>Charging Station</b> farther down the street.\n\n<color=#8A90A0>No e-bike? Press B to call a free one.</color>";
            return;
        }
        scooterText.text = "<b>Battery: " + Mathf.RoundToInt(data.fuel) + "%</b>\n\n" +
                           (data.riding ? "You are riding it now.\n<color=#8A90A0>Press F to get off.</color>" : "Parked: " + data.scooterWhere + "\n<color=#8A90A0>Walk up to it and press F to ride.</color>") +
                           "\n\nW: pedal   S: brake / reverse   A / D: steer\nShift: full throttle   Space: hard brake\n<color=#C62828>No riding on the Fountain Plaza - campus security hands out fines!</color>" +
                           (data.fuel < 20f ? "\n\n<b><color=#C62828>Low battery! Go to the Charging Station.</color></b>" : "");
    }

    void FillWeather()
    {
        weatherText.text = data.weatherText;
        umbrellaButton.SetActive(data.canOrderUmbrella);
        if (raincoatButton != null) raincoatButton.SetActive(data.canOrderRaincoat);
    }

    // rebuilt only when the app is opened (rebuilding every refresh would reset the scroll position)
    void FillAwards()
    {
        awardsHeader.text = data.awardsHeader;
        Clear(awardsList);
        foreach (var line in data.achievements) Row(awardsList, line, 54f, Color.white);
        Row(awardsList, "<b>Endings discovered</b>", 40f, new Color(0.9f, 0.92f, 0.96f));
        foreach (var line in data.endings) Row(awardsList, line, 40f, Color.white);
    }

    void RebuildMap()
    {
        Clear(mapDynamic);
        Color grid = new Color32(121, 150, 122, 32);
        for (int i = -4; i <= 4; i++)
        {
            MapImage("North-south grid", new Vector2(i * 42f, 0f), new Vector2(1f, MapHeight - 16f), grid);
            if (i != 0) MapImage("East-west grid", new Vector2(0f, i * 55f), new Vector2(MapWidth - 16f, 1f), grid);
        }

        var water = new GameObject("Lake outlines", typeof(RectTransform), typeof(CanvasRenderer), typeof(CampusMapWater));
        water.transform.SetParent(mapDynamic, false);
        Stretch((RectTransform)water.transform, 0f, 0f, 0f, 0f);
        var waterGraphic = water.GetComponent<CampusMapWater>();
        waterGraphic.raycastTarget = false;
        waterGraphic.SetOutlines(data.lakeOutlines, CampusWorld.MapBounds.center, MapScale);

        foreach (var road in data.roads)
            MapRect("Road edge", road, new Color32(169, 187, 168, 255), Vector2.zero, 2.5f);
        foreach (var road in data.roads)
            MapRect("Road", road, new Color32(250, 249, 233, 255), Vector2.zero);
        foreach (var building in data.buildings)
        {
            MapRect("Building shadow", building, new Color32(124, 143, 126, 115), new Vector2(2f, -2f));
            MapRect("Building footprint", building, new Color32(191, 169, 145, 255), Vector2.zero);
            MapRect("Building roof", building, new Color32(217, 200, 173, 255), Vector2.zero, -2f);
        }

        var pins = new List<PhoneSnapshot.Pin>(data.pins);
        pins.Sort((a, b) => MapPinPriority(b).CompareTo(MapPinPriority(a)));
        selectedMapPin = pins.Find(pin => pin.target);
        var occupied = new List<Rect> { new Rect(MapWidth * 0.5f - 54f, MapHeight * 0.5f - 70f, 54f, 70f) };
        foreach (var pin in pins)
        {
            Vector2 pos = MapPos(pin.pos);
            occupied.Add(new Rect(pos - Vector2.one * 8f, Vector2.one * 16f));
        }
        if (data.lakeOutlines.Count > 0)
        {
            Vector3 lakeCenter = Vector3.zero;
            foreach (var point in data.lakeOutlines[0]) lakeCenter += point;
            lakeCenter /= data.lakeOutlines[0].Length;
            var waterName = Txt(mapDynamic, "寧靜湖", 16f, new Color32(26, 82, 95, 255),
                TextAlignmentOptions.Center, FontStyles.Bold);
            Vector2 pos = MapPos(lakeCenter);
            Vector2 size = new Vector2(66f, 22f);
            var center = Vector2.one * 0.5f;
            Anchor(waterName.rectTransform, center, center, center, pos, size);
            occupied.Add(new Rect(pos - size * 0.5f, size));
        }
        foreach (var pin in pins)
            if (MapPinPriority(pin) > 0) AddMapLabel(pin, occupied);

        var selection = MapImage("Selected marker halo", Vector2.zero, Vector2.one * 28f, new Color32(255, 238, 180, 190));
        ApplyRoundedSurface(selection);
        selectionMarker = selection.rectTransform;

        // Add targets last so their larger tap areas win in dense clusters.
        for (int i = pins.Count - 1; i >= 0; i--) AddMapPin(pins[i]);

        scooterMarker = MapMarker("Parked e-bike", MapScooter, 15f);
        playerMarker = MapMarker("Player location", MapPlayer, 22f);
        var arrow = Txt(playerMarker, "▲", 13f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(arrow.rectTransform, 0f, 0f, 0f, 0f);
    }

    static int MapPinPriority(PhoneSnapshot.Pin pin)
    {
        if (pin.target) return 3;
        if (pin.home || pin.landmark) return 2;
        return pin.streetVendor ? 1 : 0;
    }

    void AddMapLabel(PhoneSnapshot.Pin pin, List<Rect> occupied)
    {
        var label = Txt(mapDynamic, pin.name, 16f, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        var size = new Vector2(Mathf.Clamp(label.GetPreferredValues(pin.name).x + 14f, 34f, 135f), 22f);
        float side = pin.labelSide != 0 ? pin.labelSide : pin.pos.x < 0f ? -1f : 1f;
        float sideOffset = 10f + size.x * 0.5f;
        var offsets = new[]
        {
            new Vector2(side * sideOffset, 0f),
            new Vector2(0f, 22f),
            new Vector2(0f, -22f),
            new Vector2(-side * sideOffset, 0f)
        };
        foreach (var offset in offsets)
        {
            Vector2 pos = MapPos(pin.pos) + offset;
            var rect = new Rect(pos - size * 0.5f, size);
            if (!MapLabelArea.Contains(rect.min) || !MapLabelArea.Contains(rect.max) ||
                occupied.Exists(reserved => reserved.Overlaps(rect))) continue;

            var surface = MapImage("Place label", pos, size,
                pin.target ? new Color32(255, 238, 179, 255) : new Color32(248, 250, 241, 243));
            ApplyRoundedSurface(surface);
            label.transform.SetParent(surface.transform, false);
            Stretch(label.rectTransform, 4f, 0f, 4f, 0f);
            occupied.Add(new Rect(rect.min - Vector2.one * 2f, rect.size + Vector2.one * 4f));
            return;
        }

        label.gameObject.SetActive(false);
        Destroy(label.gameObject);
    }

    void AddMapPin(PhoneSnapshot.Pin pin)
    {
        var hit = MapImage("Open " + pin.name, MapPos(pin.pos), Vector2.one * 24f, Color.clear);
        hit.raycastTarget = true;
        var button = hit.gameObject.AddComponent<Button>();
        var dotColor = pin.target ? MapTarget : pin.home ? (Color)new Color32(66, 143, 97, 255) :
            pin.landmark ? ChatAccent : (Color)new Color32(108, 120, 114, 255);
        var dot = Img(hit.transform, "Place marker", dotColor);
        ApplyRoundedSurface(dot);
        Anchor(dot.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero,
            Vector2.one * (pin.target ? 16f : 10f));
        AddMapOutline(dot);
        button.targetGraphic = dot;
        button.onClick.AddListener(() =>
        {
            selectedMapPin = pin;
            UpdateMapDetails();
        });
    }

    RectTransform MapMarker(string name, Color color, float diameter)
    {
        var marker = MapImage(name, Vector2.zero, Vector2.one * diameter, color);
        ApplyRoundedSurface(marker);
        AddMapOutline(marker);
        return marker.rectTransform;
    }

    static void AddMapOutline(Image marker)
    {
        var outline = marker.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.white;
        outline.effectDistance = new Vector2(1.4f, -1.4f);
    }

    void UpdateMapMarkers()
    {
        playerMarker.anchoredPosition = MapPos(data.playerPos);
        playerMarker.localRotation = Quaternion.Euler(0f, 0f, -data.playerYaw);
        scooterMarker.gameObject.SetActive(data.hasScooterPos);
        if (data.hasScooterPos) scooterMarker.anchoredPosition = MapPos(data.scooterPos);
        UpdateMapDetails();
    }

    void UpdateMapDetails()
    {
        selectionMarker.gameObject.SetActive(selectedMapPin != null);
        if (navButton != null) navButton.gameObject.SetActive(selectedMapPin != null);
        if (selectedMapPin == null)
        {
            mapPlaceName.text = "Campus map";
            mapPlaceInfo.text = "";
            return;
        }
        bool navigatingHere = data != null && data.navigatingTo == selectedMapPin.name;
        if (navButtonText != null) navButtonText.text = navigatingHere ? "Stop" : "Navigate";
        if (navButton != null)
            navButton.GetComponent<Image>().color = navigatingHere ? new Color32(200, 70, 60, 255) : new Color32(30, 160, 200, 255);

        selectionMarker.anchoredPosition = MapPos(selectedMapPin.pos);
        mapPlaceName.text = selectedMapPin.name;
        Vector3 delta = selectedMapPin.pos - data.playerPos;
        float meters = new Vector2(delta.x, delta.z).magnitude;
        string type = navigatingHere ? "Navigating" : selectedMapPin.target ? "Current goal" : selectedMapPin.home ? "Home" : "Place";
        mapPlaceInfo.text = type + "   ·   " + Mathf.RoundToInt(meters) + " m away";
    }

    static Vector2 MapPos(Vector3 world)
    {
        return (new Vector2(world.x, world.z) - CampusWorld.MapBounds.center) * MapScale;
    }

    void MapRect(string name, Rect worldRect, Color color, Vector2 offset, float border = 0f)
    {
        Vector2 size = worldRect.size * MapScale + Vector2.one * border;
        if (size.x <= 0f || size.y <= 0f) return;
        Vector2 pos = MapPos(new Vector3(worldRect.center.x, 0f, worldRect.center.y));
        MapImage(name, pos + offset, size, color);
    }

    Image MapImage(string name, Vector2 pos, Vector2 size, Color color)
    {
        var image = Img(mapDynamic, name, color);
        var center = Vector2.one * 0.5f;
        Anchor(image.rectTransform, center, center, center, pos, size);
        return image;
    }

    // ------------------------------------------------------------------ helpers

    void LoadIconSprites()
    {
        var texture = Resources.Load<Texture2D>("Campus3D/PhoneIcons");
        if (texture == null || texture.width != texture.height * 7) return;
        int cell = texture.height;
        var pivot = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < appGlyphs.Length; i++)
            appGlyphs[i] = Sprite.Create(texture, new Rect(i * cell, 0f, cell, cell), pivot, 100f, 0, SpriteMeshType.FullRect);

        float border = cell * 0.25f;
        roundedSurface = Sprite.Create(texture, new Rect(6 * cell, 0f, cell, cell), pivot, 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    void ApplyRoundedSurface(Image image)
    {
        if (roundedSurface == null) return;
        image.sprite = roundedSurface;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2.4f;
    }

    void OnDestroy()
    {
        foreach (var glyph in appGlyphs)
            if (glyph != null) Destroy(glyph);
        if (roundedSurface != null) Destroy(roundedSurface);
    }

    RectTransform ScrollList(RectTransform parent)
    {
        var view = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        view.transform.SetParent(parent, false);
        var vrt = (RectTransform)view.transform;
        Stretch(vrt, 10f, 10f, 10f, 10f);
        view.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.02f);

        var content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(view.transform, false);
        var crt = (RectTransform)content.transform;
        crt.anchorMin = new Vector2(0f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(0.5f, 1f);
        crt.offsetMin = Vector2.zero;
        crt.offsetMax = Vector2.zero;
        var v = content.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f;
        v.padding = new RectOffset(4, 4, 4, 4);
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = content.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = view.AddComponent<ScrollRect>();
        scroll.content = crt;
        scroll.viewport = vrt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        return crt;
    }

    void Row(RectTransform list, string text, float minHeight, Color bg)
    {
        var row = new GameObject("Row", typeof(RectTransform), typeof(Image));
        row.transform.SetParent(list, false);
        row.GetComponent<Image>().color = bg;
        row.GetComponent<Image>().raycastTarget = false;
        var v = row.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(16, 16, 10, 10);
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var le = row.AddComponent<LayoutElement>();
        le.minHeight = minHeight;

        var t = Txt(row.transform, text, 21f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        t.richText = true;
    }

    static void Clear(RectTransform rt)
    {
        for (int i = rt.childCount - 1; i >= 0; i--)
        {
            var c = rt.GetChild(i).gameObject;
            c.SetActive(false);
            Destroy(c);
        }
    }

    static Image Img(Transform parent, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    static TMP_Text Txt(Transform parent, string text, float size, Color color, TextAlignmentOptions align, FontStyles style)
    {
        return GameUI3D.Text(parent, "Text", text, size, color, align, style);
    }

    static Button Btn(Transform parent, string label, Color textColor, float size, Action onClick)
    {
        var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = true;
        var b = go.GetComponent<Button>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        b.colors = colors;
        var t = GameUI3D.Text(go.transform, "Text", label, size, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(t.rectTransform, 4f, 4f, 4f, 4f);
        b.onClick.AddListener(() => onClick());
        return b;
    }

    static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }
}

// Draw the same shoreline vertices used by the campus mesh in map coordinates.
[RequireComponent(typeof(CanvasRenderer))]
public class CampusMapWater : MaskableGraphic
{
    IReadOnlyList<Vector3[]> outlines;
    Vector2 worldCenter;
    float scale;

    public void SetOutlines(IReadOnlyList<Vector3[]> lakeOutlines, Vector2 center, float mapScale)
    {
        outlines = lakeOutlines;
        worldCenter = center;
        scale = mapScale;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (outlines == null) return;
        Color32 shallow = new Color32(127, 184, 183, 255);
        Color32 deep = new Color32(93, 160, 174, 255);
        foreach (var outline in outlines)
        {
            if (outline.Length < 3) continue;
            Vector2 center = Vector2.zero;
            foreach (var point in outline) center += new Vector2(point.x, point.z);
            center /= outline.Length;

            int hub = mesh.currentVertCount;
            mesh.AddVert((center - worldCenter) * scale, deep, Vector2.zero);
            foreach (var point in outline)
                mesh.AddVert((new Vector2(point.x, point.z) - worldCenter) * scale, shallow, Vector2.zero);

            for (int i = 0; i < outline.Length; i++)
                mesh.AddTriangle(hub, hub + 1 + (i + 1) % outline.Length, hub + 1 + i);
        }
    }
}

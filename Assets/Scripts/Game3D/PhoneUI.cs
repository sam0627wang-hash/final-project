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

    public class Pin { public string name; public Vector3 pos; public bool target; public bool home; }
    public List<Pin> pins = new List<Pin>();
    public List<Rect> roads = new List<Rect>();
    public List<Rect> buildings = new List<Rect>();
    public Vector3 playerPos;
    public float playerYaw;
    public bool hasScooterPos;
    public Vector3 scooterPos;

    public bool hasScooter, riding;
    public float fuel;          // 0..100
    public string scooterWhere = "";
}

// The in-game phone (Tab). A home screen with app icons, and six apps:
// Messages, Map, Wallet, Friends, Schedule and Scooter.
public class PhoneUI : MonoBehaviour
{
    struct Message { public string from, text, time; public Color color; }
    struct Transaction { public string what, time; public int amount; }

    readonly List<Message> messages = new List<Message>();
    readonly List<Transaction> transactions = new List<Transaction>();
    public int Unread { get; private set; }
    public bool IsOpen { get { return gameObject.activeSelf; } }
    public Action onUnreadChanged;
    public Func<PhoneSnapshot> provider;

    PhoneSnapshot data = new PhoneSnapshot();
    RectTransform screen;
    TMP_Text statusClock, title;
    GameObject backButton;
    GameObject home;
    readonly Dictionary<string, GameObject> apps = new Dictionary<string, GameObject>();
    string currentApp = "";
    TMP_Text badge;
    GameObject badgeRoot;
    float refreshTimer;

    // app contents
    RectTransform messageList, walletList;
    TMP_Text walletBalance, walletSpent, friendsText, scheduleText, scooterText;
    Image fuelFill;
    RectTransform mapArea, mapDynamic;
    Image playerMarker, scooterMarker;

    static readonly Color Bezel = new Color(0.07f, 0.07f, 0.09f);
    static readonly Color ScreenBg = new Color(0.95f, 0.96f, 0.98f);
    static readonly Color Ink = new Color(0.12f, 0.14f, 0.2f);
    static readonly Color Soft = new Color(0.45f, 0.48f, 0.56f);

    const float MapSize = 400f;
    const float WorldSize = 170f;   // the map shows x and z from -85 to 85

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
        var back = Btn(bar.transform, "< Back", Soft, 24f, () => ShowApp(""));
        back.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        Anchor((RectTransform)back.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(120f, 50f));
        back.GetComponentInChildren<TMP_Text>().richText = false;
        backButton = back.gameObject;
        var close = Btn(bar.transform, "X", Soft, 26f, Close);
        close.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        Anchor((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(56f, 50f));

        BuildHome();
        BuildMessages();
        BuildMap();
        BuildWallet();
        apps["Friends"] = TextApp("Friends", out friendsText);
        apps["Schedule"] = TextApp("Schedule", out scheduleText);
        BuildScooterApp();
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

        var greet = Txt(rt, "Good morning!", 26f, Soft, TextAlignmentOptions.Center, FontStyles.Italic);
        Anchor(greet.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(0f, 40f));

        string[] names = { "Messages", "Map", "Wallet", "Friends", "Schedule", "Scooter" };
        Color[] colors =
        {
            new Color(0.02f, 0.78f, 0.33f), new Color(0.2f, 0.5f, 0.95f), new Color(0.95f, 0.7f, 0.15f),
            new Color(0.95f, 0.45f, 0.65f), new Color(0.55f, 0.35f, 0.85f), new Color(0.95f, 0.45f, 0.15f)
        };
        string[] glyphs = { "Msg", "Map", "$", "Fr", "Cal", "Go" };
        for (int i = 0; i < names.Length; i++)
        {
            int col = i % 3, row = i / 3;
            string app = names[i];
            var icon = Btn(rt, glyphs[i], Color.white, 34f, () => ShowApp(app));
            icon.GetComponent<Image>().color = colors[i];
            var irt = (RectTransform)icon.transform;
            Anchor(irt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2((col - 1) * 140f, -90f - row * 190f), new Vector2(104f, 104f));
            var label = Txt(rt, app, 22f, Ink, TextAlignmentOptions.Center, FontStyles.Normal);
            Anchor(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2((col - 1) * 140f, -200f - row * 190f), new Vector2(140f, 32f));

            if (app == "Messages")
            {
                var b = Img(irt, "Badge", new Color(0.92f, 0.15f, 0.15f));
                Anchor(b.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(38f, 38f));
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
        var page = AppPage("Scooter");
        var fuelLabel = Txt(page, "Fuel", 24f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Bold);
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

    void BuildMap()
    {
        var page = AppPage("Map");
        var frame = Img(page, "MapFrame", new Color(0.42f, 0.62f, 0.38f));
        mapArea = frame.rectTransform;
        Anchor(mapArea, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(MapSize, MapSize));
        frame.gameObject.AddComponent<RectMask2D>();

        var dyn = new GameObject("Dynamic", typeof(RectTransform));
        dyn.transform.SetParent(mapArea, false);
        mapDynamic = (RectTransform)dyn.transform;
        Stretch(mapDynamic, 0f, 0f, 0f, 0f);

        var legend = Txt(page, "<color=#FFD84D>Yellow</color> = where to go     <color=#2E7DF6>Blue</color> = you     <color=#F07A2A>Orange</color> = scooter",
            19f, Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        legend.richText = true;
        Anchor(legend.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -MapSize - 24f), new Vector2(-20f, 60f));
    }

    // ------------------------------------------------------------------ open / close / apps

    public void Toggle() { if (IsOpen) Close(); else Open(); }

    public void Open()
    {
        gameObject.SetActive(true);
        ShowApp("");
        Refresh();
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    void ShowApp(string app)
    {
        currentApp = app;
        home.SetActive(app == "");
        foreach (var kv in apps) kv.Value.SetActive(kv.Key == app);
        backButton.SetActive(app != "");
        title.text = app == "" ? "Home" : app;
        if (app == "Messages" && Unread > 0)
        {
            Unread = 0;
            if (onUnreadChanged != null) onUnreadChanged();
        }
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
        if (badgeRoot != null)
        {
            badgeRoot.SetActive(Unread > 0);
            badge.text = Unread > 9 ? "9+" : Unread.ToString();
        }
        switch (currentApp)
        {
            case "Messages": FillMessages(); break;
            case "Map": FillMap(); break;
            case "Wallet": FillWallet(); break;
            case "Friends": FillFriends(); break;
            case "Schedule": FillSchedule(); break;
            case "Scooter": FillScooter(); break;
        }
    }

    // ------------------------------------------------------------------ data from the game

    public void AddMessage(string from, string text, Color color, string time)
    {
        messages.Insert(0, new Message { from = from, text = text, color = color, time = time });
        if (messages.Count > 40) messages.RemoveAt(messages.Count - 1);
        if (!(IsOpen && currentApp == "Messages"))
        {
            Unread++;
            if (onUnreadChanged != null) onUnreadChanged();
        }
        if (IsOpen && currentApp == "Messages") FillMessages();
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
        Unread = 0;
        if (onUnreadChanged != null) onUnreadChanged();
    }

    // ------------------------------------------------------------------ filling the apps

    void FillMessages()
    {
        Clear(messageList);
        if (messages.Count == 0) { Row(messageList, "<i>No messages yet.</i>", 60f, Color.clear); return; }
        foreach (var m in messages)
        {
            string hex = ColorUtility.ToHtmlStringRGB(m.color);
            Row(messageList, "<b><color=#" + hex + ">" + m.from + "</color></b>  <size=75%><color=#8A90A0>" + m.time + "</color></size>\n" + m.text,
                0f, Color.white);
        }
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
            scooterText.text = "<b>You don't have a scooter yet.</b>\n\nBuy a used one at the <b>Scooter Shop</b> at the east end of Da Chi Street (outside the main gate).\n\n" +
                               "A scooter is much faster than walking. Fill up at the <b>Gas Station</b> at the west end of Da Chi Street.";
            return;
        }
        scooterText.text = "<b>Fuel: " + Mathf.RoundToInt(data.fuel) + "%</b>\n\n" +
                           (data.riding ? "You are riding it now.\n<color=#8A90A0>Press F to get off.</color>" : "Parked: " + data.scooterWhere + "\n<color=#8A90A0>Walk up to it and press F to ride.</color>") +
                           "\n\nHold Shift for full throttle.\n<color=#C62828>No riding on the Fountain Plaza - campus security hands out fines!</color>" +
                           (data.fuel < 20f ? "\n\n<b><color=#C62828>Low fuel! Go to the Gas Station.</color></b>" : "");
    }

    void FillMap()
    {
        Clear(mapDynamic);
        foreach (var r in data.roads) MapRect(r, new Color(0.62f, 0.62f, 0.64f));
        foreach (var r in data.buildings) MapRect(r, new Color(0.88f, 0.84f, 0.76f));
        foreach (var p in data.pins)
        {
            Color c = p.target ? new Color(1f, 0.85f, 0.2f) : p.home ? new Color(0.35f, 0.8f, 0.45f) : Color.white;
            var dot = Img(mapDynamic, "Pin", c);
            Anchor(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), MapPos(p.pos), new Vector2(p.target ? 16f : 10f, p.target ? 16f : 10f));
            var o = dot.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.6f);
            if (p.target || p.home)
            {
                var label = Txt(mapDynamic, p.name, 15f, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
                Anchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), MapPos(p.pos) + new Vector2(0f, 9f), new Vector2(160f, 22f));
                label.outlineWidth = 0.25f;
                label.outlineColor = new Color32(255, 255, 255, 255);
            }
        }
        if (data.hasScooterPos)
        {
            var sc = Img(mapDynamic, "Scooter", new Color(0.94f, 0.48f, 0.16f));
            Anchor(sc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), MapPos(data.scooterPos), new Vector2(14f, 14f));
            sc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
        // you: a blue arrow (a square with a pointer)
        var me = Img(mapDynamic, "You", new Color(0.18f, 0.49f, 0.96f));
        Anchor(me.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), MapPos(data.playerPos), new Vector2(18f, 18f));
        me.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -data.playerYaw + 45f);
        var mo = me.gameObject.AddComponent<Outline>();
        mo.effectColor = Color.white;
        mo.effectDistance = new Vector2(2f, -2f);
        var nose = Img(me.rectTransform, "Nose", Color.white);
        Anchor(nose.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(7f, 7f));
    }

    Vector2 MapPos(Vector3 world)
    {
        return new Vector2(world.x / WorldSize * MapSize, world.z / WorldSize * MapSize);
    }

    void MapRect(Rect r, Color c)
    {
        var img = Img(mapDynamic, "R", c);
        Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            MapPos(new Vector3(r.center.x, 0f, r.center.y)), new Vector2(r.width / WorldSize * MapSize, r.height / WorldSize * MapSize));
    }

    // ------------------------------------------------------------------ helpers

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

using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// The 3D version of the game. Same rules as the original GameManager, but instead of clicking
// through menus you walk around campus:
//   Morning   -> Breakfast: Convenience Store, Breakfast Shop or Home (commuter)
//   (Working student) -> Part-time shift at the Cafe
//   Noon      -> Lunch: Cafeteria or Restaurant
//   Evening   -> Dinner: Convenience Store (instant noodles), Cafeteria, Restaurant or Home (commuter)
//   Night     -> Today's event: a classmate with a "!" somewhere on campus,
//                or the Classroom Building (midterm / final exams) / Administration Building (fees due)
//   Then go Home to sleep. Survive 30 days.
//
// Everything (campus, player, camera, UI) is built in code, so the scene only needs
// one empty GameObject with this component on it.
public class Campus3DGame : MonoBehaviour
{
    [Header("Game Settings")]
    public int totalDays = 30;
    public float interactRadius = 3.2f;

    enum State { Select, Customize, Walking, Card, Minigame, Ended }

    class Phase
    {
        public string kind;     // "meal", "work", "event", "sleep"
        public string label;    // shown in the top bar
        public float hour;      // time of day (lighting)
        public GameEvent card;  // the options for meal / work phases
    }

    // game data (same as the original)
    EventDatabase database;
    SoundFx sfx;
    StatsModel stats;
    CharacterProfile profile;
    string playerName = "Player";
    int day;
    readonly HashSet<string> flags = new HashSet<string>();
    bool hasShown;
    int shownMoney, shownEnergy, shownGrade, shownMood;

    // 3D world
    CampusWorld world;
    PlayerController3D player;
    Transform playerVisual;
    Transform guideArrow;   // yellow arrow on the ground pointing to where you need to go
    PlayerAppearance appearance = new PlayerAppearance();
    bool appearanceCustomized;
    CharacterProfile pendingProfile;
    Vector3 previewCamPos, previewLookAt;
    TextMeshPro nameplate;
    CameraFollow3D cameraFollow;
    Camera cam;
    Light sun;
    GameUI3D ui;

    // day flow
    State state;
    List<Phase> phases = new List<Phase>();
    int phaseIndex;
    GameEvent todaysEvent;
    Place eventPlace;
    Place eventMarker;
    Place lastNear;
    Coroutine bannerRoutine, toastRoutine;

    // living campus: friends and random encounters
    List<CampusFriend> friends = new List<CampusFriend>();
    readonly List<Place> extraPlaces = new List<Place>();
    readonly Dictionary<Place, GameEvent> encounters = new Dictionary<Place, GameEvent>();
    readonly List<GameEvent> encounterDeck = new List<GameEvent>();
    public float encounterChance = 0.55f;   // per meal / work phase

    // clock: the time of day moves with what you do (meals 30 min, work N hours, pool N hours...)
    float clock = 8f;

    // billiards
    public int poolPricePerHour = 170;
    public int maxPoolHours = 4;
    bool playedPoolToday;
    bool rodeHomeToday;   // commuter: already took the evening bus home today

    // scooter
    public int scooterPrice = 6000;
    public float fuelPerMeter = 0.12f;       // a full tank lasts about 800 m
    public float gasPricePerPercent = 1.5f;  // a full tank costs about NT$150
    public int plazaFine = 300;
    bool hasScooter;
    float fuel = 100f;
    CampusWorld.ScooterModel scooter;
    Vector3 lastRidePos;
    float plazaTimer, fineCooldown;
    bool warnedPlaza;

    // phone
    string moneyReason;     // what the next money change is for (shown in the Wallet app)
    string encounterTitle;
    bool momHelped;

    // ------------------------------------------------------------------ setup

    void Start()
    {
        sfx = gameObject.AddComponent<SoundFx>();
        database = gameObject.AddComponent<EventDatabase>();

        BuildCameraAndLight();
        world = CampusWorld.Build();
        BuildPlayer();
        cameraFollow.target = player.transform;
        cameraFollow.hideWhenClose = playerVisual;
        player.cameraTransform = cam.transform;

        ui = GameUI3D.Build();
        SpawnFriends();
        ui.skipButton.onClick.AddListener(OnSkip);
        ui.phone.provider = BuildSnapshot;
        ui.phone.onUnreadChanged = UpdatePhoneBadge;
        ui.phoneButton.onClick.AddListener(() => { if (state == State.Walking) TogglePhone(); });
        ui.restartButton.onClick.AddListener(Restart);

        ShowCharacterSelect();
    }

    void BuildCameraAndLight()
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.1f;   // smaller, so nothing gets cut off when the camera is close to a wall
        cam.farClipPlane = 300f;
        camGo.AddComponent<AudioListener>();
        cameraFollow = camGo.AddComponent<CameraFollow3D>();

        var sunGo = new GameObject("Sun");
        sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.8f;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 140f;
    }

    void BuildPlayer()
    {
        var go = new GameObject("Player");
        go.layer = 2;   // "Ignore Raycast": the camera's wall check must not hit the player
        go.transform.position = world.spawnPoint;
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0f, 0.92f, 0f);
        cc.stepOffset = 0.4f;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);

        playerVisual = visual;
        PlayerAppearance.Build(visual, appearance);

        guideArrow = new GameObject("GuideArrow").transform;
        guideArrow.SetParent(go.transform, false);
        guideArrow.localPosition = new Vector3(0f, 0.08f, 0f);
        Color arrowColor = new Color(1f, 0.85f, 0.15f);
        CampusWorld.Prim(PrimitiveType.Cube, "Shaft", guideArrow, new Vector3(0f, 0f, 1.3f), new Vector3(0.18f, 0.03f, 0.7f), arrowColor, false, true);
        var headL = CampusWorld.Prim(PrimitiveType.Cube, "HeadL", guideArrow, new Vector3(-0.17f, 0f, 1.68f), new Vector3(0.14f, 0.03f, 0.5f), arrowColor, false, true);
        headL.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        var headR = CampusWorld.Prim(PrimitiveType.Cube, "HeadR", guideArrow, new Vector3(0.17f, 0f, 1.68f), new Vector3(0.14f, 0.03f, 0.5f), arrowColor, false, true);
        headR.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
        guideArrow.gameObject.SetActive(false);

        nameplate = CampusWorld.Label3D(go.transform, go.transform.position + Vector3.up * 2.8f, "Player", 5f, Color.white);

        player = go.AddComponent<PlayerController3D>();
        player.visual = visual;
        player.canMove = false;
        player.Teleport(world.spawnPoint, world.spawnYaw);
    }

    // ------------------------------------------------------------------ character select / start

    void ShowCharacterSelect()
    {
        state = State.Select;
        player.canMove = false;
        ClearEventMarker();
        HighlightNothing();
        ui.hudRoot.SetActive(false);
        ui.endingPanel.SetActive(false);
        ui.cardUI.gameObject.SetActive(false);
        ui.appearanceUI.Hide();
        cameraFollow.enabled = true;
        world.SetHome(profile != null ? profile.id : "renter");
        player.Teleport(world.spawnPoint, world.spawnYaw);
        cameraFollow.yaw = world.spawnYaw - 90f;   // look from the side, so the camera isn't inside the house
        cameraFollow.SnapToTarget();
        foreach (var f in friends) { f.ResetState(); UpdateFriendLabel(f); }
        ClearCampusStuff();
        RemoveScooter();
        ui.phone.Close();
        ui.phone.ClearAll();
        momHelped = false;
        SetTimeOfDay(8f);
        ui.characterUI.Show(CharacterProfile.All(), ShowCustomize);
    }

    // ------------------------------------------------------------------ appearance

    void ShowCustomize(CharacterProfile picked)
    {
        state = State.Customize;
        pendingProfile = picked;
        player.canMove = false;
        if (!appearanceCustomized) appearance.shirt = PlayerAppearance.DefaultShirtFor(picked.id);
        world.SetHome(picked.id);   // the rental, the dorm or the bus stop appears behind the player
        PlayerAppearance.Build(playerVisual, appearance);
        nameplate.text = ui.characterUI.PlayerName;
        nameplate.gameObject.SetActive(false);   // the big name tag would cover the close-up

        // close-up camera in front of the player; the player stands on the left, the panel is on the right
        player.Teleport(world.spawnPoint, world.spawnYaw);
        Vector3 fwd = player.transform.forward;
        Vector3 pos = player.transform.position;
        previewCamPos = pos + fwd * 3.6f + Vector3.up * 1.5f;
        Vector3 camRight = Vector3.Cross(Vector3.up, -fwd).normalized;
        previewLookAt = pos + Vector3.up * 1.15f + camRight * 1.0f;
        cameraFollow.enabled = false;
        cam.transform.position = previewCamPos;
        cam.transform.LookAt(previewLookAt);

        ui.appearanceUI.Show(appearance, picked.displayName + "  -  " + ui.characterUI.PlayerName,
            () => PlayerAppearance.Build(playerVisual, appearance),
            () =>
            {
                appearanceCustomized = true;
                ui.appearanceUI.Hide();
                nameplate.gameObject.SetActive(true);
                player.Teleport(world.spawnPoint, world.spawnYaw);
                cameraFollow.enabled = true;
                cameraFollow.yaw = world.spawnYaw - 90f;
                cameraFollow.SnapToTarget();
                StartGame(pendingProfile);
            },
            () =>
            {
                ui.appearanceUI.Hide();
                nameplate.gameObject.SetActive(true);
                ShowCharacterSelect();
            });
    }

    // drag on the 3D preview to turn the character around
    void UpdateCustomize()
    {
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed && !ui.appearanceUI.PointerOverPanel())
        {
            float dx = mouse.delta.ReadValue().x;
            player.transform.Rotate(Vector3.up, -dx * 0.5f, Space.World);
        }
        cam.transform.position = previewCamPos;
        cam.transform.LookAt(previewLookAt);
    }

    void StartGame(CharacterProfile picked)
    {
        profile = picked;
        playerName = ui.characterUI.PlayerName;
        stats = new StatsModel(profile);
        flags.Clear();
        database.SetCharacter(profile.id);
        hasShown = false;
        day = 0;

        nameplate.text = playerName;

        ui.hudRoot.SetActive(true);
        NextDay();
    }

    // ------------------------------------------------------------------ day flow

    void NextDay()
    {
        ClearEventMarker();
        ClearCampusStuff();
        if (day > 0) FriendsNewDay();
        day++;
        if (day > totalDays)
        {
            ShowEnding(null);
            return;
        }

        // the only automatic daily changes: energy (e.g. the commute), and the commuter's morning bus ride
        ParkScooterAtHome();
        if (profile.busFare > 0) moneyReason = "Bus to campus";
        stats.Apply(new Effect { energy = -profile.dailyEnergyCost, money = -profile.busFare });
        rodeHomeToday = false;

        phases = BuildPhases();
        phaseIndex = 0;
        clock = phases[0].hour;
        playedPoolToday = false;
        SetTimeOfDay(clock);
        RefreshUI();
        ShowBanner("Day " + day);
        if (profile.busFare > 0) ShowToast("Bus to campus  -NT$" + profile.busFare);

        string fail = stats.CheckFail();
        if (fail != null) { ShowEnding(fail); return; }

        phaseIndex = -1;
        AdvancePhase();
        if (state == State.Walking) DailyMessages();
    }

    List<Phase> BuildPhases()
    {
        var list = new List<Phase>();
        list.Add(new Phase { kind = "meal", label = "Breakfast", hour = 8f, card = DayCards.Meal("Breakfast", profile) });
        if (profile.hourlyWage > 0)
            list.Add(new Phase { kind = "work", label = "Work", hour = 9f, card = DayCards.Work(profile) });
        list.Add(new Phase { kind = "meal", label = "Lunch", hour = 12.5f, card = DayCards.Meal("Lunch", profile) });
        list.Add(new Phase { kind = "meal", label = "Dinner", hour = 18f, card = DayCards.Meal("Dinner", profile) });
        list.Add(new Phase { kind = "event", label = "Evening", hour = 19.5f });
        list.Add(new Phase { kind = "sleep", label = "Night", hour = 22f });
        return list;
    }

    Phase Current { get { return (phaseIndex >= 0 && phaseIndex < phases.Count) ? phases[phaseIndex] : null; } }

    void AdvancePhase()
    {
        phaseIndex++;
        if (phaseIndex >= phases.Count) { NextDay(); return; }

        var ph = Current;
        clock = Mathf.Max(clock, ph.hour);   // a phase can't start before its usual time, but can start later
        SetTimeOfDay(clock);
        lastNear = null;

        if (ph.kind == "event")
        {
            PrepareEvent();
            if (eventPlace == null) { AdvancePhase(); return; }
        }

        if (ph.kind == "meal" || ph.kind == "work") MaybeSpawnCampusStuff();

        RefreshUI();
        UpdateHighlights();
        UpdateObjective();

        state = State.Walking;
        player.canMove = true;
    }

    // Picks today's event (same rules as the original) and decides where it happens.
    void PrepareEvent()
    {
        GameEvent ev;
        Place where = null;
        switch (Milestones.Today(day, totalDays))
        {
            case Milestones.Kind.Midterm: ev = Milestones.Exam(false, stats); where = world.Get(CampusWorld.Hall); break;
            case Milestones.Kind.Final:   ev = Milestones.Exam(true, stats);  where = world.Get(CampusWorld.Hall); break;
            case Milestones.Kind.Tuition: ev = Milestones.Tuition(profile);   where = world.Get(CampusWorld.Admin); break;
            default:
                ev = database.DrawFollowUp(flags);   // yesterday's choices come back to haunt you
                if (ev == null) ev = database.Draw();
                if (ev != null)
                {
                    eventMarker = world.SpawnEventMarker(ev.title);
                    where = eventMarker;
                }
                break;
        }

        // flags only last until today's event; today's choices may set new ones for tomorrow
        flags.Clear();

        if (ev == null) Debug.LogError("No event available to draw");
        todaysEvent = ev;
        eventPlace = ev != null ? where : null;
    }

    // Which building each meal option belongs to
    static string PlaceFor(GameEvent card, Choice c)
    {
        if (card.id == "work_hours") return CampusWorld.Workplace;
        switch (c.label)
        {
            case "Convenience store":
            case "Instant noodles": return CampusWorld.Store;
            case "Breakfast shop": return CampusWorld.BreakfastShop;
            case "Cafeteria":
            case "Set meal": return CampusWorld.Cafeteria;
            case "Restaurant": return CampusWorld.Restaurant;
            case "Eat at home": return CampusWorld.Home;
            default: return CampusWorld.Cafeteria;
        }
    }

    // Places the player should go to right now
    HashSet<Place> Targets()
    {
        var set = new HashSet<Place>();
        var ph = Current;
        if (ph == null) return set;

        if (ph.kind == "meal" || ph.kind == "work")
        {
            // choice 0 is always "Skip it" / "Day off" (that's the Skip button)
            for (int i = 1; i < ph.card.choices.Length; i++)
            {
                var p = world.Get(PlaceFor(ph.card, ph.card.choices[i]));
                if (p != null) set.Add(p);
            }
        }
        else if (ph.kind == "event")
        {
            if (eventPlace != null) set.Add(eventPlace);
        }
        else if (ph.kind == "sleep")
        {
            set.Add(world.Get(CampusWorld.Home));
        }
        return set;
    }

    void UpdateHighlights()
    {
        var targets = Targets();
        foreach (var p in world.places.Values) p.SetHighlighted(targets.Contains(p));
    }

    void HighlightNothing()
    {
        foreach (var p in world.places.Values) p.SetHighlighted(false);
    }

    void UpdateObjective()
    {
        var ph = Current;
        if (ph == null) return;

        string text;
        bool showSkip = false;

        if (ph.kind == "meal" || ph.kind == "work")
        {
            var names = new List<string>();
            foreach (var p in Targets()) names.Add(p.displayName);

            if (ph.kind == "meal")
                text = "<b>" + ph.label + " time</b>\nHead to: " + JoinNames(names) + ".\nFollow the yellow markers, or skip the meal.";
            else
                text = "<b>Part-time work</b>\nGo to the " + JoinNames(names) + " to pick your hours,\nor take the day off.";

            var skip = ph.card.choices[0];
            string label = ph.kind == "meal" ? "Skip " + ph.label.ToLower() : "Take the day off";
            string fx = EffectText.Format(skip.effect, GameUI3D.GainHex, GameUI3D.LossHex);
            ui.skipLabel.text = label + (fx == "" ? "" : "\n<size=70%>" + fx + "</size>");
            showSkip = true;
        }
        else if (ph.kind == "event")
        {
            switch (Milestones.Today(day, totalDays))
            {
                case Milestones.Kind.Midterm: text = "<b>Midterm exams today!</b>\nGo to the Classroom Building."; break;
                case Milestones.Kind.Final:   text = "<b>Final exams today!</b>\nGo to the Classroom Building. This is it."; break;
                case Milestones.Kind.Tuition: text = "<b>Fees are due today.</b>\nGo to the Administration Building."; break;
                default: text = "<b>Something is happening on campus.</b>\nFind the classmate with the <color=#FFD84D>!</color> marker."; break;
            }
        }
        else
        {
            text = "<b>It's getting late.</b>\nGo home and get some sleep.";
        }

        ui.objectiveText.text = text;
        ui.skipButton.gameObject.SetActive(showSkip);
    }

    static string JoinNames(List<string> names)
    {
        if (names.Count == 0) return "";
        if (names.Count == 1) return names[0];
        return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " or " + names[names.Count - 1];
    }

    // ------------------------------------------------------------------ walking & interacting

    void Update()
    {
        if (state == State.Customize) { UpdateCustomize(); return; }
        var kb = Keyboard.current;

        // the phone (Tab) can be used whenever you're walking around
        if (kb != null && state == State.Walking && kb.tabKey.wasPressedThisFrame) TogglePhone();
        if (kb != null && ui.phone.IsOpen && kb.escapeKey.wasPressedThisFrame) TogglePhone();

        if (state != State.Walking || ui.phone.IsOpen)
        {
            if (ui != null && ui.promptRoot.activeSelf) ui.promptRoot.SetActive(false);
            if (guideArrow != null && guideArrow.gameObject.activeSelf) guideArrow.gameObject.SetActive(false);
            if (state != State.Walking && ui.phone.IsOpen) ui.phone.Close();
            return;
        }

        Vector3 pos = player.transform.position;
        UpdateScooter(pos, kb);
        UpdateGuideArrow(pos);
        if (CheckEncounters(pos)) return;

        extraPlaces.Clear();
        if (eventMarker != null) extraPlaces.Add(eventMarker);
        foreach (var f in friends) extraPlaces.Add(f.place);

        var near = world.Nearest(pos, interactRadius, extraPlaces);
        bool pressE = kb != null && kb.eKey.wasPressedThisFrame;

        if (near == null)
        {
            if (ui.promptRoot.activeSelf) ui.promptRoot.SetActive(false);
            lastNear = null;
            return;
        }

        // you get off the scooter before going inside or talking to someone (but not at the gas station)
        if (pressE && player.riding && near.id != CampusWorld.GasStation) Dismount();

        var friend = FriendAt(near);
        if (friend != null)
        {
            ShowPrompt(near, friend.talkedToday
                ? friend.name + ": \"See you tomorrow!\""
                : "<color=#FFD84D>[E]</color>  Talk to " + friend.FullName);
            if (!friend.talkedToday && pressE) TalkTo(friend);
            return;
        }

        if (near.id == CampusWorld.Billiards)
        {
            ShowPrompt(near, playedPoolToday
                ? "Billiards Hall  -  Kai: \"Come back tomorrow!\""
                : "<color=#FFD84D>[E]</color>  Play pool with Kai  (NT$" + poolPricePerHour + " / hour)");
            if (!playedPoolToday && pressE) OfferPool(near);
            return;
        }

        if (near.id == CampusWorld.ScooterShop)
        {
            ShowPrompt(near, "<color=#FFD84D>[E]</color>  Scooter Shop" + (hasScooter ? "" : "  (used scooter NT$" + scooterPrice + ")"));
            if (pressE) OfferScooter();
            return;
        }

        if (near.id == CampusWorld.GasStation)
        {
            ShowPrompt(near, "<color=#FFD84D>[E]</color>  Gas Station" + (hasScooter ? "  (fuel " + Mathf.RoundToInt(fuel) + "%)" : ""));
            if (pressE) OfferGas();
            return;
        }

        bool isTarget = Targets().Contains(near);
        ShowPrompt(near, isTarget
            ? "<color=#FFD84D>[E]</color>  " + near.action
            : near.displayName + "  -  nothing to do here right now");

        if (isTarget && pressE)
            Interact(near);
    }

    void ShowPrompt(Place near, string text)
    {
        if (near != lastNear || !ui.promptRoot.activeSelf || ui.promptText.text != text)
        {
            ui.promptText.text = text;
            ui.promptRoot.SetActive(true);
            lastNear = near;
        }
    }

    // ------------------------------------------------------------------ phone

    void TogglePhone()
    {
        if (ui.phone.IsOpen)
        {
            ui.phone.Close();
            player.canMove = state == State.Walking;
        }
        else
        {
            ui.phone.Open();
            player.canMove = false;
        }
    }

    void UpdatePhoneBadge()
    {
        int n = ui.phone.Unread;
        ui.phoneBadge.SetActive(n > 0);
        ui.phoneBadgeText.text = n > 9 ? "9+" : n.ToString();
    }

    string Stamp()
    {
        return "Day " + Mathf.Max(1, day) + "  " + Clock(clock);
    }

    void Msg(string from, string text, Color color)
    {
        ui.phone.AddMessage(from, text, color, Stamp());
        ShowToast("New message from " + from + "  [Tab]");
    }

    PhoneSnapshot BuildSnapshot()
    {
        var snap = new PhoneSnapshot();
        snap.clock = Clock(clock);
        if (profile != null) snap.dayLine = profile.displayName + "   Day " + Mathf.Min(day, totalDays) + " / " + totalDays;
        if (stats != null) { snap.money = stats.Money; snap.totalSpent = stats.TotalSpent; }

        foreach (var f in friends)
            snap.friends.Add(new PhoneSnapshot.Friend { name = f.name, role = f.role, friendship = f.friendship, talkedToday = f.talkedToday, color = f.look.ShirtColor });

        for (int i = 0; i < phases.Count; i++)
        {
            var ph = phases[i];
            string status = i < phaseIndex ? "  <color=#8A90A0>done</color>" : i == phaseIndex ? "  <color=#1B8F5A><b>now</b></color>" : "";
            snap.todayPlan.Add(Clock(ph.hour) + "   " + ph.label + status);
        }
        for (int d = day + 1; d <= totalDays && snap.upcoming.Count < 3; d++)
        {
            var k = Milestones.Today(d, totalDays);
            if (k == Milestones.Kind.None) continue;
            string what = k == Milestones.Kind.Midterm ? "Midterm exams" : k == Milestones.Kind.Final ? "Final exams" : "Fees due";
            snap.upcoming.Add("Day " + d + ":  " + what + "  <color=#8A90A0>(in " + (d - day) + (d - day == 1 ? " day)" : " days)") + "</color>");
        }

        var targets = Targets();
        var homePlace = world.Get(CampusWorld.Home);
        foreach (var p in world.places.Values)
            snap.pins.Add(new PhoneSnapshot.Pin { name = p.displayName, pos = p.door, target = targets.Contains(p), home = p == homePlace });
        if (eventMarker != null) snap.pins.Add(new PhoneSnapshot.Pin { name = "Event", pos = eventMarker.door, target = true });
        snap.roads = world.roadRects;
        snap.buildings = world.buildingRects;
        snap.playerPos = player.transform.position;
        snap.playerYaw = player.transform.eulerAngles.y;

        snap.hasScooter = hasScooter;
        snap.riding = player.riding;
        snap.fuel = fuel;
        if (hasScooter && !player.riding && scooter != null)
        {
            snap.hasScooterPos = true;
            snap.scooterPos = scooter.root.position;
            snap.scooterWhere = NearestPlaceName(scooter.root.position);
        }
        return snap;
    }

    string NearestPlaceName(Vector3 pos)
    {
        string best = "somewhere on campus";
        float bestD = float.MaxValue;
        foreach (var p in world.places.Values)
        {
            float d = (p.door - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = "near " + p.displayName; }
        }
        return best;
    }

    // daily messages: reminders, friends chatting, Mom
    void DailyMessages()
    {
        if (day == 1)
        {
            Msg("CCU", "Welcome to National Chung Cheng University! Open the Schedule app to see what's coming up.", new Color(0.2f, 0.45f, 0.8f));
            if (friends.Count > 0) Msg(friends[0].name, "Hey! I'm hanging out by the Administration Building. Come say hi!", friends[0].look.ShirtColor);
            return;
        }

        int midGap = Milestones.MidtermDay(totalDays) - day;
        int finalGap = totalDays - day;
        int feeGap = Milestones.TuitionDay(totalDays) - day;
        var jamie = friends.Find(x => x.id == "jamie");
        if (jamie != null && (midGap == 3 || midGap == 1))
            Msg(jamie.name, "Midterms in " + midGap + (midGap == 1 ? " day" : " days") + "! Come find me on the library steps if you want study tips.", jamie.look.ShirtColor);
        if (jamie != null && (finalGap == 3 || finalGap == 1))
            Msg(jamie.name, "Finals in " + finalGap + (finalGap == 1 ? " day" : " days") + ". You've got this. Get some sleep!", jamie.look.ShirtColor);
        if (feeGap == 2)
            Msg("CCU Admin", "Reminder: fees are due in 2 days. Please come to the Administration Building.", new Color(0.2f, 0.45f, 0.8f));

        if (!momHelped && stats.Money < 1500 && profile.id != "worker")
        {
            momHelped = true;
            moneyReason = "Transfer from Mom";
            stats.Apply(new Effect { money = 500 });
            RefreshUI();
            Msg("Mom", "Are you eating properly? I sent you NT$500. Don't skip meals!", new Color(0.85f, 0.35f, 0.5f));
        }

        if (friends.Count > 0 && Random.value < 0.45f)
        {
            var f = friends[Random.Range(0, friends.Count)];
            string[] lines = FriendChat(f.id);
            Msg(f.name, lines[Random.Range(0, lines.Length)], f.look.ShirtColor);
        }
    }

    static string[] FriendChat(string id)
    {
        switch (id)
        {
            case "alex": return new[]
            {
                "Bro the Da Chi chicken rice place has a new menu. We HAVE to go.",
                "Did you take my charger again? Lol jk. ...unless?",
                "Lost at pool to Kai again. That guy is a machine.",
                "It's so hot today. Minxiong summer never ends."
            };
            case "jamie": return new[]
            {
                "Library's quiet this morning. Perfect for studying.",
                "Tip: review a little every day. Cramming never works.",
                "The professor hinted at what's on the exam today. Ask me about it!",
                "Coffee first, then calculus."
            };
            default: return new[]
            {
                "The fountain looks so pretty today!",
                "Did you finish the homework? I'm stuck on question 3...",
                "Bubble tea later? My treat... maybe.",
                "I saw the campus cat again! It ignored me. Rude."
            };
        }
    }

    // ------------------------------------------------------------------ scooter

    void UpdateScooter(Vector3 pos, Keyboard kb)
    {
        if (hasScooter)
            ui.scooterHud.text = "Scooter  <color=" + (fuel < 20f ? "#FF6B6B" : "#FFD84D") + ">Fuel " + Mathf.RoundToInt(fuel) + "%</color>" +
                                 (player.riding ? "   <size=80%>[F] get off   Shift: throttle</size>" : "   <size=80%>[F] ride (stand next to it)</size>");
        else if (ui.scooterHud.text != "") ui.scooterHud.text = "";

        if (kb != null && kb.fKey.wasPressedThisFrame)
        {
            if (player.riding) Dismount();
            else if (!hasScooter) ShowToast("You don't have a scooter. Buy one at the Scooter Shop on Da Chi Street.");
            else if (fuel <= 0f) ShowToast("Out of fuel! Go to the Gas Station.");
            else if (scooter != null && (scooter.root.position - pos).sqrMagnitude < 3f * 3f) Mount();
            else ShowToast("Your scooter is parked " + NearestPlaceName(scooter.root.position) + ".");
        }

        if (!player.riding) { lastRidePos = pos; return; }

        // fuel
        Vector3 d = pos - lastRidePos;
        d.y = 0f;
        lastRidePos = pos;
        fuel = Mathf.Max(0f, fuel - d.magnitude * fuelPerMeter);
        if (fuel <= 0f)
        {
            Dismount();
            ShowToast("Out of fuel! Go to the Gas Station to refill.");
            return;
        }

        // no riding on the Fountain Plaza
        fineCooldown -= Time.deltaTime;
        if (CampusWorld.PlazaRect.Contains(new Vector2(pos.x, pos.z)))
        {
            if (!warnedPlaza) { warnedPlaza = true; ShowToast("No riding on the Fountain Plaza! Campus security is watching."); }
            plazaTimer += Time.deltaTime;
            if (plazaTimer > 2.5f && fineCooldown <= 0f)
            {
                plazaTimer = 0f;
                if (Random.value < 0.35f)
                {
                    fineCooldown = 20f;
                    moneyReason = "Fine: riding on the plaza";
                    stats.Apply(new Effect { money = -plazaFine, mood = -3 });
                    RefreshUI();
                    Msg("Campus Security", "You were fined NT$" + plazaFine + " for riding a scooter on the Fountain Plaza.", new Color(0.3f, 0.3f, 0.35f));
                    string fail = stats.CheckFail();
                    if (fail != null) ShowEnding(fail);
                }
            }
        }
        else
        {
            plazaTimer = 0f;
            warnedPlaza = false;
        }
    }

    void Mount()
    {
        player.StartRiding(scooter.root, scooter.wheels);
        lastRidePos = player.transform.position;
    }

    void Dismount()
    {
        if (!player.riding) return;
        var t = player.StopRiding();
        if (t == null) return;
        t.SetParent(null, true);
        t.position = player.transform.position + player.transform.right * 1.0f;
        t.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, -6f);   // on its kickstand
    }

    // every morning the scooter is parked next to your home
    void ParkScooterAtHome()
    {
        if (!hasScooter || scooter == null) return;
        Dismount();
        Quaternion r = Quaternion.Euler(0f, world.spawnYaw, 0f);
        scooter.root.SetParent(null, true);
        scooter.root.position = world.spawnPoint + r * new Vector3(2.2f, 0f, 0f);
        scooter.root.rotation = r * Quaternion.Euler(0f, 0f, -6f);
    }

    void RemoveScooter()
    {
        if (player.riding) player.StopRiding();
        if (scooter != null) Destroy(scooter.root.gameObject);
        scooter = null;
        hasScooter = false;
        fuel = 100f;
        ui.scooterHud.text = "";
    }

    void OfferScooter()
    {
        if (hasScooter)
        {
            ui.cardUI.ShowResult("Scooter Shop", "\"Your scooter is running fine. Ride safe, and remember: no riding on the plaza!\"", CloseCard);
            state = State.Card;
            player.canMove = false;
            return;
        }
        var buy = new Choice
        {
            label = "Buy it (NT$" + scooterPrice + ")",
            effect = new Effect { money = -scooterPrice, mood = 6 },
            hint = "much faster"
        };
        var leave = new Choice { label = "Leave", effect = new Effect() };
        bool canAfford = stats.Money > scooterPrice;
        var ev = new GameEvent
        {
            id = "scooter_shop",
            title = "Scooter Shop",
            text = "A used 125cc scooter, full tank, NT$" + scooterPrice + ".\nPress F to ride once you have it. Refuel at the Gas Station." +
                   (canAfford ? "" : "\n\n<color=#C62828>You can't afford it right now.</color>"),
            choices = canAfford ? new[] { buy, leave } : new[] { leave }
        };
        OpenCard(ev, c =>
        {
            CloseCard();
            if (c != buy) return;
            if (sfx != null) sfx.Click();
            moneyReason = "Used scooter";
            stats.Apply(c.effect);
            RefreshUI();
            hasScooter = true;
            fuel = 100f;
            scooter = CampusWorld.BuildScooter(null, appearance.ShirtColor);
            scooter.root.position = player.transform.position + player.transform.right * 1.2f;
            scooter.root.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, -6f);
            ShowToast("You bought a scooter! Press F next to it to ride.");
            Msg("Scooter Shop", "Thanks for your purchase! Fill up at the Gas Station on the west end of Da Chi Street.", new Color(0.85f, 0.2f, 0.15f));
        });
    }

    void OfferGas()
    {
        if (!hasScooter)
        {
            ui.cardUI.ShowResult("Gas Station", "You don't have a scooter. The Scooter Shop is at the other end of Da Chi Street.", CloseCard);
            state = State.Card;
            player.canMove = false;
            return;
        }
        if (fuel >= 99f)
        {
            ui.cardUI.ShowResult("Gas Station", "Your tank is already full.", CloseCard);
            state = State.Card;
            player.canMove = false;
            return;
        }
        int cost = Mathf.CeilToInt((100f - fuel) * gasPricePerPercent);
        var fill = new Choice { label = "Fill up (NT$" + cost + ")", effect = new Effect { money = -cost } };
        var leave = new Choice { label = "Leave", effect = new Effect() };
        var ev = new GameEvent
        {
            id = "gas",
            title = "Gas Station",
            text = "Fuel: " + Mathf.RoundToInt(fuel) + "%." + (player.riding ? "" : "\n(If your scooter ran dry somewhere, the station will send someone to fill it up.)"),
            choices = new[] { fill, leave }
        };
        OpenCard(ev, c =>
        {
            CloseCard();
            if (c != fill) return;
            if (sfx != null) sfx.Click();
            moneyReason = "Gas";
            stats.Apply(c.effect);
            fuel = 100f;
            RefreshUI();
            ShowToast("Tank full!");
            string fail = stats.CheckFail();
            if (fail != null) ShowEnding(fail);
        });
    }

    // points at the nearest place you need to go; hidden when you're already there
    void UpdateGuideArrow(Vector3 pos)
    {
        Place best = null;
        float bestD = float.MaxValue;
        foreach (var t in Targets())
        {
            if (t == null) continue;
            Vector3 d = t.door - pos;
            d.y = 0f;
            if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = t; }
        }
        bool show = best != null && bestD > 5f * 5f;
        if (guideArrow.gameObject.activeSelf != show) guideArrow.gameObject.SetActive(show);
        if (!show) return;
        Vector3 dir = best.door - pos;
        dir.y = 0f;
        guideArrow.rotation = Quaternion.LookRotation(dir.normalized);
    }

    void Interact(Place place)
    {
        var ph = Current;
        if (ph == null) return;

        if (ph.kind == "meal" || ph.kind == "work")
        {
            var options = new List<Choice>();
            Choice busRide = null;
            for (int i = 1; i < ph.card.choices.Length; i++)
            {
                var c = ph.card.choices[i];
                if (PlaceFor(ph.card, c) != place.id) continue;
                // dinner at home means taking the bus home first (breakfast at home is before the morning ride)
                if (place.id == CampusWorld.Home && profile.busFare > 0 && ph.label == "Dinner" && !rodeHomeToday)
                {
                    var e = c.effect;
                    c = new Choice
                    {
                        label = c.label,
                        effect = new Effect { money = e.money - profile.busFare, energy = e.energy, grade = e.grade, mood = e.mood },
                        hint = "incl. bus home"
                    };
                    busRide = c;
                }
                options.Add(c);
            }
            if (options.Count == 0) return;

            var leave = new Choice { label = "Leave", effect = new Effect() };
            options.Add(leave);

            var ev = new GameEvent
            {
                id = ph.card.id + "_" + place.id,
                title = place.displayName + "  -  " + ph.card.title,
                text = ph.card.text,
                choices = options.ToArray()
            };
            OpenCard(ev, c =>
            {
                CloseCard();
                if (c == busRide) rodeHomeToday = true;
                if (c != leave) ApplyDayChoice(c);
            });
        }
        else if (ph.kind == "event")
        {
            if (todaysEvent != null) OpenCard(todaysEvent, OnEventChoice);
        }
        else if (ph.kind == "sleep")
        {
            bool needBus = profile.busFare > 0 && !rodeHomeToday;
            var sleep = new Choice { label = needBus ? "Take the bus home" : "Go to sleep", effect = new Effect { money = needBus ? -profile.busFare : 0 } };
            var stay = new Choice { label = "Not yet", effect = new Effect() };
            var ev = new GameEvent
            {
                id = "sleep",
                title = place.displayName,
                text = (needBus ? "Take the bus home (NT$" + profile.busFare + ") and call it a day?\n" : "Call it a day and go to sleep?\n")
                       + Milestones.Countdown(day + 1, totalDays),
                choices = new[] { sleep, stay }
            };
            OpenCard(ev, c =>
            {
                CloseCard();
                if (c == sleep)
                {
                    if (sfx != null) sfx.Click();
                    if (needBus)
                    {
                        rodeHomeToday = true;
                        moneyReason = "Bus home";
                        stats.Apply(sleep.effect);
                        RefreshUI();
                        string fail = stats.CheckFail();
                        if (fail != null) { ShowEnding(fail); return; }
                    }
                    NextDay();
                }
            }, needBus);
        }
    }

    void OpenCard(GameEvent ev, System.Action<Choice> onChosen, bool preview = true)
    {
        if (ui.phone.IsOpen) ui.phone.Close();
        state = State.Card;
        player.canMove = false;
        ui.promptRoot.SetActive(false);
        ui.cardUI.Show(ev, onChosen, preview);
    }

    void CloseCard()
    {
        ui.cardUI.gameObject.SetActive(false);
        if (state == State.Card)
        {
            state = State.Walking;
            player.canMove = true;
        }
    }

    // "6 hours" -> 6, "Day off" -> 0
    static int WorkHours(Choice c)
    {
        if (c == null || string.IsNullOrEmpty(c.label)) return 0;
        int h = 0;
        foreach (char ch in c.label)
        {
            if (ch >= '0' && ch <= '9') h = h * 10 + (ch - '0');
            else if (h > 0) break;
        }
        return h;
    }

    void OnSkip()
    {
        if (state != State.Walking) return;
        var ph = Current;
        if (ph == null || (ph.kind != "meal" && ph.kind != "work")) return;
        ApplyDayChoice(ph.card.choices[0]);
    }

    void ApplyDayChoice(Choice c)
    {
        if (sfx != null) sfx.Click();
        var ph = Current;
        if (ph != null && ph.kind == "work") clock += WorkHours(c);
        else clock += 0.5f;   // a meal takes half an hour
        moneyReason = ph == null ? c.label : ph.kind == "work" ? "Part-time job (" + c.label + ")" : c.label + " (" + ph.label + ")";
        stats.Apply(c.effect);
        RefreshUI();

        string fail = stats.CheckFail();
        if (fail != null) { ShowEnding(fail); return; }

        AdvancePhase();
    }

    void OnEventChoice(Choice choice)
    {
        if (sfx != null) sfx.Click();
        if (todaysEvent != null) moneyReason = todaysEvent.title;

        stats.Apply(choice.effect);

        // random outcome (optional)
        Outcome outcome = RollOutcome(choice.outcomes);
        if (outcome != null)
        {
            stats.Apply(outcome.effect);
            if (!string.IsNullOrEmpty(outcome.sets)) flags.Add(outcome.sets);
        }

        // chain flag (optional)
        if (!string.IsNullOrEmpty(choice.sets) && (choice.setChance <= 0 || Random.Range(0, 100) < choice.setChance))
            flags.Add(choice.sets);

        clock += 1f;   // the event takes about an hour
        RefreshUI();
        ClearEventMarker();

        string fail = stats.CheckFail();
        if (fail != null) { CloseCard(); ShowEnding(fail); return; }

        if (outcome != null && !string.IsNullOrEmpty(outcome.text))
        {
            string body = outcome.text;
            string effectLine = EffectText.Format(outcome.effect, ui.cardUI.resultGainColor, ui.cardUI.resultLossColor);
            if (effectLine != "") body += "\n\n" + effectLine;
            ui.cardUI.ShowResult(ResultTitle(outcome.effect), body, () => { CloseCard(); AdvancePhase(); });
        }
        else
        {
            CloseCard();
            AdvancePhase();
        }
    }

    Outcome RollOutcome(Outcome[] outcomes)
    {
        if (outcomes == null || outcomes.Length == 0) return null;

        int total = 0;
        foreach (var o in outcomes) total += Mathf.Max(0, o.chance);
        if (total <= 0) return null;

        int roll = Random.Range(0, total);
        foreach (var o in outcomes)
        {
            roll -= Mathf.Max(0, o.chance);
            if (roll < 0) return o;
        }
        return outcomes[outcomes.Length - 1];
    }

    string ResultTitle(Effect e)
    {
        int net = e.money / 100 + e.energy + e.grade + e.mood;
        if (net > 0) return "Good news!";
        if (net < 0) return "Bad luck...";
        return "Result";
    }

    void ClearEventMarker()
    {
        if (eventMarker != null) Destroy(eventMarker.gameObject);
        eventMarker = null;
    }

    // ------------------------------------------------------------------ lighting

    void SetTimeOfDay(float hour)
    {
        Color sunColor, sky, ambient;
        float intensity;

        if (hour <= 9f)       { sunColor = new Color(1f, 0.92f, 0.8f);  intensity = 1.1f;  sky = new Color(0.62f, 0.8f, 0.95f);  ambient = new Color(0.55f, 0.6f, 0.68f); }
        else if (hour <= 15f) { sunColor = new Color(1f, 0.98f, 0.95f); intensity = 1.3f;  sky = new Color(0.5f, 0.75f, 0.98f);  ambient = new Color(0.6f, 0.63f, 0.7f); }
        else if (hour <= 19f) { sunColor = new Color(1f, 0.65f, 0.4f);  intensity = 0.9f;  sky = new Color(0.98f, 0.6f, 0.42f);  ambient = new Color(0.5f, 0.42f, 0.42f); }
        else if (hour <= 20.5f) { sunColor = new Color(0.9f, 0.5f, 0.45f); intensity = 0.6f; sky = new Color(0.45f, 0.33f, 0.5f); ambient = new Color(0.35f, 0.3f, 0.4f); }
        else                  { sunColor = new Color(0.6f, 0.7f, 1f);   intensity = 0.35f; sky = new Color(0.08f, 0.1f, 0.2f);   ambient = new Color(0.22f, 0.25f, 0.35f); }

        float t = Mathf.InverseLerp(6f, 20f, hour);
        float elevation = hour > 20.5f ? 35f : Mathf.Sin(t * Mathf.PI) * 55f + 10f;
        sun.transform.rotation = Quaternion.Euler(elevation, -40f + t * 140f, 0f);
        sun.color = sunColor;
        sun.intensity = intensity;

        cam.backgroundColor = sky;
        RenderSettings.fogColor = sky;
        RenderSettings.ambientLight = ambient;
        world.SetLampsOn(hour >= 18f);
    }

    static string Clock(float hour)
    {
        hour = Mathf.Repeat(hour, 24f);
        int h = Mathf.FloorToInt(hour);
        int m = Mathf.RoundToInt((hour - h) * 60f);
        return h.ToString("00") + ":" + m.ToString("00");
    }

    // ------------------------------------------------------------------ UI

    void RefreshUI()
    {
        string text = profile.displayName + "   Day " + Mathf.Min(day, totalDays) + " / " + totalDays;
        var ph = Current;
        if (ph != null) text += "   " + Clock(clock) + " " + ph.label;
        string countdown = Milestones.Countdown(day, totalDays);
        if (countdown != "") text += "   |   " + countdown;
        ui.dayText.text = text;

        ui.moneyBar.SetValue(stats.Money, StatsModel.MaxMoney);
        ui.energyBar.SetValue(stats.Energy, StatsModel.MaxStat);
        ui.gradeBar.SetValue(stats.Grade, StatsModel.MaxStat);
        ui.moodBar.SetValue(stats.Mood, StatsModel.MaxStat);

        if (hasShown)
        {
            int dMoney = stats.Money - shownMoney;
            if (dMoney != 0) ui.phone.AddTransaction(string.IsNullOrEmpty(moneyReason) ? "Other" : moneyReason, dMoney, Stamp());
            int dEnergy = stats.Energy - shownEnergy;
            int dGrade = stats.Grade - shownGrade;
            int dMood = stats.Mood - shownMood;

            ui.moneyBar.PopDelta(dMoney);
            ui.energyBar.PopDelta(dEnergy);
            ui.gradeBar.PopDelta(dGrade);
            ui.moodBar.PopDelta(dMood);

            if (sfx != null)
            {
                int net = dMoney / 100 + dEnergy + dGrade + dMood;
                if (net > 0) sfx.Good();
                else if (net < 0) sfx.Bad();
            }
        }

        moneyReason = null;
        shownMoney = stats.Money;
        shownEnergy = stats.Energy;
        shownGrade = stats.Grade;
        shownMood = stats.Mood;
        hasShown = true;
    }

    void ShowBanner(string text)
    {
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(Banner(text));
    }

    IEnumerator Banner(string text)
    {
        var t = ui.bannerText;
        t.text = text;
        t.gameObject.SetActive(true);
        float time = 0f;
        const float duration = 1.8f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = time / duration;
            float alpha = k < 0.2f ? k / 0.2f : (k > 0.7f ? 1f - (k - 0.7f) / 0.3f : 1f);
            t.alpha = Mathf.Clamp01(alpha);
            t.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.2f, 1f, Mathf.Clamp01(k * 4f));
            yield return null;
        }
        t.gameObject.SetActive(false);
        bannerRoutine = null;
    }

    // ------------------------------------------------------------------ ending, score, leaderboard

    int ComputeScore(bool survived, int daysLived)
    {
        int score = daysLived * 10 + stats.Grade * 3 + stats.Mood * 2 + stats.Energy + stats.Money / 200;
        if (survived) score += 200;
        foreach (var f in friends) score += f.friendship / 5;   // friends are worth up to +20 each
        return Mathf.Max(0, score);
    }

    void ShowEnding(string failReason)
    {
        state = State.Ended;
        if (ui.phone.IsOpen) ui.phone.Close();
        if (player.riding) Dismount();
        player.canMove = false;
        ClearEventMarker();
        HighlightNothing();
        ui.cardUI.gameObject.SetActive(false);
        ui.promptRoot.SetActive(false);
        ui.skipButton.gameObject.SetActive(false);
        ui.endingPanel.SetActive(true);

        bool survived = failReason == null;
        int daysLived = survived ? totalDays : Mathf.Min(day, totalDays);
        int score = ComputeScore(survived, daysLived);

        var entry = new ScoreEntry
        {
            name = playerName,
            character = profile.displayName,
            score = score,
            days = daysLived,
            survived = survived
        };
        int rank;
        var board = Leaderboard.Add(entry, out rank);

        string summary;
        if (!survived)
        {
            ui.endingTitle.text = "Game Over";
            summary = profile.displayName + "\n" + failReason + "\n\nYou lasted until day " + daysLived;
            if (sfx != null) sfx.GameOver();
        }
        else
        {
            string title;
            if (stats.Grade >= 80 && stats.Mood >= 60) title = "Life Winner";
            else if (stats.Grade >= 80) title = "Overachiever (a bit tired)";
            else if (stats.Mood >= 80) title = "Happy-Go-Lucky";
            else if (stats.Money >= 5000) title = "Frugal Master";
            else title = "Made It Through the Month";

            ui.endingTitle.text = "Monthly Summary: " + title;
            summary =
                "Character: " + profile.displayName + "\n" +
                "Money left: " + stats.Money + "   Total spent: " + stats.TotalSpent + "\n" +
                "Energy: " + stats.Energy + "   Grade: " + stats.Grade + "   Mood: " + stats.Mood;
            if (sfx != null) sfx.Win();
        }

        var fs = new List<string>();
        foreach (var f in friends) fs.Add(f.name + " " + f.friendship);
        summary += "\nFriendship: " + string.Join("   ", fs.ToArray());

        summary += "\n\nScore: " + score + "     Rank: " + rank + " / " + Mathf.Max(board.Count, rank);
        ui.endingBody.text = summary;
        ui.leaderboardText.text = BuildBoard(board, entry, rank);
    }

    string BuildBoard(List<ScoreEntry> board, ScoreEntry me, int rank)
    {
        var sb = new StringBuilder("<b>LEADERBOARD</b>\n");
        int shown = Mathf.Min(5, board.Count);
        for (int i = 0; i < shown; i++)
            sb.AppendLine(BoardLine(i + 1, board[i], board[i] == me));

        if (rank > shown)
        {
            sb.AppendLine("...");
            sb.AppendLine(BoardLine(rank, me, true));
        }
        return sb.ToString().TrimEnd();
    }

    string BoardLine(int rank, ScoreEntry e, bool mine)
    {
        string result = e.survived ? "survived" : "day " + e.days;
        string text = rank + ". " + e.name + "   " + e.score + "   (" + e.character + ", " + result + ")";
        return mine ? "<color=#D4880F>" + text + "   <- you</color>" : text;
    }

    // "Play Again": back to character select without reloading the scene
    // ------------------------------------------------------------------ billiards

    void OfferPool(Place place)
    {
        var options = new List<Choice>();
        var hoursOf = new Dictionary<Choice, int>();
        for (int h = 1; h <= maxPoolHours; h++)
        {
            int cost = h * poolPricePerHour;
            if (cost >= stats.Money) break;          // can't afford it
            if (clock + h > 23.5f) break;            // the hall closes at midnight
            var c = new Choice
            {
                label = h + (h == 1 ? " hour" : " hours"),
                effect = new Effect { money = -cost, energy = -3 * h, mood = 4 * h },
                hint = h + (h == 1 ? " game" : " games")
            };
            options.Add(c);
            hoursOf[c] = h;
        }

        var leave = new Choice { label = "Leave", effect = new Effect() };
        options.Add(leave);

        string text = "Kai, the campus pool shark, chalks his cue.\n\"NT$" + poolPricePerHour + " an hour. One hour, one game. Win and you'll feel great.\"";
        if (options.Count == 1) text += "\n\n<color=#C62828>You can't afford a game, or it's too late tonight.</color>";

        var ev = new GameEvent { id = "billiards", title = "Billiards Hall", text = text, choices = options.ToArray() };
        OpenCard(ev, c =>
        {
            CloseCard();
            if (c == leave) return;
            StartPool(hoursOf[c], c.effect);
        });
    }

    void StartPool(int hours, Effect cost)
    {
        if (sfx != null) sfx.Click();
        playedPoolToday = true;
        moneyReason = "Billiards (" + hours + (hours == 1 ? " hour)" : " hours)");
        stats.Apply(cost);
        RefreshUI();
        string fail = stats.CheckFail();
        if (fail != null) { ShowEnding(fail); return; }

        state = State.Minigame;
        player.canMove = false;
        cameraFollow.enabled = false;
        ui.hudRoot.SetActive(false);
        ui.promptRoot.SetActive(false);

        PoolGame.Create(cam, hours, playerName, appearance.Clone(), results => OnPoolFinished(hours, results));
    }

    void OnPoolFinished(int hours, List<bool> results)
    {
        int wins = 0;
        foreach (var r in results) if (r) wins++;
        int losses = results.Count - wins;

        clock += hours;
        cameraFollow.enabled = true;
        cameraFollow.SnapToTarget();
        ui.hudRoot.SetActive(true);
        SetTimeOfDay(clock);
        RenderSettings.fog = true;

        // winning feels great, losing stings a little
        var bonus = new Effect { mood = wins * 5 - losses * 2 };
        stats.Apply(bonus);
        RefreshUI();

        state = State.Walking;
        player.canMove = true;
        lastNear = null;

        string fail = stats.CheckFail();
        if (fail != null) { ShowEnding(fail); return; }

        string line = EffectText.Format(bonus, ui.cardUI.resultGainColor, ui.cardUI.resultLossColor);
        string body = "You played " + results.Count + (results.Count == 1 ? " game" : " games") + " against Kai.\n" +
                      "Result:  You " + wins + "  -  " + losses + "  Kai\n\nIt's now " + Clock(clock) + ".";
        if (line != "") body += "\n\n" + line;
        string title = wins > losses ? "You beat the pool shark!" : wins == losses ? "A close match" : "Kai wins this time";
        state = State.Card;
        player.canMove = false;
        ui.cardUI.ShowResult(title, body, CloseCard);
    }

    // ------------------------------------------------------------------ friends

    void SpawnFriends()
    {
        friends = CampusFriend.All();
        foreach (var f in friends)
        {
            TextMeshPro label;
            f.place = world.SpawnNpc(f.id, f.name, f.position, f.yaw, f.look, out label);
            f.label = label;
            UpdateFriendLabel(f);
        }
    }

    CampusFriend FriendAt(Place p)
    {
        if (p == null) return null;
        foreach (var f in friends) if (f.place == p) return f;
        return null;
    }

    void UpdateFriendLabel(CampusFriend f)
    {
        if (f.label == null) return;
        string talk = f.talkedToday ? "" : "  <color=#FFD84D>!</color>";
        f.label.text = f.name + talk + "\n<size=70%>" + f.role + "  -  Friendship " + f.friendship + "</size>";
    }

    void FriendsNewDay()
    {
        foreach (var f in friends)
        {
            if (f.talkedToday) f.daysWithoutTalking = 0;
            else
            {
                f.daysWithoutTalking++;
                if (f.daysWithoutTalking >= 2) f.friendship = Mathf.Max(0, f.friendship - 3);  // friendships fade if ignored
            }
            f.talkedToday = false;
            UpdateFriendLabel(f);
        }
    }

    void TalkTo(CampusFriend f)
    {
        var options = new List<Choice>();
        var gains = new Dictionary<Choice, int>();
        foreach (var o in f.options)
        {
            options.Add(o.choice);
            gains[o.choice] = o.friendship;
        }
        var leave = new Choice { label = "Maybe later", effect = new Effect() };
        options.Add(leave);

        var ev = new GameEvent
        {
            id = "talk_" + f.id,
            title = f.FullName + "  -  Friendship " + f.friendship + "/100",
            text = f.Greeting(),
            choices = options.ToArray()
        };

        OpenCard(ev, c =>
        {
            if (c == leave) { CloseCard(); return; }
            if (sfx != null) sfx.Click();

            int before = f.friendship;
            f.friendship = Mathf.Min(100, f.friendship + gains[c]);
            f.talkedToday = true;
            f.daysWithoutTalking = 0;
            UpdateFriendLabel(f);
            lastNear = null;

            moneyReason = c.label;
            stats.Apply(c.effect);
            RefreshUI();
            string fail = stats.CheckFail();
            if (fail != null) { CloseCard(); ShowEnding(fail); return; }

            // friendship milestone reward
            foreach (var r in f.rewards)
            {
                if (before < r.at && f.friendship >= r.at && !f.rewardsGiven.Contains(r.at))
                {
                    f.rewardsGiven.Add(r.at);
                    moneyReason = r.title;
                    stats.Apply(r.effect);
                    Msg(f.name, r.at >= 80 ? "Honestly, I'm really glad we met. :)" : "Hey, thanks for always hanging out with me!", f.look.ShirtColor);
                    RefreshUI();
                    string body = r.text;
                    string line = EffectText.Format(r.effect, ui.cardUI.resultGainColor, ui.cardUI.resultLossColor);
                    if (line != "") body += "\n\n" + line;
                    ui.cardUI.ShowResult(f.name + ": " + r.title, body, CloseCard);
                    return;
                }
            }

            ShowToast(f.name + "  Friendship +" + (f.friendship - before));
            CloseCard();
        });
    }

    // ------------------------------------------------------------------ random encounters

    void MaybeSpawnCampusStuff()
    {
        Vector3 p = player.transform.position;

        if (encounters.Count < 2 && Random.value < encounterChance)
        {
            Vector3 spot = FarSpot(p, 10f);
            var place = world.SpawnEncounter(spot);
            encounters[place] = NextEncounter();
        }

    }

    Vector3 FarSpot(Vector3 from, float minDistance)
    {
        Vector3 spot = world.RandomPathPoint();
        for (int i = 0; i < 12; i++)
        {
            Vector3 d = spot - from;
            d.y = 0f;
            if (d.magnitude >= minDistance) break;
            spot = world.RandomPathPoint();
        }
        return spot;
    }

    GameEvent NextEncounter()
    {
        if (encounterDeck.Count == 0)
        {
            encounterDeck.AddRange(CampusEncounters.All());
            for (int i = encounterDeck.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var tmp = encounterDeck[i]; encounterDeck[i] = encounterDeck[j]; encounterDeck[j] = tmp;
            }
        }
        var ev = encounterDeck[encounterDeck.Count - 1];
        encounterDeck.RemoveAt(encounterDeck.Count - 1);
        return ev;
    }

    // Walking close to a stranger starts their event. Returns true if a card was opened.
    bool CheckEncounters(Vector3 pos)
    {
        foreach (var kv in encounters)
        {
            if (kv.Key == null) continue;
            Vector3 d = kv.Key.door - pos;
            d.y = 0f;
            if (d.sqrMagnitude < 2.2f * 2.2f)
            {
                var place = kv.Key;
                var ev = kv.Value;
                encounters.Remove(place);
                Destroy(place.gameObject);
                encounterTitle = ev.title;
                OpenCard(ev, OnEncounterChoice);
                return true;
            }
        }
        return false;
    }

    void OnEncounterChoice(Choice choice)
    {
        if (sfx != null) sfx.Click();
        moneyReason = encounterTitle;
        stats.Apply(choice.effect);
        Outcome outcome = RollOutcome(choice.outcomes);
        if (outcome != null) stats.Apply(outcome.effect);
        RefreshUI();

        string fail = stats.CheckFail();
        if (fail != null) { CloseCard(); ShowEnding(fail); return; }

        if (outcome != null && !string.IsNullOrEmpty(outcome.text))
        {
            string body = outcome.text;
            string line = EffectText.Format(outcome.effect, ui.cardUI.resultGainColor, ui.cardUI.resultLossColor);
            if (line != "") body += "\n\n" + line;
            ui.cardUI.ShowResult(ResultTitle(outcome.effect), body, CloseCard);
        }
        else
        {
            CloseCard();
        }
    }

    void ClearCampusStuff()
    {
        foreach (var kv in encounters) if (kv.Key != null) Destroy(kv.Key.gameObject);
        encounters.Clear();
    }

    void ShowToast(string text)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(Toast(text));
    }

    IEnumerator Toast(string text)
    {
        var t = ui.toastText;
        t.text = text;
        t.gameObject.SetActive(true);
        float time = 0f;
        const float duration = 2.2f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = time / duration;
            t.alpha = k > 0.75f ? 1f - (k - 0.75f) / 0.25f : 1f;
            t.rectTransform.anchoredPosition = new Vector2(0f, 230f + 30f * k);
            yield return null;
        }
        t.gameObject.SetActive(false);
        toastRoutine = null;
    }

    public void Restart()
    {
        ShowCharacterSelect();
    }

    [ContextMenu("Clear Leaderboard")]
    void ClearLeaderboard()
    {
        Leaderboard.Clear();
        Debug.Log("Leaderboard cleared");
    }
}

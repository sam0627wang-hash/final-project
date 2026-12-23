using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// The 3D version of the game. Same rules as the original GameManager, but instead of clicking
// through menus you walk around campus:
//   Morning   -> Breakfast: Breakfast Shop or Home (commuter)
//   10:00     -> Morning class at the CSIE building (or skip it)
//   Noon      -> Lunch: Cafeteria or Restaurant
//   14:00     -> Afternoon class at the General Education building (or skip it)
//   (Working student) -> Part-time shift at the Cafe
//   Evening   -> Dinner: Cafeteria, Restaurant or Home (commuter)
//   Night     -> Today's event: a classmate with a "!" somewhere on campus,
//                or an exam venue on exam days
//   Then go Home to sleep. Survive 30 days.
//
// Everything (campus, player, camera, UI) is built in code, so the scene only needs
// one empty GameObject with this component on it.
public class Campus3DGame : MonoBehaviour
{
    [Header("Game Settings")]
    public int totalDays = 30;
    public float interactRadius = 3.2f;
    const float BuildingNameRadius = 5f;

    static readonly Dictionary<string, (string category, Choice[] items)> StreetFoodMenus = new()
    {
        [CampusWorld.YangSoyMilk] = ("豆漿菜單", new[]
        {
            StreetFood("豆漿", 30, 3, 4),
            StreetFood("蛋餅", 40, 6, 3)
        }),
        [CampusWorld.VietnamJin] = ("小吃菜單", new[] { StreetFood("關東煮", 65, 7, 4) }),
        [CampusWorld.MorningHill] = ("早午餐菜單", new[]
        {
            StreetFood("玉米蛋餅", 45, 6, 4),
            StreetFood("豬肉蛋吐司", 55, 8, 4)
        }),
        [CampusWorld.Qilixiang] = ("飲料菜單", new[] { StreetFood("紅茶", 35, 0, 4) }),
        [CampusWorld.ChungChengAirport] = ("小吃菜單", new[] { StreetFood("鹹酥雞", 80, 3, 6) }),
        [CampusWorld.QingHuoTang] = ("甜品菜單", new[]
        {
            StreetFood("純正嫩仙草", 40, 1, 4),
            StreetFood("綜合嫩仙草", 60, 3, 5)
        }),
        [CampusWorld.ATangGe] = ("小吃菜單", new[]
        {
            StreetFood("爆漿湯包", 65, 6, 3),
            StreetFood("薄皮生煎", 75, 7, 4)
        }),
        [CampusWorld.TeasOriginal] = ("飲料菜單", new[]
        {
            StreetFood("甘蔗青茶", 50, 1, 5),
            StreetFood("古早味鮮奶茶", 65, 2, 6)
        }),
        [CampusWorld.Donburi] = ("丼飯菜單", new[] { StreetFood("唐揚雞咖哩飯", 145, 12, 5), StreetFood("豬排丼飯", 130, 10, 4) }),
        [CampusWorld.RedNoodleHouse] = ("麵食菜單", new[] { StreetFood("牛肉麵", 125, 10, 5), StreetFood("乾拌麵", 70, 7, 3) }),
        [CampusWorld.OrientalBreakfast] = ("早午餐菜單", new[] { StreetFood("蛋餅", 40, 5, 3), StreetFood("鮮奶茶", 40, 1, 4) }),
        [CampusWorld.MorningKitchen] = ("早午餐菜單", new[] { StreetFood("鐵板麵", 65, 7, 3), StreetFood("紅茶", 25, 0, 3) }),
        [CampusWorld.XianSheng] = ("小吃菜單", new[] { StreetFood("蛋炒飯", 85, 8, 4), StreetFood("鍋燒意麵", 90, 9, 4) }),
        [CampusWorld.FengZheng] = ("台式料理菜單", new[] { StreetFood("排骨飯", 95, 9, 4), StreetFood("滷肉飯", 50, 6, 3) })
    };

    static Choice StreetFood(string label, int price, int energy, int mood)
    {
        return new Choice { label = label, effect = new Effect { money = -price, energy = energy, mood = mood } };
    }

    static readonly Choice[] BreakfastMenu =
    {
        new Choice { label = "鐵板麵", effect = new Effect { money = -65, energy = 5, mood = 3 } },
        new Choice { label = "奶茶", effect = new Effect { money = -30, energy = 2, mood = 3 } },
        new Choice { label = "紅茶", effect = new Effect { money = -25, energy = 1, mood = 2 } }
    };

    internal static IReadOnlyList<Choice> FoodMenuFor(string id)
    {
        if (id == CampusWorld.BreakfastShop) return BreakfastMenu;
        return StreetFoodMenus.TryGetValue(id, out var menu) ? menu.items : null;
    }

    enum State { Select, Customize, Walking, Card, Minigame, Ended }

    class Phase
    {
        public string kind;     // "meal", "class", "work", "event", "sleep"
        public string label;    // shown in the top bar
        public float hour;      // time of day (lighting)
        public GameEvent card;  // the options for meal / work phases
    }

    // game data (same as the original)
    EventDatabase database;
    SoundFx sfx;
    GameAudio gameAudio;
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
    TextMeshPro nameplate;
    CameraFollow3D cameraFollow;
    Camera cam;
    Light sun;
    Material campusSky;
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
    // a free e-bike the player can call with one key (B): no fuel, quick to get around (demo)
    Transform ebike;
    Transform[] ebikeWheels;
    bool ridingEBike;
    float scooterTopSpeed = -1f;
    const float EBikeTopSpeed = 16f;  // as fast as the scooter (Shift: x1.3), handy for getting around in a demo
    Vector3 lastRidePos;
    float plazaTimer, fineCooldown;
    bool warnedPlaza;

    // phone
    string moneyReason;     // what the next money change is for (shown in the Wallet app)
    string encounterTitle;
    bool momHelped;

    // weather (rolled every morning; see WeatherSystem)
    WeatherSystem weather;
    public int umbrellaPrice = 199;
    bool hasUmbrella, umbrellaOrdered;
    float wetness;            // 0..100, you get soaked at 100
    float umbrellaRainTime;
    bool soakedToday;
    Transform umbrellaModel, umbrellaShape;
    CampusAvatarRig umbrellaRig;
    static readonly Color ShopColor = new Color(0.93f, 0.3f, 0.18f);
    static readonly Color WeatherColor = new Color(0.12f, 0.52f, 0.78f);

    // background students walking and riding e-bikes (see CampusCrowd.cs)
    CampusCrowd crowd;
    public int crowdWalkers = 18;
    public int crowdRiders = 7;
    public int crowdShoppers = 18;   // people strolling and window shopping on Big Eat Street
    bool indoors;
    bool ebikeCrashToday;
    bool recklessRiderToday;
    float recklessRiderAt, walkingTime;

    // endings & achievements (see Achievements.cs)
    RunRecord run = new RunRecord();
    readonly Queue<string> achievementQueue = new Queue<string>();
    Coroutine achievementRoutine;

    // ------------------------------------------------------------------ setup

    void Start()
    {
        sfx = gameObject.AddComponent<SoundFx>();
        gameAudio = GameAudio.Create();
        database = gameObject.AddComponent<EventDatabase>();

        BuildCameraAndLight();
        world = CampusWorld.Build();
        BuildPlayer();
        world.TrackGatePlayer(player.transform);
        cameraFollow.target = player.transform;
        cameraFollow.hideWhenClose = playerVisual;
        player.cameraTransform = cam.transform;

        ui = GameUI3D.Build();
        weather = WeatherSystem.Create(cam.transform, sun);
        weather.onLightning = () => { if (gameAudio != null) gameAudio.Thunder(); };
        ui.phone.onOrder = OrderItem;
        ui.phone.onNavigate = StartNavigation;
        SpawnFriends();
        crowd = CampusCrowd.Create(world, player.transform);
        crowd.Spawn(crowdWalkers, crowdRiders, crowdShoppers);
        crowd.onHitPlayer = OnEBikeHit;
        ui.skipButton.onClick.AddListener(OnSkip);
        ui.phone.provider = BuildSnapshot;
        ui.phone.onUnreadChanged = UpdatePhoneBadge;
        ui.phone.onClosed = () =>
        {
            player.canMove = state == State.Walking;
            if (sfx != null) sfx.PhoneClose();
        };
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
        var atmosphere = Resources.Load<Shader>("Campus3D/CampusAtmosphere");
        if (atmosphere != null && atmosphere.isSupported)
        {
            campusSky = new Material(atmosphere) { name = "Campus atmosphere" };
            camGo.AddComponent<Skybox>().material = campusSky;
            cam.clearFlags = CameraClearFlags.Skybox;
        }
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
        RenderSettings.fogStartDistance = 55f;
        RenderSettings.fogEndDistance = 150f;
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

        // umbrella, opened automatically when it rains (if you own one)
        umbrellaModel = new GameObject("Umbrella").transform;
        umbrellaModel.SetParent(go.transform, false);
        umbrellaModel.localPosition = new Vector3(0.3f, 0f, 0.12f);
        // The straight grip is aligned with the player's hand; the wooden hook extends below it.
        umbrellaShape = new GameObject("Shape").transform;
        umbrellaShape.SetParent(umbrellaModel, false);
        umbrellaShape.localPosition = new Vector3(0f, 1.25f, 0f);   // standing on the ground until a hand holds it
        umbrellaShape.gameObject.AddComponent<CampusUmbrella>();
        umbrellaModel.gameObject.SetActive(false);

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
        ui.interactionUI.Hide();
        ui.appearanceUI.Hide();
        cameraFollow.enabled = false;
        world.SetHome(profile != null ? profile.id : "renter");
        player.Teleport(world.spawnPoint, world.spawnYaw);
        cam.transform.position = CampusWorld.FountainPosition + new Vector3(-9f, 7.4f, -26f);
        cam.transform.LookAt(CampusWorld.FountainPosition + new Vector3(1f, 0.8f, 11f));
        foreach (var f in friends) { f.ResetState(); UpdateFriendLabel(f); }
        ClearCampusStuff();
        RemoveScooter();
        ui.phone.Close();
        ui.phone.ClearAll();
        momHelped = false;
        ResetWeatherGear();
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
        world.SetHome(picked.id);
        PlayerAppearance.Build(playerVisual, appearance);
        nameplate.text = ui.characterUI.PlayerName;
        nameplate.gameObject.SetActive(false);   // the big name tag would cover the close-up

        // Frame all profiles from the open south end of the fountain plaza.
        Vector3 pos = CampusWorld.FountainPosition + Vector3.back * 11.5f;
        player.Teleport(pos, 180f);
        Vector3 fwd = player.transform.forward;
        Vector3 camRight = Vector3.Cross(Vector3.up, -fwd).normalized;
        cameraFollow.enabled = false;
        cam.transform.position = pos + fwd * 3.6f + Vector3.up * 1.5f;
        cam.transform.LookAt(pos + Vector3.up * 1.15f + camRight);

        ui.appearanceUI.Show(appearance, picked.displayName + "  -  " + ui.characterUI.PlayerName,
            () => PlayerAppearance.Build(playerVisual, appearance),
            () =>
            {
                appearanceCustomized = true;
                ui.appearanceUI.Hide();
                nameplate.gameObject.SetActive(!namesHidden);
                player.Teleport(world.spawnPoint, world.spawnYaw);
                cameraFollow.enabled = true;
                cameraFollow.yaw = world.spawnYaw - 90f;
                cameraFollow.SnapToTarget();
                StartGame(pendingProfile);
            },
            () =>
            {
                ui.appearanceUI.Hide();
                nameplate.gameObject.SetActive(!namesHidden);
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
        run = new RunRecord();
        ResetWeatherGear();

        nameplate.text = playerName;

        ui.hudRoot.SetActive(true);
        NextDay();
    }

    // ------------------------------------------------------------------ day flow

    void NextDay(bool stayedAtDorm = false)
    {
        ClearEventMarker();
        ClearCampusStuff();
        if (day > 0) FriendsNewDay();
        if (day == 1) Unlock("first_day");
        if (day > 0 && weather.Today == WeatherSystem.Kind.Storm) Unlock("storm");
        day++;
        if (day > totalDays)
        {
            ShowEnding(null);
            return;
        }

        // the only automatic daily changes: energy (e.g. the commute), and the commuter's morning bus ride
        ParkScooterAtHome(stayedAtDorm ? world.Get(CampusWorld.Dormitory) : null);
        int morningFare = stayedAtDorm ? 0 : profile.busFare;
        if (morningFare > 0) moneyReason = "Bus to campus";
        stats.Apply(new Effect { energy = -profile.dailyEnergyCost, money = -morningFare });
        rodeHomeToday = false;

        // today's weather, and anything ordered online yesterday
        weather.NewDay();
        soakedToday = false;
        ebikeCrashToday = false;
        // some days a rider staring at their phone comes straight at you (you can dodge!)
        recklessRiderToday = Random.value < 0.35f;
        recklessRiderAt = walkingTime + Random.Range(25f, 120f);
        wetness = 0f;
        DeliverOrders();
        var weatherEffect = weather.MorningEffect();
        stats.Apply(weatherEffect);

        phases = BuildPhases();
        phaseIndex = 0;
        clock = phases[0].hour;
        playedPoolToday = false;
        SetTimeOfDay(clock);
        RefreshUI();
        ShowBanner("Day " + day);
        string weatherFx = EffectText.Format(weatherEffect, "#7CFC9A", "#FF8A80");
        ShowToast(WeatherSystem.Name(weather.Today) + "  " + weather.TodayTemp + "°C" + (weatherFx == "" ? "" : "  " + weatherFx) +
                  (morningFare > 0 ? "     Bus to campus  -NT$" + morningFare : ""));

        string fail = stats.CheckFail();
        if (fail != null) { ShowEnding(fail); return; }

        phaseIndex = -1;
        AdvancePhase();
        if (state == State.Walking) DailyMessages();
    }

    List<Phase> BuildPhases()
    {
        var list = new List<Phase>();
        list.Add(new Phase { kind = "meal", label = "Breakfast", hour = 8f, card = DayCards.Meal("Breakfast", profile, includeConvenienceStore: false) });
        list.Add(new Phase { kind = "class", label = "Morning class", hour = 10f, card = ClassCard("class_am", "Morning Class", CampusWorld.ComputerScience) });
        list.Add(new Phase { kind = "meal", label = "Lunch", hour = 12.5f, card = DayCards.Meal("Lunch", profile) });
        list.Add(new Phase { kind = "class", label = "Afternoon class", hour = 14f, card = ClassCard("class_pm", "Afternoon Class", CampusWorld.Hall) });
        if (profile.hourlyWage > 0)
            list.Add(new Phase { kind = "work", label = "Work", hour = 15.5f, card = DayCards.Work(profile) });
        list.Add(new Phase { kind = "meal", label = "Dinner", hour = 18f, card = DayCards.Meal("Dinner", profile, includeConvenienceStore: false) });
        list.Add(new Phase { kind = "event", label = "Evening", hour = 19.5f });
        list.Add(new Phase { kind = "sleep", label = "Night", hour = 22f });
        return list;
    }

    // Dinner that only starts after 9 pm (e.g. after a long shift): the cafeteria has closed
    bool LateDinner => Current != null && Current.kind == "meal" && Current.label == "Dinner" && clock >= 21f;

    // Meals, classes and work all work the same way: walk to a place and pick from a card
    static bool IsCardPhase(Phase ph) => ph != null && (ph.kind == "meal" || ph.kind == "class" || ph.kind == "work");

    // A class: go to the building and attend (choice 1), or skip it (choice 0, the Skip button)
    static GameEvent ClassCard(string id, string title, string building)
    {
        return new GameEvent
        {
            id = id + ":" + building,
            title = title,
            text = "Attending class raises your Grade a little. Skipping it is more fun, but you fall behind.",
            choices = new[]
            {
                new Choice { label = "Skip class", effect = new Effect { grade = -1, mood = 2 } },
                new Choice { label = "Attend class", effect = new Effect { grade = 1, energy = -2 } },
            }
        };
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

        if (IsCardPhase(ph)) MaybeSpawnCampusStuff();

        RefreshUI();
        UpdateHighlights();
        UpdateObjective();

        state = State.Walking;
        player.canMove = true;
    }

    static string ExamVenue(Milestones.Kind exam)
    {
        switch (exam)
        {
            case Milestones.Kind.LinearAlgebra:
            case Milestones.Kind.Programming: return CampusWorld.ComputerScience;
            case Milestones.Kind.Calculus: return CampusWorld.Hall;
            default: return null;
        }
    }

    // Some cards only make sense in the right situation
    bool EventFitsToday(GameEvent ev)
    {
        switch (ev.id)
        {
            case "e014": return hasScooter;   // Flat Tire: you need an e-bike of your own
            case "y05":                        // Surprise Rain: only on a rainy day, and only without an umbrella
                return weather != null && WeatherSystem.HasRain(weather.Today) && !hasUmbrella;
            default: return true;
        }
    }

    // Picks today's event (same rules as the original) and decides where it happens.
    void PrepareEvent()
    {
        GameEvent ev;
        Place where = null;
        var milestone = Milestones.Today(day, totalDays);
        switch (milestone)
        {
            case Milestones.Kind.LinearAlgebra:
            case Milestones.Kind.Calculus:
            case Milestones.Kind.Programming: ev = Milestones.Exam(milestone, stats); where = world.Get(ExamVenue(milestone)); break;
            default:
                ev = database.DrawFollowUp(flags);   // yesterday's choices come back to haunt you
                // draw again (a few times) if the card doesn't make sense today
                for (int tries = 0; ev == null && tries < 8; tries++)
                {
                    ev = database.Draw();
                    if (ev != null && !EventFitsToday(ev)) ev = null;
                }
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
        if (card.id.StartsWith("class_")) return card.id.Substring(card.id.IndexOf(':') + 1);
        switch (c.label)
        {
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

        if (IsCardPhase(ph))
        {
            // choice 0 is always "Skip it" / "Day off" (that's the Skip button)
            for (int i = 1; i < ph.card.choices.Length; i++)
            {
                var p = world.Get(PlaceFor(ph.card, ph.card.choices[i]));
                if (p != null) set.Add(p);
            }
            if (ph.kind == "meal")
            {
                // any shop on Big Eat Street also counts as a meal; after 9 pm the cafeteria has closed
                if (LateDinner) set.Remove(world.Get(CampusWorld.Cafeteria));
                foreach (var id in StreetFoodMenus.Keys)
                {
                    var shop = world.Get(id);
                    if (shop != null) set.Add(shop);
                }
            }
        }
        else if (ph.kind == "event")
        {
            if (eventPlace != null) set.Add(eventPlace);
        }
        else if (ph.kind == "sleep")
        {
            // each character sleeps at their own home: the bus stop (commuter), the rented apartment
            // outside the gate (renter) or the dorm (working student)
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

        if (IsCardPhase(ph))
        {
            var names = new List<string>();
            foreach (var p in Targets())
                if (!StreetFoodMenus.ContainsKey(p.id)) names.Add(p.displayName);   // street stalls are summed up as "Big Eat Street"
            if (ph.kind == "meal") names.Add("any shop on Big Eat Street");

            if (LateDinner)
                text = "<b>Late dinner</b>\nThe cafeteria has closed. Grab something\nat any shop on Big Eat Street, or skip dinner.";
            else if (ph.kind == "meal")
                text = "<b>" + ph.label + " time</b>\nHead to: " + JoinNames(names) + ".\nFollow the yellow markers, or skip the meal.";
            else if (ph.kind == "class")
                text = "<b>" + ph.label + "</b>\nGo to the " + JoinNames(names) + " to attend,\nor skip it.";
            else
                text = "<b>Part-time work</b>\nGo to the " + JoinNames(names) + " to pick your hours,\nor take the day off.";

            var skip = ph.card.choices[0];
            string label = ph.kind == "meal" ? "Skip " + ph.label.ToLower() : ph.kind == "class" ? "Skip class" : "Take the day off";
            string fx = EffectText.Format(skip.effect, GameUI3D.GainHex, GameUI3D.LossHex);
            ui.skipLabel.text = label + (fx == "" ? "" : "\n<size=70%>" + fx + "</size>");
            showSkip = true;
        }
        else if (ph.kind == "event")
        {
            var milestone = Milestones.Today(day, totalDays);
            switch (milestone)
            {
                case Milestones.Kind.LinearAlgebra:
                case Milestones.Kind.Calculus:
                case Milestones.Kind.Programming:
                    text = "<b>今天有" + Milestones.Name(milestone) + "</b>\n前往" + eventPlace.displayName + "應考。";
                    break;
                default: text = "<b>Something is happening on campus.</b>\nFind the classmate with the <color=#FFD84D>!</color> marker."; break;
            }
        }
        else
        {
            if (profile.busFare > 0)
                text = "<b>It's getting late.</b>\nTake the bus home and get some sleep.";
            else if (profile.id == "renter")
                text = "<b>It's getting late.</b>\nHead back to your apartment and get some sleep.";
            else
                text = "<b>It's getting late.</b>\nHead back to the dorm and get some sleep.";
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
        if (ui == null) return;
        UpdateAudio();
        if (state == State.Customize) { UpdateCustomize(); return; }
        var kb = Keyboard.current;

        // the phone (Tab) can be used whenever you're walking around
        if (kb != null && state == State.Walking && kb.tabKey.wasPressedThisFrame) TogglePhone();
        if (kb != null && state == State.Walking && kb.mKey.wasPressedThisFrame) ToggleMap();
        if (kb != null && ui.phone.IsOpen && kb.escapeKey.wasPressedThisFrame) TogglePhone();
        if (kb != null && state == State.Card && ui.interactionUI.gameObject.activeSelf && kb.escapeKey.wasPressedThisFrame)
        {
            CloseCard();
            return;
        }

        if (state != State.Walking)
        {
            if (ui != null && ui.promptRoot.activeSelf) ui.promptRoot.SetActive(false);
            if (guideArrow != null && guideArrow.gameObject.activeSelf) guideArrow.gameObject.SetActive(false);
            if (ui.phone.IsOpen) ui.phone.Close();
            return;
        }

        // N: hide / show your own name tag (e.g. for screenshots or a cleaner view)
        if (kb != null && kb.nKey.wasPressedThisFrame) ToggleNames();

        // with the phone out you can still walk and ride, but E / F / B and the demo keys wait until it's put away
        bool phoneOut = ui.phone.IsOpen;
        if (phoneOut) player.canMove = true;
        if (phoneOut) kb = null;

        Vector3 pos = player.transform.position;
        UpdateScooter(pos, kb);
        if (state != State.Walking) return;   // (the scooter can end the game, e.g. a fine)
        UpdateWeather();
        if (state != State.Walking) return;
#if UNITY_EDITOR
        // editor-only demo keys (see DemoKeys): F1-F6 jump around / change things, F7 next exam, F9 sends an e-bike at you
        if (kb != null) DemoKeys(kb);
#endif
        if (!player.riding)
        {
            walkingTime += Time.deltaTime;
            if (recklessRiderToday && walkingTime >= recklessRiderAt)
            {
                if (crowd.SendRecklessRider()) recklessRiderToday = false;
                else recklessRiderAt = walkingTime + 5f;   // no rider close enough yet: try again soon
            }
        }
        UpdateGuideArrow(pos);
        UpdateMinimap(pos);
        if (CheckEncounters(pos)) return;

        extraPlaces.Clear();
        if (eventMarker != null) extraPlaces.Add(eventMarker);
        foreach (var f in friends) extraPlaces.Add(f.place);

        var near = world.Nearest(pos, interactRadius, extraPlaces);
        bool pressE = kb != null && kb.eKey.wasPressedThisFrame;

        if (near == null)
        {
            var building = world.NearestBuilding(pos, BuildingNameRadius);
            string name = building != null ? building.NearbyName : world.NearbyLandmark(pos);
            if (name != null) ShowPrompt(building, name);
            else
            {
                if (ui.promptRoot.activeSelf) ui.promptRoot.SetActive(false);
                lastNear = null;
            }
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

        if (near.id == CampusWorld.Library)
        {
            ShowPrompt(near, "<color=#FFD84D>[E]</color>  " + near.NearbyName + " · 內捲");
            if (pressE) OfferLibraryStudy(near);
            return;
        }

        if (near.id == CampusWorld.Billiards)
        {
            ShowPrompt(near, playedPoolToday
                ? near.NearbyName + " · Kai：明天再來！"
                : "<color=#FFD84D>[E]</color>  " + near.NearbyName + "（NT$" + poolPricePerHour + "／小時）");
            if (!playedPoolToday && pressE) OfferPool(near);
            return;
        }

        if (near.id == CampusWorld.ScooterShop)
        {
            ShowPrompt(near, "<color=#FFD84D>[E]</color>  " + near.NearbyName + (hasScooter ? "" : "  (e-bike NT$" + scooterPrice + ")"));
            if (pressE) OfferScooter();
            return;
        }

        if (near.id == CampusWorld.GasStation)
        {
            ShowPrompt(near, "<color=#FFD84D>[E]</color>  " + near.NearbyName + (hasScooter ? "  (battery " + Mathf.RoundToInt(fuel) + "%)" : ""));
            if (pressE) OfferGas();
            return;
        }

        if (StreetFoodMenus.ContainsKey(near.id))
        {
            ShowPrompt(near, "<color=#FFD84D>[E]</color>  " + near.NearbyName + " · " + near.action);
            if (pressE) OfferStreetFood(near);
            return;
        }

        bool isTarget = Targets().Contains(near);
        if (near.id == CampusWorld.BreakfastShop && isTarget)
        {
            ShowPrompt(near, "<color=#FFD84D>[E]</color>  " + near.NearbyName + " · " + near.action);
            if (pressE) OfferBreakfast(near);
            return;
        }

        ShowPrompt(near, isTarget
            ? "<color=#FFD84D>[E]</color>  " + near.NearbyName
            : near.NearbyName);

        if (isTarget && pressE)
            Interact(near);
    }

    void ShowPrompt(Place near, string text)
    {
        if (near != lastNear || !ui.promptRoot.activeSelf || ui.promptText.text != text)
        {
            ui.promptText.text = text;
            var rect = (RectTransform)ui.promptRoot.transform;
            float maxWidth = Mathf.Max(120f, ((RectTransform)rect.parent).rect.width - 40f);
            float width = Mathf.Clamp(ui.promptText.GetPreferredValues(text).x + 36f, 120f, Mathf.Min(850f, maxWidth));
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            ui.promptRoot.SetActive(true);
            lastNear = near;
        }
    }

    // ------------------------------------------------------------------ phone

    // M: the phone's Map app (press again to put the phone away)
    void ToggleMap()
    {
        if (ui.phone.ShowingMap) { ui.phone.Close(); return; }
        bool wasOpen = ui.phone.IsOpen;
        ui.phone.OpenMap();
        if (!wasOpen && sfx != null) sfx.PhoneOpen();
    }

    void TogglePhone()
    {
        if (ui.phone.IsOpen)
        {
            ui.phone.Close();
        }
        else
        {
            ui.phone.Open();   // you can keep walking (or riding) with the phone out
            if (sfx != null) sfx.PhoneOpen();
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
        // don't cover a more important toast (the morning weather, getting soaked...); the phone badge still shows
        if (toastRoutine == null) ShowToast("New message from " + from + "  [Tab]");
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
        for (int d = day + 1; d <= totalDays; d++)
        {
            var k = Milestones.Today(d, totalDays);
            if (k == Milestones.Kind.None) continue;
            string venueId = ExamVenue(k);
            string venue = venueId == null ? "" : " · " + world.Get(venueId).displayName;
            snap.upcoming.Add("Day " + d + ":  " + Milestones.Name(k) + venue + "  <color=#8A90A0>(" + (d - day) + " 天後)</color>");
        }

        var targets = Targets();
        var homePlace = world.Get(CampusWorld.Home);
        foreach (var p in world.places.Values)
        {
            snap.pins.Add(new PhoneSnapshot.Pin
            {
                name = p.displayName,
                pos = p.door,
                target = targets.Contains(p),
                home = p == homePlace,
                streetVendor = StreetFoodMenus.ContainsKey(p.id),
                landmark = p.id == CampusWorld.Library || p.id == CampusWorld.Hall ||
                           p.id == CampusWorld.ComputerScience || p.id == CampusWorld.Dormitory || p.id == CampusWorld.BusStop ||
                           p.id == CampusWorld.Billiards || p.id == CampusWorld.Admin || p.id == CampusWorld.Cafeteria ||
                           p.id == "gym" || p.id == "auditorium"
            });
        }
        if (eventMarker != null) snap.pins.Add(new PhoneSnapshot.Pin { name = "Event", pos = eventMarker.door, target = true });
        snap.pins.Add(new PhoneSnapshot.Pin { name = "CCU 大門", pos = CampusWorld.GateArchPosition, landmark = true, labelSide = 1 });
        snap.pins.Add(new PhoneSnapshot.Pin { name = "校徽地標", pos = CampusWorld.GateLandmarkPosition, landmark = true, labelSide = -1 });
        snap.pins.Add(new PhoneSnapshot.Pin { name = CampusWorld.GateParkingName, pos = CampusWorld.GateParkingPosition, landmark = true });
        snap.pins.Add(new PhoneSnapshot.Pin { name = "噴水池", pos = CampusWorld.FountainPosition, landmark = true });
        snap.pins.Add(new PhoneSnapshot.Pin { name = "至善廣場", pos = CampusWorld.ZhishanPosition, landmark = true });
        snap.roads = world.roadRects;
        snap.buildings = world.buildingRects;
        snap.lakeOutlines = world.lakeOutlines;
        snap.navigatingTo = navigating ? navName : null;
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

        FillWeatherSnapshot(snap);
        FillAwardsSnapshot(snap);
        return snap;
    }

    void FillWeatherSnapshot(PhoneSnapshot snap)
    {
        if (weather == null) return;
        snap.weatherTile = weather.TodayTemp + "°";
        var sb = new StringBuilder();
        sb.Append("<b>Today</b>   <color=#5A6270>").Append(WeatherSystem.Chinese(weather.Today)).Append("</color>\n");
        sb.Append("<size=150%><b>").Append(weather.TodayTemp).Append("°C</b></size>   ").Append(WeatherSystem.Name(weather.Today)).Append("\n");
        sb.Append(weather.RainingNow ? "<color=#1A73C8><b>Raining right now</b></color>" : "<color=#1B8F5A>Dry right now</color>").Append("\n");
        sb.Append("<size=88%><color=#5A6270>").Append(weather.Tip(weather.Today)).Append("</color></size>\n\n");
        sb.Append("<b>Tomorrow</b>   ").Append(WeatherSystem.Name(weather.Tomorrow)).Append("  ").Append(weather.TomorrowTemp).Append("°C\n");
        sb.Append("<size=88%><color=#5A6270>").Append(weather.Tip(weather.Tomorrow)).Append("</color></size>\n\n");
        sb.Append("<b>Rain gear</b>\n");
        sb.Append("Umbrella: ").Append(GearState(hasUmbrella, umbrellaOrdered)).Append("  <size=85%><color=#8A90A0>(also one-handed on the e-bike)</color></size>");
        if (wetness >= 1f) sb.Append("\n<color=#1A73C8>You are ").Append(Mathf.RoundToInt(wetness)).Append("% wet.</color>");
        snap.weatherText = sb.ToString();
        snap.canOrderUmbrella = !hasUmbrella && !umbrellaOrdered;
        snap.canOrderRaincoat = false;
    }

    static string GearState(bool owned, bool ordered)
    {
        if (owned) return "<color=#1B8F5A>yes</color>";
        if (ordered) return "<color=#C77800>arriving tomorrow</color>";
        return "<color=#C62828>none</color>";
    }

    static void FillAwardsSnapshot(PhoneSnapshot snap)
    {
        snap.awardsTile = Achievements.UnlockedCount + "/" + Achievements.All.Length;
        snap.awardsHeader = "Achievements  " + Achievements.UnlockedCount + " / " + Achievements.All.Length +
                            "\nEndings found  " + Achievements.EndingCount + " / " + Endings.All.Length;
        foreach (var a in Achievements.All)
        {
            if (Achievements.Has(a.id))
                snap.achievements.Add("<color=#B07A00><b>" + a.title + "</b></color>\n<size=85%>" + a.desc + "</size>");
            else if (a.hidden)
                snap.achievements.Add("<color=#A0A4AE><b>???</b>\n<size=85%>Hidden achievement</size></color>");
            else
                snap.achievements.Add("<color=#8A90A0><b>" + a.title + "</b>\n<size=85%>" + a.desc + "</size></color>");
        }
        foreach (var e in Endings.All)
            snap.endings.Add(Achievements.HasEnding(e.id)
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(e.color) + "><b>" + e.title + "</b></color>"
                : "<color=#A0A4AE>???  <size=85%>(" + (e.good ? "ending" : "game over") + ")</size></color>");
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
        if (WeatherSystem.HasRain(weather.Tomorrow) && !hasUmbrella && !umbrellaOrdered)
            Msg("CWA Weather", "Forecast for tomorrow: " + WeatherSystem.Name(weather.Tomorrow) + ", " + weather.TomorrowTemp +
                "°C. You don't have an umbrella yet - order one in the Weather app and it arrives tomorrow morning.", WeatherColor);

        if (day == 1)
        {
            Msg("CCU", "Welcome to National Chung Cheng University! Open the Schedule app to see what's coming up, " +
                "the Weather app for the forecast, and Awards for achievements and endings you've found.", new Color(0.2f, 0.45f, 0.8f));
            if (friends.Count > 0) Msg(friends[0].name, "Hey! I'm hanging out by the Administration Building. Come say hi!", friends[0].look.ShirtColor);
            return;
        }

        var jamie = friends.Find(x => x.id == "jamie");
        if (jamie != null)
        {
            for (int gap = 1; gap <= 3; gap += 2)
            {
                var exam = Milestones.Today(day + gap, totalDays);
                if (Milestones.IsExam(exam))
                    Msg(jamie.name, Milestones.Name(exam) + "還有 " + gap + " 天。想一起複習的話，可以來圖書館階梯找我。", jamie.look.ShirtColor);
            }
        }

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
                "Bro the Big Eat Street chicken rice place has a new menu. We HAVE to go.",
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
        if (player.riding && ridingEBike)
            ui.scooterHud.text = "E-bike  <size=80%>W pedal  A/D steer  [F] get off</size>";
        else if (hasScooter)
            ui.scooterHud.text = "E-bike  <color=" + (fuel < 20f ? "#FF6B6B" : "#FFD84D") + ">Battery " + Mathf.RoundToInt(fuel) + "%</color>" +
                                 (player.riding ? "   <size=80%>W pedal  A/D steer  [F] get off</size>" : "   <size=80%>[F] ride   [B] bring it here</size>");
        else
            ui.scooterHud.text = "<size=80%>[B] call e-bike" + (ebike != null ? "   [F] ride" : "") + "</size>";

        if (kb != null && kb.bKey.wasPressedThisFrame) CallEBike();

        if (kb != null && kb.fKey.wasPressedThisFrame)
        {
            bool nearScooter = hasScooter && scooter != null && (scooter.root.position - pos).sqrMagnitude < 3f * 3f;
            bool nearEBike = ebike != null && (ebike.position - pos).sqrMagnitude < 3f * 3f;
            if (player.riding) Dismount();
            else if (nearScooter && fuel > 0f && (!nearEBike || (scooter.root.position - pos).sqrMagnitude <= (ebike.position - pos).sqrMagnitude)) Mount();
            else if (nearEBike) MountEBike();
            else if (nearScooter) ShowToast("Battery is flat! Charge it at the Charging Station on Big Eat Street.");
            else if (hasScooter && scooter != null) ShowToast("Your e-bike is parked " + NearestPlaceName(scooter.root.position) + ".   (Press B to bring it here.)");
            else ShowToast("Press B to call an e-bike, or buy your own at the E-bike Shop on Big Eat Street.");
        }

        if (!player.riding) { lastRidePos = pos; return; }
        if (ridingEBike)
        {
            // no fuel to burn; still counts toward the road trip
            Vector3 step = pos - lastRidePos;
            step.y = 0f;
            lastRidePos = pos;
            float before = run.metersRidden;
            run.metersRidden += step.magnitude;
            if (before < 3000f && run.metersRidden >= 3000f) Unlock("road_trip");
            return;
        }

        // fuel
        Vector3 d = pos - lastRidePos;
        d.y = 0f;
        lastRidePos = pos;
        float ridden = run.metersRidden;
        run.metersRidden += d.magnitude;
        if (ridden < 3000f && run.metersRidden >= 3000f) Unlock("road_trip");
        fuel = Mathf.Max(0f, fuel - d.magnitude * fuelPerMeter);
        if (fuel <= 0f)
        {
            Dismount();
            ShowToast("Battery is flat! Charge it at the Charging Station on Big Eat Street.");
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
                    Msg("Campus Security", "You were fined NT$" + plazaFine + " for riding an e-bike on the Fountain Plaza.", new Color(0.3f, 0.3f, 0.35f));
                    Unlock("outlaw");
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
        SetTopSpeed(false);
        player.StartRiding(scooter.root, scooter.wheels);
        lastRidePos = player.transform.position;
    }

    void MountEBike()
    {
        SetTopSpeed(true);
        player.StartRiding(ebike, ebikeWheels);
        ridingEBike = true;
        lastRidePos = player.transform.position;
    }

    void SetTopSpeed(bool eBike)
    {
        if (scooterTopSpeed < 0f) scooterTopSpeed = player.rideSpeed;
        player.rideSpeed = eBike ? EBikeTopSpeed : scooterTopSpeed;
    }

    // B: an e-bike rolls up next to you, ready to ride (the same one each time; it is free)
    void CallEBike()
    {
        if (player.riding) { ShowToast("Get off first, then press B."); return; }
        if (indoors) { ShowToast("You can't call an e-bike indoors."); return; }
        Transform me0 = player.transform;
        if (hasScooter && scooter != null)
        {
            // you own one: it comes to you
            scooter.root.SetParent(null, true);
            scooter.root.position = me0.position + me0.right * 1.1f + me0.forward * 0.3f;
            scooter.root.rotation = Quaternion.Euler(0f, me0.eulerAngles.y, -6f);
            if (sfx != null) sfx.Click();
            ShowToast("Your e-bike is here! Press F to ride.");
            return;
        }
        if (ebike == null)
        {
            ebike = new GameObject("My e-bike").transform;
            var frame = new GameObject("Frame").transform;   // StartRiding parents the root under the player
            frame.SetParent(ebike, false);
            ebikeWheels = CampusCrowd.BuildEBike(frame, appearance.ShirtColor);
        }
        ebike.SetParent(null, true);
        Transform me = player.transform;
        Vector3 spot = me.position + me.right * 1.1f + me.forward * 0.3f;
        if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            spot.y = hit.point.y;
        ebike.position = spot;
        ebike.rotation = Quaternion.Euler(0f, me.eulerAngles.y, -6f);   // on its kickstand
        if (sfx != null) sfx.Click();
        ShowToast("Your e-bike is here! Press F to ride.");
    }

    void Dismount()
    {
        if (!player.riding) return;
        ridingEBike = false;
        var t = player.StopRiding();
        if (t == null) return;
        t.SetParent(null, true);
        t.position = player.transform.position + player.transform.right * 1.0f;
        t.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, -6f);   // on its kickstand
    }

    // every morning the scooter is parked next to your home
    void ParkScooterAtHome(Place overnightDorm)
    {
        Dismount();   // off the scooter or the e-bike for the night
        if (!hasScooter || scooter == null) return;
        Quaternion r = overnightDorm == null
            ? Quaternion.Euler(0f, world.spawnYaw, 0f)
            : overnightDorm.transform.rotation;
        Vector3 spawn = overnightDorm == null ? world.spawnPoint : overnightDorm.door + overnightDorm.transform.forward * 1.5f;
        scooter.root.SetParent(null, true);
        scooter.root.position = spawn + r * new Vector3(2.2f, 0f, 0f);
        scooter.root.rotation = r * Quaternion.Euler(0f, 0f, -6f);
    }

    void RemoveScooter()
    {
        if (player.riding) player.StopRiding();
        ridingEBike = false;
        if (ebike != null) Destroy(ebike.gameObject);
        ebike = null;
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
            ui.cardUI.ShowResult("E-bike Shop", "\"Your e-bike is running fine. Ride safe, and remember: no riding on the plaza!\"", CloseCard);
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
            title = "E-bike Shop",
            text = "A city e-bike, fully charged, NT$" + scooterPrice + ".\nPress F to ride once you have it, B to bring it to you. Charge it at the Charging Station." +
                   (canAfford ? "" : "\n\n<color=#C62828>You can't afford it right now.</color>"),
            choices = canAfford ? new[] { buy, leave } : new[] { leave }
        };
        OpenCard(ev, c =>
        {
            CloseCard();
            if (c != buy) return;
            if (sfx != null) sfx.Click();
            moneyReason = "E-bike";
            stats.Apply(c.effect);
            RefreshUI();
            hasScooter = true;
            Unlock("rider");
            fuel = 100f;
            scooter = CampusWorld.BuildEBikeModel(null, appearance.ShirtColor);
            if (ebike != null) { Destroy(ebike.gameObject); ebike = null; }   // your own e-bike replaces the free one
            scooter.root.position = player.transform.position + player.transform.right * 1.2f;
            scooter.root.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, -6f);
            ShowToast("You bought an e-bike! Press F next to it to ride.");
            Msg("E-bike Shop", "Thanks for your purchase! The Charging Station is farther down Big Eat Street, away from the main gate.", new Color(0.85f, 0.2f, 0.15f));
        });
    }

    void OfferGas()
    {
        if (!hasScooter)
        {
            ui.cardUI.ShowResult("Charging Station", "You don't have an e-bike. The E-bike Shop is up the street toward the main gate.", CloseCard);
            state = State.Card;
            player.canMove = false;
            return;
        }
        if (fuel >= 99f)
        {
            ui.cardUI.ShowResult("Charging Station", "Your battery is already full.", CloseCard);
            state = State.Card;
            player.canMove = false;
            return;
        }
        int cost = Mathf.CeilToInt((100f - fuel) * gasPricePerPercent);
        var fill = new Choice { label = "Charge it (NT$" + cost + ")", effect = new Effect { money = -cost } };
        var leave = new Choice { label = "Leave", effect = new Effect() };
        var ev = new GameEvent
        {
            id = "gas",
            title = "Charging Station",
            text = "Battery: " + Mathf.RoundToInt(fuel) + "%." + (player.riding ? "" : "\n(If your e-bike ran flat somewhere, the station will send someone to charge it.)"),
            choices = new[] { fill, leave }
        };
        OpenCard(ev, c =>
        {
            CloseCard();
            if (c != fill) return;
            if (sfx != null) sfx.Click();
            moneyReason = "Charging";
            stats.Apply(c.effect);
            fuel = 100f;
            RefreshUI();
            ShowToast("Fully charged!");
            string fail = stats.CheckFail();
            if (fail != null) ShowEnding(fail);
        });
    }

    void OfferLibraryStudy(Place library)
    {
        const int energyCost = 12;
        const int gradeReward = 8;
        int gradeGain = Mathf.Min(gradeReward, StatsModel.MaxStat - stats.Grade);
        bool canStudy = stats.Energy > energyCost && gradeGain > 0;
        var study = new Choice
        {
            label = "內捲",
            effect = new Effect { energy = -energyCost, grade = gradeGain }
        };
        var leave = new Choice { label = "離開", effect = new Effect() };
        string description = "在圖書館專心讀書，花一些體力換取成績。";
        if (gradeGain <= 0) description = "成績已達上限。";
        else if (stats.Energy <= energyCost) description = "體力不足，讀完會耗盡體力。";

        OpenCard(new GameEvent
        {
            id = "library_study",
            title = library.displayName,
            text = description,
            choices = canStudy ? new[] { study, leave } : new[] { leave }
        }, choice =>
        {
            CloseCard();
            if (choice != study) return;
            if (sfx != null) sfx.Click();
            if (sfx != null) sfx.Page();
            stats.Apply(study.effect);
            RefreshUI();
            run.studySessions++;
            if (run.studySessions >= 5) Unlock("bookworm");
        });
    }

    void OfferBreakfast(Place shop)
    {
        OpenFoodMenu(shop, "早餐菜單", "", BreakfastMenu, true, choice =>
        {
            CloseCard();
            if (choice != null) ApplyDayChoice(choice);
        });
    }

    void OfferStreetFood(Place shop)
    {
        var menu = StreetFoodMenus[shop.id];
        OpenFoodMenu(shop, menu.category, "", menu.items, true, choice =>
        {
            CloseCard();
            if (choice == null) return;
            run.stallsTried.Add(shop.id);
            if (run.stallsTried.Count >= StreetFoodMenus.Count) Unlock("foodie");
            if (Current != null && Current.kind == "meal")
            {
                // food bought on Big Eat Street during a meal period counts as that meal
                ApplyDayChoice(choice);
                return;
            }
            if (sfx != null) sfx.Click();
            moneyReason = shop.displayName;
            stats.Apply(choice.effect);
            RefreshUI();
            string fail = stats.CheckFail();
            if (fail != null) ShowEnding(fail);
        });
    }

    void OpenFoodMenu(Place shop, string category, string message, IReadOnlyList<Choice> choices,
                      bool requireBalance, System.Action<Choice> onChosen)
    {
        BeginCard();
        ui.interactionUI.ShowMenu(shop.displayName, category, message, stats.Money, choices, requireBalance, onChosen);
    }

    // navigation picked in the phone's Map app: the guide arrow and the corner map lead there
    bool navigating;
    Vector3 navPos;
    string navName;
    readonly List<Vector3> minimapTargets = new List<Vector3>();

    void StartNavigation(string name, Vector3 pos)
    {
        ui.phone.Close();
        if (name == null)
        {
            navigating = false;
            ShowToast("Navigation stopped");
            return;
        }
        navigating = true;
        navName = name;
        navPos = pos;
        ShowToast("Navigating to " + name);
    }

    void UpdateMinimap(Vector3 pos)
    {
        if (ui.minimap == null) return;
        ui.minimap.Setup(world.roadRects, world.buildingRects, world.lakeOutlines);
        minimapTargets.Clear();
        foreach (var t in Targets()) if (t != null) minimapTargets.Add(t.door);
        string navText = "";
        if (navigating)
        {
            Vector3 d = navPos - pos;
            d.y = 0f;
            navText = "<color=#4FD8F0>▶</color> " + navName + "   " + Mathf.RoundToInt(d.magnitude) + " m";
        }
        ui.minimap.Refresh(pos, player.transform.eulerAngles.y, minimapTargets, navigating, navPos, navText);
    }

    // points at the nearest place you need to go (or where you're navigating to); hidden when you're there
    void UpdateGuideArrow(Vector3 pos)
    {
        Vector3 goal = Vector3.zero;
        float bestD = float.MaxValue;
        if (navigating)
        {
            Vector3 d = navPos - pos;
            d.y = 0f;
            if (d.sqrMagnitude < 6f * 6f)
            {
                navigating = false;
                ShowToast("You have arrived: " + navName);
                if (sfx != null) sfx.Chime();
            }
            else { goal = navPos; bestD = d.sqrMagnitude; }
        }
        if (!navigating)
        {
            foreach (var t in Targets())
            {
                if (t == null) continue;
                Vector3 d = t.door - pos;
                d.y = 0f;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; goal = t.door; }
            }
        }
        bool show = bestD < float.MaxValue && bestD > 5f * 5f;
        if (guideArrow.gameObject.activeSelf != show) guideArrow.gameObject.SetActive(show);
        if (!show) return;
        Vector3 dir = world.GuidePoint(pos, goal) - pos;
        dir.y = 0f;
        guideArrow.rotation = Quaternion.LookRotation(dir.normalized);
    }

    void Interact(Place place)
    {
        var ph = Current;
        if (ph == null) return;

        if (IsCardPhase(ph))
        {
            var options = new List<Choice>();
            Choice busRide = null;
            for (int i = 1; i < ph.card.choices.Length; i++)
            {
                var c = ph.card.choices[i];
                if (world.Get(PlaceFor(ph.card, c)) != place) continue;
                // dinner at home means taking the bus home first (breakfast at home is before the morning ride)
                if (place.id == CampusWorld.BusStop && profile.busFare > 0 && ph.label == "Dinner" && !rodeHomeToday)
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

            if (place.id == CampusWorld.Cafeteria || place.id == CampusWorld.Restaurant)
            {
                OpenFoodMenu(place, ph.label == "Lunch" ? "午餐菜單" : "晚餐菜單", ph.card.text, options, false, choice =>
                {
                    CloseCard();
                    if (choice != null) ApplyDayChoice(choice);
                });
                return;
            }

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
            var milestone = Milestones.Today(day, totalDays);
            if (place.id == ExamVenue(milestone))
                todaysEvent = Milestones.Exam(milestone, stats);
            if (todaysEvent != null) OpenCard(todaysEvent, OnEventChoice);
        }
        else if (ph.kind == "sleep")
        {
            OfferSleep(place);
        }
    }

    void OfferSleep(Place place)
    {
        bool atBusStop = place.id == CampusWorld.BusStop;
        int fare = atBusStop && !rodeHomeToday ? profile.busFare : 0;
        string label = fare > 0 ? "Take the bus home and sleep\n<size=68%>NT$" + fare + "</size>"
                     : profile.busFare > 0 ? "Go home and sleep"
                     : profile.id == "renter" ? "Sleep at the apartment" : "Sleep in the dorm";
        var sleep = new Choice { label = label, effect = new Effect { money = -fare } };
        var stay = new Choice { label = "Not yet", effect = new Effect() };
        var ev = new GameEvent
        {
            id = "sleep",
            title = place.displayName,
            text = profile.busFare > 0 ? "The last buses are leaving. Head home and get some sleep?"
                     : profile.id == "renter" ? "Back at your apartment. Get some rest and start the next day?"
                                              : "Back at the dorm. Get some rest and start the next day?",
            choices = new[] { sleep, stay }
        };
        OpenCard(ev, choice =>
        {
            CloseCard();
            if (choice != sleep) return;

            if (sfx != null) sfx.Click();
            if (fare > 0)
            {
                moneyReason = "Bus home";
                stats.Apply(sleep.effect);
                RefreshUI();
                string fail = stats.CheckFail();
                if (fail != null) { ShowEnding(fail); return; }
            }
            NextDay();
        }, false);
    }

    // tells the music / ambience / footsteps what is going on
    void UpdateAudio()
    {
        var kb = Keyboard.current;
#if UNITY_EDITOR
        // editor-only: F12 saves a screenshot of the game view to <project>/Screenshots
        if (kb != null && kb.f12Key.wasPressedThisFrame)
        {
            string folder = System.IO.Path.Combine(Application.dataPath, "..", "Screenshots");
            System.IO.Directory.CreateDirectory(folder);
            string file = System.IO.Path.Combine(folder, "shot_" + System.DateTime.Now.ToString("HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("Screenshot saved: " + file);
        }
#endif
        if (gameAudio == null || player == null) return;
        if (kb != null && kb.kKey.wasPressedThisFrame && state != State.Customize)   // M opens the map, so music is on K
        {
            gameAudio.musicOn = !gameAudio.musicOn;
            ShowToast(gameAudio.musicOn ? "Music on  (K)" : "Music off  (K)");
        }
        bool walking = state == State.Walking;
        gameAudio.player = player.transform;
        gameAudio.walking = walking && !player.riding;
        gameAudio.riding = walking && player.riding;
        gameAudio.playerSpeed = player.Speed;
        gameAudio.rideSpeed = player.Speed;
        gameAudio.indoors = indoors || state == State.Minigame;
        gameAudio.raining = weather != null && weather.RainingNow && state != State.Minigame;
        gameAudio.storm = weather != null && weather.Today == WeatherSystem.Kind.Storm;
        gameAudio.night = clock >= 18.5f || clock < 5.5f;
    }

    void OpenCard(GameEvent ev, System.Action<Choice> onChosen, bool preview = true)
    {
        if (sfx != null) sfx.Pop();
        BeginCard();
        ui.cardUI.Show(ev, onChosen, preview);
    }

    void BeginCard()
    {
        if (ui.phone.IsOpen) ui.phone.Close();
        state = State.Card;
        player.canMove = false;
        ui.promptRoot.SetActive(false);
        ui.cardUI.gameObject.SetActive(false);
        ui.interactionUI.Hide();
    }

    void CloseCard()
    {
        ui.cardUI.gameObject.SetActive(false);
        ui.interactionUI.Hide();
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
        if (!IsCardPhase(ph)) return;
        ApplyDayChoice(ph.card.choices[0]);
    }

    void ApplyDayChoice(Choice c)
    {
        if (sfx != null) sfx.Click();
        var ph = Current;
        if (ph != null && ph.kind == "work")
        {
            // the shift starts after the afternoon class, so a long shift pushes dinner and the evening later
            clock = Mathf.Min(clock + WorkHours(c), 23.5f);
            SetTimeOfDay(clock);
            run.workHours += WorkHours(c);
        }
        else if (ph != null && ph.kind == "class" && c != ph.card.choices[0]) clock += 1.5f;   // a class takes an hour and a half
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

        // Surprise Rain: the umbrella you buy there is a real one
        if (todaysEvent != null && todaysEvent.id == "y05" && choice.label == "Buy an umbrella") hasUmbrella = true;

        clock += 1f;   // the event takes about an hour

        string fail = stats.CheckFail();
        int? examGrade = null;
        bool isExam = todaysEvent != null && Milestones.IsExam(Milestones.Today(day, totalDays));
        if (fail == null && isExam)
        {
            run.examsTaken++;
            fail = stats.CompleteExam(todaysEvent.title);
            if (fail == null)
            {
                examGrade = stats.LastExamGrade;
                if (outcome != null && outcome == choice.outcomes[0])
                {
                    run.examsAced++;
                    Unlock("ace");
                }
            }
            else
            {
                run.examsFailed++;
                if (outcome != null && !string.IsNullOrEmpty(outcome.text))
                    fail = outcome.text + "\n" + fail;
            }
        }
        RefreshUI(examGrade);
        ClearEventMarker();
        if (fail != null) { CloseCard(); ShowEnding(fail); return; }

        if (examGrade.HasValue || (outcome != null && !string.IsNullOrEmpty(outcome.text)))
        {
            string body = outcome != null ? outcome.text : "";
            if (outcome != null)
            {
                string effectLine = EffectText.Format(outcome.effect, ui.cardUI.resultGainColor, ui.cardUI.resultLossColor);
                if (effectLine != "") body += "\n\n" + effectLine;
            }
            if (examGrade.HasValue) body += "\n\n" + Milestones.PassedExamText(examGrade.Value);
            string title = examGrade.HasValue ? "考試及格" : ResultTitle(outcome.effect);
            ui.cardUI.ShowResult(title, body.Trim(), () => { CloseCard(); AdvancePhase(); });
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

    static readonly (float hour, Color sun, Color horizon, Color zenith, Color ambient, float intensity, float clouds)[] Lighting =
    {
        (7.5f, new Color(1f, 0.87f, 0.72f), new Color(0.76f, 0.82f, 0.84f),
            new Color(0.36f, 0.54f, 0.72f), new Color(0.44f, 0.48f, 0.51f), 1.18f, 0.6f),
        (13f, new Color(1f, 0.97f, 0.91f), new Color(0.75f, 0.84f, 0.88f),
            new Color(0.30f, 0.50f, 0.72f), new Color(0.47f, 0.51f, 0.55f), 1.32f, 0.55f),
        (18f, new Color(1f, 0.78f, 0.60f), new Color(0.83f, 0.69f, 0.60f),
            new Color(0.40f, 0.49f, 0.66f), new Color(0.45f, 0.45f, 0.48f), 1.03f, 0.55f),
        (19.75f, new Color(0.94f, 0.69f, 0.61f), new Color(0.59f, 0.49f, 0.55f),
            new Color(0.24f, 0.34f, 0.53f), new Color(0.35f, 0.38f, 0.44f), 0.63f, 0.4f),
        (22f, new Color(0.63f, 0.75f, 1f), new Color(0.19f, 0.24f, 0.36f),
            new Color(0.06f, 0.11f, 0.22f), new Color(0.25f, 0.29f, 0.37f), 0.38f, 0.07f)
    };

    void SetTimeOfDay(float hour)
    {
        int next = 1;
        while (next < Lighting.Length - 1 && hour > Lighting[next].hour) next++;
        var from = Lighting[next - 1];
        var to = Lighting[next];
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from.hour, to.hour, hour));
        Color horizon = Color.Lerp(from.horizon, to.horizon, blend);
        Color zenith = Color.Lerp(from.zenith, to.zenith, blend);

        float t = Mathf.InverseLerp(6f, 20f, hour);
        float elevation = hour > 20.5f ? 35f : Mathf.Sin(t * Mathf.PI) * 55f + 10f;
        sun.transform.rotation = Quaternion.Euler(elevation, -40f + t * 140f, 0f);
        sun.color = Color.Lerp(from.sun, to.sun, blend);

        // today's weather greys out the sky, dims the sun and pulls the fog in
        Color ambient = Color.Lerp(from.ambient, to.ambient, blend);
        float intensity = Mathf.Lerp(from.intensity, to.intensity, blend);
        float clouds = Mathf.Lerp(from.clouds, to.clouds, blend);
        float fogStart = 55f, fogEnd = 150f;
        float overcast = weather != null ? weather.Overcast(hour) : 0f;
        if (weather != null) weather.Tint(hour, ref horizon, ref zenith, ref ambient, ref intensity, ref clouds, out fogStart, out fogEnd);
        sun.intensity = intensity;
        sun.shadowStrength = Mathf.Lerp(0.8f, 0.3f, overcast);

        cam.backgroundColor = horizon;
        RenderSettings.fogColor = horizon;
        RenderSettings.fogStartDistance = fogStart;
        RenderSettings.fogEndDistance = fogEnd;
        RenderSettings.ambientLight = ambient;
        if (campusSky != null)
        {
            campusSky.SetColor("_Horizon", horizon);
            campusSky.SetColor("_Zenith", zenith);
            campusSky.SetColor("_CloudTint", Color.Lerp(horizon, sun.color, 0.37f));
            campusSky.SetFloat("_CloudStrength", clouds);
        }
        world.SetLampsOn(hour >= 18f || overcast > 0.85f);

        if (weather != null)
        {
            weather.Apply(hour);
            player.grip = weather.RainingNow ? 0f : 1f;   // wet roads
            UpdateWeatherHud();
        }
    }

    static string Clock(float hour)
    {
        hour = Mathf.Repeat(hour, 24f);
        int h = Mathf.FloorToInt(hour);
        int m = Mathf.RoundToInt((hour - h) * 60f);
        return h.ToString("00") + ":" + m.ToString("00");
    }

    // ------------------------------------------------------------------ UI

    void RefreshUI(int? examGrade = null)
    {
        string text = profile.displayName + "   Day " + Mathf.Min(day, totalDays) + " / " + totalDays;
        var ph = Current;
        if (ph != null) text += "   " + Clock(clock) + " " + ph.label;
        bool todayCompleted = examGrade.HasValue || (ph != null && ph.kind == "sleep");
        string countdown = Milestones.Countdown(day, totalDays, todayCompleted);
        if (countdown != "") text += "   |   " + countdown;
        ui.dayText.text = text;

        ui.moneyBar.SetValue(stats.Money, StatsModel.MaxMoney);
        ui.energyBar.SetValue(stats.Energy, StatsModel.MaxStat);
        ui.gradeBar.SetValue(stats.Grade, StatsModel.MaxStat);
        ui.moodBar.SetValue(stats.Mood, StatsModel.MaxStat);

        if (hasShown)
        {
            int dMoney = stats.Money - shownMoney;
            if (dMoney != 0 && sfx != null) sfx.Coin();
            if (dMoney != 0) ui.phone.AddTransaction(string.IsNullOrEmpty(moneyReason) ? "Other" : moneyReason, dMoney, Stamp());
            int dEnergy = stats.Energy - shownEnergy;
            int dGrade = (examGrade ?? stats.Grade) - shownGrade;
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
        int grade = survived ? stats.FinalGrade : stats.Grade;
        // Money counts against everything you had to spend (starting money + wages earned), so a rich start
        // or a lot of shifts don't win by themselves: keeping it all = 50, doubling it = 100 (max).
        int start = Achievements.SavingsBase(profile, run);
        int moneyScore = Mathf.RoundToInt(Mathf.Clamp((float)stats.Money / start, 0f, 2f) * 50f);
        int score = daysLived * 10 + grade * 3 + stats.Mood * 2 + stats.Energy + moneyScore;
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
        ui.interactionUI.Hide();
        ui.promptRoot.SetActive(false);
        ui.skipButton.gameObject.SetActive(false);
        ui.endingPanel.SetActive(true);

        bool survived = failReason == null;
        int finalGrade = survived ? stats.FinalGrade : stats.Grade;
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

        // every one of the 11 endings you qualify for this month (the first is the headline)
        var endings = Endings.PickAll(stats, profile, run, friends, survived);
        var ending = endings[0];
        var isNew = new List<bool>();
        foreach (var e in endings) isNew.Add(Achievements.MarkEnding(e.id));
        bool newEnding = isNew[0];
        if (survived)
        {
            Unlock("survivor");
            if (finalGrade >= 90) Unlock("honor");
            if (stats.Money >= 10000) Unlock("saver");
            if (run.examsTaken > 0 && run.examsTaken >= Milestones.ExamCount(totalDays) && run.examsFailed == 0) Unlock("no_retakes");
            if (sfx != null) sfx.Win();
        }
        else
        {
            Unlock("game_over");
            if (sfx != null) sfx.GameOver();
        }
        if (Achievements.EndingCount >= 5) Unlock("collector");

        string header = !survived ? "GAME OVER" : endings.Count > 1 ? endings.Count + " ENDINGS UNLOCKED" : "ENDING";
        ui.endingTitle.text = "<size=50%><color=#8A90A0>" + header +
                              (newEnding ? "   <color=#D4880F>NEW!</color>" : "") + "</color></size>\n" +
                              "<color=#" + ColorUtility.ToHtmlStringRGB(ending.color) + ">" + ending.title + "</color>";

        // a long list of endings shrinks the text instead of running off the panel
        ui.endingBody.enableAutoSizing = true;
        ui.endingBody.fontSizeMax = 27f;
        ui.endingBody.fontSizeMin = 15f;

        string summary = "<i>" + ending.epilogue + "</i>\n\n";
        if (endings.Count > 1)
        {
            summary += "<b>Also unlocked:</b>\n";
            for (int i = 1; i < endings.Count; i++)
                summary += "<color=#" + ColorUtility.ToHtmlStringRGB(endings[i].color) + "><b>" + endings[i].title + "</b></color>" +
                           (isNew[i] ? "  <color=#D4880F>NEW!</color>" : "") +
                           "  <size=80%><i>" + endings[i].epilogue + "</i></size>\n";
            summary += "\n";
        }
        if (!survived) summary += failReason + "  (day " + daysLived + ")\n";
        summary += profile.displayName + "   Money NT$" + stats.Money + " (spent " + stats.TotalSpent + ")   Energy " + stats.Energy +
                   "   Grade " + finalGrade + "   Mood " + stats.Mood;

        var fs = new List<string>();
        foreach (var f in friends) fs.Add(f.name + " " + f.friendship);
        summary += "\nFriendship: " + string.Join("   ", fs.ToArray());

        summary += "\n\nEndings found <b>" + Achievements.EndingCount + " / " + Endings.All.Length + "</b>" +
                   "        Achievements <b>" + Achievements.UnlockedCount + " / " + Achievements.All.Length + "</b>";
        if (run.newAchievements.Count > 0)
        {
            var titles = new List<string>();
            foreach (var id in run.newAchievements) titles.Add(Achievements.Get(id).title);
            summary += "\n<color=#B07A00>New this month: " + string.Join(", ", titles.ToArray()) + "</color>";
        }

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
        string why = "";
        for (int h = 1; h <= maxPoolHours; h++)
        {
            int cost = h * poolPricePerHour;
            if (cost >= stats.Money) { why = "You can't afford more than " + (h - 1) + (h == 2 ? " game" : " games") + " right now."; break; }
            if (clock + h > 23.5f) { why = "The hall closes at midnight."; break; }
            var c = new Choice
            {
                // short and readable on the button: games, price, when you'd be done
                label = h + (h == 1 ? " game" : " games") +
                        "\n<size=68%>NT$" + cost.ToString("N0") + "  ·  until " + Clock(clock + h) + "</size>",
                effect = new Effect { money = -cost, energy = -3 * h, mood = 4 * h }
            };
            options.Add(c);
            hoursOf[c] = h;
        }

        var leave = new Choice { label = "Not today", effect = new Effect() };
        options.Add(leave);

        string text = "Kai, the campus pool shark, chalks his cue.\n\"One game an hour, NT$" + poolPricePerHour + ". Beat me and you'll feel great.\"" +
                      "\n\n<size=85%>Every game:  <color=#C62828>Energy -3</color>   <color=#1B8F5A>Mood +4</color>" +
                      "\nWin  <color=#1B8F5A>Mood +5</color>     Lose  <color=#C62828>Mood -2</color>" +
                      "\nYou have NT$" + stats.Money.ToString("N0") + ".  It's " + Clock(clock) + ".</size>";
        if (options.Count == 1) text += "\n\n<color=#C62828>You can't afford a game, or it's too late tonight.</color>";
        else if (why != "") text += "\n<size=80%><color=#7A6F5F>" + why + "</color></size>";

        var ev = new GameEvent { id = "billiards", title = "Billiards Hall", text = text, choices = options.ToArray() };
        OpenCard(ev, c =>
        {
            CloseCard();
            if (c == leave) return;
            StartPool(hoursOf[c], c.effect);
        }, false);   // the costs are spelled out above; the buttons stay short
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
        weather.Suppress(true);   // the pool table is indoors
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
        run.poolWins += wins;
        run.poolGames += results.Count;
        if (wins > 0) Unlock("pool_win");
        if (run.poolWins >= 5) Unlock("pool_master");

        clock += hours;
        weather.Suppress(false);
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

    // ------------------------------------------------------------------ weather

    void ResetWeatherGear()
    {
        weather.StartNewGame();
        hasUmbrella = umbrellaOrdered = false;
        wetness = 0f;
        umbrellaRainTime = 0f;
        soakedToday = false;
        if (umbrellaModel != null) umbrellaModel.gameObject.SetActive(false);
        ui.weatherHud.text = "";
    }

    // things ordered in the Weather app arrive the next morning
    void DeliverOrders()
    {
        if (umbrellaOrdered)
        {
            umbrellaOrdered = false;
            hasUmbrella = true;
            Msg("Shopee", "Your umbrella was delivered! You'll open it automatically when it rains.", ShopColor);
        }
    }

    // the character rig puts the umbrella in its right hand every frame; without a rig it stands where it was
    void HoldUmbrellaInHand()
    {
        if (umbrellaRig == null || !umbrellaRig.isActiveAndEnabled) umbrellaRig = player.GetComponentInChildren<CampusAvatarRig>();
        if (umbrellaRig == null) return;
        if (umbrellaRig.heldUmbrella != umbrellaModel)
        {
            umbrellaRig.heldUmbrella = umbrellaModel;
            umbrellaShape.localPosition = Vector3.zero;   // the hand is the origin now
        }
    }

    void OrderItem(string item)
    {
        if (state != State.Walking || stats == null) return;
        if (item != "umbrella" || hasUmbrella || umbrellaOrdered) return;
        int price = umbrellaPrice;
        if (stats.Money <= price) { ShowToast("Not enough money for that."); return; }

        if (sfx != null) sfx.Click();
        moneyReason = "Shopee: " + item;
        stats.Apply(new Effect { money = -price });
        // on a rainy day you get it right away and use it as soon as it rains; otherwise it comes tomorrow morning
        bool rainyToday = weather != null && WeatherSystem.HasRain(weather.Today);
        if (rainyToday)
        {
            hasUmbrella = true;
            RefreshUI();
            Msg("Shopee", "Express delivery! Your umbrella (NT$" + price + ") is here - you'll open it whenever it rains, even on the e-bike.", ShopColor);
            ShowToast("Got an umbrella!");
            return;
        }
        umbrellaOrdered = true;
        RefreshUI();
        Msg("Shopee", "Order placed! Your " + item + " (NT$" + price + ") will be delivered tomorrow morning.", ShopColor);
    }

    // Walking or riding in the rain gets you wet. At 100% you're soaked: Mood -6, Energy -4 (once a day).
    void UpdateWeather()
    {
        float dt = Time.deltaTime;
        bool nowIndoors = world.IsIndoors(player.transform.position);
        if (nowIndoors != indoors)
        {
            indoors = nowIndoors;
            weather.Suppress(indoors);   // no rain inside the library
        }
        bool raining = weather.RainingNow && !indoors;
        if (crowd != null) crowd.raining = weather.RainingNow;
        NpcUmbrella.Raining = weather.RainingNow;
        if (NpcUmbrella.IsSheltered == null) NpcUmbrella.IsSheltered = world.IsIndoors;
        bool showUmbrella = raining && hasUmbrella;   // riders hold it one-handed, like the NPCs
        if (umbrellaModel.gameObject.activeSelf != showUmbrella) umbrellaModel.gameObject.SetActive(showUmbrella);
        if (showUmbrella) HoldUmbrellaInHand();

        if (!raining)
        {
            if (wetness > 0f)
            {
                float before = wetness;
                wetness = Mathf.Max(0f, wetness - 3f * dt);   // drying off
                if (Mathf.FloorToInt(before) != Mathf.FloorToInt(wetness)) UpdateWeatherHud();
            }
            return;
        }

        bool storm = weather.Today == WeatherSystem.Kind.Storm;
        bool moving = player.Speed > 0.5f;
        float rate;                                           // % per second
        if (hasUmbrella) rate = storm ? 2.5f : (player.riding ? 1.2f : 0f);   // wind (or riding) blows rain under the umbrella
        else if (player.riding) rate = 9f;
        else rate = moving ? 5f : 3f;
        if (storm) rate *= 1.4f;

        float old = wetness;
        wetness = Mathf.Min(100f, wetness + rate * dt);
        if (Mathf.FloorToInt(old) != Mathf.FloorToInt(wetness)) UpdateWeatherHud();

        if (hasUmbrella && !player.riding && moving)
        {
            float t0 = umbrellaRainTime;
            umbrellaRainTime += dt;
            if (t0 < 8f && umbrellaRainTime >= 8f) Unlock("prepared");
        }

        if (wetness >= 100f && !soakedToday)
        {
            soakedToday = true;
            run.soakedDays++;
            stats.Apply(new Effect { mood = -6, energy = -4 });
            RefreshUI();
            ShowToast("You got soaked!  Mood -6  Energy -4" + (hasUmbrella ? "" : "     (Order an umbrella in the phone's Weather app)"));
            Unlock("drenched");
            string fail = stats.CheckFail();
            if (fail != null) ShowEnding(fail);
        }
    }

    void UpdateWeatherHud()
    {
        if (ui == null || weather == null || profile == null) return;
        string text = WeatherSystem.Name(weather.Today) + "  " + weather.TodayTemp + "°C";
        if (weather.RainingNow) text += "   <color=#8FD3FF>Raining</color>";
        else if (weather.Today == WeatherSystem.Kind.Showers && clock < 14f) text += "   <color=#C8D0DC>Rain from 14:00</color>";
        if (weather.RainingNow && hasUmbrella && (player == null || !player.riding)) text += "   <size=85%>(umbrella)</size>";
        if (wetness >= 1f)
            text += "   <color=" + (wetness >= 100f ? "#FF8A80" : "#8FD3FF") + ">Wet " + Mathf.RoundToInt(wetness) + "%</color>";
        ui.weatherHud.text = text;
    }

    // ------------------------------------------------------------------ achievements

    void Unlock(string id)
    {
        if (!Achievements.Unlock(id)) return;   // already had it
        run.newAchievements.Add(id);
        achievementQueue.Enqueue(id);
        if (achievementRoutine == null) achievementRoutine = StartCoroutine(AchievementPopups());
    }

    IEnumerator AchievementPopups()
    {
        while (achievementQueue.Count > 0)
        {
            var def = Achievements.Get(achievementQueue.Dequeue());
            ui.achievementText.text = "<size=65%><color=#FFD24D>ACHIEVEMENT UNLOCKED</color></size>\n<b>" + def.title +
                                      "</b>\n<size=62%><color=#C8CCD6>" + def.desc + "</color></size>";
            ui.achievementRoot.SetActive(true);
            if (sfx != null) sfx.Chime();
            yield return new WaitForSeconds(3f);
            ui.achievementRoot.SetActive(false);
            yield return new WaitForSeconds(0.25f);
        }
        achievementRoutine = null;
    }

    void CheckFriendAchievements()
    {
        int lowest = 100;
        bool bestFriend = false;
        foreach (var f in friends)
        {
            lowest = Mathf.Min(lowest, f.friendship);
            if (f.friendship >= 80) bestFriend = true;
        }
        if (bestFriend) Unlock("best_friend");
        if (friends.Count > 0 && lowest >= 40) Unlock("social");
    }

    // Right-click the Campus3DGame component in the Inspector while playing:
#if UNITY_EDITOR
    // Shortcuts for presenting the game live. They exist only in the Unity editor, never in a build.
    //   F1 library entrance   F2 fountain plaza   F3 billiards hall   F4 Big Eat Street
    //   F5 storm on / off     F6 end the month now (ending screen)   F7 next exam   F8 skip to the next day
    //   F9 e-bike crash   F10 jump to where you need to go now (class, cafe, meal, event)   F11 screenshot burst
    //   Shift+F6 end the month with a preset, a different one each press:
    //            perfect month (5 endings) -> burnt-out month -> ordinary month -> ...
    void DemoKeys(Keyboard kb)
    {
        if (kb.f9Key.wasPressedThisFrame) DebugEBikeCrash();
        if (kb.f11Key.wasPressedThisFrame) StartCoroutine(BurstCapture());
        if (kb.f5Key.wasPressedThisFrame)
        {
            bool stormy = weather != null && weather.Today == WeatherSystem.Kind.Storm;
            if (stormy) DebugSunny(); else { DebugStorm(); hasUmbrella = true; }   // the demo storm comes with an umbrella
            ShowToast(stormy ? "Demo: clear weather" : "Demo: storm (umbrella in hand)");
        }
        if (kb.f6Key.wasPressedThisFrame)
        {
            if (kb.shiftKey.isPressed) { DemoEndMonthAs(demoPreset); demoPreset = (demoPreset + 1) % 3; }
            else DebugEndMonth();
        }
        if (kb.f7Key.wasPressedThisFrame) DemoNextExam();
        if (kb.f8Key.wasPressedThisFrame) DemoSkipDay();
        if (player == null || player.riding) return;
        if (kb.f1Key.wasPressedThisFrame)
            DemoJump(CampusWorld.FountainPosition + new Vector3(-18f, 0.6f, 2f), -90f, "Library");
        if (kb.f2Key.wasPressedThisFrame)
            DemoJump(CampusWorld.FountainPosition + new Vector3(0f, 0.6f, -10f), 0f, "Fountain plaza");
        if (kb.f3Key.wasPressedThisFrame) DemoJumpTo(CampusWorld.Billiards, "Billiards hall");
        if (kb.f4Key.wasPressedThisFrame) DemoJumpTo(CampusWorld.Qilixiang, "Big Eat Street");
        if (kb.f10Key.wasPressedThisFrame) DemoJumpToObjective();
    }

    // F7: skip ahead to the evening of the next scheduled exam and stand at its venue.
    // The days in between are skipped, not played: only the morning of the exam day itself happens.
    // Skips the rest of today and starts the next morning, as if you had gone to sleep now.
    // (An exam still due today is skipped with it.)
    void DemoSkipDay()
    {
        if (state != State.Walking || phases == null) return;
        if (player.riding) Dismount();
        if (day >= totalDays) { ShowToast("Demo: this is the last day"); return; }
        NextDay();
    }

    void DemoNextExam()
    {
        if (state != State.Walking || phases == null) return;
        int eventIndex = phases.FindIndex(p => p.kind == "event");
        int target = -1;
        Milestones.Kind exam = Milestones.Kind.None;
        for (int d = day; d <= totalDays; d++)
        {
            var kind = Milestones.Today(d, totalDays);
            if (!Milestones.IsExam(kind)) continue;
            if (d == day && phaseIndex >= eventIndex) continue;   // today's exam is already done
            target = d;
            exam = kind;
            break;
        }
        if (target < 0) { ShowToast("Demo: no exams left"); return; }

        if (player.riding) Dismount();
        if (target > day)
        {
            day = target - 1;
            NextDay();
            if (state == State.Ended || phases == null) return;
        }
        eventIndex = phases.FindIndex(p => p.kind == "event");
        phaseIndex = eventIndex - 1;
        AdvancePhase();
        if (state != State.Walking) return;
        DemoJumpTo(ExamVenue(exam), "Day " + day + " exam");
    }

    // F11: after a 1.2 s pause, saves 12 screenshots 0.07 s apart (for checking an animation frame by frame)
    System.Collections.IEnumerator BurstCapture()
    {
        string folder = System.IO.Path.Combine(Application.dataPath, "..", "Screenshots");
        System.IO.Directory.CreateDirectory(folder);
        string stamp = System.DateTime.Now.ToString("HHmmss");
        yield return new WaitForSecondsRealtime(1.2f);
        for (int i = 0; i < 12; i++)
        {
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, "burst_" + stamp + "_" + i.ToString("00") + ".png"));
            yield return new WaitForSecondsRealtime(0.07f);
        }
        Debug.Log("Burst saved: burst_" + stamp + "_00..11");
    }

    void DemoJumpToObjective()
    {
        foreach (var p in Targets()) { DemoJumpTo(p.id, p.displayName); return; }
        ShowToast("Demo: nowhere to go right now");
    }

    void DemoJumpTo(string placeId, string label)
    {
        var place = world.Get(placeId);
        if (place == null) { ShowToast("Demo: " + label + " not found"); return; }
        Vector3 toBuilding = place.transform.position - place.door;
        toBuilding.y = 0f;
        float yaw = toBuilding.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toBuilding).eulerAngles.y : player.transform.eulerAngles.y;
        DemoJump(place.door + Vector3.up * 0.6f, yaw, label);
    }

    void DemoJump(Vector3 position, float yaw, string label)
    {
        if (state != State.Walking) return;
        player.Teleport(position, yaw);
        if (cameraFollow != null) cameraFollow.SnapToTarget();
        ShowToast("Demo: " + label);
    }
#endif

    [ContextMenu("Debug: Make It Storm")]
    void DebugStorm()
    {
        if (!Application.isPlaying || weather == null || profile == null) return;
        weather.DebugSetToday(WeatherSystem.Kind.Storm);
        SetTimeOfDay(clock);
    }

    [ContextMenu("Debug: Clear Weather")]
    void DebugSunny()
    {
        if (!Application.isPlaying || weather == null || profile == null) return;
        weather.DebugSetToday(WeatherSystem.Kind.Sunny);
        SetTimeOfDay(clock);
    }

    [ContextMenu("Debug: E-bike Crash")]
    void DebugEBikeCrash()
    {
        if (!Application.isPlaying || crowd == null || state != State.Walking) return;
        ebikeCrashToday = false;
        crowd.DebugRiderAtPlayer();
    }

    // Sets the stats to a preset and ends the month, to show the survive endings on demand.
    //   0 perfect: Life Winner + Honor Roll + Campus Star + Saving Master + Workaholic
    //   1 burnt out: Burnt Out only     2 ordinary: Just Getting By
    static int demoPreset;

    void DemoEndMonthAs(int preset)
    {
        if (!Application.isPlaying || profile == null || state == State.Ended) return;
        bool perfect = preset == 0;
        stats.Grade = perfect ? 95 : 65;
        stats.Mood = perfect ? 85 : preset == 1 ? 20 : 60;
        stats.Energy = perfect ? 80 : preset == 1 ? 15 : 60;
        foreach (var f in friends) f.friendship = perfect ? 85 : 30;
        run.workHours = perfect ? 100 : 10;
        stats.Money = perfect ? Achievements.SavingsBase(profile, run) : Mathf.RoundToInt(profile.money * 0.3f);
        ShowEnding(null);
    }

    [ContextMenu("Debug: End The Month Now")]
    void DebugEndMonth()
    {
        if (!Application.isPlaying || profile == null || state == State.Ended) return;
        ShowEnding(null);
    }

    [ContextMenu("Reset Achievements and Endings")]
    void ResetAchievements()
    {
        Achievements.ResetAll();
        Debug.Log("Achievements and endings reset");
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

    bool namesHidden;

    void ToggleNames()
    {
        namesHidden = !namesHidden;
        if (nameplate != null) nameplate.gameObject.SetActive(!namesHidden);
        ShowToast(namesHidden ? "Your name is hidden  (N to show)" : "Your name is shown  (N to hide)");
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
        var gains = new Dictionary<Choice, int>();
        foreach (var o in f.options)
            gains[o.choice] = o.friendship;

        BeginCard();
        ui.interactionUI.ShowDialogue(f, c =>
        {
            if (c == null) { CloseCard(); return; }
            ui.interactionUI.Hide();
            if (sfx != null) sfx.Click();

            int before = f.friendship;
            f.friendship = Mathf.Min(100, f.friendship + gains[c]);
            f.talkedToday = true;
            f.daysWithoutTalking = 0;
            UpdateFriendLabel(f);
            lastNear = null;
            CheckFriendAchievements();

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

    // An e-bike ran into you (see CampusCrowd). One real crash per day at most; otherwise a near miss.
    void OnEBikeHit(bool reckless)
    {
        if (state != State.Walking || player.riding || stats == null) return;
        if (ebikeCrashToday)
        {
            ShowToast("An e-bike brushes past you. That was close!");
            return;
        }
        ebikeCrashToday = true;
        if (sfx != null) sfx.Crash();
        var ev = CampusEncounters.EBikeCrash(reckless);
        encounterTitle = ev.title;
        OpenCard(ev, OnEncounterChoice);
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

    void OnDestroy()
    {
        world?.ReleaseVisuals();
        if (campusSky != null) Destroy(campusSky);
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

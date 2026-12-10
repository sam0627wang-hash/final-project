using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Builds the whole 3D campus in code, laid out after National Chung Cheng University (CCU), Chiayi:
//
//   Da Chi street (outside the gate): Breakfast Shop, Restaurant, Cafe (part-time job), Rental Apartment
//   Main Gate -> Serenity Lake -> Chung-Cheng Boulevard -> Fountain Plaza
//   Phoenix Boulevard runs west toward the sports district. Ji Ji Road serves the Activity Center.
//
// Not to scale, but the landmarks sit roughly where they are on the real campus.
// Nothing has to be placed by hand in the Unity editor.
public partial class CampusWorld
{
    public readonly Dictionary<string, Place> places = new Dictionary<string, Place>();
    public Vector3 spawnPoint;
    public float spawnYaw;

    readonly List<Vector3> eventSpots = new List<Vector3>();
    readonly List<Light> lampLights = new List<Light>();
    readonly List<Renderer> lampHeads = new List<Renderer>();
    Transform root;
    int lastSpot = -1;
    Material fountainWater, fountainSpray;

    enum Surface { Asphalt, Lawn, Concrete, Paving }
    readonly Dictionary<Surface, Texture2D> surfaceTextures = new Dictionary<Surface, Texture2D>();
    readonly Dictionary<(Surface, Color32), Material> surfaceMaterials = new Dictionary<(Surface, Color32), Material>();
    readonly List<Mesh> detailMeshes = new List<Mesh>();
    readonly Dictionary<(CampusTreeSpecies, int), Mesh> treeMeshes = new Dictionary<(CampusTreeSpecies, int), Mesh>();
    readonly Dictionary<CampusTreeSpecies, Material[]> treeMaterials = new Dictionary<CampusTreeSpecies, Material[]>();

    public const string Home = "home";
    public const string BreakfastShop = "breakfast";
    public const string Cafeteria = "cafeteria";
    public const string Restaurant = "restaurant";
    public const string Workplace = "work";
    public const string Hall = "hall";
    public const string Library = "library";
    public const string ComputerScience = "csie";
    public const string Dormitory = "dormitory";
    public const string BusStop = "bus_stop";
    public const string Admin = "admin";
    public const string Billiards = "billiards";
    public const string ScooterShop = "scooter_shop";
    public const string GasStation = "gas";
    public const string Qilixiang = "qilixiang";
    public const string ChungChengAirport = "chung_cheng_airport";
    public const string QingHuoTang = "qing_huo_tang";
    public const string ATangGe = "a_tang_ge";
    public const string TeasOriginal = "teas_original";

    const float CampusHalf = 80f;
    const float MainGateZ = -70f;
    const float BridgeNorthZ = MainGateZ + 15f;
    const float GateIslandZ = MainGateZ - 7f;
    const float DaChiLength = 200f;
    const float DaChiEndZ = MainGateZ - DaChiLength;
    const float CampusCrossingZ = -22.5f;
    const float JiJiRoadZ = -18f;
    static readonly Vector3 CampusBusStop = new Vector3(-8.4f, 0f, CampusCrossingZ - 15f);
    const float GateIslandRadius = 2.6f;
    const float BridgeHalfWidth = 5.3f;
    public static readonly Rect MapBounds = Rect.MinMaxRect(-CampusHalf, DaChiEndZ - 3f, CampusHalf, CampusHalf);

    // exact footprints, for the phone's map
    public readonly List<Rect> roadRects = new List<Rect>();
    public readonly List<Rect> buildingRects = new List<Rect>();
    public readonly List<Vector3[]> lakeOutlines = new List<Vector3[]>();
    public static Vector3 GateLandmarkPosition => new Vector3(0f, 0f, GateIslandZ);
    public static Vector3 GateArchPosition => new Vector3(0f, 0f, MainGateZ);
    public static Vector3 FountainPosition => new Vector3(0f, 0f, 2f);
    public static readonly Rect PlazaRect = new Rect(-23f, -12f, 46f, 28f);   // no riding here

    readonly List<Rect> buildingAreas = new List<Rect>();
    readonly List<Place> nameOnlyBuildings = new List<Place>();
    readonly Dictionary<string, Place> homes = new Dictionary<string, Place>();   // by character id

    public static CampusWorld Build()
    {
        var w = new CampusWorld();
        w.root = new GameObject("Campus").transform;
        w.BuildGround();
        w.BuildBuildings();
        w.BuildDecor();
        w.BuildWalkGuides();
        w.eventSpots.AddRange(new[]
        {
            new Vector3(-10, 0, -8), new Vector3(14, 0, 9), new Vector3(-12, 0, 12), new Vector3(6, 0, -10),
            new Vector3(2, 0, -29), new Vector3(-26, 0, -18), new Vector3(26, 0, -18), new Vector3(-6, 0, 13)
        });
        w.SetHome("renter");
        return w;
    }

    // The campus dorm and bus stop stay visible for all three profiles.
    //   renter   -> Rental Apartment on Da Chi street
    //   worker   -> CCU Dormitory on campus
    //   commuter -> the entrance avenue's bus stop (the bus takes you home)
    public void SetHome(string characterId)
    {
        Place chosen;
        if (!homes.TryGetValue(characterId ?? "renter", out chosen)) chosen = homes["renter"];
        var dorm = homes["worker"];
        var bus = homes["commuter"];
        foreach (var h in homes.Values) h.gameObject.SetActive(h == chosen || h == dorm || h == bus);
        if (chosen == dorm) places.Remove(Dormitory);
        else places[Dormitory] = dorm;
        if (chosen == bus) places.Remove(BusStop);
        else places[BusStop] = bus;
        places[Home] = chosen;

        Vector3 dir = chosen.door - chosen.transform.position;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
        // At the bus stop, spawn along the platform so the player clears the parked bus.
        spawnPoint = chosen.door + (chosen == bus ? Vector3.forward : dir) * 1.5f;
        spawnYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
    }

    public Place Get(string id)
    {
        Place p;
        return places.TryGetValue(id, out p) ? p : null;
    }

    // The closest place whose door is within 'radius' (the event marker is checked too, if given)
    public Place Nearest(Vector3 pos, float radius, List<Place> extras)
    {
        Place best = null;
        float bestD = radius * radius;
        foreach (var p in places.Values) Check(p, pos, ref best, ref bestD);
        if (extras != null)
            foreach (var p in extras)
                if (p != null) Check(p, pos, ref best, ref bestD);
        return best;
    }

    public Place NearestBuilding(Vector3 pos, float radius)
    {
        Place best = null;
        float bestDistance = radius * radius;
        foreach (var place in places.Values)
            CheckBuilding(place, pos, ref best, ref bestDistance);
        foreach (var place in nameOnlyBuildings)
            CheckBuilding(place, pos, ref best, ref bestDistance);
        return best;
    }

    static void CheckBuilding(Place place, Vector3 pos, ref Place best, ref float bestDistance)
    {
        if (!place.isActiveAndEnabled) return;
        float distance = place.BuildingDistanceSquared(pos);
        if (distance >= bestDistance) return;
        best = place;
        bestDistance = distance;
    }

    // A random point on a road (used for random encounters)
    public Vector3 RandomPathPoint()
    {
        switch (Random.Range(0, 5))
        {
            case 0: return new Vector3(Random.Range(-2.5f, 2.5f), 0f, Random.Range(BridgeNorthZ + 1f, -14f));
            case 1: return new Vector3(Random.Range(-64f, 42f), 0f, Random.Range(-19.5f, -16.5f));    // Ji Ji Road
            case 2: return new Vector3(Random.Range(-3.5f, 3.5f), 0f, Random.Range(DaChiEndZ + 3f, GateIslandZ - 9f));
            default:
                // the edge of the fountain plaza
                return Random.value < 0.5f
                    ? new Vector3(Random.Range(-18f, 8f), 0f, -9f)
                    : new Vector3(Random.Range(-18f, 8f), 0f, 14f);
        }
    }

    static void Check(Place p, Vector3 pos, ref Place best, ref float bestD)
    {
        Vector3 d = p.door - pos;
        d.y = 0f;
        float sq = d.sqrMagnitude;
        if (sq < bestD) { bestD = sq; best = p; }
    }

    public string NearbyLandmark(Vector3 position)
    {
        if (Mathf.Abs(position.x) <= BridgeHalfWidth + 0.65f &&
            position.z >= MainGateZ && position.z <= BridgeNorthZ)
            return "中正大學景觀大橋";

        if (Mathf.Abs(position.x) <= 7.8f && Mathf.Abs(position.z - (GateIslandZ - 5f)) <= 3.5f)
            return "大吃街";

        return null;
    }

    public void SetLampsOn(bool on)
    {
        if (fountainWater != null) fountainWater.SetFloat("_Night", on ? 1f : 0f);
        foreach (var l in lampLights) if (l != null) l.enabled = on;
        foreach (var r in lampHeads)
            if (r != null) r.sharedMaterial = Mats.Get(on ? new Color(1f, 0.92f, 0.6f) : new Color(0.85f, 0.85f, 0.8f), on);
    }

    // ------------------------------------------------------------------ event marker

    // A classmate with a big "!" somewhere on campus. Walk up to it to open today's event card.
    public Place SpawnEventMarker(string title)
    {
        int i = Random.Range(0, eventSpots.Count);
        if (i == lastSpot) i = (i + 1) % eventSpots.Count;
        lastSpot = i;
        Vector3 pos = eventSpots[i];

        var go = new GameObject("EventMarker");
        go.transform.SetParent(root, false);
        go.transform.position = pos;

        // a simple classmate figure
        BuildPerson(go.transform);

        var bang = Label3D(go.transform, pos + Vector3.up * 3.4f, "!", 40f, new Color(1f, 0.85f, 0.1f));
        bang.gameObject.AddComponent<Bob>();

        Prim(PrimitiveType.Cylinder, "Ring", go.transform, new Vector3(0, 0.03f, 0), new Vector3(3f, 0.02f, 3f), new Color(1f, 0.85f, 0.2f), false, true);

        var place = go.AddComponent<Place>();
        place.id = "event";
        place.displayName = title;
        place.action = "Talk: " + title;
        place.door = pos;
        place.beacon = null;
        return place;
    }

    // A person standing still, built with the same detailed figure as the player.
    // look == null gives a random passer-by. Adds a capsule collider so the player can't walk through them.
    public static void BuildPerson(Transform parent, PlayerAppearance look = null, bool backpack = true)
    {
        PlayerAppearance.Build(parent, look ?? PlayerAppearance.RandomPerson(), backpack);
        if (parent.GetComponent<Collider>() == null)
        {
            var col = parent.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.height = 1.9f;
            col.radius = 0.35f;
        }
    }

    // A named campus character you can talk to every day
    public Place SpawnNpc(string id, string displayName, Vector3 pos, float yaw, PlayerAppearance look, out TextMeshPro label)
    {
        var go = new GameObject("NPC_" + id);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        BuildPerson(go.transform, look);
        label = Label3D(go.transform, pos + Vector3.up * 3.0f, displayName, 5f, Color.white);
        label.rectTransform.sizeDelta = new Vector2(20f, 4f);

        var place = go.AddComponent<Place>();
        place.id = "npc_" + id;
        place.displayName = displayName;
        place.action = "Talk to " + displayName;
        place.door = pos;
        return place;
    }

    // A stranger with a "?" standing on the path. Walking close starts a small event.
    public Place SpawnEncounter(Vector3 pos)
    {
        var go = new GameObject("Encounter");
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        BuildPerson(go.transform);
        var q = Label3D(go.transform, pos + Vector3.up * 3.0f, "?", 22f, new Color(0.75f, 0.6f, 1f));
        q.gameObject.AddComponent<Bob>();

        var place = go.AddComponent<Place>();
        place.id = "encounter";
        place.displayName = "Stranger";
        place.door = pos;
        return place;
    }

    // ------------------------------------------------------------------ ground & roads

    void BuildGround()
    {
        Rect bounds = MapBounds;
        var ground = Box("Ground", root, new Vector3(bounds.center.x, -0.5f, bounds.center.y),
            new Vector3(bounds.width + 10f, 1f, bounds.height + 10f), new Color(0.42f, 0.56f, 0.33f), true);
        TextureBox(ground, Surface.Lawn, Color.white, 2.8f);

        Color stone = new Color(0.84f, 0.81f, 0.76f);

        Road("Chung-Cheng Boulevard", new Vector3(0f, 0f, (BridgeNorthZ - 12f) * 0.5f), new Vector2(8f, -12f - BridgeNorthZ), Surface.Asphalt);
        float avenueSidewalkCenter = (BridgeNorthZ - 20.5f) * 0.5f;
        float avenueSidewalkLength = -20.5f - BridgeNorthZ;
        Road("Campus entrance east sidewalk", new Vector3(6.75f, 0f, avenueSidewalkCenter),
            new Vector2(5.5f, avenueSidewalkLength), Surface.Paving);
        Road("Campus entrance west sidewalk", new Vector3(-5.5f, 0f, avenueSidewalkCenter),
            new Vector2(3f, avenueSidewalkLength), Surface.Paving);
        float streetCenter = (MainGateZ + DaChiEndZ) / 2f;
        Road("Shennong Road (Da Chi Street)", new Vector3(0, 0, streetCenter), new Vector2(10f, DaChiLength), Surface.Asphalt);
        foreach (float x in new[] { -6.4f, 6.4f })
        {
            Road("Da Chi Sidewalk", new Vector3(x, 0, streetCenter - 2f), new Vector2(2.8f, DaChiLength - 4f), Surface.Paving);
            Box("Da Chi Edge Line", root, new Vector3(x * 0.74f, 0.056f, streetCenter),
                new Vector3(0.12f, 0.008f, DaChiLength - 1f), stone, false);
        }
        Road("Ji Ji Road", new Vector3(-11.5f, 0f, JiJiRoadZ), new Vector2(109f, 5f), Surface.Asphalt);
        Road("Fountain Plaza", FountainPosition, PlazaRect.size, Surface.Paving);
        Road("Chung-Cheng Boulevard North", new Vector3(0f, 0f, 28f), new Vector2(7f, 24f), Surface.Asphalt);
        Road("Phoenix Boulevard", new Vector3(-52f, 0f, 3f), new Vector2(36f, 6f), Surface.Asphalt, 0.002f);
        Road("Health Road", new Vector3(-41f, 0f, 10f), new Vector2(6f, 56f), Surface.Asphalt, 0.001f);
        Road("Library North Walk", new Vector3(-23f, 0f, 18.5f), new Vector2(35f, 6f), Surface.Paving, 0.003f);
        Road("Library Forecourt", LibraryCenter + Vector3.right * 10f, new Vector2(9f, 13f), Surface.Paving, 0.004f);
        Road("Administration Forecourt", AdministrationCenter + Vector3.left * 8.6f, new Vector2(8f, 12f), Surface.Paving, 0.004f);
        Road("University Square", new Vector3(32.5f, 0f, 8f), new Vector2(23f, 10f), Surface.Paving, 0.004f);
        Road("Classrooms Walk", ClassroomCenter + new Vector3(-11.25f, 0f, -3.5f), new Vector2(6f, 17f), Surface.Paving, 0.005f);
        Road("East Campus Walk", new Vector3(39.5f, 0f, 5.75f), new Vector2(6f, 48f), Surface.Paving, 0.006f);
        Road("Engineering Walk", EngineeringCenter + new Vector3(-6f, 0f, -9.8f), new Vector2(24f, 6f), Surface.Paving, 0.005f);
        Road("Gym Entrance Walk", GymCenter + Vector3.back * 10f, new Vector2(7f, 8f), Surface.Paving);
        Road("Dormitory Approach", new Vector3(-36.8f, 0f, -36.75f), new Vector2(5.5f, 33.5f), Surface.Asphalt, 0.003f);
        Road("Dormitory Courtyard Walk", new Vector3(-54.5f, 0f, -52.8f), new Vector2(38f, 3.4f), Surface.Paving, 0.005f);

        // centre lines on the roads
        float avenueMarkStart = BridgeNorthZ + 0.5f;
        float avenueMarkEnd = CampusCrossingZ - 1.25f;
        Box("Campus avenue center line", root, new Vector3(0f, 0.056f, (avenueMarkStart + avenueMarkEnd) * 0.5f),
            new Vector3(0.15f, 0.008f, avenueMarkEnd - avenueMarkStart), new Color(0.95f, 0.85f, 0.3f), false);
        BuildActivityCenterJunction();
        for (float z = GateIslandZ - 10f; z > DaChiEndZ + 2f; z -= 5f)
            Box("Da Chi Center Line", root, new Vector3(0f, 0.056f, z), new Vector3(0.14f, 0.008f, 2.4f),
                new Color(0.95f, 0.85f, 0.3f), false);

        // invisible walls at the edge of the map
        Wall(new Vector3(bounds.center.x, 2f, bounds.yMax), new Vector3(bounds.width, 4f, 1f));
        Wall(new Vector3(bounds.center.x, 2f, bounds.yMin), new Vector3(bounds.width, 4f, 1f));
        Wall(new Vector3(bounds.xMax, 2f, bounds.center.y), new Vector3(1f, 4f, bounds.height));
        Wall(new Vector3(bounds.xMin, 2f, bounds.center.y), new Vector3(1f, 4f, bounds.height));
    }

    static Vector3 DaChiPoint(float x, float distanceFromGate)
    {
        return new Vector3(x, 0f, MainGateZ - distanceFromGate);
    }

    void BuildActivityCenterJunction()
    {
        Color paint = new Color32(237, 235, 217, 255);
        Color yellow = new Color32(214, 177, 74, 255);
        for (int i = -4; i <= 4; i++)
            Box("Chung-Cheng Boulevard crosswalk", root, new Vector3(i * 0.82f, 0.057f, CampusCrossingZ),
                new Vector3(0.43f, 0.009f, 1.55f), paint, false);
        for (int i = -3; i <= 3; i++)
            Box("Activity Center crosswalk", root, new Vector3(-7.2f, 0.057f, JiJiRoadZ + i * 0.65f),
                new Vector3(1.75f, 0.009f, 0.36f), paint, false);

        Box("Activity Center speed hump", root, new Vector3(0f, 0.062f, -25.25f),
            new Vector3(7.5f, 0.035f, 0.56f), new Color32(81, 79, 73, 255), false);
        for (int i = -4; i <= 4; i++)
            Box("Speed hump marking", root, new Vector3(i * 0.8f, 0.084f, -25.25f),
                new Vector3(0.46f, 0.008f, 0.56f), yellow, false);

        Road("East visitor parking", new Vector3(17f, 0f, -37.25f), new Vector2(15f, 15.5f), Surface.Asphalt);
        Road("Visitor parking entrance", new Vector3(7f, 0f, -31.8f), new Vector2(7.7f, 3.2f), Surface.Asphalt, 0.003f);
        for (int slot = 0; slot <= 5; slot++)
            Box("Visitor parking stall line", root, new Vector3(10.75f + slot * 2.48f, 0.055f, -42.1f),
                new Vector3(0.085f, 0.008f, 4.3f), paint, false);

        var sign = CampusSite("積極路路標", new Vector3(-10.6f, 0f, JiJiRoadZ - 3.15f), Vector3.back);
        var green = new Color32(44, 99, 83, 255);
        Box("Street sign post", sign, new Vector3(0f, 1.35f, 0f), new Vector3(0.1f, 2.7f, 0.1f), CampusStone, true);
        Box("Street sign", sign, new Vector3(0f, 2.58f, 0f), new Vector3(2.38f, 0.52f, 0.075f), green, false);
        StorefrontText(sign, "積極路", new Vector3(0f, 2.58f, 0.046f), new Vector2(2.18f, 0.43f), 4.8f);
    }

    void Road(string name, Vector3 center, Vector2 size, Surface surface, float surfaceOffset = 0f)
    {
        bool paved = surface == Surface.Paving;
        Color fallback = paved ? new Color(0.68f, 0.66f, 0.60f) : new Color(0.34f, 0.35f, 0.35f);
        var road = Box(name, root, new Vector3(center.x, 0.03f + surfaceOffset, center.z), new Vector3(size.x, 0.04f, size.y), fallback, false);
        TextureBox(road, surface, Color.white, paved ? 3.2f : 2.8f);
        roadRects.Add(new Rect(center.x - size.x / 2f, center.z - size.y / 2f, size.x, size.y));
    }

    Material GetSurface(Surface surface, Color tint)
    {
        var key = (surface, (Color32)tint);
        if (surfaceMaterials.TryGetValue(key, out var material)) return material;
        if (!surfaceTextures.TryGetValue(surface, out var texture))
        {
            texture = Resources.Load<Texture2D>("Campus3D/Surface" + surface);
            surfaceTextures[surface] = texture;
        }
        if (texture == null) return null;

        material = Mats.NewLit();
        material.name = "Campus " + surface;
        material.color = tint;
        material.mainTexture = texture;
        material.SetFloat("_Smoothness", surface == Surface.Asphalt ? 0.14f : 0.21f);
        surfaceMaterials[key] = material;
        return material;
    }

    void TextureBox(GameObject box, Surface surface, Color tint, float tileSize)
    {
        var material = GetSurface(surface, tint);
        if (material == null) return;

        var filter = box.GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(filter.sharedMesh);
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var uv = new Vector2[vertices.Length];
        var size = box.transform.localScale;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 point = Vector3.Scale(vertices[i], size) / tileSize;
            if (Mathf.Abs(normals[i].y) > 0.5f) uv[i] = new Vector2(point.x, point.z);
            else if (Mathf.Abs(normals[i].x) > 0.5f) uv[i] = new Vector2(point.z, point.y);
            else uv[i] = new Vector2(point.x, point.y);
        }
        mesh.uv = uv;
        detailMeshes.Add(mesh);
        filter.sharedMesh = mesh;
        box.GetComponent<Renderer>().sharedMaterial = material;
    }

    public void ReleaseVisuals()
    {
        foreach (var mesh in detailMeshes) Object.Destroy(mesh);
        foreach (var material in surfaceMaterials.Values) Object.Destroy(material);
        if (fountainWater != null) Object.Destroy(fountainWater);
        if (fountainSpray != null) Object.Destroy(fountainSpray);
    }

    void Wall(Vector3 pos, Vector3 size)
    {
        var w = Box("Edge", root, pos, size, Color.white, true);
        w.GetComponent<Renderer>().enabled = false;
    }

    // ------------------------------------------------------------------ buildings

    void BuildBuildings()
    {
        // National Chung Cheng University campus plan, compressed for walking time.
        BuildLibrary();
        BuildAdministration();
        BuildActivityCenter();
        BuildGymnasium();
        BuildClassrooms();
        BuildComputerScienceBuilding();
        BuildAuditorium();

        // Breakfast faces University Road. The neighboring stalls are farther down Shennong Road.
        BuildBreakfastShop();
        BuildQingHuoTang(DaChiPoint(11.8f, 41f));
        AddStreetVendor(Qilixiang, "七里香", "點飲料", DaChiPoint(11.8f, 54f), Vector3.left,
            new Color(0.91f, 0.87f, 0.72f), new Color(0.22f, 0.44f, 0.32f));
        BuildFriedChickenStall(DaChiPoint(11.8f, 67f));
        BuildATangGe(DaChiPoint(11.8f, 78f));
        BuildTeasOriginal(DaChiPoint(-11.8f, 54f));
        AddBuilding(Restaurant, "Restaurant", "Enter the Restaurant", DaChiPoint(11.8f, 91f), Vector3.left, 11, 8, 6,
            new Color(0.95f, 0.8f, 0.8f), new Color(0.6f, 0.15f, 0.2f));
        AddBuilding(Workplace, "Cafe (Part-Time Job)", "Start your shift", DaChiPoint(-11.8f, 114f), Vector3.right, 10, 8, 5,
            new Color(0.85f, 0.75f, 0.65f), new Color(0.4f, 0.3f, 0.25f));

        const float scooterShopDistance = 151f;
        AddBuilding(ScooterShop, "Scooter Shop", "Enter the Scooter Shop", DaChiPoint(11.8f, scooterShopDistance), Vector3.left, 9, 8, 5,
            new Color(0.9f, 0.9f, 0.92f), new Color(0.85f, 0.2f, 0.15f));
        for (int i = 0; i < 3; i++)   // scooters for sale out front
        {
            var display = BuildScooter(root, new Color[] { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.45f, 0.85f), new Color(0.95f, 0.95f, 0.92f) }[i]);
            display.root.position = DaChiPoint(7.1f, scooterShopDistance + 4.5f - i * 1.2f);
            display.root.rotation = Quaternion.Euler(0f, -115f, 0f);
        }
        BuildGasStation(DaChiPoint(-13f, 179f));

        // Profile-specific homes and the permanent campus dorm.
        homes["renter"] = AddBuilding(Home, "Rental Apartment", "Go home", DaChiPoint(11.8f, 130f), Vector3.left, 10, 8, 9,
            new Color(0.93f, 0.85f, 0.7f), new Color(0.7f, 0.35f, 0.3f), false);
        BuildDormitories();
        homes["commuter"] = BuildBusStop(CampusBusStop);
    }

    void BuildBreakfastShop()
    {
        Vector3 center = GateLandmarkPosition + new Vector3(-46f, 0f, -10.8f);
        Color wall = new Color32(213, 202, 186, 255);
        Color steel = new Color32(160, 166, 162, 255);
        Color recess = new Color32(44, 48, 44, 255);
        Color slats = new Color32(80, 94, 92, 255);
        Color wood = new Color32(115, 78, 54, 255);
        var shop = AddBuilding(BreakfastShop, "123 活力早餐屋", "點早餐", center, Vector3.forward,
            9f, 8f, 9f, wall, wall, entranceFromFacade: 2.9f);
        var front = shop.transform;

        Box("Recessed storefront", front, new Vector3(0f, 1.59f, 4.17f), new Vector3(8.3f, 2.9f, 0.24f), recess, false);
        Box("Warm shop window", front, new Vector3(0f, 1.72f, 4.31f), new Vector3(5.9f, 2.34f, 0.06f),
            new Color32(153, 117, 69, 255), false);
        for (int i = -2; i <= 2; i++)
            Box("Storefront mullion", front, new Vector3(i * 1.45f, 1.72f, 4.36f), new Vector3(0.09f, 2.34f, 0.09f), wood, false);

        Box("Metal canopy", front, new Vector3(0f, 3.03f, 5f), new Vector3(8.9f, 0.18f, 2f), steel, true);
        Box("Raised porch", front, new Vector3(0f, 0.11f, 5f), new Vector3(8.9f, 0.22f, 2f), steel, false);
        foreach (float side in new[] { -1f, 1f })
            Box("Canopy support", front, new Vector3(side * 4.19f, 1.55f, 5.86f), new Vector3(0.12f, 2.9f, 0.12f), steel, true);
        Box("Porch handrail", front, new Vector3(2.59f, 1.07f, 5.88f), new Vector3(3.35f, 0.11f, 0.13f), wood, true);
        for (int i = 0; i <= 6; i++)
            Box("Porch baluster", front, new Vector3(0.94f + i * 0.55f, 0.65f, 5.88f), new Vector3(0.08f, 0.84f, 0.09f), wood, false);

        Box("Sign backing", front, new Vector3(0f, 4.17f, 4.23f), new Vector3(8.45f, 2.1f, 0.46f), recess, false);
        for (int i = 0; i < 12; i++)
            Box("Horizontal sign slat", front, new Vector3(0f, 3.23f + i * 0.17f, 4.48f), new Vector3(8.39f, 0.12f, 0.08f), slats, false);
        StorefrontText(front, "123", new Vector3(-2.3f, 4.28f, 4.55f), new Vector2(3.2f, 1.5f), 13f);
        StorefrontText(front, "活力早餐屋", new Vector3(1.59f, 3.92f, 4.55f), new Vector2(4.7f, 0.9f), 7f);

        Box("Porch menu board", front, new Vector3(2.25f, 1.82f, 5.12f), new Vector3(2.8f, 1.35f, 0.1f), wood, false);
        StorefrontText(front, "鐵板麵\n奶茶　紅茶", new Vector3(2.25f, 1.82f, 5.19f), new Vector2(2.65f, 1.24f), 4f);

        for (int floor = 0; floor < 2; floor++)
        {
            float height = 6.01f + floor * 1.85f;
            Box("Balcony recess", front, new Vector3(0f, height, 4.16f), new Vector3(8.3f, 1.54f, 0.28f), recess, false);
            Box("Balcony sill", front, new Vector3(0f, height - 0.73f, 4.45f), new Vector3(8.8f, 0.23f, 0.7f), wall, false);
            Box("Balcony railing", front, new Vector3(0f, height - 0.41f, 4.7f), new Vector3(8.35f, 0.08f, 0.08f), wood, false);
            for (int column = -2; column <= 2; column++)
                Box("Balcony column", front, new Vector3(column * 2.06f, height, 4.54f), new Vector3(0.25f, 1.6f, 0.3f), wall, false);
        }
    }

    TextMeshPro StorefrontText(Transform parent, string label, Vector3 pos, Vector2 size, float fontSize)
    {
        var sign = new GameObject(label, typeof(RectTransform), typeof(TextMeshPro));
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = pos;
        sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var text = sign.GetComponent<TextMeshPro>();
        text.text = label;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = size;
        return text;
    }

    void AddStreetVendor(string id, string name, string action, Vector3 center, Vector3 facing, Color wall, Color awning)
    {
        var shop = AddBuilding(id, name, action, center, facing, 8.8f, 8f, 4.2f, wall, awning);
        var front = shop.transform;
        var canopy = Box("Street Canopy", front, new Vector3(0f, 2.88f, 4.82f),
            new Vector3(8.2f, 0.13f, 1.65f), awning, false);
        canopy.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
        Box("Counter Shutter", front, new Vector3(2.52f, 1.78f, 4.2f), new Vector3(2.15f, 1.3f, 0.28f),
            new Color(0.25f, 0.24f, 0.23f), false);
        Box("Serving Counter", front, new Vector3(2.52f, 1.1f, 4.35f), new Vector3(2.35f, 0.22f, 0.64f), wall, false);
    }

    void BuildQingHuoTang(Vector3 center)
    {
        Color wood = new Color32(129, 92, 61, 255);
        Color cloth = new Color32(239, 232, 217, 255);
        Color ink = new Color32(40, 35, 32, 255);
        var shop = BuildDaChiShop(QingHuoTang, "清火堂", "點甜品", center, Vector3.left,
            new Color32(71, 74, 67, 255), wood);

        Box("Curtain rail", shop, new Vector3(0f, 2.86f, 4.45f), new Vector3(6.7f, 0.075f, 0.075f), ink, false);
        Box("Shop curtain", shop, new Vector3(-1.95f, 2.21f, 4.45f), new Vector3(2.7f, 1.28f, 0.05f), cloth, false);
        Box("Dessert curtain", shop, new Vector3(1.43f, 2.24f, 4.45f), new Vector3(3.8f, 1.22f, 0.05f), cloth, false);
        StorefrontText(shop, "清\n火\n堂", new Vector3(-1.95f, 2.21f, 4.49f), new Vector2(2.6f, 1.25f), 4.2f).color = ink;
        StorefrontText(shop, "嫩仙草", new Vector3(1.43f, 2.24f, 4.49f), new Vector2(3.7f, 1.15f), 7.3f).color = ink;

        for (int slat = 0; slat < 25; slat++)
            Box("Timber counter slat", shop, new Vector3((slat - 12) * 0.27f, 0.55f, 3.79f),
                new Vector3(0.19f, 0.86f, 0.055f), new Color32(160, 122, 83, 255), false);
        for (int bowl = 0; bowl < 3; bowl++)
        {
            float x = 0.9f + bowl * 0.61f;
            Prim(PrimitiveType.Sphere, "Porcelain bowl", shop, new Vector3(x, 1.19f, 3.44f),
                new Vector3(0.43f, 0.24f, 0.43f), cloth, false);
            Prim(PrimitiveType.Cylinder, "Grass jelly", shop, new Vector3(x, 1.28f, 3.44f),
                new Vector3(0.36f, 0.018f, 0.36f), ink, false);
        }
    }

    void BuildATangGe(Vector3 center)
    {
        Color steel = new Color32(139, 149, 151, 255);
        Color paper = new Color32(237, 238, 233, 255);
        Color ink = new Color32(35, 37, 38, 255);
        Color bamboo = new Color32(194, 150, 91, 255);
        var shop = BuildDaChiShop(ATangGe, "阿湯哥", "點湯包", center, Vector3.left,
            new Color32(88, 92, 91, 255), steel);

        foreach (float side in new[] { -1f, 1f })
            Box("Roof sign bracket", shop, new Vector3(side * 2.55f, 3.53f, 3.37f),
                new Vector3(0.10f, 0.8f, 0.12f), steel, false);
        Box("White roof sign", shop, new Vector3(0f, 4.03f, 3.39f), new Vector3(6.1f, 1.12f, 0.16f), paper, false);
        StorefrontText(shop, "阿湯哥", new Vector3(0f, 4.21f, 3.49f), new Vector2(5.9f, 0.66f), 9f).color = ink;
        StorefrontText(shop, "爆漿湯包專賣店", new Vector3(0f, 3.77f, 3.49f), new Vector2(5.9f, 0.32f), 4.2f).color = ink;
        Box("Kitchen splashback", shop, new Vector3(0f, 1.86f, 1.18f), new Vector3(6.7f, 1.1f, 0.085f), steel, false);
        for (int steamer = 0; steamer < 3; steamer++)
        {
            float x = (steamer - 1) * 0.96f;
            float top = 1.39f + steamer * 0.12f;
            Prim(PrimitiveType.Cylinder, "Bamboo steamer", shop, new Vector3(x, (1.11f + top) * 0.5f, 3.36f),
                new Vector3(0.74f, (top - 1.11f) * 0.5f, 0.74f), bamboo, false);
            Prim(PrimitiveType.Cylinder, "Steamer lid", shop, new Vector3(x, top, 3.36f),
                new Vector3(0.78f, 0.04f, 0.78f), new Color32(223, 190, 131, 255), false);
            Box("Lid handle", shop, new Vector3(x, top + 0.075f, 3.36f), new Vector3(0.19f, 0.08f, 0.11f), bamboo, false);
        }
    }

    void BuildTeasOriginal(Vector3 center)
    {
        Color green = new Color32(104, 151, 50, 255);
        Color darkGreen = new Color32(46, 77, 48, 255);
        Color cream = new Color32(246, 243, 223, 255);
        var shop = BuildDaChiShop(TeasOriginal, "TEA'S 原味", "點手搖飲", center, Vector3.right, darkGreen, green);

        Box("Green fascia", shop, new Vector3(0f, 3.14f, 4.77f), new Vector3(7.4f, 0.78f, 0.115f), green, false);
        StorefrontText(shop, "TEA'S 原味", new Vector3(0f, 3.14f, 4.84f), new Vector2(7.1f, 0.73f), 9f).color = cream;
        Box("Tea menu board", shop, new Vector3(0f, 2.43f, 2.01f), new Vector3(5.8f, 0.58f, 0.1f), cream, false);
        StorefrontText(shop, "甘蔗青茶　　古早味鮮奶茶", new Vector3(0f, 2.43f, 2.07f),
            new Vector2(5.65f, 0.52f), 3.8f).color = darkGreen;
        for (int cup = 0; cup < 4; cup++)
        {
            float x = -2.5f + cup * 0.31f;
            Prim(PrimitiveType.Cylinder, "Paper cup", shop, new Vector3(x, 1.27f, 3.46f),
                new Vector3(0.23f, 0.16f, 0.23f), cream, false);
            Prim(PrimitiveType.Cylinder, "Cup lid", shop, new Vector3(x, 1.43f, 3.46f),
                new Vector3(0.25f, 0.025f, 0.25f), green, false);
        }
    }

    Transform BuildDaChiShop(string id, string name, string action, Vector3 center, Vector3 facing, Color frame, Color counter)
    {
        var shop = CampusSite(name, center, facing);
        Color steel = new Color32(151, 155, 151, 255);
        Box("Concrete floor", shop, new Vector3(0f, 0.035f, 0f), new Vector3(7.4f, 0.07f, 7.6f), steel, false);
        Box("Rear wall", shop, new Vector3(0f, 1.54f, -3.7f), new Vector3(7.4f, 3.08f, 0.2f), frame, true);
        Box("Kitchen partition", shop, new Vector3(0f, 1.54f, 1.1f), new Vector3(7.1f, 3.08f, 0.18f), frame, true);
        foreach (float side in new[] { -1f, 1f })
            Box("Side wall", shop, new Vector3(side * 3.6f, 1.54f, 0f), new Vector3(0.2f, 3.08f, 7.6f), frame, true);

        Box("Sheet metal roof", shop, new Vector3(0f, 3.16f, 0.46f), new Vector3(7.65f, 0.18f, 8.56f), steel, true);
        for (int rib = 0; rib < 19; rib++)
            Box("Roof rib", shop, new Vector3((rib - 9) * 0.4f, 3.26f, 0.46f),
                new Vector3(0.055f, 0.035f, 8.56f), frame, false);
        Box("Canopy gutter", shop, new Vector3(0f, 3.06f, 4.72f), new Vector3(7.66f, 0.14f, 0.14f), steel, false);
        Box("Counter base", shop, new Vector3(0f, 0.56f, 3.42f), new Vector3(7.05f, 1.12f, 0.7f), counter, true);
        Box("Counter top", shop, new Vector3(0f, 1.07f, 3.42f), new Vector3(7.17f, 0.08f, 0.77f), steel, false);

        Rect footprint = CampusFootprint(shop, Vector2.zero, new Vector2(7.4f, 7.6f));
        buildingRects.Add(footprint);
        buildingAreas.Add(Rect.MinMaxRect(footprint.xMin - 1f, footprint.yMin - 1f, footprint.xMax + 1f, footprint.yMax + 1f));
        CampusPaving(shop, "Shop entrance paving", new Vector2(0f, 3.9f), new Vector2(7.4f, 0.52f), 0.006f);
        RegisterCampusPlace(shop, id, name, action, new Vector3(0f, 0f, 5.4f), 5f);
        return shop;
    }

    void BuildFriedChickenStall(Vector3 center)
    {
        const float width = 6.8f;
        const float depth = 8f;
        const float height = 3.8f;
        const string name = "中正雞場";
        var stall = new GameObject(name).transform;
        stall.SetParent(root, false);
        stall.SetPositionAndRotation(center, Quaternion.LookRotation(Vector3.left));

        Color wall = new Color32(164, 116, 72, 255);
        Color steel = new Color32(149, 154, 151, 255);
        Color frame = new Color32(59, 54, 49, 255);
        Color bulb = new Color32(255, 226, 171, 255);
        Box("Floor", stall, new Vector3(0f, 0.02f, 0f), new Vector3(width, 0.07f, depth), frame, false);
        Box("Back wall", stall, new Vector3(0f, height * 0.5f, -3.9f), new Vector3(width, height, 0.2f), wall, true);
        Box("Sheet metal roof", stall, new Vector3(0f, height, 0.2f), new Vector3(7f, 0.23f, 8.4f), frame, true);

        foreach (float side in new[] { -1f, 1f })
        {
            Box("Side wall", stall, new Vector3(side * 3.3f, height * 0.5f, -0.25f),
                new Vector3(0.2f, height, 7.5f), wall, true);
            Box("Front post", stall, new Vector3(side * 3.28f, height * 0.5f, 4.08f),
                new Vector3(0.14f, height, 0.14f), frame, true);
            Box("Rear window", stall, new Vector3(side * 0.99f, 2.27f, -3.77f),
                new Vector3(1.8f, 1.8f, 0.08f), new Color32(48, 68, 66, 255), false);
            Box("Window crossbar", stall, new Vector3(side * 0.99f, 2.78f, -3.71f),
                new Vector3(1.8f, 0.075f, 0.08f), steel, false);

            Box("Pendant cord", stall, new Vector3(side * 1.63f, 3.45f, 2.75f),
                new Vector3(0.035f, 0.55f, 0.035f), frame, false);
            Prim(PrimitiveType.Sphere, "Pendant shade", stall, new Vector3(side * 1.63f, 3.15f, 2.75f),
                new Vector3(0.69f, 0.44f, 0.69f), steel, false);
            var glow = Prim(PrimitiveType.Sphere, "Warm pendant bulb", stall, new Vector3(side * 1.63f, 2.99f, 2.75f),
                new Vector3(0.48f, 0.12f, 0.48f), bulb, false, true);
            var light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = bulb;
            light.intensity = 1.6f;
            light.range = 4.5f;
        }

        Box("Counter cabinet", stall, new Vector3(0f, 0.62f, 3.46f), new Vector3(6.45f, 1.22f, 1.05f), frame, true);
        Box("Stainless counter top", stall, new Vector3(0f, 1.25f, 3.43f), new Vector3(6.58f, 0.09f, 1.16f), steel, false);
        Prim(PrimitiveType.Cube, "Blue illuminated sign", stall, new Vector3(0f, 0.66f, 4.01f),
            new Vector3(6.25f, 0.98f, 0.08f), new Color32(20, 48, 143, 255), false, true);
        var title = StorefrontText(stall, "中正雞場鹽酥雞", new Vector3(0f, 0.84f, 4.06f), new Vector2(6.1f, 0.54f), 7.3f);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.color = new Color32(221, 54, 31, 255);
        title.outlineColor = new Color32(255, 242, 205, 255);
        title.outlineWidth = 0.16f;
        StorefrontText(stall, "香香酥酥・不油膩・每日換油", new Vector3(0f, 0.41f, 4.06f),
            new Vector2(6.1f, 0.32f), 4.25f).color = new Color32(232, 228, 120, 255);

        Color[] ingredients =
        {
            new Color32(210, 156, 70, 255), new Color32(232, 197, 105, 255),
            new Color32(148, 103, 67, 255), new Color32(124, 151, 68, 255)
        };
        for (int tray = 0; tray < 8; tray++)
        {
            float x = (tray - 3.5f) * 0.74f;
            Box("Display tray", stall, new Vector3(x, 1.34f, 3.48f), new Vector3(0.68f, 0.09f, 0.68f), steel, false);
            Box("Tray label", stall, new Vector3(x, 1.35f, 3.83f), new Vector3(0.42f, 0.09f, 0.025f), bulb, false);
            for (int piece = 0; piece < 6; piece++)
            {
                Vector3 pos = new Vector3(x + (piece % 3 - 1) * 0.17f, 1.43f, 3.33f + (piece / 3) * 0.25f);
                var food = Prim(PrimitiveType.Sphere, "Tray ingredient", stall, pos,
                    new Vector3(0.18f, 0.12f + (piece % 3) * 0.02f, 0.21f), ingredients[(tray / 2) % ingredients.Length], false);
                food.transform.localRotation = Quaternion.Euler(0f, 23f * (piece + tray), 0f);
            }
        }

        var owner = new GameObject("鹽酥雞攤老闆").transform;
        owner.SetParent(stall, false);
        owner.localPosition = new Vector3(0.35f, 0.055f, 2.26f);
        owner.localRotation = Quaternion.Euler(0f, -12f, 0f);
        BuildPerson(owner, new PlayerAppearance(skin: 2, hairStyle: 0, hairColor: 0,
            shirt: 7, pants: 1, body: 1, accessory: 1), backpack: false);

        buildingAreas.Add(new Rect(center.x - depth * 0.5f - 1f, center.z - width * 0.5f - 1f, depth + 2f, width + 2f));
        buildingRects.Add(new Rect(center.x - depth * 0.5f, center.z - width * 0.5f, depth, width));
        Vector3 orderPoint = stall.TransformPoint(new Vector3(0f, 0f, 5.5f));
        places[ChungChengAirport] = AddPlace(stall.gameObject, ChungChengAirport, name, "點鹹酥雞",
            orderPoint, center + Vector3.up * 5f);
    }

    Place AddBuilding(string id, string name, string action, Vector3 center, Vector3 facing,
                      float width, float depth, float height, Color wall, Color roof,
                      bool register = true, float entranceFromFacade = 1.5f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = center;
        go.transform.rotation = Quaternion.LookRotation(facing);
        var t = go.transform;

        // remember the footprint so trees don't grow through the walls
        bool sideways = Mathf.Abs(facing.x) > 0.5f;
        float ex = (sideways ? depth : width) / 2f + 2.5f;
        float ez = (sideways ? width : depth) / 2f + 2.5f;
        buildingAreas.Add(new Rect(center.x - ex, center.z - ez, ex * 2f, ez * 2f));
        if (register) buildingRects.Add(new Rect(center.x - ex + 2.5f, center.z - ez + 2.5f, (ex - 2.5f) * 2f, (ez - 2.5f) * 2f));

        var walls = Box("Walls", t, new Vector3(0, height / 2f, 0), new Vector3(width, height, depth), wall, true);
        Mesh cube = walls.GetComponent<MeshFilter>().sharedMesh;
        TextureBox(walls, Surface.Concrete, Color.Lerp(wall, Color.white, 0.38f), 3.5f);
        var roofSlab = Box("Roof", t, new Vector3(0, height + 0.25f, 0), new Vector3(width + 0.6f, 0.5f, depth + 0.6f), roof, true);
        TextureBox(roofSlab, Surface.Concrete, Color.Lerp(roof, Color.white, 0.22f), 3.5f);
        Box("Concrete plinth", t, new Vector3(0f, 0.24f, 0f),
            new Vector3(width + 0.1f, 0.48f, depth + 0.1f), Color.Lerp(wall, Color.gray, 0.57f), false);
        Box("Door", t, new Vector3(0, 1.3f, depth / 2f + 0.05f), new Vector3(2.2f, 2.6f, 0.2f), new Color(0.3f, 0.22f, 0.18f), false);
        Box("Awning", t, new Vector3(0, 2.9f, depth / 2f + 0.6f), new Vector3(3.4f, 0.15f, 1.2f), roof, true);   // collider: keeps the camera out of it (it's above head height)

        BuildFacade(t, cube, width, depth, height, wall, roof);

        Vector3 door = center + facing * (depth / 2f + entranceFromFacade);
        door.y = 0f;
        var place = AddPlace(go, id, name, action, door, center + Vector3.up * (height + 3.8f));
        if (register) places[id] = place;
        return place;
    }

    void BuildFacade(Transform building, Mesh cube, float width, float depth, float height, Color wall, Color roof, float floorSpacing = 2.8f)
    {
        var frames = new List<CombineInstance>();
        var clearGlass = new List<CombineInstance>();
        var shadedGlass = new List<CombineInstance>();
        for (int side = 0; side < 4; side++)
        {
            bool endWall = side % 2 != 0;
            float span = endWall ? depth : width;
            float faceDepth = (endWall ? width : depth) * 0.5f;
            Matrix4x4 facing = Matrix4x4.Rotate(Quaternion.Euler(0f, side * 90f, 0f));
            int columns = Mathf.Max(1, Mathf.FloorToInt(span / 3.2f));
            int floor = 0;
            for (float y = 1.8f; y < height - 0.8f; y += floorSpacing, floor++)
            {
                for (int column = 0; column < columns; column++)
                {
                    float x = -span * 0.5f + (column + 0.5f) * span / columns;
                    if (side == 0 && floor == 0 && Mathf.Abs(x) < 1.8f) continue;
                    var pane = new Vector3(x, y, faceDepth);
                    AddFacadePiece(frames, cube, facing, pane + Vector3.forward * 0.055f, new Vector3(1.75f, 1.42f, 0.16f));
                    AddFacadePiece(frames, cube, facing, pane + new Vector3(0f, -0.73f, 0.135f), new Vector3(1.92f, 0.12f, 0.28f));
                    var glazing = (column + floor * 2 + side) % 4 == 0 ? shadedGlass : clearGlass;
                    AddFacadePiece(glazing, cube, facing, pane + Vector3.forward * 0.142f, new Vector3(1.54f, 1.20f, 0.026f));
                    AddFacadePiece(frames, cube, facing, pane + Vector3.forward * 0.164f, new Vector3(0.065f, 1.25f, 0.028f));
                }
            }
        }

        AddFacadeMesh(building, "Window frames and sills", frames, Color.Lerp(wall, roof, 0.46f));
        AddFacadeMesh(building, "Glazing", clearGlass, new Color(0.29f, 0.41f, 0.47f));
        AddFacadeMesh(building, "Shaded glazing", shadedGlass, new Color(0.19f, 0.27f, 0.30f));
    }

    static void AddFacadePiece(List<CombineInstance> batch, Mesh cube, Matrix4x4 facing, Vector3 position, Vector3 size)
    {
        batch.Add(new CombineInstance { mesh = cube, transform = facing * Matrix4x4.TRS(position, Quaternion.identity, size) });
    }

    void AddFacadeMesh(Transform building, string name, List<CombineInstance> pieces, Color color)
    {
        if (pieces.Count == 0) return;
        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(pieces.ToArray());
        detailMeshes.Add(mesh);
        var facade = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        facade.transform.SetParent(building, false);
        facade.GetComponent<MeshFilter>().sharedMesh = mesh;
        facade.GetComponent<MeshRenderer>().sharedMaterial = Mats.Get(color);
    }

    // a Place with the yellow "go here" marker (diamond above, ring at the door)
    Place AddPlace(GameObject go, string id, string name, string action, Vector3 door, Vector3? markerPos)
    {
        var place = go.AddComponent<Place>();
        place.id = id;
        place.displayName = name;
        place.action = action;
        place.door = door;
        place.CacheBuildingBounds();
        if (!markerPos.HasValue) return place;

        var beacon = new GameObject("Beacon");
        beacon.transform.SetParent(go.transform, true);
        var diamond = Prim(PrimitiveType.Cube, "Diamond", beacon.transform, Vector3.zero, Vector3.one * 0.9f, new Color(1f, 0.85f, 0.15f), false, true);
        diamond.transform.position = markerPos.Value;
        diamond.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
        diamond.AddComponent<Bob>();
        var ring = Prim(PrimitiveType.Cylinder, "DoorRing", beacon.transform, Vector3.zero, new Vector3(3f, 0.02f, 3f), new Color(1f, 0.85f, 0.2f), false, true);
        ring.transform.position = door + Vector3.up * 0.06f;
        beacon.SetActive(false);
        place.beacon = beacon;
        return place;
    }

    // a small gas station: a kiosk, a canopy and two pumps
    void BuildGasStation(Vector3 pos)
    {
        AddBuilding(GasStation, "Gas Station", "Refuel your scooter", pos + new Vector3(-6f, 0f, 0f), Vector3.right, 7, 5, 3.8f,
            new Color(0.95f, 0.95f, 0.95f), new Color(0.1f, 0.45f, 0.75f));
        Color pillar = new Color(0.85f, 0.85f, 0.85f);
        Box("Canopy", root, pos + new Vector3(1f, 4.2f, 0f), new Vector3(7f, 0.4f, 8f), new Color(0.1f, 0.45f, 0.75f), true);
        Box("CanopyTrim", root, pos + new Vector3(1f, 3.95f, 0f), new Vector3(7.1f, 0.12f, 8.1f), new Color(0.95f, 0.75f, 0.15f), false);
        foreach (var o in new[] { new Vector3(-2f, 0, -3.5f), new Vector3(4f, 0, -3.5f), new Vector3(-2f, 0, 3.5f), new Vector3(4f, 0, 3.5f) })
            Box("CanopyPost", root, pos + o + Vector3.up * 2f, new Vector3(0.3f, 4f, 0.3f), pillar, true);
        foreach (float z in new[] { -1.8f, 1.8f })
        {
            Box("Pump", root, pos + new Vector3(1f, 0.8f, z), new Vector3(0.7f, 1.6f, 0.5f), new Color(0.9f, 0.2f, 0.15f), true);
            Prim(PrimitiveType.Cube, "PumpScreen", root, pos + new Vector3(1.36f, 1.2f, z), new Vector3(0.02f, 0.35f, 0.3f), new Color(0.2f, 0.9f, 0.5f), false, true);
        }
        buildingAreas.Add(new Rect(pos.x - 10f, pos.z - 6f, 16f, 12f));
    }

    // ------------------------------------------------------------------ scooter

    public class ScooterModel
    {
        public Transform root;
        public Transform[] wheels;
    }

    // A small scooter facing +Z. The rider sits on the seat at about 0.78 m.
    public static ScooterModel BuildScooter(Transform parent, Color paint)
    {
        var go = new GameObject("Scooter");
        go.transform.SetParent(parent, false);
        var t = go.transform;
        Color dark = new Color(0.12f, 0.12f, 0.13f);
        Color chrome = new Color(0.75f, 0.76f, 0.78f);

        var wheels = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            var holder = new GameObject(i == 0 ? "FrontWheel" : "RearWheel").transform;
            holder.SetParent(t, false);
            holder.localPosition = new Vector3(0f, 0.24f, i == 0 ? 0.62f : -0.62f);
            var tyre = Prim(PrimitiveType.Cylinder, "Tyre", holder, Vector3.zero, new Vector3(0.48f, 0.06f, 0.48f), dark, false);
            tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var hub = Prim(PrimitiveType.Cylinder, "Hub", holder, Vector3.zero, new Vector3(0.22f, 0.07f, 0.22f), chrome, false);
            hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Prim(PrimitiveType.Cube, "Spoke", holder, Vector3.zero, new Vector3(0.15f, 0.04f, 0.4f), chrome, false);   // shows the wheel turning
            wheels[i] = holder;
        }

        Prim(PrimitiveType.Cube, "Floorboard", t, new Vector3(0f, 0.32f, 0.08f), new Vector3(0.34f, 0.08f, 0.7f), dark, false);
        Prim(PrimitiveType.Cube, "RearBody", t, new Vector3(0f, 0.5f, -0.42f), new Vector3(0.42f, 0.38f, 0.75f), paint, false);
        Prim(PrimitiveType.Cube, "Seat", t, new Vector3(0f, 0.74f, -0.35f), new Vector3(0.36f, 0.1f, 0.68f), new Color(0.15f, 0.12f, 0.1f), false);
        Prim(PrimitiveType.Cube, "TailLight", t, new Vector3(0f, 0.62f, -0.8f), new Vector3(0.25f, 0.08f, 0.04f), new Color(0.9f, 0.1f, 0.1f), false, true);
        var shield = Prim(PrimitiveType.Cube, "FrontShield", t, new Vector3(0f, 0.72f, 0.5f), new Vector3(0.42f, 0.8f, 0.12f), paint, false);
        shield.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        var stem = Prim(PrimitiveType.Cylinder, "Stem", t, new Vector3(0f, 0.75f, 0.6f), new Vector3(0.06f, 0.45f, 0.06f), chrome, false);
        stem.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        Prim(PrimitiveType.Cube, "Handlebar", t, new Vector3(0f, 1.15f, 0.66f), new Vector3(0.72f, 0.05f, 0.05f), dark, false);
        Prim(PrimitiveType.Cube, "HeadlightBox", t, new Vector3(0f, 1.06f, 0.7f), new Vector3(0.22f, 0.14f, 0.1f), paint, false);
        Prim(PrimitiveType.Cube, "Headlight", t, new Vector3(0f, 1.06f, 0.755f), new Vector3(0.16f, 0.09f, 0.02f), new Color(1f, 0.97f, 0.8f), false, true);
        Prim(PrimitiveType.Cube, "Fender", t, new Vector3(0f, 0.47f, 0.62f), new Vector3(0.14f, 0.05f, 0.4f), paint, false);
        return new ScooterModel { root = t, wheels = wheels };
    }

    // The commuter boards on the west sidewalk, to the right when facing the gate.
    Place BuildBusStop(Vector3 pos)
    {
        var go = new GameObject("Campus Bus Stop");
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.right);
        var t = go.transform;
        Color metal = new Color(0.39f, 0.26f, 0.17f);
        Box("Roof", t, new Vector3(0, 2.7f, 0), new Vector3(4.5f, 0.15f, 2.2f), metal, true);
        Box("Back", t, new Vector3(0, 1.4f, -1f), new Vector3(4.5f, 2.4f, 0.08f), new Color(0.52f, 0.62f, 0.57f), true);
        Box("PostL", t, new Vector3(-2.1f, 1.35f, 0.9f), new Vector3(0.12f, 2.7f, 0.12f), metal, true);
        Box("PostR", t, new Vector3(2.1f, 1.35f, 0.9f), new Vector3(0.12f, 2.7f, 0.12f), metal, true);
        Box("Bench", t, new Vector3(0, 0.5f, -0.6f), new Vector3(3.5f, 0.1f, 0.5f), new Color(0.6f, 0.42f, 0.28f), false);
        Vector3 door = pos + Vector3.right * 1.65f;
        buildingAreas.Add(new Rect(pos.x - 1.8f, pos.z - 3.6f, 3.6f, 7.2f));
        buildingRects.Add(new Rect(pos.x - 1.1f, pos.z - 2.25f, 2.2f, 4.5f));
        Road("7309 Boarding Platform", pos + Vector3.right * 0.45f, new Vector2(3.3f, 7.6f),
            Surface.Paving, surfaceOffset: 0.008f);
        Vector3 bay = pos + new Vector3(3.7f, 0.015f, 3.5f);
        Road("7309 Curbside Bus Bay", bay, new Vector2(3.2f, 12f), Surface.Asphalt, surfaceOffset: bay.y);
        Box("Bus bay edge marking", root, bay + new Vector3(-1.56f, 0.056f, 0f),
            new Vector3(0.1f, 0.008f, 11.6f), new Color32(235, 192, 67, 255), false);
        BuildRoute7309Bus(bay + Vector3.up * 0.05f);
        return AddPlace(go, BusStop, "活動中心前候車亭", "搭公車", door, pos + Vector3.up * 4.2f);
    }

    void BuildRoute7309Bus(Vector3 pos)
    {
        var bus = new GameObject("Route 7309 Bus").transform;
        bus.SetParent(root, false);
        bus.position = pos;
        bus.rotation = Quaternion.LookRotation(Vector3.back);

        Color green = new Color32(166, 209, 126, 255);
        Color trim = new Color32(65, 108, 79, 255);
        Color glass = new Color32(35, 63, 64, 255);
        Color rubber = new Color32(28, 30, 29, 255);
        Color silver = new Color32(172, 179, 171, 255);
        Color reflection = new Color32(72, 112, 111, 255);
        AddBusBodyBand(bus, "Rounded body panels", green, false, 0f,
            new BusBodySection(0.94f, 1.23f, 4.39f, 0.36f),
            new BusBodySection(1.12f, 1.28f, 4.53f, 0.34f),
            new BusBodySection(1.67f, 1.28f, 4.53f, 0.34f),
            new BusBodySection(1.78f, 1.25f, 4.50f, 0.34f));
        AddBusBodyBand(bus, "Rounded window belt", trim, false, 0f,
            new BusBodySection(1.78f, 1.25f, 4.50f, 0.34f),
            new BusBodySection(2.64f, 1.25f, 4.47f, 0.34f),
            new BusBodySection(3.04f, 1.20f, 4.37f, 0.32f));
        AddBusBodyBand(bus, "Rounded roof", green, true, 0f,
            new BusBodySection(3.04f, 1.20f, 4.37f, 0.32f),
            new BusBodySection(3.17f, 1.19f, 4.34f, 0.34f),
            new BusBodySection(3.26f, 1.10f, 4.24f, 0.37f));
        var parkedCollider = bus.gameObject.AddComponent<BoxCollider>();
        parkedCollider.center = new Vector3(0f, 1.86f, 0f);
        parkedCollider.size = new Vector3(2.5f, 2.8f, 9f);

        AddBusWindshield(bus, glass);
        Box("Rear window seal", bus, new Vector3(0f, 2.42f, -4.48f), new Vector3(2.03f, 1.06f, 0.07f), rubber, false);
        Box("Rear window", bus, new Vector3(0f, 2.42f, -4.52f), new Vector3(1.93f, 0.96f, 0.035f), glass, false);
        Box("Destination display", bus, new Vector3(0f, 2.87f, 4.47f), new Vector3(2.18f, 0.35f, 0.10f), rubber, false);
        AddBusDisplayText(bus, "嘉義", 0.79f, 0.48f, 2.7f);
        AddBusDisplayText(bus, "7309", 0.19f, 0.61f, 3.05f);
        AddBusDisplayText(bus, "中正大學", -0.52f, 0.87f, 2.7f);
        Box("Windshield lower seal", bus, new Vector3(0f, 1.81f, 4.53f), new Vector3(1.84f, 0.066f, 0.036f), rubber, false);
        Box("Windshield reflection", bus, new Vector3(0f, 2.54f, 4.543f), new Vector3(1.72f, 0.055f, 0.018f), reflection, false);
        Box("Front plate mount", bus, new Vector3(0f, 0.82f, 4.56f), new Vector3(0.34f, 0.15f, 0.036f), trim, false);
        Prim(PrimitiveType.Sphere, "Front badge", bus, new Vector3(0f, 1.32f, 4.54f),
            new Vector3(0.21f, 0.21f, 0.055f), new Color32(179, 76, 61, 255), false);
        AddBusBodyBand(bus, "Rounded front bumper", trim, true, 4.14f,
            new BusBodySection(0.54f, 1.17f, 0.37f, 0.20f),
            new BusBodySection(0.64f, 1.26f, 0.45f, 0.22f),
            new BusBodySection(0.95f, 1.23f, 0.39f, 0.20f));
        AddBusBodyBand(bus, "Rounded rear bumper", trim, true, -4.14f,
            new BusBodySection(0.54f, 1.17f, 0.37f, 0.20f),
            new BusBodySection(0.64f, 1.26f, 0.45f, 0.22f),
            new BusBodySection(0.95f, 1.23f, 0.39f, 0.20f));
        Box("Roof ventilation housing", bus, new Vector3(0f, 3.33f, -1.8f), new Vector3(1.81f, 0.15f, 1.32f), trim, false);
        for (int i = 0; i < 6; i++)
            Box("Vent grille", bus, new Vector3(0f, 3.41f, -2.29f + i * 0.19f), new Vector3(1.42f, 0.022f, 0.065f), rubber, false);

        const float rearAxle = -2.78f;
        const float frontAxle = 2.74f;
        var axles = new[] { rearAxle, frontAxle };
        foreach (float side in new[] { -1f, 1f })
        {
            AddBusSideSkirt(bus, side, rearAxle, frontAxle, green);
            for (int i = 0; i < 5; i++)
            {
                float z = -3.55f + i * 1.28f;
                Box("Passenger window seal", bus, new Vector3(side * 1.254f, 2.42f, z),
                    new Vector3(0.043f, 1.05f, 1.21f), rubber, false);
                Box("Passenger window", bus, new Vector3(side * 1.28f, 2.42f, z),
                    new Vector3(0.024f, 0.96f, 1.11f), glass, false);
                Box("Window reflection", bus, new Vector3(side * 1.295f, 2.81f, z),
                    new Vector3(0.01f, 0.068f, 1.04f), reflection, false);
                Box("Sliding window divider", bus, new Vector3(side * 1.297f, 2.56f, z),
                    new Vector3(0.014f, 0.036f, 1.1f), rubber, false);
            }

            Box("Side stripe", bus, new Vector3(side * 1.29f, 1.57f, 0f), new Vector3(0.025f, 0.15f, 8.24f), trim, false);
            Box("Luggage compartment", bus, new Vector3(side * 1.289f, 1.13f, -0.15f),
                new Vector3(0.018f, 0.49f, 2.94f), new Color32(135, 181, 111, 255), false);
            Box("Luggage compartment handle", bus, new Vector3(side * 1.305f, 1.21f, -0.15f),
                new Vector3(0.025f, 0.059f, 0.21f), trim, false);
            var wiper = Box("Windshield wiper", bus, new Vector3(side * 0.51f, 1.96f, 4.556f),
                new Vector3(0.58f, 0.033f, 0.035f), rubber, false);
            wiper.transform.localRotation = Quaternion.Euler(0f, 0f, side * -24f);
            Box("Mirror arm", bus, new Vector3(side * 1.35f, 2.59f, 4.18f), new Vector3(0.32f, 0.08f, 0.12f), rubber, false);
            Box("Mirror housing", bus, new Vector3(side * 1.51f, 2.45f, 4.18f), new Vector3(0.14f, 0.36f, 0.19f), green, false);
            Prim(PrimitiveType.Sphere, "Headlamp housing", bus, new Vector3(side * 0.91f, 0.97f, 4.51f),
                new Vector3(0.54f, 0.25f, 0.15f), trim, false);
            for (int lamp = 0; lamp < 2; lamp++)
                Prim(PrimitiveType.Sphere, "Round headlamp", bus, new Vector3(side * (0.8f + lamp * 0.21f), 0.97f, 4.57f),
                    new Vector3(0.17f, 0.17f, 0.06f), new Color32(247, 235, 184, 255), false);
            Box("Tail light", bus, new Vector3(side * 1.02f, 0.94f, -4.52f), new Vector3(0.19f, 0.32f, 0.08f), new Color32(188, 49, 42, 255), false);

            foreach (float axle in axles)
            {
                var tire = Prim(PrimitiveType.Cylinder, "Tire", bus, new Vector3(side * 1.16f, 0.49f, axle),
                    new Vector3(0.98f, 0.16f, 0.98f), rubber, false);
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var hub = Prim(PrimitiveType.Cylinder, "Wheel hub", bus, new Vector3(side * 1.33f, 0.49f, axle),
                    new Vector3(0.53f, 0.025f, 0.53f), silver, false);
                hub.transform.localRotation = tire.transform.localRotation;
                for (int bolt = 0; bolt < 5; bolt++)
                {
                    float angle = bolt * Mathf.PI * 2f / 5f;
                    Prim(PrimitiveType.Sphere, "Wheel lug", bus,
                        new Vector3(side * 1.36f, 0.49f + Mathf.Sin(angle) * 0.15f, axle + Mathf.Cos(angle) * 0.15f),
                        Vector3.one * 0.043f, trim, false);
                }
            }
        }

        Box("Entrance doors", bus, new Vector3(1.31f, 1.76f, 3.53f), new Vector3(0.06f, 2.36f, 1.23f), rubber, false);
        foreach (float z in new[] { 3.25f, 3.81f })
        {
            Box("Door glass", bus, new Vector3(1.348f, 2.12f, z), new Vector3(0.018f, 1.40f, 0.49f), glass, false);
            Box("Door lower panel", bus, new Vector3(1.347f, 1.01f, z), new Vector3(0.018f, 0.70f, 0.49f), green, false);
        }
        Box("Door step trim", bus, new Vector3(1.347f, 0.65f, 3.53f), new Vector3(0.028f, 0.10f, 1.16f), silver, false);

        buildingRects.Add(new Rect(pos.x - 1.25f, pos.z - 4.5f, 2.5f, 9f));
    }

    readonly struct BusBodySection
    {
        public readonly float height, halfWidth, halfLength, radius;

        public BusBodySection(float height, float halfWidth, float halfLength, float radius)
        {
            this.height = height;
            this.halfWidth = halfWidth;
            this.halfLength = halfLength;
            this.radius = radius;
        }
    }

    void AddBusBodyBand(Transform bus, string name, Color color, bool capTop, float centerZ, params BusBodySection[] sections)
    {
        const int pointsPerCorner = 6;
        const int ringSize = 4 * pointsPerCorner;
        var vertices = new Vector3[sections.Length * ringSize + (capTop ? 1 : 0)];
        var triangles = new List<int>(ringSize * ((sections.Length - 1) * 6 + (capTop ? 3 : 0)));
        for (int row = 0; row < sections.Length; row++)
        {
            var section = sections[row];
            for (int corner = 0; corner < 4; corner++)
            {
                float x = (corner == 0 || corner == 3 ? 1f : -1f) * (section.halfWidth - section.radius);
                float z = (corner < 2 ? 1f : -1f) * (section.halfLength - section.radius);
                for (int point = 0; point < pointsPerCorner; point++)
                {
                    float angle = (corner + point / (float)(pointsPerCorner - 1)) * Mathf.PI * 0.5f;
                    vertices[row * ringSize + corner * pointsPerCorner + point] = new Vector3(
                        x + Mathf.Cos(angle) * section.radius, section.height, centerZ + z + Mathf.Sin(angle) * section.radius);
                }
            }

            if (row == 0) continue;
            int lower = (row - 1) * ringSize;
            int upper = row * ringSize;
            for (int point = 0; point < ringSize; point++)
            {
                int next = (point + 1) % ringSize;
                AddBusQuad(triangles, lower + point, upper + point, upper + next, lower + next);
            }
        }

        if (capTop)
        {
            int center = vertices.Length - 1;
            vertices[center] = new Vector3(0f, sections[sections.Length - 1].height, centerZ);
            int ring = center - ringSize;
            for (int point = 0; point < ringSize; point++)
            {
                triangles.Add(center);
                triangles.Add(ring + (point + 1) % ringSize);
                triangles.Add(ring + point);
            }
        }

        BuildEntranceSurface(name, vertices, triangles.ToArray(), color, bus);
    }

    void AddBusWindshield(Transform bus, Color color)
    {
        var vertices = new[]
        {
            new Vector3(-1.14f, 1.82f, 4.439f), new Vector3(-1.10f, 2.62f, 4.436f),
            new Vector3(-0.88f, 1.82f, 4.537f), new Vector3(-0.85f, 2.62f, 4.528f),
            new Vector3(0.88f, 1.82f, 4.537f), new Vector3(0.85f, 2.62f, 4.528f),
            new Vector3(1.14f, 1.82f, 4.439f), new Vector3(1.10f, 2.62f, 4.436f)
        };
        var triangles = new List<int>(18);
        for (int bottom = 0; bottom < vertices.Length - 2; bottom += 2)
            AddBusQuad(triangles, bottom, bottom + 2, bottom + 3, bottom + 1);
        BuildEntranceSurface("Wraparound windshield", vertices, triangles.ToArray(), color, bus);
    }

    void AddBusSideSkirt(Transform bus, float side, float rearAxle, float frontAxle, Color color)
    {
        const int sections = 84;
        const float wheelY = 0.49f;
        const float archRadius = 0.55f;
        var vertices = new Vector3[2 * (sections + 1)];
        var triangles = new List<int>(sections * 6);
        for (int i = 0; i <= sections; i++)
        {
            float z = Mathf.Lerp(-4.16f, 4.16f, (float)i / sections);
            float distanceToAxle = Mathf.Min(Mathf.Abs(z - rearAxle), Mathf.Abs(z - frontAxle));
            float archHeight = wheelY + Mathf.Sqrt(Mathf.Max(0f, archRadius * archRadius - distanceToAxle * distanceToAxle));
            float bottomY = Mathf.Max(0.56f, archHeight);
            int bottom = i * 2;
            float bottomX = Mathf.Lerp(1.20f, 1.28f, Mathf.InverseLerp(0.56f, 1.10f, bottomY));
            vertices[bottom] = new Vector3(side * bottomX, bottomY, z);
            vertices[bottom + 1] = new Vector3(side * 1.282f, 1.10f, z);
            if (i == 0) continue;
            if (side > 0f) AddBusQuad(triangles, bottom - 2, bottom - 1, bottom + 1, bottom);
            else AddBusQuad(triangles, bottom - 2, bottom, bottom + 1, bottom - 1);
        }
        BuildEntranceSurface("Side skirt with wheel arches", vertices, triangles.ToArray(), color, bus);
    }

    static void AddBusQuad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
        triangles.Add(a);
        triangles.Add(c);
        triangles.Add(d);
    }

    static void AddBusDisplayText(Transform bus, string label, float x, float width, float maxSize)
    {
        var display = new GameObject("LED display " + label, typeof(RectTransform), typeof(TextMeshPro));
        display.transform.SetParent(bus, false);
        display.transform.localPosition = new Vector3(x, 2.87f, 4.526f);
        display.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var text = display.GetComponent<TextMeshPro>();
        text.text = label;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.8f;
        text.fontSizeMax = maxSize;
        text.color = new Color32(255, 151, 56, 255);
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = new Vector2(width, 0.30f);
    }

    // ------------------------------------------------------------------ decor

    void BuildDecor()
    {
        BuildGate();
        BuildCcuArch();
        BuildScenicBridge();
        BuildFountain(FountainPosition);
        BuildPlazaPaving();

        // Keep tree crowns clear of both sidewalks along the extended approach.
        for (float z = BridgeNorthZ + 4f; z < -22.5f; z += 5.5f)
        {
            FlameTree(new Vector3(-10.3f, 0f, z));
            FlameTree(new Vector3(12.8f, 0f, z));
        }

        // Ji Ji Road: pink bauhinia trees
        for (float x = -61f; x <= 30f; x += 7f)
        {
            if (Mathf.Abs(x) < 9f) continue;
            BauhiniaTree(new Vector3(x, 0, -22.5f));
            BauhiniaTree(new Vector3(x, 0, -13.5f));
        }

        // street lamps
        foreach (var p in new[]
        {
            new Vector3(-5.95f, 0f, MainGateZ + 1.9f), new Vector3(5.95f, 0f, MainGateZ + 1.9f),
            new Vector3(-7.6f, 0f, BridgeNorthZ + 9f), new Vector3(9.9f, 0f, BridgeNorthZ + 17f),
            new Vector3(-7.6f, 0f, CampusCrossingZ - 4f),
            new Vector3(-21f, 0, -10), new Vector3(34.4f, 0, -12), new Vector3(-21f, 0, 14), new Vector3(29.3f, 0, 13.7f),
            new Vector3(-35.2f, 0f, 6.1f), new Vector3(-34f, 0f, -43f), new Vector3(-57.9f, 0f, -53f),
            GateLandmarkPosition + new Vector3(-38f, 0f, -4.9f), GateLandmarkPosition + new Vector3(-54f, 0f, -4.9f),
            DaChiPoint(-7.5f, 27f), DaChiPoint(8.8f, 61f), DaChiPoint(-7.5f, 82f), DaChiPoint(7.4f, 104f),
            DaChiPoint(-7.5f, 136f), DaChiPoint(7.4f, 166f), DaChiPoint(7.4f, 190f),
            new Vector3(-30f, 0, -15f), new Vector3(30f, 0, -21f)
        })
            Lamp(p);

        // everything else: lots of green trees (fixed seed, so the campus always looks the same)
        var rng = new System.Random(7);
        for (int i = 0; i < 260; i++)
        {
            float x = (float)(rng.NextDouble() * 2.0 - 1.0) * (CampusHalf - 4f);
            float z = (float)(rng.NextDouble() * 2.0 - 1.0) * (CampusHalf - 4f);
            if (Mathf.Abs(z - MainGateZ) < 3f) continue;         // the campus wall
            if (new Vector2(x, z - 2f).magnitude < 24f) continue; // the plaza
            Tree(new Vector3(x, 0, z), 0.8f + (float)rng.NextDouble() * 0.7f);
        }
    }

    void BuildPlazaPaving()
    {
        Color border = new Color(0.63f, 0.55f, 0.47f);
        Color tile = new Color(0.9f, 0.85f, 0.76f);
        foreach (float x in new[] { -22f, 22f })
            Box("PlazaStoneBorder", root, new Vector3(x, 0.055f, 2f), new Vector3(0.32f, 0.012f, 26f), border, false);
        foreach (float z in new[] { -11f, 15f })
            Box("PlazaStoneBorder", root, new Vector3(0f, 0.055f, z), new Vector3(44f, 0.012f, 0.32f), border, false);

        Vector3 center = FountainPosition + Vector3.up * 0.055f;
        BuildFountainStone("Fountain paving ring", center, Surface.Paving, new Color(0.83f, 0.80f, 0.75f), new[]
        {
            new Vector2(7.58f, 0.004f), new Vector2(9.18f, 0.004f)
        });
        for (int i = 0; i < 24; i++)
        {
            Quaternion rotation = Quaternion.Euler(0f, i * 15f, 0f);
            Vector3 position = center + Vector3.up * 0.013f + rotation * (Vector3.forward * 8.35f);
            var inlay = Box("FountainInlay", root, position, new Vector3(0.7f, 0.009f, 0.18f), tile, false);
            inlay.transform.localRotation = rotation;
        }
    }

    // The entry island sits between Da Chi Street and the bridge over Serenity Lake.
    void BuildGate()
    {
        Color concrete = new Color(0.72f, 0.73f, 0.71f);
        Color asphalt = new Color(0.34f, 0.35f, 0.37f);
        Color blue = new Color(0.14f, 0.27f, 0.42f);
        Color gold = new Color(0.97f, 0.78f, 0.42f);
        var center = GateLandmarkPosition;

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 roadside = center + Vector3.right * (side * 35.25f);
            Road("University Road Section 1", roadside, new Vector2(57.5f, 6.4f), Surface.Asphalt);
            Road("University Road sidewalk", roadside + Vector3.back * 4.65f, new Vector2(57.5f, 2.9f), Surface.Paving, 0.004f);
            float length = CampusHalf - 7.1f;
            Box("Campus Boundary", root, new Vector3(side * (7.1f + length * 0.5f), 0.6f, MainGateZ),
                new Vector3(length, 1.2f, 0.55f), concrete, true);
        }

        Prim(PrimitiveType.Cylinder, "Entrance Roundabout", root, center + Vector3.up * 0.042f,
            new Vector3(16.8f, 0.036f, 16.8f), asphalt, false);
        var island = Prim(PrimitiveType.Cylinder, "Island Stone Curb", root, center + Vector3.up * 0.29f,
            new Vector3(GateIslandRadius * 2f, 0.29f, GateIslandRadius * 2f), concrete, false);
        island.AddComponent<MeshCollider>().sharedMesh = island.GetComponent<MeshFilter>().sharedMesh;
        Prim(PrimitiveType.Cylinder, "Island Garden", root, center + Vector3.up * 0.54f,
            new Vector3(4.8f, 0.08f, 4.8f), new Color(0.29f, 0.43f, 0.26f), false);
        buildingAreas.Add(new Rect(-8.6f, GateIslandZ - 8.6f, 17.2f, 17.2f));

        for (int i = -3; i <= 3; i++)
        {
            Box("Entrance Crosswalk", root, new Vector3(i * 0.86f, 0.087f, GateIslandZ - 6.9f),
                new Vector3(0.45f, 0.009f, 1.6f), concrete, false);
        }

        var guard = new Vector3(9.6f, 0f, MainGateZ - 1.8f);
        Box("Gatehouse", root, guard + Vector3.up * 1.15f, new Vector3(3.0f, 2.3f, 2.6f), concrete, true);
        Box("Gatehouse Roof", root, guard + Vector3.up * 2.37f, new Vector3(3.6f, 0.23f, 3.2f), blue, false);
        Box("Gatehouse Window", root, guard + new Vector3(-1.52f, 1.42f, 0f),
            new Vector3(0.07f, 0.87f, 1.75f), new Color(0.30f, 0.47f, 0.54f), false);
        buildingAreas.Add(new Rect(guard.x - 2f, guard.z - 2f, 4f, 4f));

        Box("Monument Footing", root, center + Vector3.up * 0.69f, new Vector3(3.1f, 0.35f, 2.6f), concrete, false);
        Box("University Monument", root, center + Vector3.up * 3f, new Vector3(1.85f, 4.65f, 1.52f), concrete, true);
        Box("Monument Crown", root, center + Vector3.up * 5.29f, new Vector3(2.13f, 0.3f, 1.68f), blue, false);
        var crestBacking = Prim(PrimitiveType.Cylinder, "Emblem Medallion", root, center + Vector3.up * 6.25f,
            new Vector3(3.15f, 0.26f, 3.15f), new Color(0.94f, 0.94f, 0.9f), false);
        crestBacking.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Box("Monument Flagpole", root, center + Vector3.up * 8.3f, new Vector3(0.075f, 1.15f, 0.075f), blue, false);

        Texture2D emblem = Resources.Load<Texture2D>("Campus3D/CCUEmblem");
        Sprite crest = emblem == null ? null : Sprite.Create(emblem, new Rect(0f, 0f, emblem.width, emblem.height),
            new Vector2(0.5f, 0.5f), emblem.width / 2.75f);
        foreach (float side in new[] { -1f, 1f })
        {
            var rotation = Quaternion.Euler(0f, side > 0f ? 180f : 0f, 0f);
            var title = new GameObject("University Name", typeof(RectTransform), typeof(TextMeshPro));
            title.transform.SetParent(root, false);
            title.transform.SetPositionAndRotation(center + new Vector3(0f, 3f, side * 0.78f), rotation);
            var text = title.GetComponent<TextMeshPro>();
            text.text = "國\n立\n中\n正\n大\n學";
            text.fontSize = 4.8f;
            text.color = gold;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(1.4f, 4.35f);

            if (crest == null) continue;
            var face = new GameObject("CCU Official Emblem", typeof(SpriteRenderer));
            face.transform.SetParent(root, false);
            face.transform.SetPositionAndRotation(center + new Vector3(0f, 6.25f, side * 0.28f), rotation);
            face.GetComponent<SpriteRenderer>().sprite = crest;
        }

    }

    void BuildCcuArch()
    {
        Color stone = new Color(0.84f, 0.82f, 0.75f);
        Color trim = new Color(0.63f, 0.33f, 0.24f);
        Color lettering = new Color(0.14f, 0.25f, 0.40f);
        Vector3 center = GateArchPosition;
        foreach (float x in new[] { -6.3f, 6.3f })
        {
            Box("CCU Gate Pillar", root, center + new Vector3(x, 3.2f, 0f),
                new Vector3(1.55f, 6.4f, 1.7f), stone, true);
            Box("CCU Gate Pillar Base", root, center + new Vector3(x, 0.28f, 0f),
                new Vector3(1.8f, 0.56f, 1.95f), trim, true);
        }
        Box("CCU Gate Beam", root, center + Vector3.up * 6.8f, new Vector3(14.3f, 1.38f, 1.6f), stone, true);
        Box("CCU Gate Coping", root, center + Vector3.up * 7.58f, new Vector3(14.8f, 0.18f, 1.86f), trim, false);

        foreach (float side in new[] { -1f, 1f })
        {
            var label = Label3D(root, center + new Vector3(0f, 6.82f, side * 0.84f),
                "CCU   國立中正大學", 10f, lettering);
            label.GetComponent<Billboard>().enabled = false;
            label.transform.rotation = Quaternion.Euler(0f, side > 0f ? 180f : 0f, 0f);
            label.rectTransform.sizeDelta = new Vector2(13f, 1.18f);
            label.outlineWidth = 0f;
        }
    }

    void BuildScenicBridge()
    {
        Color asphalt = new Color(0.32f, 0.34f, 0.37f);
        Color stone = new Color(0.76f, 0.72f, 0.65f);
        Color metal = new Color(0.22f, 0.29f, 0.32f);
        Color water = new Color(0.12f, 0.34f, 0.39f);
        float bridgeLength = BridgeNorthZ - MainGateZ;
        float centerZ = (BridgeNorthZ + MainGateZ) * 0.5f;
        BuildLakeBasin(new Vector2(-18.1f, centerZ - 1.2f), new Vector2(13.2f, 7.4f), water);
        BuildLakeBasin(new Vector2(16.5f, centerZ + 0.5f), new Vector2(11.4f, 6.1f), water);
        Box("Water Beneath Bridge", root, new Vector3(0f, 0.018f, centerZ),
            new Vector3(11.3f, 0.022f, 6f), water, false);

        roadRects.Add(new Rect(-BridgeHalfWidth, MainGateZ, BridgeHalfWidth * 2f, bridgeLength));
        BuildBridgeStrip("Scenic Bridge Deck", -3.55f, 3.55f, 0f, asphalt, true);
        BuildBridgeStrip("Scenic Bridge West Walkway", -BridgeHalfWidth, -3.55f, 0.12f, stone, true);
        BuildBridgeStrip("Scenic Bridge East Walkway", 3.55f, BridgeHalfWidth, 0.12f, stone, true);
        BuildBridgeStrip("Scenic Bridge Center Line", -0.07f, 0.07f, 0.012f,
            new Color(0.92f, 0.78f, 0.36f), false);

        const int railSections = 8;
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * (BridgeHalfWidth - 0.14f);
            for (int i = 0; i < railSections; i++)
            {
                float start = Mathf.Lerp(MainGateZ, BridgeNorthZ, i / (float)railSections);
                float end = Mathf.Lerp(MainGateZ, BridgeNorthZ, (i + 1f) / railSections);
                var a = new Vector3(x, BridgeHeight(start), start);
                var b = new Vector3(x, BridgeHeight(end), end);
                Vector3 span = b - a;
                var rotation = Quaternion.LookRotation(span);
                var rail = Box("Scenic Bridge Handrail", root, (a + b) * 0.5f + Vector3.up * 1.19f,
                    new Vector3(0.16f, 0.14f, span.magnitude + 0.04f), metal, true);
                rail.transform.localRotation = rotation;
                var barrier = rail.GetComponent<BoxCollider>();
                barrier.center = new Vector3(0f, -3.5f, 0f);
                barrier.size = new Vector3(1f, 8f, 1f);
                var baluster = Box("Scenic Bridge Lower Rail", root, (a + b) * 0.5f + Vector3.up * 0.63f,
                    new Vector3(0.11f, 0.09f, span.magnitude + 0.04f), metal, false);
                baluster.transform.localRotation = rotation;
                Box("Scenic Bridge Post", root, a + Vector3.up * 0.69f, new Vector3(0.28f, 1.22f, 0.28f), stone, false);
            }
            Box("Scenic Bridge End Post", root, new Vector3(x, BridgeHeight(BridgeNorthZ) + 0.69f, BridgeNorthZ),
                new Vector3(0.28f, 1.22f, 0.28f), stone, false);
        }

    }

    static float BridgeHeight(float z)
    {
        float progress = Mathf.InverseLerp(MainGateZ, BridgeNorthZ, z);
        return 0.055f + Mathf.Sin(progress * Mathf.PI) * 0.8f;
    }

    void BuildBridgeStrip(string name, float left, float right, float rise, Color color, bool walkable)
    {
        const int sections = 16;
        var vertices = new Vector3[(sections + 1) * 2];
        var triangles = new int[sections * 6];
        for (int i = 0; i <= sections; i++)
        {
            float z = Mathf.Lerp(MainGateZ, BridgeNorthZ, i / (float)sections);
            float y = BridgeHeight(z) + rise;
            int v = i * 2;
            vertices[v] = new Vector3(left, y, z);
            vertices[v + 1] = new Vector3(right, y, z);
            if (i == sections) break;
            int t = i * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 2;
            triangles[t + 2] = v + 1;
            triangles[t + 3] = v + 1;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
        var strip = BuildEntranceSurface(name, vertices, triangles, color);
        if (!walkable) return;

        var mesh = strip.GetComponent<MeshFilter>().sharedMesh;
        strip.AddComponent<MeshCollider>().sharedMesh = mesh;
        var material = GetSurface(rise > 0f ? Surface.Paving : Surface.Asphalt, Color.white);
        if (material == null) return;
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            uv[i] = new Vector2(vertices[i].x, vertices[i].z) / 2.8f;
        mesh.uv = uv;
        strip.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    void BuildLakeBasin(Vector2 center, Vector2 radius, Color water)
    {
        const int edges = 24;
        const float edgeHeight = 0.04f;
        var rim = new Vector3[edges];
        var surface = new Vector3[edges + 1];
        var triangles = new int[edges * 3];
        var shoreColor = new Color(0.44f, 0.50f, 0.42f);
        surface[0] = new Vector3(center.x, edgeHeight, center.y);
        Vector2 min = center;
        Vector2 max = center;
        for (int i = 0; i < edges; i++)
        {
            float angle = i * Mathf.PI * 2f / edges;
            float variation = 1f + 0.08f * Mathf.Sin(angle * 3f) + 0.065f * Mathf.Cos(angle * 5f);
            Vector2 p = center + new Vector2(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y) * variation;
            p.x = Mathf.Sign(center.x) * Mathf.Max(Mathf.Abs(p.x), BridgeHalfWidth - 0.22f);
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
            rim[i] = new Vector3(p.x, edgeHeight, p.y);
            surface[i + 1] = rim[i];
            int t = i * 3;
            triangles[t] = 0;
            triangles[t + 1] = (i + 1) % edges + 1;
            triangles[t + 2] = i + 1;
        }
        BuildEntranceSurface("Serenity Lake", surface, triangles, water);
        for (int i = 0; i < 5; i++)
        {
            var ripplePosition = new Vector3(center.x + (i - 2f) * radius.x * 0.23f, edgeHeight + 0.008f,
                center.y + Mathf.Sin(i * 2.4f) * radius.y * 0.4f);
            Box("Lake Surface Highlight", root, ripplePosition, new Vector3(1.45f + i * 0.14f, 0.006f, 0.06f),
                Color.Lerp(water, new Color(0.52f, 0.72f, 0.74f), 0.38f), false);
        }

        Rect area = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        lakeOutlines.Add(rim);
        buildingAreas.Add(area);
        for (int i = 0; i < edges; i++)
        {
            Vector3 a = rim[i];
            Vector3 b = rim[(i + 1) % edges];
            Vector3 span = b - a;
            if (span.sqrMagnitude < 0.001f || Mathf.Max(Mathf.Abs(a.x), Mathf.Abs(b.x)) <= BridgeHalfWidth) continue;
            var bank = Box("Lake Stone Shore", root, (a + b) * 0.5f + Vector3.up * 0.1f,
                new Vector3(0.32f, 0.25f, span.magnitude + 0.05f), shoreColor, false);
            bank.transform.localRotation = Quaternion.LookRotation(span);
            var barrier = bank.AddComponent<BoxCollider>();
            barrier.center = Vector3.up * 0.36f;
            barrier.size = new Vector3(1f, 4.4f, 1f);
        }
    }

    GameObject BuildEntranceSurface(string name, Vector3[] vertices, int[] triangles, Color color, Transform parent = null)
    {
        var surface = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        surface.transform.SetParent(parent != null ? parent : root, false);
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        detailMeshes.Add(mesh);
        surface.GetComponent<MeshFilter>().sharedMesh = mesh;
        surface.GetComponent<MeshRenderer>().sharedMaterial = Mats.Get(color);
        return surface;
    }

    // The fountain at the center of the plaza, with animated water jets.
    void BuildFountain(Vector3 center)
    {
        const float basinRadius = 7.5f;
        const float waterRadius = 6.98f;
        const float waterHeight = 0.49f;
        Color granite = new Color(0.75f, 0.74f, 0.69f);

        BuildFountainStone("Beveled granite basin", center, Surface.Concrete, granite, new[]
        {
            new Vector2(6.9f, 0.09f), new Vector2(6.9f, 0.61f),
            new Vector2(7.01f, 0.72f), new Vector2(7.37f, 0.72f),
            new Vector2(basinRadius, 0.61f), new Vector2(basinRadius, 0.15f), new Vector2(7.38f, 0.06f)
        });
        BuildFountainStone("Basin footing", center, Surface.Concrete, new Color(0.61f, 0.60f, 0.56f), new[]
        {
            new Vector2(7.49f, 0.11f), new Vector2(7.59f, 0.11f), new Vector2(7.59f, 0.055f)
        });

        const int wallSegments = 24;
        const float collisionRadius = 7.22f;
        float wallWidth = 2f * collisionRadius * Mathf.Tan(Mathf.PI / wallSegments) + 0.04f;
        for (int i = 0; i < wallSegments; i++)
        {
            var rotation = Quaternion.Euler(0f, i * 360f / wallSegments, 0f);
            var segment = new GameObject("Basin collision", typeof(BoxCollider));
            segment.transform.SetParent(root, false);
            segment.transform.SetPositionAndRotation(center + rotation * new Vector3(0f, 0.47f, collisionRadius), rotation);
            segment.GetComponent<BoxCollider>().size = new Vector3(wallWidth, 0.94f, 0.56f);
        }

        BuildFountainWater(center, waterRadius, waterHeight);
        var shader = Resources.Load<Shader>("Campus3D/FountainSpray");
        if (shader != null && shader.isSupported)
            fountainSpray = new Material(shader) { name = "Fountain water droplets" };
        var spray = fountainSpray != null ? fountainSpray : Mats.Get(new Color(0.84f, 0.89f, 0.92f), true);

        for (int i = 0; i < 12; i++)
        {
            var rotation = Quaternion.Euler(0f, 15f + i * 30f, 0f);
            Vector3 radial = rotation * Vector3.forward;
            Vector3 lampBase = center + radial * 6.33f + Vector3.up * 0.46f;
            BuildFountainLantern(lampBase, rotation, granite, i % 3 == 0);

            Vector3 nozzle = center + radial * 5.1f + Vector3.up * waterHeight;
            Prim(PrimitiveType.Cylinder, "Bronze rim nozzle", root, nozzle - Vector3.up * 0.01f,
                new Vector3(0.20f, 0.055f, 0.20f), new Color(0.28f, 0.25f, 0.21f), false);
            AddFountainSpray("Arcing rim jet", nozzle + Vector3.up * 0.045f,
                -radial * (2.6f + (i % 3) * 0.15f) + Vector3.up * (3.85f + (i % 4) * 0.21f), 54f, spray);
        }

        Vector3 hub = center + Vector3.up * waterHeight;
        Prim(PrimitiveType.Cylinder, "Central nozzle assembly", root, hub - Vector3.up * 0.065f,
            new Vector3(1.1f, 0.11f, 1.1f), new Color(0.29f, 0.29f, 0.26f), false);
        AddFountainSpray("Central plume", hub + Vector3.up * 0.06f, Vector3.up * 7.35f, 175f, spray);
        for (int i = 0; i < 5; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward;
            AddFountainSpray("Inner spray", hub + direction * 0.33f + Vector3.up * 0.055f,
                direction * 0.68f + Vector3.up * (5.66f + 0.13f * i), 60f, spray);
        }

        if (fountainSpray != null) AddFountainMist(hub + Vector3.up * 0.14f, fountainSpray);
        buildingAreas.Add(new Rect(center.x - 9f, center.z - 9f, 18f, 18f));
    }

    void BuildFountainStone(string name, Vector3 center, Surface surface, Color stone, Vector2[] profile)
    {
        const int sections = 96;
        int bands = profile.Length - 1;
        var vertices = new Vector3[bands * (sections + 1) * 2];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[bands * sections * 6];
        for (int band = 0; band < bands; band++)
        {
            Vector2 a = profile[band], b = profile[band + 1];
            float bandWidth = Vector2.Distance(a, b);
            float circumference = Mathf.PI * (a.x + b.x);
            for (int i = 0; i <= sections; i++)
            {
                float fraction = i / (float)sections;
                float angle = fraction * Mathf.PI * 2f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                int v = (band * (sections + 1) + i) * 2;
                vertices[v] = center + radial * a.x + Vector3.up * a.y;
                vertices[v + 1] = center + radial * b.x + Vector3.up * b.y;
                uv[v] = new Vector2(fraction * circumference / 2.4f, a.y / 2.4f);
                uv[v + 1] = uv[v] + new Vector2(0f, bandWidth / 2.4f);
                if (i == sections) break;
                int t = (band * sections + i) * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
        }

        var ring = BuildEntranceSurface(name, vertices, triangles, stone);
        var material = GetSurface(surface, stone);
        if (material == null) return;
        ring.GetComponent<MeshFilter>().sharedMesh.uv = uv;
        ring.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    void BuildFountainWater(Vector3 center, float radius, float height)
    {
        const int sections = 96;
        var vertices = new Vector3[sections + 1];
        var triangles = new int[sections * 3];
        vertices[0] = center + Vector3.up * height;
        for (int i = 0; i < sections; i++)
        {
            float angle = i * Mathf.PI * 2f / sections;
            vertices[i + 1] = vertices[0] + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % sections + 1;
            triangles[i * 3 + 2] = i + 1;
        }

        var water = BuildEntranceSurface("Fountain water surface", vertices, triangles, new Color(0.18f, 0.37f, 0.39f));
        var renderer = water.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var shader = Resources.Load<Shader>("Campus3D/FountainWater");
        if (shader == null || !shader.isSupported) return;
        fountainWater = new Material(shader) { name = "Fountain ripples and reflections" };
        fountainWater.SetVector("_Basin", new Vector4(center.x, center.z, radius, 0f));
        renderer.sharedMaterial = fountainWater;
    }

    void BuildFountainLantern(Vector3 position, Quaternion rotation, Color granite, bool castsLight)
    {
        var column = new GameObject("Fountain stone lantern").transform;
        column.SetParent(root, false);
        column.SetPositionAndRotation(position, rotation);
        Box("Stone footing", column, Vector3.up * 0.11f, new Vector3(0.55f, 0.22f, 0.55f),
            new Color(0.57f, 0.57f, 0.53f), false);
        var stone = Box("Granite shaft", column, Vector3.up * 1.02f, new Vector3(0.36f, 1.84f, 0.36f), granite, false);
        TextureBox(stone, Surface.Concrete, granite, 1.5f);
        Box("Lantern sill", column, Vector3.up * 1.96f, new Vector3(0.54f, 0.12f, 0.54f), granite, false);
        var glass = Box("Lantern glass", column, Vector3.up * 2.15f, new Vector3(0.32f, 0.33f, 0.32f),
            new Color(0.85f, 0.85f, 0.8f), false);
        lampHeads.Add(glass.GetComponent<Renderer>());
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Box("Lantern frame", column, new Vector3(x * 0.207f, 2.15f, z * 0.207f),
                    new Vector3(0.095f, 0.39f, 0.095f), granite, false);
        Box("Stone lantern cap", column, Vector3.up * 2.4f, new Vector3(0.66f, 0.18f, 0.66f), granite, false);

        if (!castsLight) return;
        var bulb = new GameObject("Fountain lantern glow", typeof(Light));
        bulb.transform.SetParent(column, false);
        bulb.transform.localPosition = Vector3.up * 2.16f;
        var lamp = bulb.GetComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.80f, 0.52f);
        lamp.range = 4f;
        lamp.intensity = 1.0f;
        lamp.enabled = false;
        lampLights.Add(lamp);
    }

    void AddFountainSpray(string name, Vector3 pos, Vector3 launch, float rate, Material material)
    {
        const float gravityScale = 0.85f;
        var emitter = new GameObject(name, typeof(ParticleSystem));
        emitter.transform.SetParent(root, false);
        emitter.transform.position = pos;
        var particles = emitter.GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravityScale;
        float splashTime = 2f * launch.y / (9.81f * gravityScale);
        main.startLifetime = new ParticleSystem.MinMaxCurve(splashTime * 0.93f, splashTime * 0.99f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.033f, 0.106f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.84f, 0.9f, 0.36f),
            new Color(0.99f, 0.99f, 1f, 0.82f));
        main.maxParticles = Mathf.CeilToInt(rate * splashTime) + 4;

        var shape = particles.shape;
        shape.enabled = false;
        var emission = particles.emission;
        emission.rateOverTime = rate;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(launch.x - 0.17f, launch.x + 0.17f);
        // All three axes must use the same curve mode (TwoConstants), otherwise Unity logs
        // "Particle Velocity curves must all be in the same mode" every frame.
        velocity.y = new ParticleSystem.MinMaxCurve(launch.y, launch.y);
        velocity.z = new ParticleSystem.MinMaxCurve(launch.z - 0.17f, launch.z + 0.17f);

        var renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.5f;
        renderer.velocityScale = 0.115f;
        renderer.cameraVelocityScale = 0f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particles.Play();
    }

    void AddFountainMist(Vector3 position, Material material)
    {
        var emitter = new GameObject("Mist above basin", typeof(ParticleSystem));
        emitter.transform.SetParent(root, false);
        emitter.transform.position = position;
        var particles = emitter.GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.8f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.82f);
        main.startColor = new Color(0.82f, 0.91f, 0.94f);
        main.maxParticles = 130;

        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 2.45f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var emission = particles.emission;
        emission.rateOverTime = 64f;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.12f, 0.34f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.13f, 0.12f);
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var opacity = new Gradient();
        opacity.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.21f, 0.29f), new GradientAlphaKey(0f, 1f) });
        fade.color = opacity;

        var renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particles.Play();
    }

    bool CanPlantTree(Vector3 pos, float crownRadius)
    {
        var p = new Vector2(pos.x, pos.z);
        foreach (var area in buildingAreas)
            if (area.Contains(p)) return false;

        const float vergeClearance = 0.25f;
        float clearance = crownRadius + vergeClearance;
        foreach (var road in roadRects)
        {
            var closest = new Vector2(Mathf.Clamp(p.x, road.xMin, road.xMax),
                Mathf.Clamp(p.y, road.yMin, road.yMax));
            if ((p - closest).sqrMagnitude <= clearance * clearance) return false;
        }
        return true;
    }

    void Tree(Vector3 position, float scale)
    {
        PlantTree(position, CampusTreeSpecies.Broadleaf, 1.3f, scale);
    }

    void FlameTree(Vector3 position)
    {
        PlantTree(position, CampusTreeSpecies.Flame, 2.7f, 1f);
    }

    void BauhiniaTree(Vector3 position)
    {
        PlantTree(position, CampusTreeSpecies.Bauhinia, 1.6f, 1f);
    }

    void PlantTree(Vector3 position, CampusTreeSpecies species, float radius, float scale)
    {
        if (!CanPlantTree(position, radius * scale)) return;

        int seed = Mathf.Abs(Mathf.RoundToInt(position.x * 13.1f + position.z * 31.7f));
        int variant = seed % 4;
        var key = (species, variant);
        if (!treeMeshes.TryGetValue(key, out var mesh))
        {
            mesh = CampusTreeMesh.Build(species, variant, radius);
            treeMeshes.Add(key, mesh);
            detailMeshes.Add(mesh);
        }

        var tree = new GameObject(species + " tree", typeof(MeshFilter), typeof(MeshRenderer), typeof(CapsuleCollider));
        tree.transform.SetParent(root, false);
        tree.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, (seed * 71) % 360, 0f));
        tree.transform.localScale = Vector3.one * scale;
        tree.GetComponent<MeshFilter>().sharedMesh = mesh;
        tree.GetComponent<MeshRenderer>().sharedMaterials = TreeMaterials(species);

        var trunk = tree.GetComponent<CapsuleCollider>();
        trunk.radius = species == CampusTreeSpecies.Flame ? 0.23f : 0.17f;
        trunk.height = 2.5f;
        trunk.center = Vector3.up * 1.22f;
    }

    Material[] TreeMaterials(CampusTreeSpecies species)
    {
        if (treeMaterials.TryGetValue(species, out var materials)) return materials;

        Color32 darkLeaf = new Color32(59, 75, 44, 255);
        Color32 leaf = new Color32(86, 104, 53, 255);
        Color32 sunlit = new Color32(111, 128, 66, 255);
        Color32 flower = new Color32(163, 91, 70, 255);
        switch (species)
        {
            case CampusTreeSpecies.Flame:
                darkLeaf = new Color32(50, 77, 42, 255);
                leaf = new Color32(73, 108, 49, 255);
                sunlit = new Color32(105, 131, 61, 255);
                flower = new Color32(203, 96, 50, 255);
                break;
            case CampusTreeSpecies.Bauhinia:
                darkLeaf = new Color32(63, 78, 52, 255);
                leaf = new Color32(83, 104, 60, 255);
                sunlit = new Color32(117, 129, 75, 255);
                flower = new Color32(210, 131, 157, 255);
                break;
        }
        materials = new[] { Mats.Get(new Color32(107, 89, 70, 255)), Mats.Get(darkLeaf), Mats.Get(leaf), Mats.Get(sunlit), Mats.Get(flower) };
        treeMaterials.Add(species, materials);
        return materials;
    }

    void Lamp(Vector3 pos)
    {
        Prim(PrimitiveType.Cylinder, "LampPole", root, pos + Vector3.up * 2f, new Vector3(0.18f, 2f, 0.18f), new Color(0.2f, 0.2f, 0.22f), true);
        var head = Prim(PrimitiveType.Sphere, "LampHead", root, pos + Vector3.up * 4.2f, Vector3.one * 0.6f, new Color(0.85f, 0.85f, 0.8f), false);
        lampHeads.Add(head.GetComponent<Renderer>());

        var lightGo = new GameObject("LampLight");
        lightGo.transform.SetParent(root, false);
        lightGo.transform.position = pos + Vector3.up * 3.9f;
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 12f;
        l.intensity = 2.5f;
        l.color = new Color(1f, 0.85f, 0.6f);
        l.shadows = LightShadows.None;
        l.enabled = false;
        lampLights.Add(l);
    }

    // ------------------------------------------------------------------ helpers

    public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color c, bool collider)
    {
        return Prim(PrimitiveType.Cube, name, parent, localPos, size, c, collider);
    }

    public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale,
                                  Color c, bool collider, bool unlit = false)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = Mats.Get(c, unlit);
        if (!collider)
        {
            var col = g.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
        }
        return g;
    }

    public static TextMeshPro Label3D(Transform parent, Vector3 worldPos, string text, float size, Color color)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        var t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(30f, 6f);
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        go.AddComponent<Billboard>();
        return t;
    }
}

// Shared, cached materials (one per color)
public static class Mats
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Material litBase, unlitBase;

    public static Material Get(Color c, bool unlit = false)
    {
        string key = (unlit ? "u" : "l") + ColorUtility.ToHtmlStringRGBA(c);
        Material m;
        if (cache.TryGetValue(key, out m) && m != null) return m;

        m = new Material(unlit ? UnlitBase() : LitBase());
        m.color = c;
        cache[key] = m;
        return m;
    }

    // A fresh (not shared) lit material, e.g. for a textured object
    public static Material NewLit()
    {
        return new Material(LitBase());
    }

    static Material LitBase()
    {
        if (litBase != null) return litBase;
        litBase = Resources.Load<Material>("Campus3D/BaseLit");
        if (litBase == null) litBase = new Material(FindShader("Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Standard"));
        return litBase;
    }

    static Material UnlitBase()
    {
        if (unlitBase != null) return unlitBase;
        unlitBase = Resources.Load<Material>("Campus3D/BaseUnlit");
        if (unlitBase == null) unlitBase = new Material(FindShader("Universal Render Pipeline/Unlit", "Unlit/Color", "Universal Render Pipeline/Lit"));
        return unlitBase;
    }

    static Shader FindShader(params string[] names)
    {
        foreach (var n in names)
        {
            var s = Shader.Find(n);
            if (s != null) return s;
        }
        return Shader.Find("Hidden/InternalErrorShader");
    }
}

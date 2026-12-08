using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Builds the whole 3D campus in code, laid out after National Chung Cheng University (CCU), Chiayi:
//
//   Da Chi street (outside the gate): Breakfast Shop, Restaurant, Cafe (part-time job), Rental Apartment
//   Main Gate  ->  Phoenix Avenue (flame trees)  ->  Fountain plaza
//   Around the plaza: Library (north), Admin Building (west), Activity Center + 7-ELEVEN (east),
//   Billiards Hall, Gymnasium, Classroom Building; Bauhinia Avenue crosses the campus;
//   Dormitory in the west. Only the home of the chosen character is shown.
//
// Not to scale, but the landmarks sit roughly where they are on the real campus.
// Nothing has to be placed by hand in the Unity editor.
public class CampusWorld
{
    public readonly Dictionary<string, Place> places = new Dictionary<string, Place>();
    public Vector3 spawnPoint;
    public float spawnYaw;

    readonly List<Vector3> eventSpots = new List<Vector3>();
    readonly List<Light> lampLights = new List<Light>();
    readonly List<Renderer> lampHeads = new List<Renderer>();
    Transform root;
    int lastSpot = -1;

    public const string Home = "home";
    public const string Store = "store";
    public const string BreakfastShop = "breakfast";
    public const string Cafeteria = "cafeteria";
    public const string Restaurant = "restaurant";
    public const string Workplace = "work";
    public const string Hall = "hall";
    public const string Admin = "admin";
    public const string Billiards = "billiards";
    public const string ScooterShop = "scooter_shop";
    public const string GasStation = "gas";

    // exact footprints, for the phone's map
    public readonly List<Rect> roadRects = new List<Rect>();
    public readonly List<Rect> buildingRects = new List<Rect>();
    public static readonly Rect PlazaRect = new Rect(-21f, -12f, 42f, 28f);   // no riding here

    readonly List<Rect> buildingAreas = new List<Rect>();
    readonly List<Rect> roadAreas = new List<Rect>();
    readonly Dictionary<string, Place> homes = new Dictionary<string, Place>();   // by character id

    const float MapHalf = 80f;

    public static CampusWorld Build()
    {
        var w = new CampusWorld();
        w.root = new GameObject("Campus").transform;
        w.BuildGround();
        w.BuildBuildings();
        w.BuildDecor();
        w.eventSpots.AddRange(new[]
        {
            new Vector3(-10, 0, -8), new Vector3(14, 0, 9), new Vector3(-12, 0, 12), new Vector3(6, 0, -10),
            new Vector3(2, 0, -32), new Vector3(-26, 0, -18), new Vector3(34, 0, -18), new Vector3(-6, 0, 13)
        });
        w.SetHome("renter");
        return w;
    }

    // Shows only the home of the chosen character and makes it the "Home" place.
    //   renter   -> Rental Apartment on Da Chi street
    //   worker   -> CCU Dormitory on campus
    //   commuter -> Bus Stop in front of the Activity Center (the bus takes you home)
    public void SetHome(string characterId)
    {
        Place chosen;
        if (!homes.TryGetValue(characterId ?? "renter", out chosen)) chosen = homes["renter"];
        foreach (var h in homes.Values) h.gameObject.SetActive(h == chosen);
        places[Home] = chosen;

        Vector3 dir = chosen.door - chosen.transform.position;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
        spawnPoint = chosen.door + dir * 1.5f;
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

    // A random point on a road (used for random encounters)
    public Vector3 RandomPathPoint()
    {
        switch (Random.Range(0, 5))
        {
            case 0: return new Vector3(Random.Range(-2.5f, 2.5f), 0f, Random.Range(-44f, -14f));      // Phoenix Avenue
            case 1: return new Vector3(Random.Range(-40f, 46f), 0f, Random.Range(-19.5f, -16.5f));    // Bauhinia Avenue
            case 2: return new Vector3(Random.Range(-45f, 45f), 0f, Random.Range(-62f, -58f));        // Da Chi street
            default:
                // the edge of the fountain plaza
                float t = Random.value;
                return Random.value < 0.5f
                    ? new Vector3(Random.Range(-18f, 18f), 0f, t < 0.5f ? -9f : 14f)
                    : new Vector3(t < 0.5f ? -18f : 18f, 0f, Random.Range(-9f, 14f));
        }
    }

    static void Check(Place p, Vector3 pos, ref Place best, ref float bestD)
    {
        Vector3 d = p.door - pos;
        d.y = 0f;
        float sq = d.sqrMagnitude;
        if (sq < bestD) { bestD = sq; best = p; }
    }

    public void SetLampsOn(bool on)
    {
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
        Box("Ground", root, new Vector3(0, -0.5f, 0), new Vector3(MapHalf * 2f + 10f, 1, MapHalf * 2f + 10f), new Color(0.42f, 0.66f, 0.36f), true);

        Color road = new Color(0.36f, 0.36f, 0.38f);
        Color walk = new Color(0.72f, 0.69f, 0.64f);
        Color stone = new Color(0.84f, 0.81f, 0.76f);

        Road("Phoenix Avenue", new Vector3(0, 0, -29), new Vector2(8, 34), road);
        Road("University Road", new Vector3(0, 0, -53), new Vector2(8, 14), road);
        Road("Da Chi Street", new Vector3(-4, 0, -60), new Vector2(116, 7), road);
        Road("Bauhinia Avenue", new Vector3(2, 0, -18), new Vector2(92, 5), road);
        Road("Fountain Plaza", new Vector3(0, 0, 2), new Vector2(42, 28), stone);
        Road("ClassroomPath", new Vector3(-19, 0, 23), new Vector2(6, 12), walk);
        Road("GymPath", new Vector3(19, 0, 28), new Vector2(6, 14), walk);
        Road("DormPath", new Vector3(-43, 0, -23), new Vector2(4, 6), walk);

        // centre lines on the roads
        Box("Line", root, new Vector3(0, 0.045f, -29), new Vector3(0.15f, 0.01f, 33), new Color(0.95f, 0.85f, 0.3f), false);
        Box("Line", root, new Vector3(-4, 0.045f, -60), new Vector3(115, 0.01f, 0.15f), new Color(0.95f, 0.95f, 0.95f), false);

        // invisible walls at the edge of the map
        float e = MapHalf;
        Wall(new Vector3(0, 2, e), new Vector3(2 * e, 4, 1));
        Wall(new Vector3(0, 2, -e), new Vector3(2 * e, 4, 1));
        Wall(new Vector3(e, 2, 0), new Vector3(1, 4, 2 * e));
        Wall(new Vector3(-e, 2, 0), new Vector3(1, 4, 2 * e));
    }

    void Road(string name, Vector3 center, Vector2 size, Color c)
    {
        Box(name, root, new Vector3(center.x, 0.03f, center.z), new Vector3(size.x, 0.04f, size.y), c, false);
        roadRects.Add(new Rect(center.x - size.x / 2f, center.z - size.y / 2f, size.x, size.y));
        roadAreas.Add(new Rect(center.x - size.x / 2f - 1.5f, center.z - size.y / 2f - 1.5f, size.x + 3f, size.y + 3f));
    }

    void Wall(Vector3 pos, Vector3 size)
    {
        var w = Box("Edge", root, pos, size, Color.white, true);
        w.GetComponent<Renderer>().enabled = false;
    }

    // ------------------------------------------------------------------ buildings

    void BuildBuildings()
    {
        // around the fountain plaza
        AddBuilding("library", "Library", "Library", new Vector3(0, 0, 25), Vector3.back, 32, 14, 12,
            new Color(0.88f, 0.86f, 0.82f), new Color(0.55f, 0.35f, 0.28f));
        AddBuilding(Admin, "Administration Building", "Enter the Administration Building", new Vector3(-28, 0, 2), Vector3.right, 14, 12, 10,
            new Color(0.9f, 0.88f, 0.84f), new Color(0.6f, 0.32f, 0.26f));
        AddBuilding(Cafeteria, "Activity Center Cafeteria", "Enter the Activity Center cafeteria", new Vector3(28, 0, 0), Vector3.left, 14, 12, 9,
            new Color(0.86f, 0.82f, 0.74f), new Color(0.5f, 0.3f, 0.22f));
        var seven = AddBuilding(Store, "7-ELEVEN", "Enter 7-ELEVEN", new Vector3(25, 0, -11.5f), Vector3.left, 7, 6, 4.2f,
            new Color(0.97f, 0.97f, 0.96f), new Color(0.95f, 0.95f, 0.95f));
        // the famous orange / green / red stripes
        var st = seven.transform;
        Box("StripeOrange", st, new Vector3(0, 3.55f, 3.06f), new Vector3(7f, 0.28f, 0.06f), new Color(0.98f, 0.5f, 0.1f), false);
        Box("StripeGreen", st, new Vector3(0, 3.25f, 3.06f), new Vector3(7f, 0.28f, 0.06f), new Color(0.0f, 0.55f, 0.35f), false);
        Box("StripeRed", st, new Vector3(0, 2.95f, 3.06f), new Vector3(7f, 0.28f, 0.06f), new Color(0.88f, 0.12f, 0.15f), false);
        AddBuilding(Billiards, "Billiards Hall", "Play pool with Kai", new Vector3(26, 0, 17), Vector3.left, 9, 9, 5,
            new Color(0.28f, 0.27f, 0.33f), new Color(0.1f, 0.45f, 0.25f));
        AddBuilding("gym", "Gymnasium", "Gymnasium", new Vector3(32, 0, 34), Vector3.left, 18, 16, 11,
            new Color(0.78f, 0.8f, 0.84f), new Color(0.3f, 0.45f, 0.65f));
        AddBuilding(Hall, "Classroom Building", "Enter the Classroom Building", new Vector3(-30, 0, 28), Vector3.right, 18, 14, 12,
            new Color(0.82f, 0.74f, 0.66f), new Color(0.48f, 0.3f, 0.24f));

        // Da Chi street, just outside the main gate
        AddBuilding(BreakfastShop, "Breakfast Shop", "Enter the Breakfast Shop", new Vector3(-14, 0, -68), Vector3.forward, 9, 8, 5,
            new Color(1f, 0.9f, 0.6f), new Color(0.9f, 0.5f, 0.2f));
        AddBuilding(Restaurant, "Restaurant", "Enter the Restaurant", new Vector3(10, 0, -68), Vector3.forward, 11, 8, 6,
            new Color(0.95f, 0.8f, 0.8f), new Color(0.6f, 0.15f, 0.2f));
        AddBuilding(Workplace, "Cafe (Part-Time Job)", "Start your shift", new Vector3(32, 0, -68), Vector3.forward, 10, 8, 5,
            new Color(0.85f, 0.75f, 0.65f), new Color(0.4f, 0.3f, 0.25f));

        // scooters: the shop at the east end of Da Chi street, the gas station at the west end
        AddBuilding(ScooterShop, "Scooter Shop", "Enter the Scooter Shop", new Vector3(50, 0, -68), Vector3.forward, 9, 8, 5,
            new Color(0.9f, 0.9f, 0.92f), new Color(0.85f, 0.2f, 0.15f));
        for (int i = 0; i < 3; i++)   // scooters for sale out front
        {
            var display = BuildScooter(root, new Color[] { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.45f, 0.85f), new Color(0.95f, 0.95f, 0.92f) }[i]);
            display.root.position = new Vector3(46.5f + i * 2.4f, 0f, -63.8f);
            display.root.rotation = Quaternion.Euler(0f, 160f, 0f);
        }
        BuildGasStation(new Vector3(-58, 0, -60));

        // homes: only the chosen character's one is visible (see SetHome)
        homes["renter"] = AddBuilding(Home, "Rental Apartment", "Go home", new Vector3(-36, 0, -68), Vector3.forward, 10, 8, 9,
            new Color(0.93f, 0.85f, 0.7f), new Color(0.7f, 0.35f, 0.3f), false);
        homes["worker"] = AddBuilding(Home, "CCU Dormitory", "Go back to the dorm", new Vector3(-52, 0, -26), Vector3.right, 20, 12, 14,
            new Color(0.86f, 0.8f, 0.72f), new Color(0.45f, 0.32f, 0.26f), false);
        homes["commuter"] = BuildBusStop(new Vector3(7, 0, -28));
    }

    Place AddBuilding(string id, string name, string action, Vector3 center, Vector3 facing,
                      float width, float depth, float height, Color wall, Color roof, bool register = true)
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

        Box("Walls", t, new Vector3(0, height / 2f, 0), new Vector3(width, height, depth), wall, true);
        Box("Roof", t, new Vector3(0, height + 0.25f, 0), new Vector3(width + 0.6f, 0.5f, depth + 0.6f), roof, true);
        Box("Door", t, new Vector3(0, 1.3f, depth / 2f + 0.05f), new Vector3(2.2f, 2.6f, 0.2f), new Color(0.3f, 0.22f, 0.18f), false);
        Box("Awning", t, new Vector3(0, 2.9f, depth / 2f + 0.6f), new Vector3(3.4f, 0.15f, 1.2f), roof, true);   // collider: keeps the camera out of it (it's above head height)

        // rows of windows across the front
        Color glass = new Color(0.62f, 0.8f, 0.92f);
        int cols = Mathf.Max(2, Mathf.FloorToInt(width / 3.2f));
        for (float y = 1.8f; y < height - 0.8f; y += 2.8f)
        {
            for (int c = 0; c < cols; c++)
            {
                float x = -width / 2f + (c + 0.5f) * width / cols;
                if (y < 3f && Mathf.Abs(x) < 1.8f) continue;   // leave room for the door
                Box("Window", t, new Vector3(x, y, depth / 2f + 0.05f), new Vector3(1.5f, 1.2f, 0.1f), glass, false);
            }
        }

        Sign(t, center + Vector3.up * (height + 2.2f), name);

        Vector3 door = center + facing * (depth / 2f + 1.5f);
        door.y = 0f;
        var place = AddPlace(go, id, name, action, door, center + Vector3.up * (height + 3.8f));
        if (register) places[id] = place;
        return place;
    }

    // a Place with the yellow "go here" marker (diamond above, ring at the door)
    Place AddPlace(GameObject go, string id, string name, string action, Vector3 door, Vector3 markerPos)
    {
        var beacon = new GameObject("Beacon");
        beacon.transform.SetParent(go.transform, true);
        var diamond = Prim(PrimitiveType.Cube, "Diamond", beacon.transform, Vector3.zero, Vector3.one * 0.9f, new Color(1f, 0.85f, 0.15f), false, true);
        diamond.transform.position = markerPos;
        diamond.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
        diamond.AddComponent<Bob>();
        var ring = Prim(PrimitiveType.Cylinder, "DoorRing", beacon.transform, Vector3.zero, new Vector3(3f, 0.02f, 3f), new Color(1f, 0.85f, 0.2f), false, true);
        ring.transform.position = door + Vector3.up * 0.06f;
        beacon.SetActive(false);

        var place = go.AddComponent<Place>();
        place.id = id;
        place.displayName = name;
        place.action = action;
        place.door = door;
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

    // the commuter's "home": the bus stop in front of the Activity Center
    Place BuildBusStop(Vector3 pos)
    {
        var go = new GameObject("Bus Stop");
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.left);
        var t = go.transform;
        Color metal = new Color(0.25f, 0.4f, 0.55f);
        Box("Roof", t, new Vector3(0, 2.7f, 0), new Vector3(4.5f, 0.15f, 2.2f), metal, true);
        Box("Back", t, new Vector3(0, 1.4f, -1f), new Vector3(4.5f, 2.4f, 0.08f), new Color(0.75f, 0.88f, 0.95f), true);
        Box("PostL", t, new Vector3(-2.1f, 1.35f, 0.9f), new Vector3(0.12f, 2.7f, 0.12f), metal, true);
        Box("PostR", t, new Vector3(2.1f, 1.35f, 0.9f), new Vector3(0.12f, 2.7f, 0.12f), metal, true);
        Box("Bench", t, new Vector3(0, 0.5f, -0.6f), new Vector3(3.5f, 0.1f, 0.5f), new Color(0.6f, 0.42f, 0.28f), false);
        Box("SignPole", t, new Vector3(3f, 1.6f, 0.8f), new Vector3(0.1f, 3.2f, 0.1f), metal, true);
        Box("Sign", t, new Vector3(3f, 3.1f, 0.8f), new Vector3(0.9f, 0.6f, 0.06f), new Color(0.95f, 0.75f, 0.1f), false);
        Sign(t, pos + Vector3.up * 4.6f, "Bus Stop (Home)");
        Vector3 door = pos + Vector3.left * 2f;
        buildingAreas.Add(new Rect(pos.x - 4f, pos.z - 9f, 16f, 18f));   // keep a clear space around the stop (no trees)
        return AddPlace(go, Home, "Bus Stop (Home)", "Take the bus home", door, pos + Vector3.up * 5.6f);
    }

    // ------------------------------------------------------------------ decor

    void BuildDecor()
    {
        BuildGate();
        BuildFountain(new Vector3(0, 0, 2));

        // Phoenix Avenue: flame trees on both sides, all the way from the gate to the plaza
        for (float z = -41f; z <= -14f; z += 4.5f)
        {
            FlameTree(new Vector3(-6.5f, 0, z));
            if (Mathf.Abs(z + 28f) > 5f) FlameTree(new Vector3(6.5f, 0, z));   // keep the bus stop clear
        }

        // Bauhinia Avenue: pink bauhinia trees
        for (float x = -40f; x <= 46f; x += 7f)
        {
            if (Mathf.Abs(x) < 9f) continue;
            BauhiniaTree(new Vector3(x, 0, -22.5f));
            BauhiniaTree(new Vector3(x, 0, -13.5f));
        }

        // benches around the fountain
        Bench(new Vector3(0, 0, 13), 0f);
        Bench(new Vector3(0, 0, -9), 180f);
        Bench(new Vector3(12, 0, 2), 90f);
        Bench(new Vector3(-12, 0, 2), -90f);

        // street lamps
        foreach (var p in new[]
        {
            new Vector3(-4.8f, 0, -40), new Vector3(4.8f, 0, -40), new Vector3(-4.8f, 0, -27),
            new Vector3(-19f, 0, -10), new Vector3(19f, 0, -10), new Vector3(-19f, 0, 14), new Vector3(19f, 0, 14),
            new Vector3(-36f, 0, -55.5f), new Vector3(-12f, 0, -55.5f), new Vector3(12f, 0, -55.5f), new Vector3(36f, 0, -55.5f),
            new Vector3(-30f, 0, -15f), new Vector3(30f, 0, -21f)
        })
            Lamp(p);

        // everything else: lots of green trees (fixed seed, so the campus always looks the same)
        var rng = new System.Random(7);
        for (int i = 0; i < 260; i++)
        {
            float x = (float)(rng.NextDouble() * 2.0 - 1.0) * (MapHalf - 4f);
            float z = (float)(rng.NextDouble() * 2.0 - 1.0) * (MapHalf - 4f);
            if (Mathf.Abs(z + 46f) < 3f) continue;               // the campus wall
            if (new Vector2(x, z - 2f).magnitude < 24f) continue; // the plaza
            Tree(new Vector3(x, 0, z), 0.8f + (float)rng.NextDouble() * 0.7f);
        }
    }

    // The main gate on University Road, with the campus wall on both sides
    void BuildGate()
    {
        Color pillar = new Color(0.85f, 0.83f, 0.78f);
        Color brick = new Color(0.62f, 0.32f, 0.25f);
        float z = -46f;
        Box("GatePillarL", root, new Vector3(-6.2f, 3.2f, z), new Vector3(1.8f, 6.4f, 1.8f), pillar, true);
        Box("GatePillarR", root, new Vector3(6.2f, 3.2f, z), new Vector3(1.8f, 6.4f, 1.8f), pillar, true);
        Box("GateBeam", root, new Vector3(0, 6.9f, z), new Vector3(15f, 1.4f, 1.6f), pillar, false);
        Box("GateBeamTrim", root, new Vector3(0, 7.7f, z), new Vector3(15.6f, 0.25f, 1.9f), brick, false);

        var outside = Label3D(root, new Vector3(0, 6.9f, z - 0.85f), "NATIONAL CHUNG CHENG UNIVERSITY", 6f, new Color(0.2f, 0.18f, 0.16f));
        outside.GetComponent<Billboard>().enabled = false;
        Object.Destroy(outside.GetComponent<Billboard>());
        outside.transform.rotation = Quaternion.identity;
        outside.outlineWidth = 0f;
        var inside = Label3D(root, new Vector3(0, 6.9f, z + 0.85f), "NATIONAL CHUNG CHENG UNIVERSITY", 6f, new Color(0.2f, 0.18f, 0.16f));
        inside.GetComponent<Billboard>().enabled = false;
        Object.Destroy(inside.GetComponent<Billboard>());
        inside.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        inside.outlineWidth = 0f;

        // the campus wall: you have to use the gate to get to Da Chi street
        float len = MapHalf - 7.1f;
        Box("WallW", root, new Vector3(-7.1f - len / 2f, 0.75f, z), new Vector3(len, 1.5f, 0.6f), brick, true);
        Box("WallE", root, new Vector3(7.1f + len / 2f, 0.75f, z), new Vector3(len, 1.5f, 0.6f), brick, true);
        Box("WallCapW", root, new Vector3(-7.1f - len / 2f, 1.56f, z), new Vector3(len, 0.12f, 0.8f), pillar, false);
        Box("WallCapE", root, new Vector3(7.1f + len / 2f, 1.56f, z), new Vector3(len, 0.12f, 0.8f), pillar, false);

        Sign(root, new Vector3(-48f, 3.2f, -57f), "Da Chi Street");
    }

    // The big fountain in front of the library, with animated water jets
    void BuildFountain(Vector3 c)
    {
        Color stoneC = new Color(0.8f, 0.78f, 0.74f);
        Color water = new Color(0.35f, 0.62f, 0.92f);
        Color spray = new Color(0.82f, 0.93f, 1f);
        Prim(PrimitiveType.Cylinder, "FountainRim", root, c + new Vector3(0, 0.35f, 0), new Vector3(15f, 0.35f, 15f), stoneC, false);
        // collision: a ring of low invisible walls along the rim (a cylinder primitive's collider would be a huge sphere)
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * 360f;
            var seg = new GameObject("FountainWall");
            seg.transform.SetParent(root, false);
            seg.transform.position = c + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.6f, 7.2f);
            seg.transform.rotation = Quaternion.Euler(0f, a, 0f);
            seg.AddComponent<BoxCollider>().size = new Vector3(3f, 1.2f, 0.6f);
        }
        Prim(PrimitiveType.Cylinder, "FountainWater", root, c + new Vector3(0, 0.4f, 0), new Vector3(14f, 0.37f, 14f), water, false);
        Prim(PrimitiveType.Cylinder, "Tier1", root, c + new Vector3(0, 1.1f, 0), new Vector3(1.4f, 1.1f, 1.4f), stoneC, false);
        Prim(PrimitiveType.Cylinder, "Bowl1", root, c + new Vector3(0, 2.25f, 0), new Vector3(5f, 0.15f, 5f), stoneC, false);
        Prim(PrimitiveType.Cylinder, "BowlWater1", root, c + new Vector3(0, 2.3f, 0), new Vector3(4.5f, 0.12f, 4.5f), water, false);
        Prim(PrimitiveType.Cylinder, "Tier2", root, c + new Vector3(0, 2.9f, 0), new Vector3(0.7f, 0.6f, 0.7f), stoneC, false);
        Prim(PrimitiveType.Cylinder, "Bowl2", root, c + new Vector3(0, 3.5f, 0), new Vector3(2.4f, 0.12f, 2.4f), stoneC, false);

        // centre jet and a ring of smaller jets
        var center = Prim(PrimitiveType.Cylinder, "Jet", root, c + new Vector3(0, 4.6f, 0), new Vector3(0.35f, 1f, 0.35f), spray, false, true);
        center.AddComponent<FountainJet>().Init(4.6f - 3.6f, 2.2f, 0f);
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.PI * 2f;
            Vector3 p = c + new Vector3(Mathf.Cos(a) * 5.2f, 1.5f, Mathf.Sin(a) * 5.2f);
            var jet = Prim(PrimitiveType.Cylinder, "Jet", root, p, new Vector3(0.18f, 1f, 0.18f), spray, false, true);
            jet.AddComponent<FountainJet>().Init(0f, 1.4f, i * 0.6f);
        }
        buildingAreas.Add(new Rect(c.x - 9f, c.z - 9f, 18f, 18f));
    }

    // A building name plate: big white text on a navy board with a gold frame, always facing the camera
    public static void Sign(Transform parent, Vector3 worldPos, string text)
    {
        var holder = new GameObject("Sign").transform;
        holder.SetParent(parent, true);
        holder.position = worldPos;
        holder.gameObject.AddComponent<Billboard>();

        float width = Mathf.Max(4f, text.Length * 0.52f + 1.4f);
        float height = 1.5f;
        // the board sits just behind the text (+Z is away from the camera)
        var frame = Prim(PrimitiveType.Cube, "Frame", holder, new Vector3(0f, 0f, 0.12f), new Vector3(width + 0.25f, height + 0.25f, 0.05f), new Color(0.95f, 0.75f, 0.25f), false, true);
        var board = Prim(PrimitiveType.Cube, "Board", holder, new Vector3(0f, 0f, 0.08f), new Vector3(width, height, 0.05f), new Color(0.12f, 0.17f, 0.3f), false, true);
        frame.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        board.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var go = new GameObject("Text");
        go.transform.SetParent(holder, false);
        var t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = 9.5f;
        t.fontStyle = FontStyles.Bold;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(width, height);
        t.enableAutoSizing = true;
        t.fontSizeMin = 6f;
        t.fontSizeMax = 9.5f;
    }

    bool Blocked(Vector3 pos)
    {
        var p = new Vector2(pos.x, pos.z);
        foreach (var r in buildingAreas) if (r.Contains(p)) return true;
        foreach (var r in roadAreas) if (r.Contains(p)) return true;
        return false;
    }

    void Tree(Vector3 pos, float scale)
    {
        if (Blocked(pos)) return;
        var trunk = Prim(PrimitiveType.Cylinder, "Trunk", root, pos + Vector3.up * 1.2f * scale, new Vector3(0.4f, 1.2f, 0.4f) * scale, new Color(0.45f, 0.3f, 0.2f), true);
        trunk.name = "Tree";
        Color leaves = Color.HSVToRGB(0.25f + Random.Range(-0.03f, 0.05f), 0.6f, 0.55f + Random.Range(-0.05f, 0.1f));
        Prim(PrimitiveType.Sphere, "Leaves", root, pos + Vector3.up * 3.2f * scale, Vector3.one * 2.6f * scale, leaves, false);
    }

    // flame tree ("phoenix tree"): a wide, flat umbrella crown of fine green leaves,
    // with just a few small orange flower clusters on top
    void FlameTree(Vector3 pos)
    {
        Prim(PrimitiveType.Cylinder, "PhoenixTrunk", root, pos + Vector3.up * 1.6f, new Vector3(0.45f, 1.6f, 0.45f), new Color(0.42f, 0.32f, 0.24f), true);
        Prim(PrimitiveType.Sphere, "PhoenixLeaves", root, pos + Vector3.up * 3.5f, new Vector3(5.4f, 1.5f, 5.4f), new Color(0.28f, 0.52f, 0.24f), false);
        Prim(PrimitiveType.Sphere, "PhoenixTop", root, pos + Vector3.up * 3.95f, new Vector3(4.2f, 1.1f, 4.2f), new Color(0.38f, 0.64f, 0.3f), false);
        int seed = Mathf.RoundToInt(pos.x * 7f + pos.z * 13f);
        for (int i = 0; i < 4; i++)
        {
            float a = (seed + i * 97) % 360 * Mathf.Deg2Rad;
            float r = 0.8f + (i % 2) * 0.9f;
            Prim(PrimitiveType.Sphere, "PhoenixFlower", root, pos + new Vector3(Mathf.Cos(a) * r, 4.35f, Mathf.Sin(a) * r),
                 new Vector3(0.6f, 0.3f, 0.6f), new Color(0.96f, 0.55f, 0.22f), false);
        }
    }

    // bauhinia: round crown with pink flowers
    void BauhiniaTree(Vector3 pos)
    {
        if (Blocked(pos) && !NearRoadOnly(pos)) return;
        Prim(PrimitiveType.Cylinder, "BauhiniaTrunk", root, pos + Vector3.up * 1.3f, new Vector3(0.35f, 1.3f, 0.35f), new Color(0.45f, 0.33f, 0.25f), true);
        Prim(PrimitiveType.Sphere, "BauhiniaLeaves", root, pos + Vector3.up * 3.1f, new Vector3(3.2f, 2.6f, 3.2f), new Color(0.35f, 0.58f, 0.3f), false);
        Prim(PrimitiveType.Sphere, "BauhiniaFlowers", root, pos + Vector3.up * 3.4f, new Vector3(2.9f, 2.3f, 2.9f), new Color(0.93f, 0.55f, 0.75f), false);
    }

    // street trees may stand next to a road, just not inside a building's footprint
    bool NearRoadOnly(Vector3 pos)
    {
        var p = new Vector2(pos.x, pos.z);
        foreach (var r in buildingAreas) if (r.Contains(p)) return false;
        return true;
    }

    void Bench(Vector3 pos, float yaw)
    {
        var go = new GameObject("Bench");
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        Color wood = new Color(0.6f, 0.42f, 0.28f);
        Box("Seat", go.transform, new Vector3(0, 0.5f, 0), new Vector3(2.4f, 0.12f, 0.7f), wood, true);
        Box("Back", go.transform, new Vector3(0, 0.9f, 0.3f), new Vector3(2.4f, 0.6f, 0.1f), wood, false);
        Box("LegL", go.transform, new Vector3(-1f, 0.25f, 0), new Vector3(0.12f, 0.5f, 0.6f), new Color(0.25f, 0.25f, 0.25f), false);
        Box("LegR", go.transform, new Vector3(1f, 0.25f, 0), new Vector3(0.12f, 0.5f, 0.6f), new Color(0.25f, 0.25f, 0.25f), false);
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

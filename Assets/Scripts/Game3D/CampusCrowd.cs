using System;
using System.Collections.Generic;
using UnityEngine;

// Path helpers for the background crowd (they reuse the walk graph built in CampusNavigation.cs).
public partial class CampusWorld
{
    // A parked scooter you can't walk or ride through. On "Ignore Raycast" so the camera doesn't bump
    // into it and e-bike riders' ground checks don't land on its seat; the player still collides with it.
    public static void MakeParked(ScooterModel scooter)
    {
        var box = scooter.root.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.55f, -0.02f);
        box.size = new Vector3(0.55f, 1.1f, 1.8f);
        scooter.root.gameObject.layer = 2;
    }

    // The next point to head for on the way from 'from' to 'to': 'to' itself if the way is clear,
    // otherwise the first building corner of the shortest way around.
    public Vector3 CrowdStep(Vector3 from, Vector3 to)
    {
        var a = new Vector2(from.x, from.z);
        var b = new Vector2(to.x, to.z);
        if (walkLinks == null || CanWalkStraight(a, b)) return new Vector3(to.x, 0f, to.z);
        Vector2 corner;
        return TryFindWalkCorner(a, b, out corner) ? new Vector3(corner.x, 0f, corner.y) : new Vector3(to.x, 0f, to.z);
    }

    public bool CrowdClear(Vector3 from, Vector3 to)
    {
        return walkLinks == null || CanWalkStraight(new Vector2(from.x, from.z), new Vector2(to.x, to.z));
    }

    // A spot on the Da Chi Street pavement in front of the shops, near 'near' (window shoppers
    // drift up and down their stretch of the street and now and then cross to the other side).
    public Vector3 RandomStreetPoint(Vector3 near)
    {
        float along = MainGateZ - near.z;                       // distance from the gate
        if (along < DaChiStart || along > DaChiLength - 3f || UnityEngine.Random.value < 0.15f)
            along = UnityEngine.Random.Range(DaChiStart + 2f, DaChiLength - 4f);
        else
            along = Mathf.Clamp(along + UnityEngine.Random.Range(-35f, 35f), DaChiStart + 2f, DaChiLength - 4f);
        float side = near.x == 0f ? (UnityEngine.Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(near.x);
        if (UnityEngine.Random.value < 0.2f) side = -side;      // cross the street
        return DaChiPoint(side * UnityEngine.Random.Range(10.8f, 12.6f), along);
    }

    // Where e-bikes like to go: the main boulevard, Ji Ji Road and Da Chi Street (not the plaza).
    public Vector3 RandomRidePoint()
    {
        switch (UnityEngine.Random.Range(0, 3))
        {
            case 0: return new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(BridgeNorthZ + 1f, PlazaRect.yMin - 3f));
            case 1: return new Vector3(UnityEngine.Random.Range(-60f, 40f), 0f, JiJiRoadZ + UnityEngine.Random.Range(-1.2f, 1.2f));
            default: return DaChiPoint(UnityEngine.Random.value < 0.5f ? -9f : 9f, UnityEngine.Random.Range(DaChiStart + 2f, DaChiLength - 4f));
        }
    }
}

// Background students that make the campus feel alive: some walk between the main paths,
// others ride e-bikes (including yellow YouBike 2.0E) along the roads.
// E-bike riders normally steer around you, but a few are staring at their phones and can hit you
// (see onHitPlayer). SendRecklessRider() sends one of those straight along your path.
public class CampusCrowd : MonoBehaviour
{
    sealed class Agent
    {
        public Transform root, body;
        public CampusAvatarRig rig;
        public bool bike, distracted, shopper;   // shopper: stays on Da Chi Street
        public Transform bikeRoot;
        public Transform umbrella;      // built the first time it rains
        public bool carriesUmbrella;
        public Transform[] wheels;
        public Vector3 goal, step;
        public float cruise, speed, pause, repath, groundTimer, ground, stopTimer, bellTimer;
    }

    public Action<bool> onHitPlayer;   // true when it was a "reckless rider" sent at you
    public bool paused;                // e.g. while an event card is open
    public bool raining;               // set by the game: pedestrians open their umbrellas

    // Umbrella fabrics for the crowd; the player's own umbrella is navy, so none of these are.
    static readonly Color[] UmbrellaColors =
    {
        new Color(0.78f, 0.16f, 0.18f),   // red
        new Color(0.95f, 0.72f, 0.12f),   // yellow
        new Color(0.18f, 0.55f, 0.35f),   // green
        new Color(0.92f, 0.55f, 0.68f),   // pink
        new Color(0.10f, 0.10f, 0.11f),   // black
        new Color(0.55f, 0.35f, 0.70f),   // purple
        new Color(0.30f, 0.68f, 0.85f),   // sky blue
        new Color(0.88f, 0.88f, 0.84f),   // white / clear-ish
        new Color(0.93f, 0.45f, 0.15f),   // orange
    };

    CampusWorld world;
    Transform player;
    readonly List<Agent> agents = new List<Agent>();
    float hitCooldown;
    Agent reckless;
    Vector3 lastPlayerPos, playerVelocity;   // to tell when the player is speeding along on an e-bike

    static readonly Color[] BikeColors =
    {
        new Color(0.97f, 0.73f, 0.07f),   // YouBike 2.0E yellow
        new Color(0.97f, 0.73f, 0.07f),
        new Color(0.93f, 0.93f, 0.9f),
        new Color(0.12f, 0.12f, 0.14f),
        new Color(0.55f, 0.8f, 0.72f),
        new Color(0.85f, 0.45f, 0.55f),
        new Color(0.2f, 0.36f, 0.62f),
    };

    public static CampusCrowd Create(CampusWorld world, Transform player)
    {
        var go = new GameObject("Campus Crowd");
        var crowd = go.AddComponent<CampusCrowd>();
        crowd.world = world;
        crowd.player = player;
        return crowd;
    }

    public void Spawn(int walkers, int riders, int shoppers = 0)
    {
        for (int i = 0; i < walkers; i++) AddWalker();
        for (int i = 0; i < riders; i++) AddRider();
        for (int i = 0; i < shoppers; i++) AddShopper();
    }

    // People out on Da Chi Street: they stroll the pavement and stop in front of the shops.
    void AddShopper()
    {
        AddWalker();
        var a = agents[agents.Count - 1];
        a.shopper = true;
        a.root.name = "Shopper (Da Chi Street)";
        a.root.position = world.RandomStreetPoint(Vector3.zero);
        a.goal = world.RandomStreetPoint(a.root.position);
        a.cruise = UnityEngine.Random.Range(0.9f, 1.3f);       // strolling, not hurrying to class
        a.pause = UnityEngine.Random.Range(0f, 6f);
    }

    // ------------------------------------------------------------------ building

    void AddWalker()
    {
        var a = new Agent { carriesUmbrella = UnityEngine.Random.value < 0.8f };
        a.root = new GameObject("Student (walking)").transform;
        a.root.SetParent(transform, false);
        a.root.position = world.RandomPathPoint();
        a.body = new GameObject("Body").transform;
        a.body.SetParent(a.root, false);
        PlayerAppearance.Build(a.body, PlayerAppearance.RandomPerson(), UnityEngine.Random.value < 0.75f);
        a.rig = a.body.GetComponentInChildren<CampusAvatarRig>();
        a.cruise = UnityEngine.Random.Range(1.15f, 1.6f);
        a.goal = world.RandomPathPoint();
        a.pause = UnityEngine.Random.Range(0f, 3f);
        agents.Add(a);
    }

    void AddRider()
    {
        var a = new Agent { bike = true };
        a.root = new GameObject("Student (e-bike)").transform;
        a.root.SetParent(transform, false);
        a.root.position = world.RandomRidePoint();

        a.bikeRoot = new GameObject("E-bike").transform;
        a.bikeRoot.SetParent(a.root, false);
        a.wheels = BuildEBike(a.bikeRoot, BikeColors[UnityEngine.Random.Range(0, BikeColors.Length)]);

        a.body = new GameObject("Rider").transform;
        a.body.SetParent(a.bikeRoot, false);
        PlayerAppearance.Build(a.body, PlayerAppearance.RandomPerson(), UnityEngine.Random.value < 0.6f);
        a.rig = a.body.GetComponentInChildren<CampusAvatarRig>();
        if (a.rig != null) a.rig.SetRiding(a.bikeRoot);
        else a.body.localPosition = new Vector3(0f, -0.15f, -0.15f);   // simple fallback figure: just sit lower

        a.cruise = UnityEngine.Random.Range(4.2f, 5.6f);           // ~15 - 20 km/h
        a.distracted = UnityEngine.Random.value < 0.3f;            // looking at their phone
        a.goal = world.RandomRidePoint();
        agents.Add(a);
    }

    // A city e-bike made from primitives. The seat, handlebar grips and pedals sit where
    // CampusAvatarRig.SetRiding expects them (seat ~0.83 m, grips ~1.14 m, pedals ~0.39 m).
    public static Transform[] BuildEBike(Transform root, Color paint)
    {
        Color tire = new Color(0.07f, 0.07f, 0.08f);
        Color metal = new Color(0.62f, 0.64f, 0.66f);
        Color dark = new Color(0.16f, 0.16f, 0.18f);
        var wheels = new Transform[2];
        float[] wheelZ = { 0.6f, -0.58f };
        for (int i = 0; i < 2; i++)
        {
            var wheel = new GameObject(i == 0 ? "Front wheel" : "Rear wheel").transform;
            wheel.SetParent(root, false);
            wheel.localPosition = new Vector3(0f, 0.33f, wheelZ[i]);
            var t = CampusWorld.Prim(PrimitiveType.Cylinder, "Tire", wheel, Vector3.zero, new Vector3(0.66f, 0.025f, 0.66f), tire, false);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var h = CampusWorld.Prim(PrimitiveType.Cylinder, "Rim", wheel, Vector3.zero, new Vector3(0.5f, 0.03f, 0.5f), metal, false);
            h.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            CampusWorld.Prim(PrimitiveType.Cube, "Spoke", wheel, Vector3.zero, new Vector3(0.02f, 0.48f, 0.03f), dark, false);
            wheels[i] = wheel;
        }

        Tube(root, new Vector3(0f, 0.36f, -0.05f), new Vector3(0f, 0.86f, 0.52f), 0.07f, paint);    // down tube
        Tube(root, new Vector3(0f, 0.36f, -0.05f), new Vector3(0f, 0.78f, -0.14f), 0.055f, paint);  // seat tube
        Tube(root, new Vector3(0f, 0.36f, -0.05f), new Vector3(0f, 0.33f, -0.58f), 0.04f, paint);   // chain stay
        Tube(root, new Vector3(0f, 0.74f, -0.14f), new Vector3(0f, 0.33f, -0.58f), 0.035f, paint);  // seat stay
        Tube(root, new Vector3(0f, 0.86f, 0.52f), new Vector3(0f, 0.33f, 0.6f), 0.04f, metal);      // fork
        Tube(root, new Vector3(0f, 0.86f, 0.52f), new Vector3(0f, 1.1f, 0.6f), 0.04f, metal);       // stem
        var bar = CampusWorld.Prim(PrimitiveType.Cylinder, "Handlebar", root, new Vector3(0f, 1.12f, 0.64f), new Vector3(0.035f, 0.32f, 0.035f), dark, false);
        bar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        CampusWorld.Box("Battery", root, new Vector3(0f, 0.6f, 0.24f), new Vector3(0.11f, 0.12f, 0.36f), dark, false)
            .transform.localRotation = Quaternion.Euler(-45f, 0f, 0f);
        CampusWorld.Box("Motor hub", root, new Vector3(0f, 0.33f, -0.58f), new Vector3(0.09f, 0.14f, 0.14f), dark, false);
        CampusWorld.Box("Seat", root, new Vector3(0f, 0.8f, -0.15f), new Vector3(0.17f, 0.06f, 0.26f), dark, false);
        CampusWorld.Box("Basket", root, new Vector3(0f, 0.93f, 0.82f), new Vector3(0.36f, 0.22f, 0.28f), new Color(0.25f, 0.25f, 0.27f), false);
        CampusWorld.Box("Rear rack", root, new Vector3(0f, 0.7f, -0.52f), new Vector3(0.18f, 0.03f, 0.32f), metal, false);
        CampusWorld.Box("Front fender", root, new Vector3(0f, 0.68f, 0.6f), new Vector3(0.08f, 0.03f, 0.4f), paint, false);
        CampusWorld.Box("Rear fender", root, new Vector3(0f, 0.68f, -0.6f), new Vector3(0.08f, 0.03f, 0.4f), paint, false);
        CampusWorld.Box("Headlight", root, new Vector3(0f, 0.98f, 0.66f), new Vector3(0.07f, 0.06f, 0.05f), new Color(1f, 0.97f, 0.8f), false);
        foreach (float side in new[] { -1f, 1f })
            CampusWorld.Box("Pedal", root, new Vector3(side * 0.13f, 0.36f, 0.05f), new Vector3(0.1f, 0.025f, 0.06f), dark, false);
        return wheels;
    }

    static void Tube(Transform root, Vector3 a, Vector3 b, float thickness, Color c)
    {
        var tube = CampusWorld.Box("Frame", root, (a + b) * 0.5f, new Vector3(thickness, thickness, Vector3.Distance(a, b)), c, false);
        tube.transform.localRotation = Quaternion.LookRotation(b - a, Vector3.up);
    }

    // ------------------------------------------------------------------ moving

    // Sends a distracted rider at you along your current path (you can still dodge).
    public bool SendRecklessRider()
    {
        if (player == null) return false;
        Vector3 p = player.position;
        Agent best = null;
        float bestDistance = float.MaxValue;
        foreach (var a in agents)
        {
            if (!a.bike || a.stopTimer > 0f) continue;
            float d = Flat(a.root.position - p).magnitude;
            if (d < 14f || d > 45f || d >= bestDistance || !world.CrowdClear(a.root.position, p)) continue;
            best = a;
            bestDistance = d;
        }
        if (best == null) return false;
        Vector3 through = Flat(p - best.root.position).normalized;
        best.goal = p + through * 12f;
        best.step = p;
        best.repath = 3f;
        best.distracted = true;
        best.speed = best.cruise = 6f;
        best.pause = 0f;
        reckless = best;
        return true;
    }

    // Debug helper: drops a rider 15 m ahead of the player and sends it straight at them.
    public bool DebugRiderAtPlayer()
    {
        if (player == null) return false;
        foreach (var a in agents)
        {
            if (!a.bike) continue;
            Vector3 fwd = Flat(player.forward).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            a.root.position = player.position + fwd * 15f;
            a.root.rotation = Quaternion.LookRotation(-fwd);
            a.stopTimer = 0f;
            a.groundTimer = 0f;
            a.ground = player.position.y;
            hitCooldown = 0f;
            a.goal = player.position - fwd * 12f;
            a.step = player.position;
            a.repath = 3f;
            a.distracted = true;
            a.speed = a.cruise = 6f;
            a.pause = 0f;
            reckless = a;
            return true;
        }
        return false;
    }

    void Update()
    {
        if (paused) return;
        float dt = Time.deltaTime;
        hitCooldown -= dt;
        Vector3 playerPos = player != null ? player.position : Vector3.one * 9999f;
        if (dt > 0f)
        {
            Vector3 v = Flat(playerPos - lastPlayerPos) / dt;
            playerVelocity = v.sqrMagnitude < 30f * 30f ? Vector3.Lerp(playerVelocity, v, Mathf.Min(1f, 8f * dt)) : Vector3.zero;   // ignore teleports
        }
        lastPlayerPos = playerPos;
        foreach (var a in agents)
        {
            if (a.bike) UpdateRider(a, dt, playerPos);
            else UpdateWalker(a, dt, playerPos);
        }
    }

    void UpdateWalker(Agent a, float dt, Vector3 playerPos)
    {
        UpdateUmbrella(a);
        if (a.pause > 0f)
        {
            a.pause -= dt;
            a.speed = Mathf.MoveTowards(a.speed, 0f, 3f * dt);
            if (a.bike == false) DodgeBikes(a, dt, playerPos);
            Animate(a, dt);
            return;
        }

        if (Steer(a, dt, 1.2f))
        {
            if (a.shopper)
            {
                // look at the shop window (they face the shop side of the street), then wander on
                a.pause = UnityEngine.Random.value < 0.7f ? UnityEngine.Random.Range(2f, 8f) : 0f;
                if (a.pause > 0f) a.root.rotation = Quaternion.LookRotation(new Vector3(Mathf.Sign(a.root.position.x), 0f, 0f));
                a.goal = world.RandomStreetPoint(a.root.position);
            }
            else
            {
                // arrived: chat / look at the phone for a bit, then pick somewhere new
                a.pause = UnityEngine.Random.value < 0.5f ? UnityEngine.Random.Range(1f, 5f) : 0f;
                a.goal = world.RandomPathPoint();
            }
            a.repath = 0f;
        }

        DodgeBikes(a, dt, playerPos);
        KeepApart(a, dt);

        // step aside for the player
        Vector3 away = Flat(a.root.position - playerPos);
        if (away.sqrMagnitude < 1.4f * 1.4f && away.sqrMagnitude > 0.0001f)
            a.root.position += away.normalized * (1.4f - away.magnitude) * Mathf.Min(1f, 6f * dt);

        a.speed = Mathf.MoveTowards(a.speed, a.cruise, 2f * dt);
        Animate(a, dt);
    }

    void UpdateRider(Agent a, float dt, Vector3 playerPos)
    {
        if (a.stopTimer > 0f)
        {
            // just bumped into someone: stand still for a moment
            a.stopTimer -= dt;
            a.speed = Mathf.MoveTowards(a.speed, 0f, 12f * dt);
            if (a.stopTimer <= 0f) a.goal = world.RandomRidePoint();
            SpinWheels(a, dt);
            return;
        }

        Vector3 toPlayer = Flat(playerPos - a.root.position);
        float ahead = Vector3.Dot(toPlayer, a.root.forward);
        float side = Vector3.Dot(toPlayer, a.root.right);
        bool inPath = ahead > 0f && ahead < 7f && Mathf.Abs(side) < 1.3f;

        float target = a.cruise;
        a.bellTimer -= dt;
        if (inPath && !a.distracted && a.bellTimer <= 0f && GameAudio.Instance != null)
        {
            // ding-ding: coming through
            GameAudio.Instance.PlayAt(Synth.Bell(), a.root.position + Vector3.up, 0.8f);
            a.bellTimer = 5f;
        }
        if (inPath && !a.distracted)
        {
            // an attentive rider slows down and swerves around you
            target = Mathf.Min(target, 2.5f);
            a.root.position += a.root.right * (side > 0f ? -1f : 1f) * 1.6f * dt;
        }
        float brake = 6f;
        if (YieldToOthers(a, dt, ref target)) brake = 9f;
        if (WaitAtBarrier(a, ref target)) brake = 10f;
        a.speed = Mathf.MoveTowards(a.speed, target, (target < a.speed ? brake : 2f) * dt);

        if (Steer(a, dt, 2.5f))
        {
            a.goal = world.RandomRidePoint();
            a.repath = 0f;
            if (a == reckless) { reckless = null; a.distracted = UnityEngine.Random.value < 0.3f; a.cruise = UnityEngine.Random.Range(4.2f, 5.6f); }
        }

        // collision with the player
        if (toPlayer.sqrMagnitude < 0.8f * 0.8f && a.speed > 1.5f && hitCooldown <= 0f)
        {
            hitCooldown = 8f;
            a.stopTimer = 3f;
            bool wasReckless = a == reckless;
            if (wasReckless) reckless = null;
            onHitPlayer?.Invoke(wasReckless);
        }
        SpinWheels(a, dt);
    }

    // Pedestrians who carry an umbrella hold it up while it rains (most do; a few just get wet).
    void UpdateUmbrella(Agent a)
    {
        bool show = raining && a.carriesUmbrella && a.rig != null;
        if (show && a.umbrella == null)
        {
            a.umbrella = new GameObject("Umbrella").transform;
            a.umbrella.SetParent(a.root, false);
            var shape = new GameObject("Shape").transform;
            shape.SetParent(a.umbrella, false);
            shape.gameObject.AddComponent<CampusUmbrella>().SetFabricColor(UmbrellaColors[UnityEngine.Random.Range(0, UmbrellaColors.Length)]);
            a.rig.heldUmbrella = a.umbrella;
        }
        if (a.umbrella != null && a.umbrella.gameObject.activeSelf != show) a.umbrella.gameObject.SetActive(show);
    }

    // Pedestrians don't walk through each other: two that get too close ease apart.
    void KeepApart(Agent w, float dt)
    {
        const float personal = 0.65f;
        Vector3 pos = w.root.position;
        Vector3 push = Vector3.zero;
        foreach (var o in agents)
        {
            if (o == w || o.bike) continue;
            Vector3 rel = Flat(pos - o.root.position);
            float d2 = rel.sqrMagnitude;
            if (d2 > personal * personal) continue;
            if (d2 < 0.0001f) rel = new Vector3(Mathf.Sin(pos.x * 37f), 0f, Mathf.Cos(pos.z * 37f));   // exactly on top: any direction
            float d = Mathf.Sqrt(d2);
            push += rel.normalized * (personal - d);
        }
        if (push.sqrMagnitude > 0f) w.root.position += Vector3.ClampMagnitude(push, 0.5f) * Mathf.Min(1f, 5f * dt);
    }

    // A rider slows behind whoever is in its lane (pedestrian or another bike) and eases around them;
    // two bikes meeting head-on both keep to their right. Returns true when it is braking for someone.
    bool YieldToOthers(Agent a, float dt, ref float target)
    {
        Vector3 pos = a.root.position;
        Vector3 fwd = Flat(a.root.forward).normalized;
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
        bool braking = false;
        float swerve = 0f;
        foreach (var o in agents)
        {
            if (o == a) continue;
            Vector3 rel = Flat(o.root.position - pos);
            float ahead = Vector3.Dot(rel, fwd);
            if (ahead < -0.2f || ahead > 6f) continue;
            float side = Vector3.Dot(rel, right);
            float lane = o.bike ? 1.3f : 1.0f;
            if (Mathf.Abs(side) > lane) continue;

            bool headOn = o.bike && Vector3.Dot(Flat(o.root.forward).normalized, fwd) < -0.5f;
            // keep a gap: the closer they are, the slower we go (a bike ahead going our way sets our pace)
            float gap = Mathf.Max(0f, ahead - 1.6f);
            float safe = Mathf.Sqrt(2f * 5f * gap);
            if (o.bike && !headOn) safe = Mathf.Max(safe, Mathf.Min(o.speed, a.cruise) * Mathf.Clamp01(gap / 2f));
            if (safe < target) { target = safe; braking = true; }
            // steer around: to the right of a bike coming the other way, otherwise to whichever side is open
            float dir = headOn ? 1f : (side > 0f ? -1f : 1f);
            swerve += dir * (1f - Mathf.Abs(side) / lane) * (1f - Mathf.Max(0f, ahead) / 6f);
        }
        if (swerve != 0f) a.root.position += right * Mathf.Clamp(swerve, -1f, 1f) * 1.4f * dt;
        return braking;
    }

    // A pedestrian in the way of an e-bike (a rider or the player riding fast) hurries to the side.
    void DodgeBikes(Agent w, float dt, Vector3 playerPos)
    {
        Vector3 pos = w.root.position;
        Vector3 push = Vector3.zero;
        foreach (var b in agents)
        {
            if (!b.bike || b.speed < 1f) continue;
            push += DodgeFrom(pos, b.root.position, b.root.forward, b.speed);
        }
        float playerSpeed = playerVelocity.magnitude;
        if (playerSpeed > 5.5f)   // faster than running (4.8 m/s): the player is on an e-bike
            push += DodgeFrom(pos, playerPos, playerVelocity / playerSpeed, playerSpeed);
        if (push.sqrMagnitude < 0.0001f) return;

        // a quick side-step out of the way
        w.root.position += Vector3.ClampMagnitude(push, 1f) * 2.6f * dt;
        w.pause = 0f;
        w.speed = Mathf.Max(w.speed, 1.2f);
    }

    // Sideways push away from a bike's path: strongest when the bike is close and heading straight at you.
    static Vector3 DodgeFrom(Vector3 walker, Vector3 bike, Vector3 forward, float speed)
    {
        Vector3 rel = Flat(walker - bike);
        forward = Flat(forward).normalized;
        float ahead = Vector3.Dot(rel, forward);
        float look = Mathf.Clamp(speed * 1.4f, 3f, 9f);   // faster bikes are noticed from further away
        if (ahead < -0.3f || ahead > look) return Vector3.zero;
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);
        float side = Vector3.Dot(rel, right);
        const float clear = 1.5f;
        if (Mathf.Abs(side) > clear) return Vector3.zero;
        float dir = Mathf.Abs(side) < 0.05f ? (Mathf.Sin(walker.x * 12.9f + walker.z * 7.3f) > 0f ? 1f : -1f) : Mathf.Sign(side);
        float urgency = (1f - Mathf.Abs(side) / clear) * (1f - Mathf.Max(0f, ahead) / look);
        return right * dir * Mathf.Clamp01(urgency * 2f);
    }

    // Riders heading through the guardhouse barrier stop at the line and wait for the arms to lift.
    bool WaitAtBarrier(Agent a, ref float target)
    {
        var barrier = world != null ? world.GateBarrier : null;
        if (barrier == null) return false;
        bool inSpan;
        float d = barrier.DistanceToLine(a.root.position, out inSpan);
        if (!inSpan || Mathf.Abs(d) > 7f) return false;
        float heading = Flat(a.root.forward).normalized.z;
        bool approaching = d * heading < 0f && Mathf.Abs(heading) > 0.3f;
        if (!approaching) return false;
        barrier.RequestOpen();
        if (barrier.IsOpen) return false;
        float gap = Mathf.Abs(d) - 1.3f;   // stop with the front wheel just short of the arm
        if (gap <= 0.05f) { target = 0f; a.speed = 0f; return true; }
        target = Mathf.Min(target, Mathf.Sqrt(2f * 8f * gap));
        return true;
    }

    // Moves the agent toward its goal around buildings. Returns true when it arrived.
    bool Steer(Agent a, float dt, float arriveRadius)
    {
        Vector3 pos = a.root.position;
        a.repath -= dt;
        if (a.repath <= 0f || Flat(a.step - pos).sqrMagnitude < 0.5f)
        {
            a.step = world.CrowdStep(pos, a.goal);
            a.repath = 1.5f;
        }
        if (Flat(a.goal - pos).sqrMagnitude < arriveRadius * arriveRadius) return true;

        Vector3 dir = Flat(a.step - pos);
        if (dir.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(dir.normalized);
            a.root.rotation = Quaternion.RotateTowards(a.root.rotation, look, (a.bike ? 110f : 260f) * dt);
            // walk the way you are facing (bikes can't strafe)
            pos += a.root.forward * a.speed * dt;
        }

        // follow the ground (bridges, kerbs)
        a.groundTimer -= dt;
        if (a.groundTimer <= 0f)
        {
            a.groundTimer = 0.25f;
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(pos.x, pos.y + 3f, pos.z), Vector3.down, out hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                a.ground = hit.point.y;
        }
        pos.y = Mathf.Lerp(pos.y, a.ground, Mathf.Min(1f, 10f * dt));
        a.root.position = pos;
        return false;
    }

    static void Animate(Agent a, float dt)
    {
        if (a.rig != null) a.rig.Locomote(Mathf.Clamp01(a.speed / 0.4f), a.speed);
    }

    static void SpinWheels(Agent a, float dt)
    {
        if (a.wheels == null) return;
        foreach (var w in a.wheels)
            if (w != null) w.Rotate(Vector3.right, a.speed / 0.33f * Mathf.Rad2Deg * dt, Space.Self);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}

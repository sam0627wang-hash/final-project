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
        public Transform[] wheels;
        public Vector3 goal, step;
        public float cruise, speed, pause, repath, groundTimer, ground, stopTimer, bellTimer;
    }

    public Action<bool> onHitPlayer;   // true when it was a "reckless rider" sent at you
    public bool paused;                // e.g. while an event card is open

    CampusWorld world;
    Transform player;
    readonly List<Agent> agents = new List<Agent>();
    float hitCooldown;
    Agent reckless;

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
        var a = new Agent();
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
        foreach (var a in agents)
        {
            if (a.bike) UpdateRider(a, dt, playerPos);
            else UpdateWalker(a, dt, playerPos);
        }
    }

    void UpdateWalker(Agent a, float dt, Vector3 playerPos)
    {
        if (a.pause > 0f)
        {
            a.pause -= dt;
            a.speed = Mathf.MoveTowards(a.speed, 0f, 3f * dt);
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
        a.speed = Mathf.MoveTowards(a.speed, target, (target < a.speed ? 6f : 2f) * dt);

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

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

// A complete 8-ball pool minigame played against Kai, the pool shark.
//
//  - Own ball physics (rolling friction, ball-to-ball collisions, cushions, pocket jaws)
//  - Mouse aiming with a guide line (ghost ball, object ball path, cue ball path)
//  - Hold the left mouse button to charge, release to shoot. Right click cancels.
//  - Left / Right arrows: fine aim (hold Shift for extra fine).
//  - W / S: follow / draw.  A / D: left / right english (side spin, changes how the cue ball comes off a cushion).
//  - V: switch between overhead view and cue view.
//  - Rules: break, open table, solids / stripes, fouls (scratch, no hit, wrong ball first),
//    ball in hand after a foul, 8 ball last.
//
// The whole room is built in code somewhere far away from the campus and removed afterwards.
public class PoolGame : MonoBehaviour
{
    // ------------------------------------------------------------------ constants

    static readonly Vector3 Origin = new Vector3(400f, 0f, 400f);
    const float L = 2.54f;           // playing surface length (9 ft table)
    const float W = 1.27f;           // playing surface width
    const float R = 0.028575f;       // ball radius
    const float TableH = 0.80f;      // cloth height
    const float CornerMouth = 0.075f;
    const float SideMouth = 0.055f;
    const float CornerPocketR = 0.06f;
    const float SidePocketR = 0.05f;
    const float MinSpeed = 0.3f;
    const float MaxSpeed = 8.5f;     // a hard break is ~8-11 m/s in real life
    const float PowerCurve = 1.6f;   // more control at low power

    // physics constants (real-world values)
    const float Gravity = 9.81f;
    const float SlideFriction = 0.2f;    // ball sliding on cloth
    const float RollFriction = 0.011f;   // ball rolling on cloth
    const float SpinFriction = 0.6f;     // how fast side spin (english) dies, 1/s
    const float BallRestitution = 0.94f;
    const float MaxStep = 1f / 480f;

    static readonly Color[] BallColors =
    {
        Color.white,
        new Color(1f, 0.82f, 0.1f),   // 1 yellow
        new Color(0.1f, 0.25f, 0.85f),// 2 blue
        new Color(0.9f, 0.12f, 0.1f), // 3 red
        new Color(0.45f, 0.15f, 0.6f),// 4 purple
        new Color(1f, 0.5f, 0.05f),   // 5 orange
        new Color(0.05f, 0.55f, 0.25f),// 6 green
        new Color(0.5f, 0.1f, 0.1f),  // 7 maroon
        new Color(0.05f, 0.05f, 0.05f)// 8 black
    };

    static Color ColorOf(int n) { return n <= 8 ? BallColors[n] : BallColors[n - 8]; }
    static int GroupOf(int n) { return n >= 1 && n <= 7 ? 1 : (n >= 9 && n <= 15 ? 2 : 0); }
    static string GroupName(int g) { return g == 1 ? "Solids" : g == 2 ? "Stripes" : "Open"; }

    class Ball
    {
        public int n;
        public Vector2 p, v;   // position and velocity on the table
        public Vector2 w;      // "rolling velocity" of the spin: the speed the ball would roll at with its current spin.
                               // w == v means pure rolling, w == 0 means pure sliding (stun), w opposite v = draw
        public Vector2 turned; // distance the surface turned since the last visual update (for the rolling animation)
        public bool down;
        public Transform t;
    }

    // the 12 jaw points at the edges of the pocket openings
    readonly List<Vector2> jaws = new List<Vector2>();

    enum Phase { Placing, Aiming, Charging, Rolling, AiThinking, GameOver }

    // ------------------------------------------------------------------ state

    Camera cam;
    Vector3 savedCamPos;
    Quaternion savedCamRot;
    float savedNear, savedFov;
    bool savedFog;
    Color savedAmbient;

    int totalGames;
    int gameIndex;               // 0-based
    readonly List<bool> results = new List<bool>();
    Action<List<bool>> onDone;
    string playerName;
    PlayerAppearance playerAppearance;

    GameObject root;
    readonly List<Ball> balls = new List<Ball>();
    Ball cue;
    readonly Vector2[] pockets = new Vector2[6];
    readonly float[] pocketR = new float[6];

    Phase phase;
    int shooter;                 // 0 = player, 1 = Kai
    readonly int[] group = new int[2];
    bool breakShot;
    bool ballInHand;
    bool kitchenOnly;            // ball in hand behind the head string (break)
    float aimAngle;              // radians, table space
    float power;
    float chargeTime;
    float spin;                  // -1 draw ... +1 follow
    float side;                  // -1 left english ... +1 right english
    float rollingSide;           // side spin left on the cue ball while it rolls
    bool overheadView = true;
    Vector2 lastMouse;

    // current shot
    int firstHit;
    readonly List<int> pocketedThisShot = new List<int>();
    bool cueDownThisShot;
    Vector2 shotDir;
    bool onEightAtStart;
    float rollTime;

    // visuals
    Transform cueStick;
    LineRenderer aimLine, objectLine, cueLine, ghostRing;
    Light tableLight;
    AudioSource audioSrc;
    AudioClip clackClip, pocketClip, cueClip, railClip;
    float lastClack;

    // UI
    Canvas canvas;
    TMP_Text scoreText, turnText, messageText, helpText, trayText;
    Image powerFill, spinDot;
    GameObject powerRoot, spinRoot, resultPanel;
    TMP_Text resultTitle, resultBody;
    Button resultButton, concedeButton;
    TMP_Text resultButtonLabel;
    Coroutine messageRoutine;

    // ------------------------------------------------------------------ create / finish

    public static PoolGame Create(Camera cam, int games, string playerName, PlayerAppearance appearance, Action<List<bool>> onDone)
    {
        var go = new GameObject("PoolGame");
        var g = go.AddComponent<PoolGame>();
        g.cam = cam;
        g.totalGames = Mathf.Max(1, games);
        g.playerName = playerName;
        g.playerAppearance = appearance;
        g.onDone = onDone;
        g.Begin();
        return g;
    }

    void Begin()
    {
        savedCamPos = cam.transform.position;
        savedCamRot = cam.transform.rotation;
        savedNear = cam.nearClipPlane;
        savedFov = cam.fieldOfView;
        savedFog = RenderSettings.fog;
        savedAmbient = RenderSettings.ambientLight;

        cam.nearClipPlane = 0.03f;
        cam.fieldOfView = 50f;
        RenderSettings.fog = false;
        RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.38f);

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        MakeSounds();

        BuildRoom();
        BuildTable();
        BuildCueAndGuides();
        BuildUI();

        // jump straight to the overhead view
        Vector3 center = World(Vector2.zero, 0f);
        cam.transform.position = center + new Vector3(0f, 2.35f, -1.05f);
        cam.transform.rotation = Quaternion.LookRotation(center + new Vector3(0f, 0f, -0.08f) - cam.transform.position);

        gameIndex = 0;
        results.Clear();
        StartGame(0);
    }

    void Finish()
    {
        cam.transform.position = savedCamPos;
        cam.transform.rotation = savedCamRot;
        cam.nearClipPlane = savedNear;
        cam.fieldOfView = savedFov;
        RenderSettings.fog = savedFog;
        RenderSettings.ambientLight = savedAmbient;

        if (root != null) Destroy(root);
        if (canvas != null) Destroy(canvas.gameObject);
        var cb = onDone;
        var res = new List<bool>(results);
        Destroy(gameObject);
        if (cb != null) cb(res);
    }

    // ------------------------------------------------------------------ coordinates

    static Vector3 World(Vector2 p, float height = R)
    {
        return Origin + new Vector3(p.x, TableH + height, p.y);
    }

    static Vector3 Dir3(Vector2 d) { return new Vector3(d.x, 0f, d.y); }

    static Vector2 FromAngle(float a) { return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

    // ------------------------------------------------------------------ building

    void BuildRoom()
    {
        root = new GameObject("PoolRoom");
        root.transform.position = Origin;
        var t = root.transform;

        Color wood = new Color(0.32f, 0.2f, 0.12f);
        Color wall = new Color(0.55f, 0.18f, 0.16f);
        CampusWorld.Prim(PrimitiveType.Cube, "Floor", t, new Vector3(0, -0.05f, 0), new Vector3(9f, 0.1f, 7f), new Color(0.25f, 0.17f, 0.12f), false);
        CampusWorld.Prim(PrimitiveType.Cube, "WallN", t, new Vector3(0, 1.6f, 3.5f), new Vector3(9f, 3.2f, 0.2f), wall, false);
        CampusWorld.Prim(PrimitiveType.Cube, "WallS", t, new Vector3(0, 1.6f, -3.5f), new Vector3(9f, 3.2f, 0.2f), wall, false);
        CampusWorld.Prim(PrimitiveType.Cube, "WallE", t, new Vector3(4.5f, 1.6f, 0), new Vector3(0.2f, 3.2f, 7f), wall, false);
        CampusWorld.Prim(PrimitiveType.Cube, "WallW", t, new Vector3(-4.5f, 1.6f, 0), new Vector3(0.2f, 3.2f, 7f), wall, false);
        CampusWorld.Prim(PrimitiveType.Cube, "Ceiling", t, new Vector3(0, 3.25f, 0), new Vector3(9f, 0.1f, 7f), new Color(0.15f, 0.12f, 0.1f), false);
        CampusWorld.Prim(PrimitiveType.Cube, "Wainscot", t, new Vector3(0, 0.5f, 3.38f), new Vector3(9f, 1f, 0.05f), wood, false);

        // bar counter, stools, cue rack and posters
        CampusWorld.Prim(PrimitiveType.Cube, "Bar", t, new Vector3(-3.6f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 4f), wood, false);
        CampusWorld.Prim(PrimitiveType.Cube, "BarTop", t, new Vector3(-3.6f, 1.12f, 0f), new Vector3(0.8f, 0.05f, 4.1f), new Color(0.15f, 0.1f, 0.08f), false);
        for (int i = 0; i < 3; i++)
        {
            float z = -1.2f + i * 1.2f;
            CampusWorld.Prim(PrimitiveType.Cylinder, "StoolLeg", t, new Vector3(-2.9f, 0.35f, z), new Vector3(0.06f, 0.35f, 0.06f), new Color(0.2f, 0.2f, 0.2f), false);
            CampusWorld.Prim(PrimitiveType.Cylinder, "StoolSeat", t, new Vector3(-2.9f, 0.72f, z), new Vector3(0.38f, 0.04f, 0.38f), new Color(0.6f, 0.1f, 0.1f), false);
        }
        for (int i = 0; i < 6; i++)
            CampusWorld.Prim(PrimitiveType.Cylinder, "RackCue", t, new Vector3(1.2f + i * 0.12f, 1.3f, 3.35f), new Vector3(0.025f, 0.72f, 0.025f), new Color(0.85f, 0.7f, 0.45f), false);
        CampusWorld.Prim(PrimitiveType.Cube, "Rack", t, new Vector3(1.5f, 0.6f, 3.33f), new Vector3(0.9f, 0.08f, 0.12f), wood, false);
        Color[] posters = { new Color(0.95f, 0.8f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.9f, 0.9f, 0.85f) };
        for (int i = 0; i < 3; i++)
            CampusWorld.Prim(PrimitiveType.Cube, "Poster", t, new Vector3(-1.8f + i * 1.3f, 2f, 3.38f), new Vector3(0.8f, 1.05f, 0.03f), posters[i], false);
        var sign = CampusWorld.Label3D(t, Origin + new Vector3(0f, 2.75f, 3.3f), "KAI'S BILLIARDS", 9f, new Color(1f, 0.6f, 0.2f));
        sign.GetComponent<Billboard>().enabled = false;
        Destroy(sign.GetComponent<Billboard>());
        sign.transform.rotation = Quaternion.Euler(0f, 0f, 0f);

        // the lamp above the table
        CampusWorld.Prim(PrimitiveType.Cube, "LampShade", t, new Vector3(0, 2.45f, 0), new Vector3(1.6f, 0.12f, 0.5f), new Color(0.05f, 0.3f, 0.15f), false);
        CampusWorld.Prim(PrimitiveType.Cube, "LampGlow", t, new Vector3(0, 2.385f, 0), new Vector3(1.5f, 0.01f, 0.4f), new Color(1f, 0.95f, 0.8f), false, true);
        CampusWorld.Prim(PrimitiveType.Cylinder, "LampCord", t, new Vector3(0, 2.85f, 0), new Vector3(0.02f, 0.35f, 0.02f), Color.black, false);
        var lightGo = new GameObject("TableLight");
        lightGo.transform.SetParent(t, false);
        lightGo.transform.localPosition = new Vector3(0, 2.35f, 0);
        lightGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        tableLight = lightGo.AddComponent<Light>();
        tableLight.type = LightType.Spot;
        tableLight.spotAngle = 95f;
        tableLight.range = 4.5f;
        tableLight.intensity = 8f;
        tableLight.color = new Color(1f, 0.95f, 0.85f);
        tableLight.shadows = LightShadows.Soft;

        var fill = new GameObject("RoomLight").AddComponent<Light>();
        fill.transform.SetParent(t, false);
        fill.transform.localPosition = new Vector3(-2.5f, 2.8f, -1f);
        fill.type = LightType.Point;
        fill.range = 8f;
        fill.intensity = 1.2f;
        fill.color = new Color(1f, 0.8f, 0.6f);

        // Kai and you, standing by the table
        var kai = new GameObject("Kai").transform;
        kai.SetParent(t, false);
        kai.localPosition = new Vector3(0.4f, 0f, W / 2f + 1.0f);
        kai.localRotation = Quaternion.Euler(0f, 180f, 0f);
        // the pool shark: all black, gray hair under a black cap, broad shoulders, no school bag
        CampusWorld.BuildPerson(kai, new PlayerAppearance(skin: 3, hairStyle: 0, hairColor: 5, shirt: 7, pants: 1, body: 2, accessory: 2), false);
        var kaiCue = CampusWorld.Prim(PrimitiveType.Cylinder, "KaiCue", kai, new Vector3(0.45f, 0.75f, 0.1f), new Vector3(0.025f, 0.72f, 0.025f), new Color(0.3f, 0.15f, 0.08f), false);
        kaiCue.transform.localRotation = Quaternion.Euler(0f, 0f, 8f);
        var kaiLabel = CampusWorld.Label3D(kai, kai.position + Vector3.up * 2.6f, "Kai  <size=70%>(Pool Shark)</size>", 3f, Color.white);
        kaiLabel.rectTransform.sizeDelta = new Vector2(12f, 2f);

        var you = new GameObject("You").transform;
        you.SetParent(t, false);
        you.localPosition = new Vector3(-0.6f, 0f, -(W / 2f + 1.0f));
        PlayerAppearance.Build(you, playerAppearance ?? new PlayerAppearance());
        var youLabel = CampusWorld.Label3D(you, you.position + Vector3.up * 2.6f, playerName, 3f, Color.white);
        youLabel.rectTransform.sizeDelta = new Vector2(12f, 2f);
    }

    void BuildTable()
    {
        var t = root.transform;
        Color cloth = new Color(0.05f, 0.42f, 0.22f);
        Color cushion = new Color(0.04f, 0.33f, 0.17f);
        Color rail = new Color(0.36f, 0.18f, 0.08f);

        Vector3 c = new Vector3(0, TableH, 0);
        CampusWorld.Prim(PrimitiveType.Cube, "Cloth", t, c + new Vector3(0, -0.02f, 0), new Vector3(L + 0.06f, 0.04f, W + 0.06f), cloth, false);
        CampusWorld.Prim(PrimitiveType.Cube, "Body", t, c + new Vector3(0, -0.17f, 0), new Vector3(L + 0.34f, 0.26f, W + 0.34f), new Color(0.28f, 0.14f, 0.06f), false);

        // wooden rails
        float railW = 0.15f;
        CampusWorld.Prim(PrimitiveType.Cube, "RailN", t, c + new Vector3(0, 0.015f, W / 2f + 0.02f + railW / 2f), new Vector3(L + 0.04f + 2 * railW, 0.07f, railW), rail, false);
        CampusWorld.Prim(PrimitiveType.Cube, "RailS", t, c + new Vector3(0, 0.015f, -(W / 2f + 0.02f + railW / 2f)), new Vector3(L + 0.04f + 2 * railW, 0.07f, railW), rail, false);
        CampusWorld.Prim(PrimitiveType.Cube, "RailE", t, c + new Vector3(L / 2f + 0.02f + railW / 2f, 0.015f, 0), new Vector3(railW, 0.07f, W + 0.04f), rail, false);
        CampusWorld.Prim(PrimitiveType.Cube, "RailW", t, c + new Vector3(-(L / 2f + 0.02f + railW / 2f), 0.015f, 0), new Vector3(railW, 0.07f, W + 0.04f), rail, false);

        // rubber cushions (with gaps at the pockets)
        float segLong = L / 2f - CornerMouth - SideMouth;
        float midA = -L / 2f + CornerMouth + segLong / 2f;
        foreach (float side in new[] { 1f, -1f })
        {
            CampusWorld.Prim(PrimitiveType.Cube, "Cushion", t, c + new Vector3(midA, 0.02f, side * (W / 2f + 0.02f)), new Vector3(segLong, 0.04f, 0.04f), cushion, false);
            CampusWorld.Prim(PrimitiveType.Cube, "Cushion", t, c + new Vector3(-midA, 0.02f, side * (W / 2f + 0.02f)), new Vector3(segLong, 0.04f, 0.04f), cushion, false);
            CampusWorld.Prim(PrimitiveType.Cube, "Cushion", t, c + new Vector3(side * (L / 2f + 0.02f), 0.02f, 0), new Vector3(0.04f, 0.04f, W - 2 * CornerMouth), cushion, false);
        }

        // pockets
        pockets[0] = new Vector2(-L / 2f, -W / 2f); pockets[1] = new Vector2(L / 2f, -W / 2f);
        pockets[2] = new Vector2(-L / 2f, W / 2f);  pockets[3] = new Vector2(L / 2f, W / 2f);
        pockets[4] = new Vector2(0f, -W / 2f - 0.012f); pockets[5] = new Vector2(0f, W / 2f + 0.012f);
        jaws.Clear();
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sy in new[] { -1f, 1f })
            {
                jaws.Add(new Vector2(sx * (L / 2f - CornerMouth), sy * W / 2f));   // corner pocket, long cushion end
                jaws.Add(new Vector2(sx * L / 2f, sy * (W / 2f - CornerMouth)));   // corner pocket, short cushion end
                jaws.Add(new Vector2(sx * SideMouth, sy * W / 2f));                // side pocket
            }
        for (int i = 0; i < 6; i++)
        {
            pocketR[i] = i < 4 ? CornerPocketR : SidePocketR;
            Vector2 pv = pockets[i] + (i < 4 ? pockets[i].normalized * 0.012f : Vector2.zero);
            var hole = CampusWorld.Prim(PrimitiveType.Cylinder, "Pocket", t, Vector3.zero, new Vector3(pocketR[i] * 2.1f, 0.012f, pocketR[i] * 2.1f), new Color(0.02f, 0.02f, 0.02f), false);
            hole.transform.position = World(pv, 0.054f);
            var rim = CampusWorld.Prim(PrimitiveType.Cylinder, "PocketRim", t, Vector3.zero, new Vector3(pocketR[i] * 2.6f, 0.01f, pocketR[i] * 2.6f), new Color(0.6f, 0.5f, 0.25f), false);
            rim.transform.position = World(pv, 0.051f);
        }

        // diamonds (sights) on the rails
        Color pearl = new Color(0.95f, 0.93f, 0.85f);
        for (int i = 1; i < 8; i++)
        {
            if (i == 4) continue;
            float x = -L / 2f + L * i / 8f;
            CampusWorld.Prim(PrimitiveType.Cube, "Sight", t, c + new Vector3(x, 0.052f, W / 2f + 0.12f), new Vector3(0.018f, 0.004f, 0.018f), pearl, false, true);
            CampusWorld.Prim(PrimitiveType.Cube, "Sight", t, c + new Vector3(x, 0.052f, -(W / 2f + 0.12f)), new Vector3(0.018f, 0.004f, 0.018f), pearl, false, true);
        }
        for (int i = 1; i < 4; i++)
        {
            float z = -W / 2f + W * i / 4f;
            CampusWorld.Prim(PrimitiveType.Cube, "Sight", t, c + new Vector3(L / 2f + 0.12f, 0.052f, z), new Vector3(0.018f, 0.004f, 0.018f), pearl, false, true);
            CampusWorld.Prim(PrimitiveType.Cube, "Sight", t, c + new Vector3(-(L / 2f + 0.12f), 0.052f, z), new Vector3(0.018f, 0.004f, 0.018f), pearl, false, true);
        }

        // head string and foot spot
        CampusWorld.Prim(PrimitiveType.Cube, "HeadString", t, c + new Vector3(-L / 4f, 0.0005f, 0), new Vector3(0.003f, 0.001f, W), new Color(0.3f, 0.6f, 0.4f), false, true);
        CampusWorld.Prim(PrimitiveType.Cylinder, "FootSpot", t, c + new Vector3(L / 4f, 0.0008f, 0), new Vector3(0.015f, 0.0008f, 0.015f), pearl, false, true);

        // legs
        foreach (var lp in new[] { new Vector2(-1.1f, -0.5f), new Vector2(1.1f, -0.5f), new Vector2(-1.1f, 0.5f), new Vector2(1.1f, 0.5f), new Vector2(0f, -0.5f), new Vector2(0f, 0.5f) })
            CampusWorld.Prim(PrimitiveType.Cube, "Leg", t, new Vector3(lp.x, (TableH - 0.3f) / 2f, lp.y), new Vector3(0.16f, TableH - 0.3f, 0.16f), new Color(0.22f, 0.11f, 0.05f), false);

        // balls
        for (int n = 0; n <= 15; n++)
        {
            var b = new Ball { n = n };
            b.t = MakeBallVisual(n, t);
            balls.Add(b);
        }
        cue = balls[0];
    }

    Transform MakeBallVisual(int n, Transform parent)
    {
        // one smooth sphere per ball, with a generated texture (colour, stripe band, number circles)
        var go = CampusWorld.Prim(PrimitiveType.Sphere, "Ball" + n, parent, Vector3.zero, Vector3.one * 2f * R, Color.white, false);
        var mat = Mats.NewLit();
        mat.color = Color.white;
        mat.mainTexture = BallTexture(n);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.88f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.transform.rotation = Random.rotation;
        return go.transform;
    }

    // 5 x 7 pixel digits, top row first
    static readonly string[] Digits =
    {
        "01110100011001110101110011000101110", // 0
        "00100011000010000100001000010001110", // 1
        "01110100010000100010001000100011111", // 2
        "11111000100010000010000011000101110", // 3
        "00010001100101010010111110001000010", // 4
        "11111100001111000001000011000101110", // 5
        "00110010001000011110100011000101110", // 6
        "11111000010001000100010000100001000", // 7
        "01110100011000101110100011000101110", // 8
        "01110100011000101111000010001001100"  // 9
    };

    // Texture laid out the way Unity's sphere is mapped: u goes around, v goes from bottom to top.
    static Texture2D BallTexture(int n)
    {
        const int TW = 256, TH = 128;
        var px = new Color32[TW * TH];
        Color32 white = new Color32(250, 248, 240, 255);
        Color32 col = ColorOf(n);
        bool stripe = n >= 9;

        for (int y = 0; y < TH; y++)
        {
            float v = (y + 0.5f) / TH;
            for (int x = 0; x < TW; x++)
            {
                Color32 c;
                if (n == 0) c = white;
                else if (stripe) c = Mathf.Abs(v - 0.5f) < 0.19f ? col : white;
                else c = col;
                px[y * TW + x] = c;
            }
        }

        if (n == 0)
        {
            // the red dots on a practice cue ball
            Disc(px, TW, TH, TW / 4, TH / 2, 4, new Color32(200, 30, 30, 255));
            Disc(px, TW, TH, 3 * TW / 4, TH / 2, 4, new Color32(200, 30, 30, 255));
            Disc(px, TW, TH, TW / 2, TH / 2 + 30, 3, new Color32(200, 30, 30, 255));
            Disc(px, TW, TH, 0, TH / 2 - 30, 3, new Color32(200, 30, 30, 255));
        }
        else
        {
            // a white circle with the number, on both sides of the ball
            foreach (int cx in new[] { TW / 4, 3 * TW / 4 })
            {
                Disc(px, TW, TH, cx, TH / 2, 15, white);
                DrawNumber(px, TW, cx, TH / 2, n, new Color32(20, 20, 20, 255));
            }
        }

        var tex = new Texture2D(TW, TH, TextureFormat.RGBA32, true);
        tex.SetPixels32(px);
        tex.wrapModeU = TextureWrapMode.Repeat;
        tex.wrapModeV = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;
        tex.Apply(true);
        return tex;
    }

    static void Disc(Color32[] px, int tw, int th, int cx, int cy, int r, Color32 c)
    {
        for (int y = cy - r; y <= cy + r; y++)
        {
            if (y < 0 || y >= th) continue;
            for (int x = cx - r; x <= cx + r; x++)
            {
                int dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy > r * r) continue;
                int wx = ((x % tw) + tw) % tw;   // wrap around the ball
                px[y * tw + wx] = c;
            }
        }
    }

    static void DrawNumber(Color32[] px, int tw, int cx, int cy, int number, Color32 c)
    {
        string text = number.ToString();
        const int scale = 2, gw = 5, gh = 7, gap = 1;
        int width = text.Length * gw * scale + (text.Length - 1) * gap * scale;
        int x0 = cx - width / 2;
        int y0 = cy - gh * scale / 2;
        for (int i = 0; i < text.Length; i++)
        {
            string glyph = Digits[text[i] - '0'];
            int gx0 = x0 + i * (gw + gap) * scale;
            for (int row = 0; row < gh; row++)
            {
                for (int col = 0; col < gw; col++)
                {
                    if (glyph[row * gw + col] != '1') continue;
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                        {
                            int x = gx0 + col * scale + sx;
                            int y = y0 + (gh - 1 - row) * scale + sy;   // texture y goes up
                            px[y * tw + ((x % tw) + tw) % tw] = c;
                        }
                }
            }
        }
    }

    void BuildCueAndGuides()
    {
        var stick = new GameObject("CueStick").transform;
        stick.SetParent(root.transform, false);
        cueStick = stick;
        AddCuePart(stick, -0.005f, 0.01f, 0.0115f, new Color(0.2f, 0.45f, 0.9f));   // chalked tip
        AddCuePart(stick, -0.02f, 0.02f, 0.0125f, new Color(0.95f, 0.95f, 0.92f)); // ferrule
        AddCuePart(stick, -0.62f, 1.18f, 0.0135f, new Color(0.88f, 0.72f, 0.48f)); // shaft
        AddCuePart(stick, -1.31f, 0.2f, 0.0165f, new Color(0.15f, 0.08f, 0.05f));  // wrap
        AddCuePart(stick, -1.47f, 0.12f, 0.0175f, new Color(0.35f, 0.12f, 0.06f)); // butt

        aimLine = MakeLine("AimLine", new Color(1f, 1f, 1f), 0.0035f);
        objectLine = MakeLine("ObjectLine", new Color(1f, 0.9f, 0.3f), 0.003f);
        cueLine = MakeLine("CueLine", new Color(0.6f, 0.85f, 1f), 0.0025f);
        ghostRing = MakeLine("GhostRing", new Color(1f, 1f, 1f), 0.0025f);
        ghostRing.loop = true;
        ghostRing.positionCount = 24;
    }

    void AddCuePart(Transform parent, float centerZ, float length, float diameter, Color color)
    {
        var part = CampusWorld.Prim(PrimitiveType.Cylinder, "CuePart", parent, new Vector3(0, 0, centerZ), new Vector3(diameter, length / 2f, diameter), color, false);
        part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
    }

    LineRenderer MakeLine(string name, Color color, float width)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = Mats.Get(color, true);
        lr.widthMultiplier = width;
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;
        return lr;
    }

    // ------------------------------------------------------------------ game flow

    void StartGame(int index)
    {
        gameIndex = index;
        group[0] = group[1] = 0;
        RackBalls();
        shooter = index % 2;   // you break first, then alternate
        breakShot = true;
        ballInHand = true;
        kitchenOnly = true;
        spin = 0f;
        side = 0f;
        resultPanel.SetActive(false);
        cue.p = new Vector2(-L / 4f, 0f);
        aimAngle = 0f;
        RefreshHud();
        if (shooter == 1) ShowMessage("Game " + (index + 1) + ": Kai breaks.");
        BeginTurn();
    }

    void RackBalls()
    {
        foreach (var b in balls) { b.down = false; b.v = Vector2.zero; b.w = Vector2.zero; b.turned = Vector2.zero; b.t.gameObject.SetActive(true); }

        // standard rack: 8 in the middle, one solid and one stripe in the back corners
        var order = new List<int> { 1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15 };
        for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int tmp = order[i]; order[i] = order[j]; order[j] = tmp; }
        int solidCorner = order.Find(x => x <= 7); order.Remove(solidCorner);
        int stripeCorner = order.Find(x => x >= 9); order.Remove(stripeCorner);

        float dx = R * 2f * 0.866f + 0.0004f;
        Vector2 apex = new Vector2(L / 4f, 0f);
        int k = 0;
        for (int row = 0; row < 5; row++)
        {
            for (int col = 0; col <= row; col++)
            {
                Vector2 pos = apex + new Vector2(row * dx, (col - row / 2f) * (2f * R + 0.0004f));
                int n;
                if (row == 2 && col == 1) n = 8;
                else if (row == 4 && col == 0) n = solidCorner;
                else if (row == 4 && col == 4) n = stripeCorner;
                else n = order[k++];
                balls[n].p = pos + new Vector2(Random.Range(-0.0003f, 0.0003f), Random.Range(-0.0003f, 0.0003f));
            }
        }
        cue.p = new Vector2(-L / 4f, 0f);
        SyncVisuals(0f);
    }

    void BeginTurn()
    {
        RefreshHud();
        onEightAtStart = group[shooter] != 0 && Remaining(group[shooter]) == 0;

        if (shooter == 0)
        {
            phase = ballInHand ? Phase.Placing : Phase.Aiming;
            power = 0f;
            if (ballInHand && kitchenOnly) ShowMessage("Your break! Place the cue ball behind the line, then click.");
        }
        else
        {
            phase = Phase.AiThinking;
            StartCoroutine(AiTurn());
        }
    }

    int Remaining(int g)
    {
        int count = 0;
        foreach (var b in balls) if (!b.down && GroupOf(b.n) == g) count++;
        return count;
    }

    void Shoot(float angle, float pow, float spinValue, float sideValue)
    {
        shotDir = FromAngle(angle);
        side = sideValue;
        rollingSide = sideValue;
        float speed = PowerToSpeed(pow);
        cue.v = shotDir * speed;
        // hitting above / below centre puts top / back spin on the ball.
        // For a solid ball struck at height h: spin speed = 2.5 * v * h / R. The tip can go 0.5 R off centre.
        cue.w = shotDir * speed * 2.5f * (spinValue * 0.5f);
        spin = spinValue;
        firstHit = -1;
        pocketedThisShot.Clear();
        cueDownThisShot = false;
        rollTime = 0f;
        ballInHand = false;
        kitchenOnly = false;
        phase = Phase.Rolling;
        PlaySound(cueClip, 0.3f + 0.7f * pow);
        SetGuidesVisible(false);
        StartCoroutine(CueStrikeAnimation(pow));
    }

    IEnumerator CueStrikeAnimation(float pow)
    {
        float t = 0f;
        while (t < 0.12f && cueStick != null)
        {
            t += Time.deltaTime;
            yield return null;
        }
        if (cueStick != null) cueStick.gameObject.SetActive(false);
    }

    // Called when every ball has stopped
    void ResolveShot()
    {
        bool foul = false;
        string msg = "";
        int me = shooter, other = 1 - shooter;
        string who = me == 0 ? "You" : "Kai";
        bool eightDown = pocketedThisShot.Contains(8);

        if (cueDownThisShot) { foul = true; msg = "Scratch! The cue ball went in."; }
        else if (firstHit < 0) { foul = true; msg = "Foul: no ball was hit."; }
        else if (!breakShot)
        {
            int g = group[me];
            if (g == 0 && firstHit == 8) { foul = true; msg = "Foul: the 8 ball can't be hit first."; }
            else if (g != 0 && onEightAtStart && firstHit != 8) { foul = true; msg = "Foul: you had to hit the 8 ball first."; }
            else if (g != 0 && !onEightAtStart && GroupOf(firstHit) != g) { foul = true; msg = "Foul: wrong ball hit first."; }
        }

        if (eightDown)
        {
            if (breakShot)
            {
                RespotEight();
                msg = "The 8 ball dropped on the break. It goes back on the spot.";
            }
            else
            {
                bool win = onEightAtStart && !foul;
                EndGame(win ? me : other, win ? who + " sank the 8 ball!" : who + (foul ? " fouled while sinking the 8 ball." : " sank the 8 ball too early."));
                return;
            }
        }

        // open table: the first ball pocketed (not on the break) decides the groups
        if (group[me] == 0 && !foul && !breakShot)
        {
            foreach (int n in pocketedThisShot)
            {
                int g = GroupOf(n);
                if (g != 0)
                {
                    group[me] = g;
                    group[other] = 3 - g;
                    msg = (me == 0 ? "You are " : "Kai is ") + GroupName(g) + ".";
                    break;
                }
            }
        }

        bool keepTurn = false;
        if (!foul)
        {
            foreach (int n in pocketedThisShot)
            {
                int g = GroupOf(n);
                if (g == 0) continue;
                if (breakShot || group[me] == 0 || g == group[me]) { keepTurn = true; break; }
            }
        }

        if (cueDownThisShot)
        {
            cue.down = false;
            cue.t.gameObject.SetActive(true);
            cue.p = new Vector2(-L / 4f, 0f);
        }

        breakShot = false;
        if (foul)
        {
            shooter = other;
            ballInHand = true;
            kitchenOnly = false;
            msg += other == 1 ? "  Kai gets ball in hand." : "  Ball in hand: move the cue ball and click to place it.";
        }
        else if (!keepTurn)
        {
            shooter = other;
        }

        if (msg == "") msg = keepTurn ? (me == 0 ? "Nice shot! Shoot again." : "Kai keeps going...") : (shooter == 0 ? "Your turn." : "Kai's turn.");
        ShowMessage(msg);
        BeginTurn();
    }

    void RespotEight()
    {
        var e = balls[8];
        e.down = false;
        e.v = Vector2.zero;
        e.t.gameObject.SetActive(true);
        Vector2 pos = new Vector2(L / 4f, 0f);
        while (Overlaps(pos, e)) pos.x += 2f * R + 0.001f;
        e.p = pos;
    }

    void EndGame(int winner, string reason)
    {
        phase = Phase.GameOver;
        results.Add(winner == 0);
        SetGuidesVisible(false);
        cueStick.gameObject.SetActive(false);
        powerRoot.SetActive(false);
        RefreshHud();

        resultTitle.text = winner == 0 ? "You win game " + (gameIndex + 1) + "!" : "Kai wins game " + (gameIndex + 1) + ".";
        int wins = 0; foreach (var r in results) if (r) wins++;
        resultBody.text = reason + "\n\nScore:  You " + wins + "  -  " + (results.Count - wins) + "  Kai";
        bool more = gameIndex + 1 < totalGames;
        resultButtonLabel.text = more ? "Next game (" + (gameIndex + 2) + "/" + totalGames + ")" : "Back to campus";
        resultButton.onClick.RemoveAllListeners();
        resultButton.onClick.AddListener(() =>
        {
            if (more) StartGame(gameIndex + 1);
            else Finish();
        });
        resultPanel.SetActive(true);
    }

    void Concede()
    {
        if (phase == Phase.GameOver || phase == Phase.Rolling || shooter != 0) return;
        EndGame(1, "You conceded. Kai smirks and racks up again.");
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        var mouse = Mouse.current;
        var kb = Keyboard.current;

        if (kb != null && kb.vKey.wasPressedThisFrame) overheadView = !overheadView;

        switch (phase)
        {
            case Phase.Placing: UpdatePlacing(mouse); break;
            case Phase.Aiming:
            case Phase.Charging: UpdateAiming(mouse, kb); break;
            case Phase.Rolling: UpdateRolling(); break;
        }

        UpdateCueStick();
        UpdateGuides();
        UpdateCamera();
        UpdatePowerUi();
    }

    bool PointerOverUi()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    bool MouseOnTable(Mouse mouse, out Vector2 point)
    {
        point = Vector2.zero;
        if (mouse == null) return false;
        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        var plane = new Plane(Vector3.up, World(Vector2.zero));
        float enter;
        if (!plane.Raycast(ray, out enter)) return false;
        Vector3 hit = ray.GetPoint(enter) - Origin;
        point = new Vector2(hit.x, hit.z);
        return true;
    }

    void UpdatePlacing(Mouse mouse)
    {
        Vector2 p;
        if (MouseOnTable(mouse, out p))
        {
            float maxX = kitchenOnly ? -L / 4f : L / 2f - R;
            p.x = Mathf.Clamp(p.x, -L / 2f + R, maxX);
            p.y = Mathf.Clamp(p.y, -W / 2f + R, W / 2f - R);
            if (!Overlaps(p, cue)) cue.p = p;
        }
        SyncVisuals(0f);

        if (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverUi())
        {
            phase = Phase.Aiming;
            if (mouse != null) lastMouse = mouse.position.ReadValue();
            AimAtNearestLegal();
            ShowMessage(breakShot ? "Aim and hold the left mouse button to break." : "Aim and hold the left mouse button to shoot.");
        }
    }

    void AimAtNearestLegal()
    {
        Ball best = null;
        float bestD = float.MaxValue;
        foreach (var b in LegalTargets(0))
        {
            float d = (b.p - cue.p).sqrMagnitude;
            if (d < bestD) { bestD = d; best = b; }
        }
        if (best != null)
        {
            Vector2 d = best.p - cue.p;
            aimAngle = Mathf.Atan2(d.y, d.x);
        }
    }

    void UpdateAiming(Mouse mouse, Keyboard kb)
    {
        if (mouse == null) return;
        Vector2 mpos = mouse.position.ReadValue();

        // coarse aim with the mouse (only when it moves, so fine aim with the keys sticks)
        if (phase == Phase.Aiming && (mpos - lastMouse).sqrMagnitude > 0.5f)
        {
            Vector2 p;
            if (MouseOnTable(mouse, out p))
            {
                Vector2 d = p - cue.p;
                if (overheadView && d.sqrMagnitude > 0.0004f) aimAngle = Mathf.Atan2(d.y, d.x);
                else if (!overheadView) aimAngle -= (mpos.x - lastMouse.x) * 0.0025f;
            }
            lastMouse = mpos;
        }

        // fine aim and spin
        if (kb != null)
        {
            float rate = (kb.leftShiftKey.isPressed ? 2f : 12f) * Mathf.Deg2Rad * Time.deltaTime;
            if (kb.leftArrowKey.isPressed) aimAngle += rate;
            if (kb.rightArrowKey.isPressed) aimAngle -= rate;
            float sp = Time.deltaTime * 1.5f;
            if (kb.wKey.isPressed) spin = Mathf.Clamp(spin + sp, -1f, 1f);
            if (kb.sKey.isPressed) spin = Mathf.Clamp(spin - sp, -1f, 1f);
            if (kb.dKey.isPressed) side = Mathf.Clamp(side + sp, -1f, 1f);
            if (kb.aKey.isPressed) side = Mathf.Clamp(side - sp, -1f, 1f);
            // keep the tip on the ball: the total offset can't go past the miscue limit
            Vector2 tipOffset = new Vector2(side, spin);
            if (tipOffset.magnitude > 1f) { tipOffset.Normalize(); side = tipOffset.x; spin = tipOffset.y; }
            if (kb.xKey.wasPressedThisFrame) { spin = 0f; side = 0f; }
        }

        if (phase == Phase.Aiming && mouse.leftButton.wasPressedThisFrame && !PointerOverUi())
        {
            phase = Phase.Charging;
            chargeTime = 0f;
        }
        else if (phase == Phase.Charging)
        {
            chargeTime += Time.deltaTime;
            power = Mathf.PingPong(chargeTime / 1.3f, 1f);   // goes up and down: release at the right moment
            if (mouse.rightButton.wasPressedThisFrame)
            {
                phase = Phase.Aiming;
                power = 0f;
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (power < 0.02f) { phase = Phase.Aiming; power = 0f; }
                else Shoot(aimAngle, power, spin, side);
            }
        }
    }

    static float PowerToSpeed(float pow)
    {
        return MinSpeed + (MaxSpeed - MinSpeed) * Mathf.Pow(Mathf.Clamp01(pow), PowerCurve);
    }

    static float SpeedToPower(float speed)
    {
        float k = Mathf.Clamp01((speed - MinSpeed) / (MaxSpeed - MinSpeed));
        return Mathf.Pow(k, 1f / PowerCurve);
    }

    void UpdateRolling()
    {
        float frame = Mathf.Min(Time.deltaTime, 0.05f);
        rollTime += Time.deltaTime;

        // adaptive sub-steps: no ball may move more than a fifth of its radius per step,
        // so even a hard break never lets balls sink into each other
        int guard = 0;
        while (frame > 0f && guard++ < 600)
        {
            float maxSpeed = 0.01f;
            foreach (var b in balls) if (!b.down) maxSpeed = Mathf.Max(maxSpeed, b.v.magnitude);
            float dt = Mathf.Min(MaxStep, 0.2f * R / maxSpeed, frame);
            Step(dt);
            frame -= dt;
        }
        SyncVisuals(Time.deltaTime);

        bool moving = false;
        foreach (var b in balls) if (!b.down && (b.v.sqrMagnitude > 0f || b.w.sqrMagnitude > 0f)) { moving = true; break; }
        if (!moving || rollTime > 30f)
        {
            foreach (var b in balls) { b.v = Vector2.zero; b.w = Vector2.zero; }
            ResolveShot();
        }
    }

    // ------------------------------------------------------------------ physics

    void Step(float dt)
    {
        int count = balls.Count;
        rollingSide *= Mathf.Exp(-SpinFriction * dt);

        // 1. friction: sliding until the spin catches up, then rolling
        for (int i = 0; i < count; i++)
        {
            var b = balls[i];
            if (b.down) continue;
            ApplyCloth(b, dt);
            b.p += b.v * dt;
            b.turned += b.w * dt;
        }

        // 2. ball to ball. Several passes, so a hit on a tight rack travels through every ball in the same step.
        for (int pass = 0; pass < 8; pass++)
        {
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                var a = balls[i];
                if (a.down) continue;
                for (int j = i + 1; j < count; j++)
                {
                    var b = balls[j];
                    if (b.down) continue;
                    if (Collide(a, b, pass == 0)) any = true;
                }
            }
            if (!any) break;
        }

        // 3. pockets, jaws and cushions
        for (int i = 0; i < count; i++)
        {
            var b = balls[i];
            if (b.down) continue;

            for (int k = 0; k < 6; k++)
            {
                if ((b.p - pockets[k]).sqrMagnitude < pocketR[k] * pocketR[k])
                {
                    Pocket(b, k);
                    break;
                }
            }
            if (b.down) continue;

            // the pointed ends of the cushions at each pocket: a ball that is slightly off rattles out
            foreach (var j in jaws)
            {
                Vector2 d = b.p - j;
                float distSq = d.sqrMagnitude;
                if (distSq >= R * R || distSq < 1e-12f) continue;
                float dist = Mathf.Sqrt(distSq);
                Vector2 n = d / dist;
                float vn = Vector2.Dot(b.v, n);
                if (vn < 0f)
                {
                    b.v -= n * vn * 1.55f;   // restitution 0.55: the jaws are soft rubber
                    b.w *= 0.8f;
                    if (-vn > 0.3f) PlaySound(railClip, Mathf.Clamp01(-vn / 3f) * 0.5f);
                }
                b.p = j + n * R;
            }

            bool inCornerY = Mathf.Abs(b.p.y) > W / 2f - CornerMouth;
            bool inCornerX = Mathf.Abs(b.p.x) > L / 2f - CornerMouth;
            bool inSideX = Mathf.Abs(b.p.x) < SideMouth;

            // end cushions
            if (!inCornerY || Mathf.Abs(b.p.x) > L / 2f + 0.02f)
            {
                if (b.p.x > L / 2f - R && b.v.x > 0f) { b.p.x = L / 2f - R; Bounce(b, new Vector2(-1f, 0f)); }
                else if (b.p.x < -L / 2f + R && b.v.x < 0f) { b.p.x = -L / 2f + R; Bounce(b, new Vector2(1f, 0f)); }
            }
            // long cushions
            if ((!inCornerX && !inSideX) || Mathf.Abs(b.p.y) > W / 2f + 0.02f)
            {
                if (b.p.y > W / 2f - R && b.v.y > 0f) { b.p.y = W / 2f - R; Bounce(b, new Vector2(0f, -1f)); }
                else if (b.p.y < -W / 2f + R && b.v.y < 0f) { b.p.y = -W / 2f + R; Bounce(b, new Vector2(0f, 1f)); }
            }

            // safety net: anything that escapes the table falls in the nearest pocket
            if (Mathf.Abs(b.p.x) > L / 2f + 0.1f || Mathf.Abs(b.p.y) > W / 2f + 0.1f)
                Pocket(b, NearestPocket(b.p));
        }
    }

    // Cloth friction for one ball.
    // Sliding: friction acts against the slip (v - w). It slows the ball by mu*g and turns the spin
    // towards rolling 2.5x as fast (solid sphere), so the slip shrinks at 3.5*mu*g.
    // Rolling: only the small rolling resistance is left.
    static void ApplyCloth(Ball b, float dt)
    {
        Vector2 slip = b.v - b.w;
        float slipSpeed = slip.magnitude;
        float slideRate = SlideFriction * Gravity;

        if (slipSpeed > 0.002f)
        {
            Vector2 dir = slip / slipSpeed;
            float needed = slipSpeed / (3.5f * slideRate);   // time until the ball starts rolling
            float t = Mathf.Min(dt, needed);
            b.v -= dir * slideRate * t;
            b.w += dir * slideRate * 2.5f * t;
            if (t < dt) { b.w = b.v; dt -= t; }               // started rolling during this step
            else return;
        }
        else
        {
            b.w = b.v;
        }

        float speed = b.v.magnitude;
        if (speed <= 0f) { b.w = Vector2.zero; return; }
        float dec = (RollFriction * Gravity + 0.04f * speed) * dt;   // a little extra drag at speed
        float ns = speed - dec;
        if (ns < 0.008f) { b.v = Vector2.zero; b.w = Vector2.zero; return; }
        b.v *= ns / speed;
        b.w = b.v;
    }

    // Returns true if the two balls were touching
    bool Collide(Ball a, Ball b, bool firstPass)
    {
        Vector2 d = b.p - a.p;
        float distSq = d.sqrMagnitude;
        float min = 2f * R;
        if (distSq >= min * min || distSq < 1e-12f) return false;

        float dist = Mathf.Sqrt(distSq);
        Vector2 n = d / dist;
        float rel = Vector2.Dot(a.v - b.v, n);
        if (rel > 0f)
        {
            // the balls are smooth, so only the speed along the line of centres is exchanged;
            // the spin (w) stays with each ball. That is what makes stun, follow and draw work.
            float imp = rel * (1f + BallRestitution) / 2f;
            a.v -= n * imp;
            b.v += n * imp;

            // a little cut-induced throw: the object ball is dragged slightly along with the cue ball
            Vector2 tangentRel = (a.v - b.v) - n * Vector2.Dot(a.v - b.v, n);
            float throwAmount = Mathf.Min(0.06f, 0.02f / Mathf.Max(0.3f, rel));
            a.v -= tangentRel * throwAmount * 0.5f;
            b.v += tangentRel * throwAmount * 0.5f;

            if (a == cue || b == cue)
            {
                Ball obj = a == cue ? b : a;
                // english throw: side spin pushes the object ball slightly the other way (up to ~2 degrees)
                if (Mathf.Abs(rollingSide) > 0.01f)
                    obj.v = Rotate(obj.v, rollingSide * 2f * Mathf.Deg2Rad);
                if (firstHit < 0) firstHit = obj.n;
            }
            if (firstPass && Time.time - lastClack > 0.02f)
            {
                PlaySound(clackClip, Mathf.Clamp01(rel / 4f));
                lastClack = Time.time;
            }
        }
        // push apart so they don't overlap
        float push = (min - dist) / 2f + 0.000005f;
        a.p -= n * push;
        b.p += n * push;
        return true;
    }

    // n = the cushion's normal, pointing back into the table
    void Bounce(Ball b, Vector2 n)
    {
        float speed = -Vector2.Dot(b.v, n);           // speed into the cushion
        Vector2 tangent = b.v + n * speed;            // speed along the cushion
        // hard hits squash the rubber more and lose more energy
        float e = Mathf.Clamp(0.86f - 0.045f * speed, 0.6f, 0.86f);
        b.v = n * speed * e + tangent * 0.95f;

        // the spin into the cushion is mostly killed; spin along the cushion is kept
        float wn = -Vector2.Dot(b.w, n);
        Vector2 wt = b.w + n * wn;
        b.w = n * wn * 0.2f + wt * 0.9f;

        // english: the spinning ball grabs the rubber and kicks sideways.
        // Right english kicks the ball to the right of its incoming direction, left english to the left.
        if (b == cue && Mathf.Abs(rollingSide) > 0.01f)
        {
            b.v += EnglishKick(n, rollingSide, speed);
            rollingSide *= 0.55f;
        }
        if (speed > 0.2f && Time.time - lastClack > 0.02f) { PlaySound(railClip, Mathf.Clamp01(speed / 4f) * 0.7f); lastClack = Time.time; }
    }

    // Sideways push from english when hitting a cushion with normal n at 'speed'
    static Vector2 EnglishKick(Vector2 n, float sideSpin, float speed)
    {
        Vector2 intoRail = -n;
        Vector2 rightOfTravel = new Vector2(intoRail.y, -intoRail.x);
        return rightOfTravel * sideSpin * speed * 0.45f;
    }

    static Vector2 Rotate(Vector2 v, float radians)
    {
        float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    int NearestPocket(Vector2 p)
    {
        int best = 0;
        float bestD = float.MaxValue;
        for (int k = 0; k < 6; k++)
        {
            float d = (p - pockets[k]).sqrMagnitude;
            if (d < bestD) { bestD = d; best = k; }
        }
        return best;
    }

    void Pocket(Ball b, int k)
    {
        b.down = true;
        b.v = Vector2.zero;
        b.w = Vector2.zero;
        if (b == cue) cueDownThisShot = true;
        else pocketedThisShot.Add(b.n);
        StartCoroutine(DropAnimation(b, pockets[k]));
        PlaySound(pocketClip, 0.8f);
        RefreshHud();
    }

    IEnumerator DropAnimation(Ball b, Vector2 pocket)
    {
        Vector3 start = b.t.position;
        Vector3 end = World(pocket, -0.06f);
        float t = 0f;
        while (t < 0.18f)
        {
            t += Time.deltaTime;
            b.t.position = Vector3.Lerp(start, end, t / 0.18f);
            yield return null;
        }
        if (b.down) b.t.gameObject.SetActive(false);
    }

    bool Overlaps(Vector2 p, Ball self)
    {
        foreach (var b in balls)
        {
            if (b == self || b.down) continue;
            if ((b.p - p).sqrMagnitude < (2f * R + 0.002f) * (2f * R + 0.002f)) return true;
        }
        return false;
    }

    void SyncVisuals(float dt)
    {
        foreach (var b in balls)
        {
            if (b.down) continue;
            // the ball turns with its spin, not its movement: a sliding (stun) ball doesn't rotate,
            // a drawn ball spins backwards while moving forwards
            Vector3 turned = Dir3(b.turned);
            float dist = turned.magnitude;
            if (dist > 1e-7f && dist < 0.5f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, turned / dist);
                b.t.rotation = Quaternion.AngleAxis(dist / R * Mathf.Rad2Deg, axis) * b.t.rotation;
            }
            if (b == cue && Mathf.Abs(rollingSide) > 0.01f && phase == Phase.Rolling)
                b.t.rotation = Quaternion.AngleAxis(-rollingSide * 900f * dt, Vector3.up) * b.t.rotation;   // english
            b.turned = Vector2.zero;
            b.t.position = World(b.p);
        }
    }

    // ------------------------------------------------------------------ aiming visuals

    void UpdateCueStick()
    {
        bool show = (phase == Phase.Aiming || phase == Phase.Charging || phase == Phase.AiThinking) && !cue.down;
        if (cueStick.gameObject.activeSelf != show) cueStick.gameObject.SetActive(show);
        if (!show) return;

        Vector2 d = FromAngle(aimAngle);
        float pull = 0.015f + power * 0.22f;
        Vector3 dir3 = Dir3(d);
        // the cue tip sits slightly above / below centre depending on the spin
        Vector3 right3 = Vector3.Cross(Vector3.up, dir3);
        Vector3 tip = World(cue.p) - dir3 * (R + pull) + Vector3.up * (spin * R * 0.5f) + right3 * (side * R * 0.5f);
        cueStick.position = tip;
        cueStick.rotation = Quaternion.LookRotation(dir3 + Vector3.down * 0.09f);
    }

    void SetGuidesVisible(bool on)
    {
        aimLine.enabled = on;
        objectLine.enabled = on;
        cueLine.enabled = on;
        ghostRing.enabled = on;
    }

    void UpdateGuides()
    {
        bool show = shooter == 0 && (phase == Phase.Aiming || phase == Phase.Charging);
        if (!show) { SetGuidesVisible(false); return; }

        Vector2 dir = FromAngle(aimAngle);
        Ball hitBall;
        Vector2 contact;
        float travel = CastCueBall(cue.p, dir, out hitBall, out contact);
        float h = R * 0.3f;

        aimLine.enabled = true;
        aimLine.SetPosition(0, World(cue.p, h));
        aimLine.SetPosition(1, World(contact, h));

        ghostRing.enabled = true;
        for (int i = 0; i < 24; i++)
        {
            float a = i / 24f * Mathf.PI * 2f;
            ghostRing.SetPosition(i, World(contact + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R, h));
        }

        if (hitBall != null)
        {
            Vector2 n = (hitBall.p - contact).normalized;
            objectLine.enabled = true;
            objectLine.SetPosition(0, World(hitBall.p, h));
            objectLine.SetPosition(1, World(hitBall.p + n * 0.35f, h));
            // the cue ball goes off at 90 degrees to the object ball (stun shot), bent by spin
            Vector2 tangent = dir - n * Vector2.Dot(dir, n);
            Vector2 cueOut = tangent + dir * spin * 0.6f * Mathf.Max(0.2f, Vector2.Dot(dir, n));
            cueLine.enabled = cueOut.sqrMagnitude > 0.0001f;
            if (cueLine.enabled)
            {
                cueLine.SetPosition(0, World(contact, h));
                cueLine.SetPosition(1, World(contact + cueOut.normalized * 0.22f * Mathf.Clamp01(cueOut.magnitude + 0.3f), h));
            }
            // red ring if this ball is not a legal target
            bool legal = LegalTargets(0).Contains(hitBall);
            ghostRing.sharedMaterial = Mats.Get(legal ? Color.white : new Color(1f, 0.3f, 0.3f), true);
        }
        else
        {
            ghostRing.sharedMaterial = Mats.Get(Color.white, true);
            // show the bounce off the cushion
            Vector2 n = Vector2.zero;
            if (contact.x >= L / 2f - R - 0.001f) n.x = -1f;
            else if (contact.x <= -L / 2f + R + 0.001f) n.x = 1f;
            if (contact.y >= W / 2f - R - 0.001f) n.y = -1f;
            else if (contact.y <= -W / 2f + R + 0.001f) n.y = 1f;
            Vector2 reflected = dir;
            if (n.x != 0f) reflected.x = -reflected.x * 0.76f;
            if (n.y != 0f) reflected.y = -reflected.y * 0.76f;
            if (n.sqrMagnitude > 0f) reflected += EnglishKick(n.normalized, side, Mathf.Abs(Vector2.Dot(dir, n.normalized)));
            reflected.Normalize();
            objectLine.enabled = false;
            cueLine.enabled = true;
            cueLine.SetPosition(0, World(contact, h));
            cueLine.SetPosition(1, World(contact + reflected * 0.25f, h));
        }
    }

    // Where would the cue ball first touch a ball or a cushion along 'dir'?
    float CastCueBall(Vector2 from, Vector2 dir, out Ball hit, out Vector2 contact)
    {
        hit = null;
        float best = float.MaxValue;

        foreach (var b in balls)
        {
            if (b == cue || b.down) continue;
            Vector2 m = from - b.p;
            float bq = Vector2.Dot(m, dir);
            float c = m.sqrMagnitude - 4f * R * R;
            float disc = bq * bq - c;
            if (disc < 0f) continue;
            float t = -bq - Mathf.Sqrt(disc);
            if (t > 0f && t < best) { best = t; hit = b; }
        }

        // cushions
        float tx = dir.x > 0 ? (L / 2f - R - from.x) / dir.x : dir.x < 0 ? (-L / 2f + R - from.x) / dir.x : float.MaxValue;
        float ty = dir.y > 0 ? (W / 2f - R - from.y) / dir.y : dir.y < 0 ? (-W / 2f + R - from.y) / dir.y : float.MaxValue;
        float tc = Mathf.Max(0f, Mathf.Min(tx, ty));
        if (tc < best) { best = tc; hit = null; }

        contact = from + dir * best;
        return best;
    }

    // ------------------------------------------------------------------ camera

    void UpdateCamera()
    {
        Vector3 targetPos;
        Quaternion targetRot;
        Vector3 center = World(Vector2.zero, 0f);

        if (overheadView || phase == Phase.Rolling || phase == Phase.GameOver || phase == Phase.Placing)
        {
            targetPos = center + new Vector3(0f, 2.35f, -1.05f);
            targetRot = Quaternion.LookRotation(center + new Vector3(0f, 0f, -0.08f) - targetPos);
        }
        else
        {
            Vector3 d = Dir3(FromAngle(aimAngle));
            Vector3 c = World(cue.p, 0f);
            targetPos = c - d * 0.85f + Vector3.up * 0.32f;
            targetRot = Quaternion.LookRotation(c + d * 0.7f - targetPos);
        }

        float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
        cam.transform.position = Vector3.Lerp(cam.transform.position, targetPos, k);
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, targetRot, k);
    }

    // ------------------------------------------------------------------ Kai (AI)

    struct ShotPlan
    {
        public bool valid;
        public float angle, power, score;
    }

    List<Ball> LegalTargets(int who)
    {
        var list = new List<Ball>();
        int g = group[who];
        foreach (var b in balls)
        {
            if (b.down || b == cue) continue;
            if (g == 0) { if (b.n != 8) list.Add(b); }
            else if (GroupOf(b.n) == g) list.Add(b);
        }
        if (list.Count == 0 && !balls[8].down) list.Add(balls[8]);
        return list;
    }

    bool PathClear(Vector2 a, Vector2 b, Ball ignoreA, Ball ignoreB, Vector2 cueAt)
    {
        Vector2 ab = b - a;
        float len = ab.magnitude;
        if (len < 1e-5f) return true;
        Vector2 dir = ab / len;
        foreach (var o in balls)
        {
            if (o.down || o == ignoreA || o == ignoreB) continue;
            Vector2 op = o == cue ? cueAt : o.p;
            float t = Mathf.Clamp(Vector2.Dot(op - a, dir), 0f, len);
            if ((a + dir * t - op).sqrMagnitude < (2f * R * 0.98f) * (2f * R * 0.98f)) return false;
        }
        return true;
    }

    ShotPlan BestShot(int who, Vector2 cueAt)
    {
        var best = new ShotPlan();
        foreach (var target in LegalTargets(who))
        {
            for (int k = 0; k < 6; k++)
            {
                Vector2 toPocket = pockets[k] - target.p;
                float d2 = toPocket.magnitude;
                if (d2 < 1e-4f) continue;
                Vector2 dirP = toPocket / d2;
                if (k >= 4 && Mathf.Abs(dirP.y) < 0.4f) continue;   // too shallow for a side pocket

                Vector2 ghost = target.p - dirP * 2f * R;
                Vector2 toGhost = ghost - cueAt;
                float d1 = toGhost.magnitude;
                if (d1 < 0.01f) continue;
                Vector2 dir1 = toGhost / d1;
                float cosCut = Vector2.Dot(dir1, dirP);
                if (cosCut < 0.22f) continue;  // cut angle over ~77 degrees

                if (!PathClear(cueAt, ghost, cue, target, cueAt)) continue;
                if (!PathClear(target.p, pockets[k], target, null, cueAt)) continue;

                float score = cosCut * cosCut / (0.35f + d1 + 1.4f * d2);
                if (score > best.score)
                {
                    best.valid = true;
                    best.score = score;
                    best.angle = Mathf.Atan2(dir1.y, dir1.x);
                    // speed needed: object ball must reach the pocket, cue ball must reach the object ball
                    // speeds needed with the new physics: the object ball slides first (loses about 2/7),
                    // then rolls; the cue ball slides on its way to the object ball
                    float rollDecel = RollFriction * Gravity + 0.08f;
                    float vObj = (Mathf.Sqrt(2f * rollDecel * (d2 + 0.05f)) + 0.15f) / 0.714f;
                    float vCue = vObj / Mathf.Max(0.3f, cosCut) / ((1f + BallRestitution) / 2f);
                    float v0 = Mathf.Sqrt(vCue * vCue + 2f * 0.5f * d1) + 0.1f;
                    best.power = Mathf.Clamp(SpeedToPower(v0), 0.08f, 0.9f);
                }
            }
        }
        return best;
    }

    IEnumerator AiTurn()
    {
        yield return new WaitForSeconds(0.9f);

        if (ballInHand)
        {
            Vector2 bestPos = new Vector2(-L / 4f, 0f);
            float bestScore = -1f;
            for (int i = 0; i < 70; i++)
            {
                float maxX = kitchenOnly ? -L / 4f : L / 2f - 2f * R;
                Vector2 p = new Vector2(Random.Range(-L / 2f + 2f * R, maxX), Random.Range(-W / 2f + 2f * R, W / 2f - 2f * R));
                if (Overlaps(p, cue)) continue;
                var plan = BestShot(1, p);
                float s = plan.valid ? plan.score : 0f;
                if (s > bestScore) { bestScore = s; bestPos = p; }
            }
            if (breakShot) bestPos = new Vector2(-L / 4f, Random.Range(-0.15f, 0.15f));
            cue.p = bestPos;
            SyncVisuals(0f);
            ShowMessage(breakShot ? "Kai lines up the break..." : "Kai places the cue ball.");
            yield return new WaitForSeconds(0.6f);
        }

        float angle, pow;
        float spinChoice = 0f, sideChoice = 0f;
        if (breakShot)
        {
            Vector2 apex = balls[1].p;
            float minX = float.MaxValue;
            foreach (var b in balls) if (b != cue && !b.down && b.p.x < minX) { minX = b.p.x; apex = b.p; }
            Vector2 d = apex - cue.p;
            angle = Mathf.Atan2(d.y, d.x) + Random.Range(-0.6f, 0.6f) * Mathf.Deg2Rad;
            pow = Random.Range(0.9f, 1f);
        }
        else
        {
            var plan = BestShot(1, cue.p);
            if (plan.valid)
            {
                angle = plan.angle;
                pow = plan.power;
                // Kai is good, but not perfect
                angle += Gaussian() * 0.75f * Mathf.Deg2Rad;
                pow = Mathf.Clamp01(pow + Gaussian() * 0.05f);
                spinChoice = Random.Range(-0.3f, 0.3f);
                sideChoice = Random.Range(-0.25f, 0.25f);
            }
            else
            {
                // no clean shot: play safe and just hit the nearest legal ball softly
                Ball nearest = null;
                float nd = float.MaxValue;
                foreach (var b in LegalTargets(1))
                {
                    float d = (b.p - cue.p).sqrMagnitude;
                    if (d < nd) { nd = d; nearest = b; }
                }
                Vector2 dir = nearest != null ? nearest.p - cue.p : Vector2.right;
                angle = Mathf.Atan2(dir.y, dir.x) + Gaussian() * 1.5f * Mathf.Deg2Rad;
                pow = 0.3f;
                ShowMessage("Kai plays it safe.");
            }
        }

        // turn the cue towards the shot
        float startAngle = aimAngle;
        float diff = Mathf.DeltaAngle(startAngle * Mathf.Rad2Deg, angle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        float t = 0f;
        while (t < 0.8f)
        {
            t += Time.deltaTime;
            aimAngle = startAngle + diff * Mathf.SmoothStep(0f, 1f, t / 0.8f);
            yield return null;
        }
        aimAngle = angle;
        spin = spinChoice;
        side = sideChoice;

        // wind up
        t = 0f;
        while (t < 0.6f)
        {
            t += Time.deltaTime;
            power = Mathf.Lerp(0f, pow, t / 0.6f);
            yield return null;
        }
        yield return new WaitForSeconds(0.15f);
        Shoot(angle, pow, spinChoice, sideChoice);
        power = 0f;
    }

    static float Gaussian()
    {
        float u1 = Mathf.Max(1e-6f, Random.value), u2 = Random.value;
        return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
    }

    // ------------------------------------------------------------------ sound (generated, no audio files needed)

    void MakeSounds()
    {
        clackClip = Tone("clack", 0.05f, 2600f, 90f, 0.25f);
        railClip = Tone("rail", 0.08f, 420f, 50f, 0.15f);
        pocketClip = Tone("pocket", 0.18f, 160f, 18f, 0.35f);
        cueClip = Tone("cue", 0.06f, 1300f, 70f, 0.2f);
    }

    static AudioClip Tone(string name, float length, float freq, float decay, float noise)
    {
        int rate = 44100;
        int n = Mathf.CeilToInt(rate * length);
        var data = new float[n];
        var rng = new System.Random(name.GetHashCode());
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-decay * t);
            float s = Mathf.Sin(2f * Mathf.PI * freq * t) * (1f - noise) + ((float)rng.NextDouble() * 2f - 1f) * noise;
            data[i] = s * env * 0.6f;
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void PlaySound(AudioClip clip, float volume)
    {
        if (clip != null && audioSrc != null && volume > 0.01f) audioSrc.PlayOneShot(clip, volume);
    }

    // ------------------------------------------------------------------ UI

    void BuildUI()
    {
        var go = new GameObject("PoolCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var r = go.transform;

        var top = Panel(r, new Color(0f, 0f, 0f, 0.6f));
        Anchor(top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 110f));
        scoreText = Txt(top.transform, 30f, TextAlignmentOptions.Center);
        Fill(scoreText.rectTransform, 20f, 50f, 20f, 6f);
        turnText = Txt(top.transform, 26f, TextAlignmentOptions.Center);
        Fill(turnText.rectTransform, 20f, 6f, 20f, 62f);

        messageText = Txt(r, 36f, TextAlignmentOptions.Center);
        Anchor(messageText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(1500f, 60f));
        messageText.fontStyle = FontStyles.Bold;
        messageText.color = new Color(1f, 0.9f, 0.45f);
        messageText.outlineWidth = 0.25f;
        messageText.outlineColor = new Color32(0, 0, 0, 255);

        trayText = Txt(r, 26f, TextAlignmentOptions.TopLeft);
        Anchor(trayText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -130f), new Vector2(520f, 140f));
        trayText.outlineWidth = 0.2f;
        trayText.outlineColor = new Color32(0, 0, 0, 255);

        helpText = Txt(r, 22f, TextAlignmentOptions.BottomLeft);
        Anchor(helpText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 20f), new Vector2(1500f, 90f));
        helpText.text = "Mouse: aim    Hold left click: charge, release: shoot    Right click: cancel    Left / Right arrows: fine aim (Shift = extra fine)\nW / S: follow / draw    A / D: left / right english    X: reset spin    V: switch camera";
        helpText.outlineWidth = 0.2f;
        helpText.outlineColor = new Color32(0, 0, 0, 255);

        // power bar
        var pbg = Panel(r, new Color(0f, 0f, 0f, 0.55f));
        powerRoot = pbg.gameObject;
        Anchor(pbg.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(46f, 420f));
        powerFill = Panel(pbg.transform, new Color(1f, 0.6f, 0.1f));
        var prt = powerFill.rectTransform;
        prt.anchorMin = new Vector2(0f, 0f);
        prt.anchorMax = new Vector2(1f, 0f);
        prt.pivot = new Vector2(0.5f, 0f);
        prt.offsetMin = new Vector2(6f, 6f);
        prt.offsetMax = new Vector2(-6f, 6f);
        var pl = Txt(pbg.transform, 22f, TextAlignmentOptions.Center);
        Anchor(pl.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(120f, 30f));
        pl.text = "POWER";

        // spin indicator: a white "ball" with a red dot that moves up (follow) or down (draw)
        var sbg = Panel(r, new Color(0.95f, 0.95f, 0.95f));
        spinRoot = sbg.gameObject;
        Anchor(sbg.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 130f), new Vector2(110f, 110f));
        spinDot = Panel(sbg.transform, new Color(0.85f, 0.1f, 0.1f));
        Anchor(spinDot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
        var sl = Txt(sbg.transform, 20f, TextAlignmentOptions.Center);
        Anchor(sl.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(220f, 28f));
        sl.text = "SPIN  (W A S D)";
        // cross-hair lines on the spin ball
        var hLine = Panel(sbg.transform, new Color(0.7f, 0.7f, 0.7f));
        Anchor(hLine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 2f));
        var vLine = Panel(sbg.transform, new Color(0.7f, 0.7f, 0.7f));
        Anchor(vLine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 96f));
        spinDot.transform.SetAsLastSibling();

        concedeButton = MakeButton(r, "Concede game", new Color(0.78f, 0.16f, 0.16f));
        Anchor((RectTransform)concedeButton.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -130f), new Vector2(260f, 64f));
        concedeButton.onClick.AddListener(Concede);

        // result panel between games
        var rp = Panel(r, new Color(0.96f, 0.94f, 0.9f, 0.97f));
        resultPanel = rp.gameObject;
        Anchor(rp.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 460f));
        resultTitle = Txt(rp.transform, 54f, TextAlignmentOptions.Center);
        resultTitle.color = GameUI3D.Dark;
        resultTitle.fontStyle = FontStyles.Bold;
        Anchor(resultTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(-40f, 80f));
        resultBody = Txt(rp.transform, 32f, TextAlignmentOptions.Center);
        resultBody.color = GameUI3D.Dark;
        Anchor(resultBody.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(-60f, 200f));
        resultButton = MakeButton(rp.transform, "Next", GameUI3D.Dark);
        Anchor((RectTransform)resultButton.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(420f, 90f));
        resultButtonLabel = resultButton.GetComponentInChildren<TMP_Text>();
        resultPanel.SetActive(false);
    }

    void UpdatePowerUi()
    {
        bool aimingMine = shooter == 0 && (phase == Phase.Aiming || phase == Phase.Charging);
        bool show = aimingMine || (shooter == 1 && phase == Phase.AiThinking);
        if (powerRoot.activeSelf != show) powerRoot.SetActive(show);
        if (spinRoot.activeSelf != show) spinRoot.SetActive(show);
        if (concedeButton.gameObject.activeSelf != (shooter == 0 && phase != Phase.GameOver && phase != Phase.Rolling))
            concedeButton.gameObject.SetActive(shooter == 0 && phase != Phase.GameOver && phase != Phase.Rolling);
        if (!show) return;

        var prt = powerFill.rectTransform;
        prt.offsetMax = new Vector2(-6f, 6f + power * (420f - 12f));
        powerFill.color = Color.Lerp(new Color(0.3f, 0.85f, 0.3f), new Color(0.95f, 0.2f, 0.1f), power);
        spinDot.rectTransform.anchoredPosition = new Vector2(side * 38f, spin * 38f);
    }

    void RefreshHud()
    {
        if (scoreText == null) return;
        int wins = 0; foreach (var r in results) if (r) wins++;
        int losses = results.Count - wins;

        scoreText.text = "<b>" + playerName + "</b> (" + GroupName(group[0]) + ")   " + BallList(group[0]) +
                         "     <color=#FFD84D>Game " + (gameIndex + 1) + " / " + totalGames + "   " + wins + " - " + losses + "</color>     " +
                         BallList(group[1]) + "   <b>Kai</b> (" + GroupName(group[1]) + ")";

        string turn;
        if (phase == Phase.GameOver) turn = "";
        else turn = shooter == 0 ? "<color=#9BFFC9>YOUR TURN</color>" : "<color=#FFB3B3>KAI'S TURN</color>";
        if (breakShot && phase != Phase.GameOver) turn += "   (break)";
        turnText.text = turn;

        var sb = new StringBuilder("<b>Pocketed</b>\n");
        int c = 0;
        foreach (var b in balls)
        {
            if (b.n == 0 || !b.down) continue;
            sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(ColorOf(b.n) == BallColors[8] ? new Color(0.6f, 0.6f, 0.6f) : ColorOf(b.n))).Append(">")
              .Append(b.n).Append(b.n >= 9 ? "s" : "").Append("</color>  ");
            if (++c % 8 == 0) sb.Append("\n");
        }
        trayText.text = sb.ToString();
    }

    string BallList(int g)
    {
        if (g == 0) return "";
        var sb = new StringBuilder();
        foreach (var b in balls)
        {
            if (b.down || GroupOf(b.n) != g) continue;
            sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(ColorOf(b.n))).Append(">").Append(b.n).Append("</color> ");
        }
        if (sb.Length == 0) sb.Append("<color=#AAAAAA>8 ball!</color>");
        return sb.ToString().TrimEnd();
    }

    void ShowMessage(string text)
    {
        if (messageRoutine != null) StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(MessageRoutine(text));
    }

    IEnumerator MessageRoutine(string text)
    {
        messageText.text = text;
        messageText.alpha = 1f;
        yield return new WaitForSeconds(2.6f);
        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            messageText.alpha = 1f - t / 0.5f;
            yield return null;
        }
        messageText.text = "";
        messageRoutine = null;
    }

    // small UI helpers
    static Image Panel(Transform parent, Color color)
    {
        var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    static TMP_Text Txt(Transform parent, float size, TextAlignmentOptions align)
    {
        var t = GameUI3D.Text(parent, "Text", "", size, Color.white, align, FontStyles.Normal);
        t.richText = true;
        return t;
    }

    static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    static void Fill(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    // light button in the same style as the rest of the game; textColor is the label colour
    static Button MakeButton(Transform parent, string label, Color textColor)
    {
        var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var b = go.GetComponent<Button>();
        b.targetGraphic = go.GetComponent<Image>();
        var t = GameUI3D.Text(go.transform, "Text", label, 30f, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
        Fill(t.rectTransform, 8f, 4f, 8f, 4f);
        GameUI3D.StyleButton(b, textColor);
        return b;
    }
}

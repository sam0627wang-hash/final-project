using UnityEngine;

// What the player looks like, and the code that builds the 3D figure from it.
// Every option is just an index into one of the lists below, so it's easy to add more.
[System.Serializable]
public class PlayerAppearance
{
    public int skin = 1;
    public int hairStyle = 0;
    public int hairColor = 1;
    public int shirt = 0;
    public int pants = 0;
    public int body = 1;
    public int accessory = 0;

    // ------------------------------------------------------------------ options

    public static readonly string[] SkinNames = { "Fair", "Light", "Medium", "Tan", "Brown", "Deep" };
    public static readonly Color[] SkinColors =
    {
        new Color(1.00f, 0.87f, 0.76f), new Color(0.96f, 0.80f, 0.66f), new Color(0.88f, 0.68f, 0.52f),
        new Color(0.75f, 0.54f, 0.38f), new Color(0.56f, 0.38f, 0.26f), new Color(0.38f, 0.25f, 0.17f)
    };

    public static readonly string[] HairStyleNames = { "Short", "Long", "Ponytail", "Bun", "Spiky", "Afro", "Bald" };

    public static readonly string[] HairColorNames = { "Black", "Dark Brown", "Brown", "Blonde", "Red", "Gray", "Pink", "Blue" };
    public static readonly Color[] HairColors =
    {
        new Color(0.10f, 0.08f, 0.07f), new Color(0.28f, 0.18f, 0.10f), new Color(0.50f, 0.33f, 0.18f), new Color(0.90f, 0.76f, 0.44f),
        new Color(0.66f, 0.22f, 0.12f), new Color(0.72f, 0.72f, 0.74f), new Color(0.96f, 0.56f, 0.76f), new Color(0.30f, 0.45f, 0.90f)
    };

    public static readonly string[] ShirtNames = { "Blue", "Green", "Orange", "Red", "Purple", "Yellow", "White", "Black", "Pink", "Teal" };
    public static readonly Color[] ShirtColors =
    {
        new Color(0.25f, 0.50f, 0.95f), new Color(0.30f, 0.75f, 0.40f), new Color(0.95f, 0.55f, 0.20f), new Color(0.88f, 0.22f, 0.22f),
        new Color(0.55f, 0.32f, 0.80f), new Color(0.98f, 0.85f, 0.25f), new Color(0.95f, 0.95f, 0.93f), new Color(0.15f, 0.15f, 0.17f),
        new Color(0.97f, 0.60f, 0.72f), new Color(0.15f, 0.65f, 0.65f)
    };

    public static readonly string[] PantsNames = { "Jeans", "Black", "Khaki", "Gray", "Navy", "Brown" };
    public static readonly Color[] PantsColors =
    {
        new Color(0.22f, 0.33f, 0.55f), new Color(0.12f, 0.12f, 0.13f), new Color(0.74f, 0.64f, 0.46f),
        new Color(0.50f, 0.50f, 0.52f), new Color(0.13f, 0.17f, 0.32f), new Color(0.42f, 0.28f, 0.18f)
    };

    public static readonly string[] BodyNames = { "Slim", "Average", "Athletic", "Round" };
    static readonly float[] BodyWidth = { 0.84f, 1.00f, 1.12f, 1.30f };
    static readonly float[] BodyHeight = { 1.02f, 1.00f, 1.04f, 0.96f };
    static readonly float[] BodyDepth = { 0.88f, 1.00f, 1.05f, 1.35f };

    public static readonly string[] AccessoryNames = { "None", "Glasses", "Cap", "Headphones" };

    // default shirt colour for each character type (matches the old look)
    public static int DefaultShirtFor(string profileId)
    {
        if (profileId == "commuter") return 1;
        if (profileId == "worker") return 2;
        return 0;
    }

    public Color ShirtColor { get { return ShirtColors[Mathf.Clamp(shirt, 0, ShirtColors.Length - 1)]; } }

    public PlayerAppearance() { }

    public PlayerAppearance(int skin, int hairStyle, int hairColor, int shirt, int pants, int body, int accessory)
    {
        this.skin = skin; this.hairStyle = hairStyle; this.hairColor = hairColor;
        this.shirt = shirt; this.pants = pants; this.body = body; this.accessory = accessory;
    }

    // a random passer-by: mostly natural hair colours, not too many accessories
    public static PlayerAppearance RandomPerson()
    {
        var a = new PlayerAppearance();
        a.Randomize();
        if (Random.value < 0.8f) a.hairColor = Random.Range(0, 6);
        if (Random.value < 0.5f) a.accessory = 0;
        return a;
    }

    public PlayerAppearance Clone()
    {
        return (PlayerAppearance)MemberwiseClone();
    }

    public void Randomize()
    {
        skin = Random.Range(0, SkinColors.Length);
        hairStyle = Random.Range(0, HairStyleNames.Length);
        hairColor = Random.Range(0, HairColors.Length);
        shirt = Random.Range(0, ShirtColors.Length);
        pants = Random.Range(0, PantsColors.Length);
        body = Random.Range(0, BodyNames.Length);
        accessory = Random.Range(0, AccessoryNames.Length);
    }

    // ------------------------------------------------------------------ building the figure

    // Builds (or rebuilds) the figure under 'parent'. The figure faces the parent's forward (+Z).
    public static void Build(Transform parent, PlayerAppearance a, bool backpack = true)
    {
        var old = parent.Find("Avatar");
        if (old != null)
        {
            old.name = "Avatar (old)";
            old.gameObject.SetActive(false);
            Object.Destroy(old.gameObject);
        }

        var root = new GameObject("Avatar").transform;
        root.SetParent(parent, false);

        float w = BodyWidth[Mathf.Clamp(a.body, 0, BodyWidth.Length - 1)];
        float h = BodyHeight[Mathf.Clamp(a.body, 0, BodyHeight.Length - 1)];
        float d = BodyDepth[Mathf.Clamp(a.body, 0, BodyDepth.Length - 1)];
        root.localScale = new Vector3(1f, h, 1f);

        Color skin = SkinColors[Mathf.Clamp(a.skin, 0, SkinColors.Length - 1)];
        Color hair = HairColors[Mathf.Clamp(a.hairColor, 0, HairColors.Length - 1)];
        Color shirt = a.ShirtColor;
        Color pants = PantsColors[Mathf.Clamp(a.pants, 0, PantsColors.Length - 1)];
        Color shoes = new Color(0.16f, 0.14f, 0.13f);
        Color dark = new Color(0.08f, 0.08f, 0.1f);

        // legs and shoes, hanging from hip pivots so they can swing when walking
        float legX = 0.12f * Mathf.Lerp(1f, w, 0.6f);
        float legW = 0.19f * Mathf.Lerp(1f, w, 0.7f);
        foreach (float side in new[] { -1f, 1f })
        {
            var hip = Pivot(root, side < 0 ? "HipL" : "HipR", new Vector3(side * legX, 0.9f, 0f));
            P(PrimitiveType.Capsule, hip, new Vector3(0f, -0.43f, 0f), new Vector3(legW, 0.45f, legW), pants);
            P(PrimitiveType.Cube, hip, new Vector3(0f, -0.85f, 0.04f), new Vector3(0.19f, 0.1f, 0.3f), shoes);
        }

        // torso, with a belt line
        P(PrimitiveType.Capsule, root, new Vector3(0f, 1.2f, 0f), new Vector3(0.56f * w, 0.42f, 0.36f * d), shirt);
        P(PrimitiveType.Cylinder, root, new Vector3(0f, 0.86f, 0f), new Vector3(0.5f * w, 0.035f, 0.34f * d), pants);

        // arms and hands, hanging from shoulder pivots
        float armX = 0.29f * w + 0.08f;
        foreach (float side in new[] { -1f, 1f })
        {
            var shoulder = Pivot(root, side < 0 ? "ShoulderL" : "ShoulderR", new Vector3(side * armX, 1.52f, 0f));
            var arm = P(PrimitiveType.Capsule, shoulder, new Vector3(side * 0.02f, -0.32f, 0f), new Vector3(0.15f, 0.34f, 0.15f), shirt);
            arm.transform.localRotation = Quaternion.Euler(0f, 0f, side * 7f);
            P(PrimitiveType.Sphere, shoulder, new Vector3(side * 0.06f, -0.67f, 0f), Vector3.one * 0.13f, skin);
        }

        // neck, head and face
        P(PrimitiveType.Cylinder, root, new Vector3(0f, 1.66f, 0f), new Vector3(0.14f, 0.06f, 0.14f), skin);
        P(PrimitiveType.Sphere, root, new Vector3(0f, 1.88f, 0f), new Vector3(0.42f, 0.44f, 0.42f), skin);
        P(PrimitiveType.Sphere, root, new Vector3(-0.075f, 1.9f, 0.185f), Vector3.one * 0.055f, dark);
        P(PrimitiveType.Sphere, root, new Vector3(0.075f, 1.9f, 0.185f), Vector3.one * 0.055f, dark);
        P(PrimitiveType.Cube, root, new Vector3(0f, 1.79f, 0.195f), new Vector3(0.08f, 0.015f, 0.02f), new Color(0.55f, 0.2f, 0.2f));
        P(PrimitiveType.Sphere, root, new Vector3(-0.21f, 1.88f, 0f), new Vector3(0.06f, 0.1f, 0.08f), skin);   // ears
        P(PrimitiveType.Sphere, root, new Vector3(0.21f, 1.88f, 0f), new Vector3(0.06f, 0.1f, 0.08f), skin);

        BuildHair(root, a.hairStyle, hair);

        // backpack (every student has one)
        if (backpack) P(PrimitiveType.Cube, root, new Vector3(0f, 1.22f, -0.2f * d - 0.06f), new Vector3(0.42f * Mathf.Lerp(1f, w, 0.5f), 0.5f, 0.18f), new Color(0.22f, 0.25f, 0.3f));
        if (backpack) P(PrimitiveType.Cube, root, new Vector3(0f, 1.08f, -0.2f * d - 0.16f), new Vector3(0.3f, 0.18f, 0.06f), new Color(0.3f, 0.34f, 0.4f));

        BuildAccessory(root, a.accessory, shirt, dark);
    }

    static void BuildHair(Transform root, int style, Color hair)
    {
        // most styles start with a cap of hair on top and at the back of the head
        Vector3 capPos = new Vector3(0f, 1.97f, -0.05f);
        Vector3 capSize = new Vector3(0.46f, 0.3f, 0.47f);

        switch (style)
        {
            case 0: // Short
                P(PrimitiveType.Sphere, root, capPos, capSize, hair);
                break;
            case 1: // Long
                P(PrimitiveType.Sphere, root, capPos, capSize, hair);
                P(PrimitiveType.Cube, root, new Vector3(0f, 1.74f, -0.13f), new Vector3(0.44f, 0.46f, 0.18f), hair);
                P(PrimitiveType.Cube, root, new Vector3(-0.2f, 1.78f, 0.02f), new Vector3(0.06f, 0.36f, 0.22f), hair);
                P(PrimitiveType.Cube, root, new Vector3(0.2f, 1.78f, 0.02f), new Vector3(0.06f, 0.36f, 0.22f), hair);
                break;
            case 2: // Ponytail
                P(PrimitiveType.Sphere, root, capPos, capSize, hair);
                P(PrimitiveType.Sphere, root, new Vector3(0f, 1.95f, -0.25f), Vector3.one * 0.15f, hair);
                var tail = P(PrimitiveType.Capsule, root, new Vector3(0f, 1.76f, -0.3f), new Vector3(0.11f, 0.16f, 0.11f), hair);
                tail.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
                break;
            case 3: // Bun
                P(PrimitiveType.Sphere, root, capPos, capSize, hair);
                P(PrimitiveType.Sphere, root, new Vector3(0f, 2.15f, -0.08f), Vector3.one * 0.2f, hair);
                break;
            case 4: // Spiky
                P(PrimitiveType.Sphere, root, capPos, capSize * 0.98f, hair);
                for (int i = 0; i < 7; i++)
                {
                    float ang = i / 7f * Mathf.PI * 2f;
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * 0.12f, 2.1f, Mathf.Sin(ang) * 0.12f - 0.04f);
                    var spike = P(PrimitiveType.Cube, root, pos, new Vector3(0.09f, 0.16f, 0.09f), hair);
                    spike.transform.localRotation = Quaternion.Euler(Mathf.Sin(ang) * -25f, 0f, Mathf.Cos(ang) * 25f) * Quaternion.Euler(0f, 45f, 0f);
                }
                P(PrimitiveType.Cube, root, new Vector3(0f, 2.15f, -0.04f), new Vector3(0.1f, 0.18f, 0.1f), hair);
                break;
            case 5: // Afro
                P(PrimitiveType.Sphere, root, new Vector3(0f, 2.0f, -0.05f), new Vector3(0.6f, 0.52f, 0.58f), hair);
                break;
            default: // Bald
                break;
        }
    }

    static void BuildAccessory(Transform root, int accessory, Color shirt, Color dark)
    {
        switch (accessory)
        {
            case 1: // Glasses
                Color lens = new Color(0.8f, 0.92f, 1f);
                P(PrimitiveType.Cube, root, new Vector3(-0.08f, 1.9f, 0.21f), new Vector3(0.12f, 0.08f, 0.015f), dark);
                P(PrimitiveType.Cube, root, new Vector3(0.08f, 1.9f, 0.21f), new Vector3(0.12f, 0.08f, 0.015f), dark);
                P(PrimitiveType.Cube, root, new Vector3(-0.08f, 1.9f, 0.218f), new Vector3(0.09f, 0.055f, 0.01f), lens);
                P(PrimitiveType.Cube, root, new Vector3(0.08f, 1.9f, 0.218f), new Vector3(0.09f, 0.055f, 0.01f), lens);
                P(PrimitiveType.Cube, root, new Vector3(0f, 1.91f, 0.21f), new Vector3(0.05f, 0.012f, 0.012f), dark);
                P(PrimitiveType.Cube, root, new Vector3(-0.2f, 1.91f, 0.1f), new Vector3(0.012f, 0.012f, 0.2f), dark);
                P(PrimitiveType.Cube, root, new Vector3(0.2f, 1.91f, 0.1f), new Vector3(0.012f, 0.012f, 0.2f), dark);
                break;
            case 2: // Cap, in a darker shade of the shirt
                Color cap = Color.Lerp(shirt, Color.black, 0.25f);
                P(PrimitiveType.Sphere, root, new Vector3(0f, 2.02f, -0.02f), new Vector3(0.47f, 0.26f, 0.48f), cap);
                P(PrimitiveType.Cube, root, new Vector3(0f, 2.0f, 0.24f), new Vector3(0.32f, 0.025f, 0.2f), cap);
                P(PrimitiveType.Sphere, root, new Vector3(0f, 2.15f, -0.02f), Vector3.one * 0.05f, cap);
                break;
            case 3: // Headphones
                Color hp = new Color(0.2f, 0.2f, 0.22f);
                P(PrimitiveType.Cube, root, new Vector3(0f, 2.13f, -0.02f), new Vector3(0.36f, 0.035f, 0.07f), hp);
                P(PrimitiveType.Cube, root, new Vector3(-0.2f, 2.02f, -0.02f), new Vector3(0.035f, 0.22f, 0.07f), hp);
                P(PrimitiveType.Cube, root, new Vector3(0.2f, 2.02f, -0.02f), new Vector3(0.035f, 0.22f, 0.07f), hp);
                var cupL = P(PrimitiveType.Cylinder, root, new Vector3(-0.23f, 1.88f, 0f), new Vector3(0.14f, 0.03f, 0.14f), Color.Lerp(shirt, hp, 0.3f));
                var cupR = P(PrimitiveType.Cylinder, root, new Vector3(0.23f, 1.88f, 0f), new Vector3(0.14f, 0.03f, 0.14f), Color.Lerp(shirt, hp, 0.3f));
                cupL.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                cupR.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                break;
        }
    }

    static Transform Pivot(Transform parent, string name, Vector3 pos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    static GameObject P(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c)
    {
        return CampusWorld.Prim(type, type.ToString(), parent, pos, scale, c, false);
    }
}

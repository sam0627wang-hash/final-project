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
        Color shirt = Color.Lerp(a.ShirtColor, new Color(0.43f, 0.43f, 0.41f), 0.13f);
        Color pants = PantsColors[Mathf.Clamp(a.pants, 0, PantsColors.Length - 1)];
        Color shoes = new Color(0.16f, 0.14f, 0.13f);
        Color dark = new Color(0.08f, 0.08f, 0.1f);

        // Keep the hip and shoulder handles used by the walk and scooter animation.
        float legX = 0.116f * Mathf.Lerp(1f, w, 0.65f);
        var legScale = new Vector3(Mathf.Lerp(1f, w, 0.78f), 1f, Mathf.Lerp(1f, d, 0.46f));
        foreach (float side in new[] { -1f, 1f })
        {
            var hip = Pivot(root, side < 0 ? "HipL" : "HipR", new Vector3(side * legX, 0.9f, 0f));
            WearMesh(hip, AvatarMeshes.Trousers, pants, legScale);
            WearMesh(hip, AvatarMeshes.Shoe, shoes, Vector3.one);
            WearMesh(hip, AvatarMeshes.Sole, new Color(0.57f, 0.55f, 0.49f), Vector3.one);
            for (int lace = 0; lace < 3; lace++)
                P(PrimitiveType.Sphere, hip, new Vector3(0f, -0.788f - lace * 0.01f, 0.078f + lace * 0.021f),
                    new Vector3(0.086f, 0.011f, 0.014f), new Color(0.51f, 0.49f, 0.45f));
        }

        // torso, with a belt line
        WearMesh(root, AvatarMeshes.Torso, shirt, new Vector3(w, 1f, d));
        P(PrimitiveType.Cylinder, root, new Vector3(0f, 0.884f, 0f), new Vector3(0.425f * w, 0.022f, 0.252f * d), pants);
        Color fabricTrim = Color.Lerp(shirt, dark, 0.27f);
        P(PrimitiveType.Cylinder, root, new Vector3(0f, 1.585f, 0.012f), new Vector3(0.23f, 0.035f, 0.21f), fabricTrim);
        P(PrimitiveType.Cube, root, new Vector3(0.13f * w, 1.34f, 0.172f * d),
            new Vector3(0.092f, 0.10f, 0.015f), Color.Lerp(shirt, dark, 0.11f));
        P(PrimitiveType.Cube, root, new Vector3(0.13f * w, 1.386f, 0.181f * d),
            new Vector3(0.098f, 0.011f, 0.012f), fabricTrim);

        // arms and hands, hanging from shoulder pivots
        float armX = 0.25f * w + 0.055f;
        foreach (float side in new[] { -1f, 1f })
        {
            var shoulder = Pivot(root, side < 0 ? "ShoulderL" : "ShoulderR", new Vector3(side * armX, 1.51f, 0f));
            var arm = Pivot(shoulder, "Relaxed arm", Vector3.zero);
            arm.localRotation = Quaternion.Euler(0f, 0f, side * 5f);
            WearMesh(arm, AvatarMeshes.Sleeve, shirt, Vector3.one);
            WearMesh(arm, AvatarMeshes.Arm, skin, Vector3.one);
            P(PrimitiveType.Cylinder, arm, new Vector3(0f, -0.285f, 0f), new Vector3(0.151f, 0.012f, 0.147f), fabricTrim);
            P(PrimitiveType.Sphere, arm, new Vector3(0f, -0.649f, 0.020f), new Vector3(0.081f, 0.128f, 0.058f), skin);
            P(PrimitiveType.Sphere, arm, new Vector3(-side * 0.035f, -0.648f, 0.036f), new Vector3(0.036f, 0.067f, 0.031f),
                Color.Lerp(skin, dark, 0.04f));
        }

        // neck, head and face
        P(PrimitiveType.Capsule, root, new Vector3(0f, 1.645f, -0.009f), new Vector3(0.139f, 0.091f, 0.133f), skin);
        var head = Pivot(root, "Head", new Vector3(0f, 1.819f, 0.005f));
        head.localScale = new Vector3(0.66f, 0.67f, 0.74f);
        // Keep the existing hair and accessory coordinates relative to avatar height.
        var headParts = Pivot(head, "Head parts", new Vector3(0f, -1.88f, 0f));
        WearMesh(headParts, AvatarMeshes.Head, skin, Vector3.one);
        Color lips = Color.Lerp(skin, new Color(0.39f, 0.18f, 0.17f), 0.54f);
        Color eyelids = Color.Lerp(skin, dark, 0.28f);
        foreach (float side in new[] { -1f, 1f })
        {
            var eye = Pivot(headParts, "Eye", new Vector3(side * 0.077f, 1.912f, 0.177f));
            eye.localRotation = Quaternion.Euler(0f, side * 12f, side * 5f);
            P(PrimitiveType.Sphere, eye, Vector3.zero, new Vector3(0.069f, 0.034f, 0.028f), eyelids);
            P(PrimitiveType.Sphere, eye, new Vector3(0f, -0.001f, 0.007f), new Vector3(0.061f, 0.025f, 0.022f),
                new Color(0.83f, 0.80f, 0.75f));
            P(PrimitiveType.Sphere, eye, new Vector3(0f, 0.001f, 0.018f), new Vector3(0.026f, 0.025f, 0.009f),
                Color.Lerp(dark, hair, 0.36f));
            P(PrimitiveType.Sphere, eye, new Vector3(0f, 0f, 0.022f), new Vector3(0.013f, 0.015f, 0.006f), dark);
            P(PrimitiveType.Sphere, eye, new Vector3(-0.004f, 0.006f, 0.025f), new Vector3(0.006f, 0.006f, 0.004f),
                new Color(0.92f, 0.9f, 0.84f));
            var brow = P(PrimitiveType.Sphere, headParts, new Vector3(side * 0.076f, 1.950f, 0.179f),
                new Vector3(0.080f, 0.015f, 0.021f), Color.Lerp(hair, dark, 0.29f));
            brow.transform.localRotation = Quaternion.Euler(0f, side * 15f, -side * 8f);
            P(PrimitiveType.Sphere, headParts, new Vector3(side * 0.196f, 1.869f, -0.017f), new Vector3(0.055f, 0.099f, 0.062f), skin);
            P(PrimitiveType.Sphere, headParts, new Vector3(side * 0.214f, 1.872f, -0.002f), new Vector3(0.022f, 0.061f, 0.033f),
                Color.Lerp(skin, lips, 0.42f));
        }
        var nose = P(PrimitiveType.Sphere, headParts, new Vector3(0f, 1.869f, 0.205f), new Vector3(0.050f, 0.099f, 0.054f), skin);
        nose.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        P(PrimitiveType.Sphere, headParts, new Vector3(0f, 1.833f, 0.221f), new Vector3(0.062f, 0.038f, 0.060f), skin);
        P(PrimitiveType.Sphere, headParts, new Vector3(0f, 1.788f, 0.177f), new Vector3(0.091f, 0.017f, 0.027f), lips);
        P(PrimitiveType.Sphere, headParts, new Vector3(0f, 1.788f, 0.191f), new Vector3(0.074f, 0.0045f, 0.005f), Color.Lerp(lips, dark, 0.31f));

        BuildHair(headParts, a.hairStyle, hair);

        if (backpack)
        {
            Color pack = new Color(0.21f, 0.25f, 0.29f);
            P(PrimitiveType.Capsule, root, new Vector3(0f, 1.23f, -0.2f * d - 0.06f),
                new Vector3(0.45f * Mathf.Lerp(1f, w, 0.5f), 0.26f, 0.23f), pack);
            P(PrimitiveType.Cube, root, new Vector3(0f, 1.13f, -0.2f * d - 0.154f),
                new Vector3(0.29f, 0.18f, 0.058f), Color.Lerp(pack, Color.gray, 0.28f));
            P(PrimitiveType.Cube, root, new Vector3(0f, 1.20f, -0.2f * d - 0.187f),
                new Vector3(0.23f, 0.012f, 0.012f), dark);
            Color webbing = Color.Lerp(pack, Color.gray, 0.38f);
            P(PrimitiveType.Cube, root, new Vector3(0.077f, 1.182f, -0.2f * d - 0.195f),
                new Vector3(0.013f, 0.032f, 0.012f), webbing);
            foreach (float side in new[] { -1f, 1f })
            {
                var strap = P(PrimitiveType.Capsule, root, new Vector3(side * 0.16f * w, 1.4f, 0.161f * d),
                    new Vector3(0.052f, 0.177f, 0.044f), pack);
                strap.transform.localRotation = Quaternion.Euler(-9f, 0f, side * 13f);
                var buckle = P(PrimitiveType.Cube, root, new Vector3(side * 0.176f * w, 1.31f, 0.185f * d),
                    new Vector3(0.054f, 0.03f, 0.021f), webbing);
                buckle.transform.localRotation = strap.transform.localRotation;
            }
        }

        BuildAccessory(headParts, a.accessory, shirt, dark);
    }

    readonly struct BodyRing
    {
        public readonly float y, width, front, back, center;
        public BodyRing(float y, float width, float front, float back, float center = 0f)
        {
            this.y = y;
            this.width = width;
            this.front = front;
            this.back = back;
            this.center = center;
        }
    }

    static class AvatarMeshes
    {
        // Play Mode can destroy native meshes while these static references survive.
        static Mesh torso;
        public static Mesh Torso => torso != null ? torso : torso = Shape("Tailored shirt",
            new BodyRing(0.86f, 0.214f, 0.135f, 0.123f),
            new BodyRing(0.93f, 0.229f, 0.147f, 0.131f),
            new BodyRing(1.10f, 0.212f, 0.149f, 0.128f),
            new BodyRing(1.29f, 0.245f, 0.170f, 0.140f),
            new BodyRing(1.46f, 0.263f, 0.153f, 0.138f),
            new BodyRing(1.535f, 0.255f, 0.116f, 0.122f),
            new BodyRing(1.595f, 0.117f, 0.081f, 0.095f));

        static Mesh trousers;
        public static Mesh Trousers => trousers != null ? trousers : trousers = Shape("Tapered trouser leg",
            new BodyRing(-0.824f, 0.067f, 0.071f, 0.069f),
            new BodyRing(-0.78f, 0.073f, 0.079f, 0.076f),
            new BodyRing(-0.60f, 0.077f, 0.079f, 0.081f, -0.009f),
            new BodyRing(-0.45f, 0.085f, 0.082f, 0.072f, 0.013f),
            new BodyRing(-0.37f, 0.084f, 0.088f, 0.075f, 0.013f),
            new BodyRing(-0.20f, 0.108f, 0.105f, 0.098f),
            new BodyRing(-0.045f, 0.113f, 0.111f, 0.101f),
            new BodyRing(0.057f, 0.107f, 0.095f, 0.098f));

        static Mesh sleeve;
        public static Mesh Sleeve => sleeve != null ? sleeve : sleeve = Shape("Short sleeve",
            new BodyRing(-0.29f, 0.074f, 0.070f, 0.071f),
            new BodyRing(-0.265f, 0.078f, 0.076f, 0.076f),
            new BodyRing(-0.16f, 0.084f, 0.079f, 0.080f),
            new BodyRing(-0.057f, 0.094f, 0.091f, 0.085f),
            new BodyRing(0.029f, 0.073f, 0.074f, 0.069f));

        static Mesh arm;
        public static Mesh Arm => arm != null ? arm : arm = Shape("Elbow and forearm",
            new BodyRing(-0.61f, 0.038f, 0.035f, 0.032f, 0.017f),
            new BodyRing(-0.515f, 0.047f, 0.045f, 0.045f, 0.012f),
            new BodyRing(-0.421f, 0.057f, 0.055f, 0.053f, 0.004f),
            new BodyRing(-0.354f, 0.052f, 0.052f, 0.055f, -0.002f),
            new BodyRing(-0.256f, 0.063f, 0.061f, 0.063f),
            new BodyRing(-0.19f, 0.067f, 0.065f, 0.065f));

        static Mesh shoe;
        public static Mesh Shoe => shoe != null ? shoe : shoe = Shape("Walking shoe",
            new BodyRing(-0.887f, 0.085f, 0.168f, 0.104f, 0.022f),
            new BodyRing(-0.864f, 0.087f, 0.166f, 0.104f, 0.023f),
            new BodyRing(-0.828f, 0.081f, 0.150f, 0.093f, 0.025f),
            new BodyRing(-0.794f, 0.071f, 0.085f, 0.086f, 0.006f),
            new BodyRing(-0.767f, 0.063f, 0.060f, 0.072f, 0.004f));

        static Mesh sole;
        public static Mesh Sole => sole != null ? sole : sole = Shape("Rubber outsole",
            new BodyRing(-0.902f, 0.082f, 0.168f, 0.101f, 0.022f),
            new BodyRing(-0.894f, 0.087f, 0.171f, 0.106f, 0.022f),
            new BodyRing(-0.878f, 0.087f, 0.171f, 0.106f, 0.022f));

        static Mesh head;
        public static Mesh Head => head != null ? head : head = Shape("Sculpted face",
            new BodyRing(1.665f, 0.065f, 0.091f, 0.070f, 0.023f),
            new BodyRing(1.698f, 0.105f, 0.126f, 0.107f, 0.019f),
            new BodyRing(1.746f, 0.144f, 0.154f, 0.140f, 0.008f),
            new BodyRing(1.790f, 0.168f, 0.176f, 0.167f, 0.004f),
            new BodyRing(1.837f, 0.195f, 0.191f, 0.187f),
            new BodyRing(1.881f, 0.204f, 0.194f, 0.193f),
            new BodyRing(1.916f, 0.198f, 0.190f, 0.196f, -0.004f),
            new BodyRing(1.959f, 0.200f, 0.194f, 0.192f, -0.004f),
            new BodyRing(2.006f, 0.186f, 0.178f, 0.178f, -0.009f),
            new BodyRing(2.054f, 0.146f, 0.137f, 0.139f, -0.011f),
            new BodyRing(2.091f, 0.083f, 0.078f, 0.078f, -0.014f),
            new BodyRing(2.104f, 0.027f, 0.025f, 0.026f, -0.014f));

        static Mesh hair;
        public static Mesh Hair => hair != null ? hair : hair = BuildHairline();

        static Mesh BuildHairline()
        {
            const int sides = 28;
            const int rows = 9;
            var vertices = new Vector3[sides * rows + 1];
            var triangles = new int[sides * (rows * 2 - 1) * 3];
            vertices[0] = new Vector3(0f, 2.142f, -0.026f);
            int cursor = 0;
            for (int row = 0; row < rows; row++)
            {
                for (int i = 0; i < sides; i++)
                {
                    float azimuth = i * Mathf.PI * 2f / sides;
                    float front = Mathf.Sin(azimuth);
                    float hem = Mathf.Lerp(2.08f, 1.26f, Mathf.InverseLerp(-0.76f, 0.93f, front));
                    hem += Mathf.Sin(azimuth * 7f + 0.41f) * 0.044f;
                    float polar = (row + 1f) / rows * hem;
                    float coverage = 1f + 0.015f * Mathf.Sin(azimuth * 12f + polar * 4.5f);
                    int a = 1 + row * sides + i;
                    int b = 1 + row * sides + (i + 1) % sides;
                    vertices[a] = new Vector3(Mathf.Cos(azimuth) * Mathf.Sin(polar) * 0.229f * coverage,
                        1.882f + Mathf.Cos(polar) * 0.26f,
                        -0.026f + front * Mathf.Sin(polar) * 0.223f * coverage);
                    if (row == 0)
                    {
                        triangles[cursor++] = 0;
                        triangles[cursor++] = b;
                        triangles[cursor++] = a;
                    }
                    if (row == rows - 1) continue;
                    triangles[cursor++] = a;
                    triangles[cursor++] = b;
                    triangles[cursor++] = a + sides;
                    triangles[cursor++] = b;
                    triangles[cursor++] = b + sides;
                    triangles[cursor++] = a + sides;
                }
            }
            var mesh = new Mesh { name = "Contoured hairline", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Shape(string name, params BodyRing[] profile)
        {
            const int sides = 20;
            var vertices = new Vector3[profile.Length * sides + 2];
            var triangles = new int[(profile.Length - 1) * sides * 6 + sides * 6];
            int cursor = 0;
            int topRing = (profile.Length - 1) * sides;
            int bottomCenter = vertices.Length - 2;
            int topCenter = vertices.Length - 1;
            vertices[bottomCenter] = new Vector3(0f, profile[0].y, profile[0].center);
            BodyRing top = profile[profile.Length - 1];
            vertices[topCenter] = new Vector3(0f, top.y, top.center);
            for (int ring = 0; ring < profile.Length; ring++)
            {
                var section = profile[ring];
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    float z = Mathf.Sin(angle);
                    int a = ring * sides + i;
                    int b = ring * sides + (i + 1) % sides;
                    vertices[a] = new Vector3(Mathf.Cos(angle) * section.width, section.y,
                        section.center + z * (z > 0f ? section.front : section.back));
                    if (ring == profile.Length - 1) continue;
                    triangles[cursor++] = a;
                    triangles[cursor++] = a + sides;
                    triangles[cursor++] = b;
                    triangles[cursor++] = b;
                    triangles[cursor++] = a + sides;
                    triangles[cursor++] = b + sides;
                }
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                triangles[cursor++] = bottomCenter;
                triangles[cursor++] = i;
                triangles[cursor++] = next;
                triangles[cursor++] = topCenter;
                triangles[cursor++] = topRing + next;
                triangles[cursor++] = topRing + i;
            }
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static void WearMesh(Transform parent, Mesh mesh, Color color, Vector3 scale)
    {
        var section = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        section.transform.SetParent(parent, false);
        section.transform.localScale = scale;
        section.GetComponent<MeshFilter>().sharedMesh = mesh;
        section.GetComponent<MeshRenderer>().sharedMaterial = Mats.Get(color);
    }

    static void BuildHair(Transform root, int style, Color hair)
    {
        if (style >= 0 && style <= 4)
            WearMesh(root, AvatarMeshes.Hair, hair, Vector3.one);
        switch (style)
        {
            case 1: // Long
                var back = P(PrimitiveType.Capsule, root, new Vector3(0f, 1.737f, -0.148f), new Vector3(0.42f, 0.235f, 0.15f), hair);
                back.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
                foreach (float side in new[] { -1f, 1f })
                {
                    var lockOfHair = P(PrimitiveType.Capsule, root, new Vector3(side * 0.180f, 1.784f, -0.015f),
                        new Vector3(0.103f, 0.196f, 0.16f), hair);
                    lockOfHair.transform.localRotation = Quaternion.Euler(12f, 0f, side * -8f);
                }
                break;
            case 2: // Ponytail
                P(PrimitiveType.Sphere, root, new Vector3(0f, 1.95f, -0.25f), Vector3.one * 0.15f, hair);
                var tail = P(PrimitiveType.Capsule, root, new Vector3(0f, 1.76f, -0.3f), new Vector3(0.11f, 0.16f, 0.11f), hair);
                tail.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
                break;
            case 3: // Bun
                P(PrimitiveType.Sphere, root, new Vector3(0f, 2.15f, -0.08f), Vector3.one * 0.2f, hair);
                break;
            case 4: // Spiky
                for (int i = 0; i < 7; i++)
                {
                    float ang = i / 7f * Mathf.PI * 2f;
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * 0.12f, 2.1f, Mathf.Sin(ang) * 0.12f - 0.04f);
                    var spike = P(PrimitiveType.Sphere, root, pos, new Vector3(0.083f, 0.16f, 0.086f), hair);
                    spike.transform.localRotation = Quaternion.Euler(Mathf.Sin(ang) * -25f, 0f, Mathf.Cos(ang) * 25f) * Quaternion.Euler(0f, 45f, 0f);
                }
                P(PrimitiveType.Sphere, root, new Vector3(0f, 2.13f, -0.04f), new Vector3(0.115f, 0.16f, 0.12f), hair);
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
                foreach (float side in new[] { -1f, 1f })
                {
                    var frame = Pivot(root, "Glasses rim", new Vector3(side * 0.085f, 1.908f, 0.216f));
                    frame.localRotation = Quaternion.Euler(0f, side * 11f, 0f);
                    foreach (float edge in new[] { -1f, 1f })
                    {
                        P(PrimitiveType.Cube, frame, Vector3.right * (edge * 0.058f), new Vector3(0.009f, 0.069f, 0.012f), dark);
                        P(PrimitiveType.Cube, frame, Vector3.up * (edge * 0.032f), new Vector3(0.119f, 0.010f, 0.013f), dark);
                    }
                    var temple = P(PrimitiveType.Cube, root, new Vector3(side * 0.167f, 1.928f, 0.081f),
                        new Vector3(0.010f, 0.012f, 0.237f), dark);
                    temple.transform.localRotation = Quaternion.Euler(0f, -side * 13f, 0f);
                }
                P(PrimitiveType.Cube, root, new Vector3(0f, 1.918f, 0.225f), new Vector3(0.052f, 0.009f, 0.011f), dark);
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

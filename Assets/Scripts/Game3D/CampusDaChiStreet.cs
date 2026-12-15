using System.Collections.Generic;
using UnityEngine;

public partial class CampusWorld
{
    const float DaChiShopLine = 18.45f;
    const float DaChiStart = 27f;
    const float DaChiLaneEdge = 7.22f;
    const float DaChiParkingEdge = 9.58f;
    const float DaChiPavingEdge = 12.76f;
    const float DaChiMedianHalfWidth = 0.87f;
    const float DaChiCrossStreetHalfWidth = 3.1f;
    static readonly float[] DaChiCrossStreets = { 92f, 159f };

    static readonly Color32 StreetCurb = new Color32(158, 154, 138, 255);
    static readonly Color32 StreetPaving = new Color32(200, 193, 178, 255);
    static readonly Color32 StreetPaint = new Color32(225, 219, 201, 255);
    static readonly Color32 MedianEdgePaint = new Color32(220, 178, 75, 255);
    readonly List<Rect> streetMedianRects = new List<Rect>();
    const float UniversityRoadHalfWidth = 4.74f;
    const float DaChiApproachHalfWidth = 5f;
    const float DaChiCornerRadius = 4.5f;
    const float DaChiCrosswalkDepth = 1.32f;
    const float ApproachPavingHeight = 0.110f;
    static Vector3 UniversityRoadCenter => GateIslandPosition + Vector3.back * 0.92f;
    static float DaChiCornerStart => MainGateZ - UniversityRoadCenter.z + UniversityRoadHalfWidth;
    static float DaChiCrosswalkDistance => DaChiCornerStart + DaChiCornerRadius + 0.71f;

    void BuildUniversityRoad()
    {
        const float roadHalfWidth = UniversityRoadHalfWidth;
        const float roadOuterX = 76f;
        const float roadInnerX = 8.0f;
        Vector3 center = UniversityRoadCenter;
        Road("University Road gate intersection", center + Vector3.back * 0.08f,
            new Vector2(roadInnerX * 2f, roadHalfWidth * 2f), Surface.Asphalt);
        var paint = new List<Vector3>();
        var yellow = new List<Vector3>();
        AddZebraAcrossZ(paint, DaChiPoint(0f, DaChiCrosswalkDistance),
            DaChiApproachHalfWidth * 2f, DaChiCrosswalkDepth, 13);

        foreach (float side in new[] { -1f, 1f })
        {
            float run = roadOuterX - roadInnerX;
            float midX = side * (roadInnerX + run * 0.5f);
            Road("University Road Section 1", center + Vector3.right * midX,
                new Vector2(run, roadHalfWidth * 2f), Surface.Asphalt);

            foreach (float edge in new[] { -1f, 1f })
            {
                float walkZ = center.z + edge * (roadHalfWidth + 1.37f);
                float curbZ = center.z + edge * (roadHalfWidth - 0.18f);
                if (side > 0f && edge > 0f)
                {
                    BuildUniversitySidewalk(roadInnerX, GateParkingEntranceMin, walkZ);
                    BuildUniversitySidewalk(GateParkingEntranceMax, roadOuterX, walkZ);
                    AddStreetMark(paint, new Vector3((12.65f + GateParkingEntranceMin) * 0.5f, 0f, curbZ),
                        GateParkingEntranceMin - 12.65f, 0.10f);
                    AddStreetMark(paint, new Vector3((GateParkingEntranceMax + 74.95f) * 0.5f, 0f, curbZ),
                        74.95f - GateParkingEntranceMax, 0.10f);
                }
                else
                {
                    float nearEnd = edge < 0f ? DaChiApproachHalfWidth + DaChiCornerRadius : roadInnerX;
                    BuildUniversitySidewalk(side * nearEnd, side * roadOuterX, walkZ);
                    AddStreetMark(paint, new Vector3(side * 43.8f, 0f, curbZ), 62.3f, 0.10f);
                }
                AddStreetMark(yellow, center + new Vector3(side * 43.8f, 0f, edge * 0.91f), 60.2f, 0.10f);
                for (float x = 14.5f; x < roadOuterX - 2f; x += 6.5f)
                    AddStreetMark(paint, center + new Vector3(side * x, 0f, edge * 2.85f), 2.6f, 0.105f);
            }
            AddZebraAcrossX(paint, center + Vector3.right * (side * 10.9f), roadHalfWidth * 2f - 0.36f, 1.48f, 12);

            const float medianNear = 13.2f;
            const float medianFar = 73.4f;
            float medianLength = medianFar - medianNear;
            Vector3 median = center + Vector3.right * (side * (medianNear + medianLength * 0.5f));
            var rotated = Quaternion.Euler(0f, 90f, 0f);
            BuildPlantedMedian("University Road planted median", median, 0.78f, medianLength, rotated);
            streetMedianRects.Add(new Rect(median.x - medianLength * 0.5f, median.z - 0.78f, medianLength, 1.56f));
            for (int tree = 0; tree < 9; tree++)
            {
                float x = side * (15.25f + tree * 6.58f);
                SpawnTree(center + new Vector3(x, 0.18f, 0f), CampusTreeSpecies.Broadleaf, 1.51f, 1.42f + tree % 3 * 0.20f);
            }
            foreach (float lamp in new[] { 20.65f, 43.4f, 65.85f })
                BuildGateStreetLamp(center + new Vector3(side * lamp, 0.16f, 0f), 90f);
        }

        PaintStreet("University Road zebra crossings and white markings", paint, StreetPaint, 0.093f);
        PaintStreet("University Road median edge lines", yellow, MedianEdgePaint);
    }

    void BuildUniversitySidewalk(float start, float end, float z)
    {
        var center = new Vector3((start + end) * 0.5f, 0f, z);
        float length = Mathf.Abs(end - start);
        Road("University Road tiled sidewalk", center, new Vector2(length, 2.74f), Surface.Paving, 0.047f, StreetPaving);
        Box("University Road sidewalk base", root, center + Vector3.up * 0.019f,
            new Vector3(length, 0.10f, 2.74f), StreetCurb, true);
    }

    public const string Donburi = "da_chi_donburi";
    public const string RedNoodleHouse = "da_chi_red_noodles";
    public const string OrientalBreakfast = "da_chi_oriental_breakfast";
    public const string MorningKitchen = "da_chi_morning_kitchen";
    public const string XianSheng = "da_chi_xiansheng";
    public const string FengZheng = "da_chi_fengzheng";

    void BuildDaChiShopRows()
    {
        BuildQingHuoTang(DaChiPoint(DaChiShopLine, 43.4f));
        BuildQilixiang(DaChiPoint(DaChiShopLine, 51.1f));
        BuildFriedChickenStall(DaChiPoint(DaChiShopLine, 58.7f));
        BuildATangGe(DaChiPoint(DaChiShopLine, 66.4f));
        BuildDaChiWestShops();
        BuildTeasOriginal(DaChiPoint(-DaChiShopLine, 117.3f));

        Color ivory = new Color32(248, 234, 197, 255);
        Color white = new Color32(234, 230, 215, 255);
        Color blue = new Color32(31, 60, 103, 255);
        Color red = new Color32(170, 48, 36, 255);
        Color orange = new Color32(188, 73, 44, 255);
        Color charcoal = new Color32(52, 51, 46, 255);
        Color green = new Color32(43, 108, 84, 255);
        Color tan = new Color32(160, 112, 73, 255);

        BuildDaChiDiningFront(Donburi, "丼飽處×味自慢", "丼飯・咖哩", DaChiPoint(DaChiShopLine, 101.7f),
            Vector3.left, charcoal, blue, white);
        BuildDaChiDiningFront(RedNoodleHouse, "紅樓極麵", "麵食", DaChiPoint(DaChiShopLine, 110.0f),
            Vector3.left, tan, red, ivory);
        BuildDaChiDiningFront(OrientalBreakfast, "巧沛東方美", "早午餐", DaChiPoint(DaChiShopLine, 118.3f),
            Vector3.left, green, orange, ivory);
        BuildDaChiDiningFront(XianSheng, "鮮盛食堂", "炒飯・鍋燒", DaChiPoint(-DaChiShopLine, 100.9f),
            Vector3.right, charcoal, ivory, charcoal);
        BuildDaChiDiningFront(MorningKitchen, "晨間廚房", "La Morning", DaChiPoint(-DaChiShopLine, 109.1f),
            Vector3.right, blue, blue, ivory);
        BuildDaChiDiningFront(FengZheng, "豐正食堂", "台式料理", DaChiPoint(26.9f, DaChiCrossStreets[0] - 7.0f),
            Vector3.back, charcoal, tan, ivory);

        foreach (float distance in new[] { 35.3f, 74.3f, 82.2f, 139.7f, 182.45f, 190.55f })
            BuildClosedDaChiFront(DaChiPoint(DaChiShopLine, distance), Vector3.left, (int)distance % 3);
        foreach (float distance in new[] { 125.6f, 150.0f, 168.0f, 190.5f })
            BuildClosedDaChiFront(DaChiPoint(-DaChiShopLine, distance), Vector3.right, (int)distance % 3);

        BuildDaChiUpperFloors(DaChiPoint(26.8f, 51.2f), Vector3.left, 21.9f, 3, new Color32(182, 163, 132, 255));
        BuildDaChiUpperFloors(DaChiPoint(-26.8f, 68.9f), Vector3.right, 20.9f, 3, new Color32(168, 157, 140, 255));
        BuildDaChiUpperFloors(DaChiPoint(-26.7f, 114.4f), Vector3.right, 24.9f, 5, new Color32(177, 181, 173, 255));
        BuildDaChiUpperFloors(DaChiPoint(26.6f, 115.3f), Vector3.left, 19.9f, 4, new Color32(190, 172, 146, 255));
        BuildDaChiUpperFloors(DaChiPoint(25.8f, 174.2f), Vector3.left, 14.9f, 3, new Color32(170, 159, 143, 255));
    }

    void BuildDaChiDiningFront(string id, string name, string subtitle, Vector3 center, Vector3 facing,
        Color frame, Color fascia, Color ink)
    {
        var shop = BuildDaChiShop(id, name, "點餐", center, facing, frame, null);
        Color dark = new Color32(44, 49, 44, 255);
        Color window = new Color32(60, 86, 84, 255);
        Color metal = new Color32(193, 189, 168, 255);

        Box("Dining room back screen", shop, new Vector3(0f, 1.53f, -0.68f), new Vector3(7.1f, 2.98f, 0.15f), dark, true);
        Box("Door threshold", shop, new Vector3(0f, 0.08f, 3.83f), new Vector3(6.85f, 0.16f, 0.78f), metal, false);
        Box("Front sign panel", shop, new Vector3(0f, 3.76f, 4.57f), new Vector3(7.24f, 1.27f, 0.17f),
            fascia, false).GetComponent<Renderer>().sharedMaterial = Mats.Get(fascia, true);
        var title = StorefrontText(shop, name, new Vector3(0f, 3.96f, 4.67f), new Vector2(7.04f, 0.69f), name.Length > 6 ? 7.9f : 10.7f);
        title.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        title.color = ink;
        var subtitleText = StorefrontText(shop, subtitle, new Vector3(0f, 3.44f, 4.67f), new Vector2(6.9f, 0.34f), 3.8f);
        subtitleText.color = id == MorningKitchen ? new Color32(241, 175, 67, 255) : ink;

        Color awning = Color.Lerp(fascia, dark, 0.16f);
        var cloth = Box("Store canvas awning", shop, new Vector3(0f, 2.94f, 4.80f),
            new Vector3(7.37f, 0.12f, 1.24f), awning, false);
        cloth.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
        Box("Awning valance", shop, new Vector3(0f, 2.82f, 5.43f), new Vector3(7.40f, 0.19f, 0.074f), fascia, false);
        if (id == RedNoodleHouse)
        {
            for (int scallop = 0; scallop < 19; scallop++)
                Prim(PrimitiveType.Sphere, "Red cloth awning scallop", shop, new Vector3((scallop - 9) * 0.38f, 2.73f, 5.43f),
                    new Vector3(0.381f, 0.141f, 0.075f), fascia, false);
            foreach (float side in new[] { -1f, 1f })
                Box("Red storefront column", shop, new Vector3(side * 3.45f, 1.43f, 3.91f),
                    new Vector3(0.22f, 2.86f, 0.25f), fascia, false);
        }
        if (id == OrientalBreakfast)
            Box("Green tiled entrance step", shop, new Vector3(0f, 0.098f, 4.01f),
                new Vector3(6.97f, 0.195f, 0.72f), frame, false);
        for (int bay = -1; bay <= 1; bay++)
        {
            float x = bay * 2.24f;
            Box("Streetfront window frame", shop, new Vector3(x, 1.42f, 3.72f), new Vector3(2.21f, 2.68f, 0.18f), frame, false);
            if (bay != 0)
            {
                Box("Streetfront dark glass", shop, new Vector3(x, 1.73f, 3.82f), new Vector3(1.99f, 1.80f, 0.046f), window, false);
                Box("Window bottom panel", shop, new Vector3(x, 0.57f, 3.85f), new Vector3(1.98f, 0.52f, 0.10f), Color.Lerp(fascia, frame, 0.58f), false);
            }
            else
            {
                Box("Recessed shop doorway", shop, new Vector3(x, 1.39f, 3.82f), new Vector3(1.98f, 2.53f, 0.046f), dark, false);
                Box("Glass entrance door", shop, new Vector3(0.54f, 1.39f, 3.85f), new Vector3(0.79f, 2.42f, 0.043f), window, false);
            }
            Box("Aluminium frame mullion", shop, new Vector3(x + 0.13f, 1.43f, 3.86f), new Vector3(0.063f, 2.52f, 0.064f), metal, false);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 pot = new Vector3(side * 3.13f, 0.21f, 4.38f);
            Prim(PrimitiveType.Cylinder, "Ceramic streetfront planter", shop, pot, new Vector3(0.46f, 0.20f, 0.46f),
                new Color32(142, 85, 59, 255), false);
            Prim(PrimitiveType.Sphere, "Streetfront plant", shop, pot + Vector3.up * 0.39f, new Vector3(0.52f, 0.53f, 0.49f),
                new Color32(69, 102, 55, 255), false);
        }
    }

    void BuildClosedDaChiFront(Vector3 center, Vector3 facing, int finish)
    {
        var frames = new Color32[] { new Color32(103, 98, 88, 255), new Color32(86, 106, 92, 255), new Color32(143, 118, 92, 255) };
        Color frame = frames[finish];
        var shop = BuildDaChiShop(null, "Da Chi row house frontage", null, center, facing, frame, null);
        Box("Closed storefront", shop, new Vector3(0f, 1.48f, 3.74f), new Vector3(6.87f, 2.82f, 0.16f), frame, true);
        for (int slat = 0; slat < 18; slat++)
            Box("Storefront shutter slat", shop, new Vector3(0f, 0.19f + slat * 0.146f, 3.84f),
                new Vector3(6.83f, 0.108f, 0.045f), Color.Lerp(frame, StreetCurb, 0.37f), false);
        Box("Roof fascia", shop, new Vector3(0f, 3.21f, 4.70f), new Vector3(7.5f, 0.26f, 0.14f), StreetCurb, false);
    }

    void BuildDaChiUpperFloors(Vector3 center, Vector3 facing, float width, int floors, Color stucco)
    {
        var row = CampusSite("Da Chi upper-floor accommodation", center, facing);
        const float depth = 7.15f;
        float height = floors * 2.48f + 0.42f;
        Color glass = new Color32(54, 71, 68, 255);
        var wall = Box("Textured stucco facade", row, Vector3.up * height * 0.5f, new Vector3(width, height, depth), stucco, true);
        TextureBox(wall, Surface.Concrete, stucco, 2.6f);
        Box("Concrete parapet", row, Vector3.up * (height + 0.11f), new Vector3(width + 0.25f, 0.26f, depth + 0.19f), stucco, false);
        for (int storey = 1; storey < floors; storey++)
        {
            float y = 1.15f + storey * 2.48f;
            for (float x = -width * 0.5f + 1.35f; x < width * 0.5f - 0.7f; x += 2.31f)
            {
                Box("Deep upper-floor window", row, new Vector3(x, y, depth * 0.5f + 0.018f),
                    new Vector3(1.12f, 1.28f, 0.069f), glass, false);
                Box("Facade sunshade", row, new Vector3(x, y + 0.75f, depth * 0.5f + 0.135f),
                    new Vector3(1.38f, 0.105f, 0.35f), stucco, false);
                Box("Window sash", row, new Vector3(x, y, depth * 0.5f + 0.065f),
                    new Vector3(0.059f, 1.26f, 0.038f), StreetCurb, false);
            }
        }
        buildingAreas.Add(CampusFootprint(row, Vector2.zero, new Vector2(width, depth)));
        buildingRects.Add(CampusFootprint(row, Vector2.zero, new Vector2(width, depth)));
    }

    void BuildDaChiRoads()
    {
        Road("Da Chi entrance approach", DaChiPoint(0f, DaChiCornerStart * 0.5f),
            new Vector2(DaChiApproachHalfWidth * 2f, DaChiCornerStart), Surface.Asphalt);
        BuildDaChiApproach();

        Road("Shennong Road", DaChiPoint(0f, (DaChiLength + DaChiStart) * 0.5f),
            new Vector2(2f * DaChiLaneEdge, DaChiLength - DaChiStart), Surface.Asphalt);

        float start = DaChiStart;
        for (int b = 0; b <= DaChiCrossStreets.Length; b++)
        {
            float end = b < DaChiCrossStreets.Length ? DaChiCrossStreets[b] - DaChiCrossStreetHalfWidth - 2.2f : DaChiLength;
            BuildDaChiStreetBlock(start, end, b);
            if (b == DaChiCrossStreets.Length) break;
            BuildDaChiCrossStreet(DaChiCrossStreets[b], b);
            start = DaChiCrossStreets[b] + DaChiCrossStreetHalfWidth + 2.2f;
        }
    }

    void BuildDaChiApproach()
    {
        var sections = new List<(float distance, float curb, float westEdge, float eastEdge)>();
        const int curveSections = 8;
        for (int i = 0; i <= curveSections; i++)
        {
            float fraction = (float)i / curveSections;
            float angle = Mathf.PI * fraction * 0.5f;
            float distance = DaChiCornerStart + DaChiCornerRadius * (1f - Mathf.Cos(angle));
            float curb = DaChiApproachHalfWidth + DaChiCornerRadius * (1f - Mathf.Sin(angle));
            sections.Add((distance, curb, Mathf.Lerp(29.2f, 25.6f, fraction), Mathf.Lerp(20.5f, 19.0f, fraction)));
        }
        sections.Add((DaChiCrosswalkDistance + DaChiCrosswalkDepth * 0.5f, 5.26f, 24.4f, 18.4f));
        sections.Add((21.6f, 6.06f, 21.9f, 17.1f));
        sections.Add((24.25f, 7.1f, 18.4f, 15.8f));
        sections.Add((DaChiStart, DaChiParkingEdge, DaChiPavingEdge + 1.85f, DaChiPavingEdge + 1.85f));

        var asphalt = new Vector3[sections.Count * 2];
        for (int i = 0; i < sections.Count; i++)
        {
            var section = sections[i];
            asphalt[i * 2] = DaChiPoint(-section.curb, section.distance) + Vector3.up * 0.054f;
            asphalt[i * 2 + 1] = DaChiPoint(section.curb, section.distance) + Vector3.up * 0.054f;
        }
        BuildDaChiApproachRibbon("Curb-to-curb asphalt at Shennong Road", asphalt, Surface.Asphalt, Color.white, false);
        roadRects.Add(Rect.MinMaxRect(-DaChiParkingEdge, MainGateZ - DaChiStart, DaChiParkingEdge, MainGateZ - DaChiCornerStart));

        Color32 plazaPaving = new Color32(192, 178, 152, 255);
        Color32 crossingPaving = new Color32(194, 137, 120, 255);
        foreach (float side in new[] { -1f, 1f })
        {
            var walk = new Vector3[sections.Count * 2];
            var plaza = new Vector3[walk.Length];
            int inner = side > 0f ? 0 : 1;
            int outer = 1 - inner;
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                int row = i * 2;
                float pavingEdge = side > 0f ? section.eastEdge : section.westEdge;
                float walkEdge = section.curb + DaChiPavingEdge - DaChiParkingEdge;
                walk[row + inner] = DaChiPoint(side * section.curb, section.distance) + Vector3.up * ApproachPavingHeight;
                walk[row + outer] = DaChiPoint(side * walkEdge, section.distance) + Vector3.up * ApproachPavingHeight;
                plaza[row + inner] = walk[row + outer];
                plaza[row + outer] = DaChiPoint(side * pavingEdge, section.distance) + Vector3.up * ApproachPavingHeight;
                if (i == 0) continue;

                var from = walk[row - 2 + inner];
                var to = walk[row + inner];
                bool atCrosswalk = i == curveSections + 1;
                if (atCrosswalk)
                {
                    // Pink setts cover the crossing landing and follow the corner's curb line.
                    var landing = new Vector3[4];
                    landing[inner] = from;
                    landing[outer] = from + Vector3.right * (side * 2.0f);
                    landing[2 + inner] = to;
                    landing[2 + outer] = to + Vector3.right * (side * 2.0f);
                    for (int corner = 0; corner < landing.Length; corner++)
                        landing[corner].y += 0.004f;
                    BuildDaChiApproachRibbon("Da Chi pink crossing landing", landing, Surface.Paving, crossingPaving, false);
                }
                else
                {
                    var curb = Box("Da Chi rounded stone curb", root, (from + to) * 0.5f - Vector3.up * 0.029f,
                        new Vector3(0.125f, 0.059f, Vector3.Distance(from, to) + 0.015f), StreetCurb, false);
                    curb.transform.rotation = Quaternion.LookRotation(to - from);
                }
            }
            BuildDaChiApproachRibbon("Tiled pedestrian connection at the gate", walk, Surface.Paving, StreetPaving, true);
            BuildDaChiApproachRibbon("Paved Da Chi corner forecourt", plaza, Surface.Paving, plazaPaving, true);
            float edge = side > 0f ? sections[0].eastEdge : sections[0].westEdge;
            roadRects.Add(Rect.MinMaxRect(side < 0f ? -edge : DaChiApproachHalfWidth, MainGateZ - DaChiStart,
                side < 0f ? -DaChiApproachHalfWidth : edge, MainGateZ - DaChiCornerStart));
        }
    }

    void BuildDaChiApproachRibbon(string name, Vector3[] vertices, Surface material, Color tint, bool walkable)
    {
        var triangles = new int[(vertices.Length / 2 - 1) * 6];
        for (int row = 0; row < vertices.Length / 2 - 1; row++)
        {
            int i = row * 2;
            int t = row * 6;
            triangles[t] = i;
            triangles[t + 1] = i + 1;
            triangles[t + 2] = i + 2;
            triangles[t + 3] = i + 2;
            triangles[t + 4] = i + 1;
            triangles[t + 5] = i + 3;
        }
        var strip = BuildEntranceSurface(name, vertices, triangles, StreetPaving);
        ApplyStreetSurface(strip, vertices, material, tint);
        if (walkable)
            strip.AddComponent<MeshCollider>().sharedMesh = strip.GetComponent<MeshFilter>().sharedMesh;
    }

    void BuildDaChiStreetBlock(float start, float end, int block)
    {
        float length = end - start;
        float middle = (start + end) * 0.5f;
        var white = new List<Vector3>();
        var gold = new List<Vector3>();
        float medianStart = start + 0.7f;
        float medianEnd = end - 0.7f;

        AddShennongMedian(medianStart, medianEnd);
        for (float distance = start + 4f; distance < end - 2f; distance += 7.7f)
        {
            float scale = 0.76f + ((block + Mathf.RoundToInt(distance)) % 4) * 0.09f;
            BuildDaChiTree(DaChiPoint(0f, distance) + Vector3.up * 0.19f, scale);
        }
        for (float distance = start + 9.2f; distance < end - 2f; distance += 23.1f)
            BuildGateStreetLamp(DaChiPoint(0.45f, distance) + Vector3.up * 0.16f);

        float parkingCenter = (DaChiLaneEdge + DaChiParkingEdge) * 0.5f;
        var scooterColors = new Color32[]
        {
            new Color32(47, 52, 55, 255), new Color32(90, 43, 47, 255),
            new Color32(89, 110, 123, 255), new Color32(173, 163, 143, 255)
        };
        foreach (float side in new[] { -1f, 1f })
        {
            Road("Scooter parking strip", DaChiPoint(side * parkingCenter, middle),
                new Vector2(DaChiParkingEdge - DaChiLaneEdge, length), Surface.Concrete, -0.003f, StreetPaving);
            BuildDaChiWalk(side, start, end);
            AddStreetMark(white, DaChiPoint(side * (DaChiLaneEdge - 0.06f), middle), 0.12f, length);
            AddStreetMark(gold, DaChiPoint(side * (DaChiMedianHalfWidth + 0.105f), middle),
                0.10f, medianEnd - medianStart);
            for (float distance = start + 2f; distance < end - 2f; distance += 6.1f)
                AddStreetMark(white, DaChiPoint(side * 4.04f, distance), 0.105f, 2.6f);

            for (int bay = 0; start + 1.2f + bay * 1.22f < end - 1.35f; bay++)
            {
                float distance = start + 1.2f + bay * 1.22f;
                bool landscaped = bay % 12 == 6 || bay % 12 == 7;
                if (bay % 12 == 6)
                {
                    Vector3 treeBed = DaChiPoint(side * (DaChiParkingEdge - 0.72f), distance + 0.61f);
                    Box("Parking tree bed", root, treeBed + Vector3.up * 0.07f, new Vector3(1.42f, 0.14f, 2.37f), StreetCurb, false);
                    var soil = Box("Parking tree planting", root, treeBed + Vector3.up * 0.13f,
                        new Vector3(1.24f, 0.10f, 2.18f), new Color32(96, 106, 65, 255), false);
                    TextureBox(soil, Surface.Lawn, StreetPaving, 2.8f);
                    BuildDaChiTree(treeBed + Vector3.up * 0.18f, 0.93f);
                    if (bay < 22) BuildStreetBench(DaChiPoint(side * (DaChiPavingEdge - 0.39f), distance));
                }
                if (landscaped) continue;
                AddStreetMark(white, DaChiPoint(side * parkingCenter, distance - 0.61f),
                    DaChiParkingEdge - DaChiLaneEdge - 0.15f, 0.067f);
                if (bay % 9 != 1 && bay % 9 != 2 && (bay > 22 || bay % 11 != 10)) continue;

                var scooter = BuildScooter(root, scooterColors[(bay / 3 + block + (side > 0f ? 1 : 0)) % scooterColors.Length]);
                scooter.root.name = "Parked scooter";
                MakeParked(scooter);
                scooter.root.SetPositionAndRotation(DaChiPoint(side * parkingCenter, distance),
                    Quaternion.Euler(0f, side * 88f + (bay % 3 - 1) * 4f, -5f));
            }
        }
        PaintStreet("Shennong white road markings", white, StreetPaint);
        PaintStreet("Shennong yellow median markings", gold, MedianEdgePaint);
    }

    void BuildDaChiWalk(float side, float start, float end)
    {
        float length = end - start;
        float middle = (start + end) * 0.5f;
        Road("Da Chi tiled pedestrian sidewalk", DaChiPoint(side * (DaChiParkingEdge + DaChiPavingEdge) * 0.5f, middle),
            new Vector2(DaChiPavingEdge - DaChiParkingEdge, length), Surface.Paving, 0.060f, StreetPaving);
        Box("Da Chi sidewalk ground", root, DaChiPoint(side * (DaChiParkingEdge + DaChiPavingEdge) * 0.5f, middle) + Vector3.up * 0.023f,
            new Vector3(DaChiPavingEdge - DaChiParkingEdge, 0.146f, length), StreetCurb, true);
        Box("Da Chi granite curb", root, DaChiPoint(side * DaChiParkingEdge, middle) + Vector3.up * 0.050f,
            new Vector3(0.18f, 0.12f, length), StreetCurb, false);
        Road("Da Chi shop forecourt", DaChiPoint(side * (DaChiPavingEdge + 1.85f * 0.5f), middle),
            new Vector2(1.85f, length), Surface.Concrete, 0.018f, new Color32(200, 191, 172, 255));
    }

    void BuildDaChiCrossStreet(float distance, int index)
    {
        string name = index == 0 ? "神農一街" : "神農二街";
        float span = DaChiCrossStreetHalfWidth * 2f;
        Road(name, DaChiPoint(0f, distance), new Vector2(64f, span), Surface.Asphalt, 0.004f);
        var markings = new List<Vector3>();
        foreach (float side in new[] { -1f, 1f })
        {
            AddZebraAcrossZ(markings, DaChiPoint(0f, distance + side * (DaChiCrossStreetHalfWidth + 1.13f)),
                DaChiLaneEdge * 2f - 0.46f, 1.27f, 19);
            AddZebraAcrossX(markings, DaChiPoint(side * 10.3f, distance), span - 0.65f, 1.18f, 8);
            foreach (float corner in new[] { -1f, 1f })
            {
                Vector3 ramp = DaChiPoint(side * (DaChiParkingEdge + 1.15f),
                    distance + corner * (DaChiCrossStreetHalfWidth + 1.10f));
                Road("Da Chi corner paving", ramp, new Vector2(2.4f, 2.20f), Surface.Paving,
                    0.035f, new Color32(188, 143, 123, 255));
            }
            Road("Da Chi side street sidewalk", DaChiPoint(side * 24f, distance + side * (DaChiCrossStreetHalfWidth + 1f)),
                new Vector2(14.7f, 1.9f), Surface.Paving, 0.024f, StreetPaving);
        }
        PaintStreet(name + "斑馬線", markings, StreetPaint, 0.077f);

        var post = CampusSite(name + "路牌", DaChiPoint(13f, distance - DaChiCrossStreetHalfWidth - 1.5f), Vector3.left);
        Box("Street sign pole", post, Vector3.up * 1.54f, new Vector3(0.085f, 3.08f, 0.085f), StreetCurb, false);
        Box("Street sign plate", post, new Vector3(0f, 2.89f, 0.058f), new Vector3(2.0f, 0.38f, 0.09f),
            new Color32(33, 91, 69, 255), false);
        StorefrontText(post, name, new Vector3(0f, 2.89f, 0.11f), new Vector2(1.94f, 0.37f), 4.12f).color = Color.white;
    }

    void AddShennongMedian(float start, float end)
    {
        Vector3 center = DaChiPoint(0f, (start + end) * 0.5f);
        float length = end - start;
        BuildPlantedMedian("Shennong planted median", center, DaChiMedianHalfWidth, length, Quaternion.identity);
        streetMedianRects.Add(new Rect(-DaChiMedianHalfWidth, center.z - length * 0.5f, 2f * DaChiMedianHalfWidth, length));
    }

    void BuildPlantedMedian(string name, Vector3 center, float halfWidth, float length, Quaternion yaw)
    {
        var curb = Box(name, root, center + Vector3.up * 0.07f, new Vector3(halfWidth * 2f, 0.14f, length), StreetCurb, true);
        curb.transform.rotation = yaw;
        var lawn = Box("Median turf", root, center + Vector3.up * 0.143f,
            new Vector3(halfWidth * 2f - 0.21f, 0.073f, length - 0.22f), new Color32(109, 112, 69, 255), false);
        lawn.transform.rotation = yaw;
        TextureBox(lawn, Surface.Lawn, new Color32(211, 209, 173, 255), 2.8f);
    }

    void BuildDaChiTree(Vector3 position, float scale)
    {
        SpawnTree(position, CampusTreeSpecies.Broadleaf, 1.3f, scale);
        Color bark = new Color32(89, 76, 55, 255);
        for (int i = 0; i < 3; i++)
        {
            float turn = (i * 120f + position.z * 7f) * Mathf.Deg2Rad;
            var basePosition = position + new Vector3(Mathf.Cos(turn) * 0.7f, 0f, Mathf.Sin(turn) * 0.7f);
            Vector3 top = position + Vector3.up * 1.02f * scale;
            var brace = Box("Triangular tree support", root, (basePosition + top) * 0.5f,
                new Vector3(0.045f, 0.047f, Vector3.Distance(basePosition, top)), bark, false);
            brace.transform.rotation = Quaternion.LookRotation(top - basePosition);
        }
    }

    void BuildStreetBench(Vector3 position)
    {
        Box("Sidewalk stone bench", root, position + Vector3.up * 0.47f, new Vector3(0.49f, 0.095f, 1.36f), StreetCurb, false);
        foreach (float foot in new[] { -0.45f, 0.45f })
            Box("Bench leg", root, position + new Vector3(0f, 0.28f, foot), new Vector3(0.37f, 0.38f, 0.16f), StreetCurb, false);
    }

    static void AddStreetMark(List<Vector3> vertices, Vector3 center, float width, float length)
    {
        float x = width * 0.5f;
        float z = length * 0.5f;
        vertices.Add(center + new Vector3(-x, 0f, -z));
        vertices.Add(center + new Vector3(-x, 0f, z));
        vertices.Add(center + new Vector3(x, 0f, -z));
        vertices.Add(center + new Vector3(x, 0f, z));
    }

    static void AddZebraAcrossZ(List<Vector3> vertices, Vector3 center, float width, float depth, int stripes)
    {
        float pitch = width / stripes;
        for (int i = 0; i < stripes; i++)
            AddStreetMark(vertices, center + Vector3.right * ((i + 0.5f) * pitch - width * 0.5f), pitch * 0.54f, depth);
    }

    static void AddZebraAcrossX(List<Vector3> vertices, Vector3 center, float width, float depth, int stripes)
    {
        float pitch = width / stripes;
        for (int i = 0; i < stripes; i++)
            AddStreetMark(vertices, center + Vector3.forward * ((i + 0.5f) * pitch - width * 0.5f), depth, pitch * 0.54f);
    }

    void PaintStreet(string name, List<Vector3> quads, Color color, float height = 0.065f)
    {
        var vertices = quads.ToArray();
        var triangles = new int[vertices.Length / 4 * 6];
        for (int i = 0; i < vertices.Length; i += 4)
        {
            for (int corner = i; corner < i + 4; corner++) vertices[corner].y = height;
            int triangle = i / 4 * 6;
            triangles[triangle] = i;
            triangles[triangle + 1] = i + 1;
            triangles[triangle + 2] = i + 2;
            triangles[triangle + 3] = i + 2;
            triangles[triangle + 4] = i + 1;
            triangles[triangle + 5] = i + 3;
        }
        BuildEntranceSurface(name, vertices, triangles, color);
    }

    void ApplyStreetSurface(GameObject surface, Vector3[] vertices, Surface kind, Color tint)
    {
        var material = GetSurface(kind, tint);
        if (material == null) return;
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            uv[i] = new Vector2(vertices[i].x, vertices[i].z) / 2.8f;
        surface.GetComponent<MeshFilter>().sharedMesh.uv = uv;
        surface.GetComponent<Renderer>().sharedMaterial = material;
    }
}

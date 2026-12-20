using UnityEngine;

public partial class CampusWorld
{
    public const string YangSoyMilk = "da_chi_yang_soy_milk";
    public const string VietnamJin = "da_chi_vietnam_jin";
    public const string MorningHill = "da_chi_morning_hill";

    static readonly Color32 WestRoof = new Color32(108, 119, 119, 255);
    static readonly Color32 WestCreamAwning = new Color32(208, 204, 179, 255);
    static readonly Color32 WestSignRed = new Color32(164, 52, 42, 255);

    void BuildDaChiWestShops()
    {
        BuildYangSoyMilk(DaChiPoint(-DaChiShopLine, 34.7f));
        BuildWestNeighbor(DaChiPoint(-DaChiShopLine, 42.8f), new Color32(52, 76, 114, 255), WestCreamAwning);
        BuildVietnamJin(DaChiPoint(-DaChiShopLine, 50.9f));
        BuildWestNeighbor(DaChiPoint(-DaChiShopLine, 59f), new Color32(109, 126, 105, 255), new Color32(156, 165, 135, 255));
        BuildMorningHill(DaChiPoint(-DaChiShopLine, 67.1f));
        BuildWestNeighbor(DaChiPoint(-DaChiShopLine, 75.2f), new Color32(143, 110, 75, 255), WestSignRed, WestCreamAwning, true);
        BuildWestNeighbor(DaChiPoint(-DaChiShopLine, 83f), new Color32(52, 114, 96, 255),
            new Color32(70, 146, 121, 255), WestCreamAwning, true);

    }

    void BuildWestRoofSegment(Transform shop)
    {
        // Individual bay segments join into the continuous roof seen from the street.
        // Each segment belongs to its own shop so the indoor camera can see the interior.
        var roof = new GameObject("West row roof segment").transform;
        roof.SetParent(shop, false);
        roof.SetLocalPositionAndRotation(new Vector3(0f, 0f, -0.28f), Quaternion.Euler(0f, -90f, 0f));
        GabledRoof(roof, "Low continuous metal roof", 8.18f, 8.12f, 0.86f, Vector3.up * 3.34f, WestRoof, WestRoof);
        Box("West row roof ridge", roof, Vector3.up * 4.285f, new Vector3(0.22f, 0.13f, 8.12f), WestRoof, false);
    }

    void BuildYangSoyMilk(Vector3 center)
    {
        Color32 white = new Color32(230, 233, 224, 255);
        Color32 ink = new Color32(36, 40, 39, 255);
        Color32 gray = new Color32(97, 101, 94, 255);
        var shop = BuildDaChiShop(YangSoyMilk, "楊家豆漿", "點餐", center, Vector3.right, gray, null);
        BuildWestRoofSegment(shop);
        BuildWestAwning(shop, WestCreamAwning);
        BuildWestSignboard(shop, white, 3.73f);
        Box("Yang sign red baseline", shop, new Vector3(0f, 3.33f, 4.735f), new Vector3(7.2f, 0.095f, 0.035f), WestSignRed, false);
        StorefrontText(shop, "楊家豆漿", new Vector3(0.56f, 3.86f, 4.75f), new Vector2(5.1f, 0.70f), 8.7f).color = ink;
        StorefrontText(shop, "茶飲・點心\n美食・宵夜", new Vector3(-2.40f, 3.76f, 4.75f),
            new Vector2(2.15f, 0.52f), 2.8f).color = WestSignRed;
        var stamp = Prim(PrimitiveType.Cylinder, "Yang red sign stamp", shop, new Vector3(3.06f, 3.77f, 4.745f),
            new Vector3(0.30f, 0.020f, 0.30f), WestSignRed, false, true);
        stamp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        BuildWestShutter(shop, -1.64f, 3.04f, raised: true);
        BuildWestServiceWindow(shop, 1.58f, 3.09f, WestSignRed);
        StorefrontText(shop, "古早味豆漿", new Vector3(1.58f, 0.68f, 4.04f),
            new Vector2(2.9f, 0.38f), 4.65f).color = white;
        Box("Aluminum storefront mullion", shop, new Vector3(0f, 1.52f, 3.96f),
            new Vector3(0.11f, 2.86f, 0.16f), WestCreamAwning, false);
        Box("Shop menu placard", shop, new Vector3(-3.26f, 1.68f, 4.05f),
            new Vector3(0.28f, 1.48f, 0.07f), white, false);
        StorefrontText(shop, "豆\n漿\n蛋\n餅", new Vector3(-3.25f, 1.68f, 4.10f),
            new Vector2(0.25f, 1.39f), 2.45f).color = WestSignRed;
    }

    void BuildVietnamJin(Vector3 center)
    {
        Color32 warmYellow = new Color32(219, 191, 112, 255);
        Color32 ink = new Color32(52, 48, 40, 255);
        var shop = BuildDaChiShop(VietnamJin, "越南金小吃", "點餐", center, Vector3.right, ink, null);
        BuildWestRoofSegment(shop);
        BuildWestAwning(shop, new Color32(135, 91, 70, 255), WestCreamAwning);
        BuildWestShutter(shop, -0.45f, 5.15f, raised: true);
        BuildWestSignboard(shop, warmYellow, 3.73f);
        StorefrontText(shop, "越南金小吃", new Vector3(0f, 3.73f, 4.75f), new Vector2(6.86f, 0.67f), 8.15f).color = ink;
        float discZ = 4.28f;
        Box("Vietnam Jin round sign post", shop, new Vector3(1.84f, 4.39f, discZ), new Vector3(0.12f, 1.7f, 0.11f), ink, false);
        var disk = Prim(PrimitiveType.Cylinder, "Vietnam Jin round sign", shop, new Vector3(1.84f, 4.93f, discZ),
            new Vector3(1.05f, 0.072f, 1.05f), WestSignRed, false);
        disk.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        StorefrontText(shop, "金", new Vector3(1.84f, 4.95f, discZ + 0.078f), new Vector2(0.91f, 0.85f), 8.75f).color = warmYellow;
    }

    void BuildMorningHill(Vector3 center)
    {
        Color32 teal = new Color32(53, 128, 114, 255);
        Color32 white = new Color32(242, 234, 206, 255);
        var shop = BuildDaChiShop(MorningHill, "早安山丘", "點早餐", center, Vector3.right, teal, null);
        BuildWestRoofSegment(shop);
        BuildWestAwning(shop, teal);
        BuildWestServiceWindow(shop, 0.65f, 4.7f, teal);
        BuildWestSignboard(shop, teal, 3.77f);
        StorefrontText(shop, "早安山丘", new Vector3(0f, 3.78f, 4.75f), new Vector2(6.80f, 0.74f), 10.2f).color = white;
        Box("Morning Hill projecting sign", shop, new Vector3(-2.55f, 3.93f, 4.83f),
            new Vector3(0.12f, 0.92f, 0.78f), teal, false);
        Box("Morning Hill menu board", shop, new Vector3(3.18f, 1.48f, 4.08f),
            new Vector3(0.42f, 1.45f, 0.055f), white, false);
    }

    void BuildWestNeighbor(Vector3 center, Color fascia, Color awning, Color? stripe = null, bool open = false)
    {
        Color32 frame = new Color32(107, 99, 82, 255);
        // The reference shows these bays and their awnings, but their shop names are obscured.
        var shop = BuildDaChiShop(null, "Da Chi west storefront", null, center, Vector3.right, frame, null);
        BuildWestRoofSegment(shop);
        BuildWestAwning(shop, awning, stripe);
        Box("Neighbor facade band", shop, new Vector3(0f, 3.36f, 4.3f), new Vector3(7.26f, 0.59f, 0.15f), fascia, false);
        if (open)
            BuildWestServiceWindow(shop, 0.2f, 5.93f, fascia);
        else
            BuildWestShutter(shop, 0f, 6.88f);
    }

    void BuildWestAwning(Transform shop, Color canopy, Color? stripe = null)
    {
        var awning = new GameObject("Streetfront sloped awning").transform;
        awning.SetParent(shop, false);
        awning.SetLocalPositionAndRotation(new Vector3(0f, 3.00f, 4.73f), Quaternion.Euler(7.5f, 0f, 0f));
        Box("West shop awning sheet", awning, Vector3.zero, new Vector3(7.60f, 0.11f, 1.72f), canopy, false);
        Box("Awning front edge", awning, new Vector3(0f, -0.062f, 0.85f), new Vector3(7.61f, 0.15f, 0.085f), canopy, false);
        Color band = stripe ?? Color.Lerp(canopy, WestRoof, 0.40f);
        float bandWidth = stripe.HasValue ? 0.19f : 0.036f;
        for (int slat = 0; slat < 19; slat++)
        {
            float x = (slat - 9) * 0.40f;
            Box("Awning strip", awning, new Vector3(x, 0.060f, 0f), new Vector3(bandWidth, 0.02f, 1.72f), band, false);
            if (stripe.HasValue)
                Box("Striped valance", awning, new Vector3(x, -0.062f, 0.899f), new Vector3(bandWidth, 0.15f, 0.02f), band, false);
        }
    }

    void BuildWestSignboard(Transform shop, Color color, float y)
    {
        Prim(PrimitiveType.Cube, "West shop sign panel", shop, new Vector3(0f, y, 4.64f),
            new Vector3(7.23f, 0.93f, 0.17f), color, false, true);
    }

    void BuildWestShutter(Transform shop, float x, float width, bool raised = false)
    {
        Color32 steel = new Color32(86, 90, 87, 255);
        float shutterHeight = raised ? 0.32f : 2.78f;
        float bottom = raised ? 2.62f : 0.06f;
        Box("Dark roller shutter", shop, new Vector3(x, bottom + shutterHeight * 0.5f, 3.75f), new Vector3(width, shutterHeight, 0.17f), steel, !raised);
        for (int slat = 0; slat < (raised ? 2 : 21); slat++)
            Box("Roller shutter seam", shop, new Vector3(x, bottom + 0.12f + slat * 0.127f, 3.85f),
                new Vector3(width, 0.034f, 0.035f), new Color32(104, 107, 99, 255), false);
    }

    void BuildWestServiceWindow(Transform shop, float x, float width, Color baseColor)
    {
        Color32 glass = new Color32(56, 74, 71, 255);
        Color32 metal = new Color32(176, 166, 145, 255);
        Box("Shopfront glass", shop, new Vector3(x, 1.76f, 3.85f), new Vector3(width, 1.88f, 0.11f), glass, false);
        Box("Window lower apron", shop, new Vector3(x, 0.55f, 3.91f), new Vector3(width, 0.90f, 0.12f), baseColor, true);
        Box("Service counter shelf", shop, new Vector3(x, 1.03f, 4.0f), new Vector3(width, 0.08f, 0.35f), metal, false);
        for (int mullion = -1; mullion <= 1; mullion++)
            Box("Shopfront display mullion", shop, new Vector3(x + mullion * (width * 0.43f), 1.83f, 3.926f),
                new Vector3(0.052f, 1.7f, 0.065f), metal, false);
    }
}

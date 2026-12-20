using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class CampusWorld
{
    enum ShopStyle { Breakfast, Dining, Noodles, Tea, Dessert, Dumplings, Chicken, Cafe, Bikes, Cafeteria }

    static readonly Color32 ShopCream = new Color32(235, 229, 215, 255);
    static readonly Color32 ShopWood = new Color32(157, 110, 73, 255);
    static readonly Color32 ShopSteel = new Color32(159, 170, 173, 255);
    static readonly Color32 ShopInk = new Color32(48, 53, 53, 255);
    static readonly Color32 ShopLamp = new Color32(255, 241, 210, 255);

    void BuildShopInteriors()
    {
        AddShopInterior(BreakfastShop, ShopStyle.Breakfast, new Color32(90, 105, 101, 255), 9f, 8f, 3.2f, 0.10f);
        AddShopInterior(YangSoyMilk, ShopStyle.Breakfast, new Color32(164, 52, 42, 255), entryX: -1.64f);
        AddShopInterior(VietnamJin, ShopStyle.Noodles, new Color32(209, 171, 87, 255));
        AddShopInterior(MorningHill, ShopStyle.Breakfast, new Color32(53, 128, 114, 255), entryX: -2.64f);
        AddShopInterior(Qilixiang, ShopStyle.Tea, new Color32(176, 67, 35, 255));
        AddShopInterior(QingHuoTang, ShopStyle.Dessert, new Color32(129, 92, 61, 255));
        AddShopInterior(ATangGe, ShopStyle.Dumplings, new Color32(85, 89, 87, 255));
        AddShopInterior(ChungChengAirport, ShopStyle.Chicken, new Color32(25, 57, 139, 255), 6.8f, 8f, 3.66f);
        AddShopInterior(TeasOriginal, ShopStyle.Tea, new Color32(96, 145, 56, 255));
        AddShopInterior(Donburi, ShopStyle.Dining, new Color32(48, 76, 119, 255));
        AddShopInterior(RedNoodleHouse, ShopStyle.Noodles, new Color32(157, 51, 40, 255));
        AddShopInterior(OrientalBreakfast, ShopStyle.Breakfast, new Color32(64, 110, 75, 255));
        AddShopInterior(MorningKitchen, ShopStyle.Breakfast, new Color32(50, 76, 125, 255));
        AddShopInterior(XianSheng, ShopStyle.Dining, new Color32(104, 123, 76, 255));
        AddShopInterior(FengZheng, ShopStyle.Dining, new Color32(172, 100, 60, 255));
        AddShopInterior(Restaurant, ShopStyle.Dining, new Color32(142, 60, 49, 255), 11f, 8f, 3.2f);
        AddShopInterior(Workplace, ShopStyle.Cafe, new Color32(111, 77, 54, 255), 10f, 8f, 3.2f);
        AddShopInterior(ScooterShop, ShopStyle.Bikes, new Color32(171, 57, 49, 255), 9f, 8f, 3.2f);
        AddShopInterior(Cafeteria, ShopStyle.Cafeteria, new Color32(100, 130, 114, 255), 21.5f, 7.3f, 3.6f, 0.48f);
    }

    // Keep the original service counters and the food displays, but move them into the shop.
    Transform CreateServiceCounter(Transform shop)
    {
        var service = new GameObject("Original service counter").transform;
        service.SetParent(shop, false);
        service.localPosition = Vector3.back * 4f;
        return service;
    }

    void BuildShopGroundShell(Transform site, float width, float depth, float height, Color wall)
    {
        Box("Ground floor rear wall", site, new Vector3(0f, height * 0.5f, -depth * 0.5f + 0.10f),
            new Vector3(width, height, 0.20f), wall, true);
        const float opening = 2.4f;
        float frontWidth = (width - opening) * 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            Box("Ground floor side wall", site, new Vector3(side * (width * 0.5f - 0.10f), height * 0.5f, 0f),
                new Vector3(0.20f, height, depth), wall, true);
            float x = side * (opening * 0.5f + frontWidth * 0.5f);
            Box("Ground floor front wall", site, new Vector3(x, height * 0.5f, depth * 0.5f - 0.10f),
                new Vector3(frontWidth, height, 0.20f), wall, true);
            Box("Ground floor window", site, new Vector3(x, 1.65f, depth * 0.5f + 0.015f),
                new Vector3(frontWidth - 0.32f, 1.95f, 0.07f), new Color32(65, 83, 80, 255), false);
            Box("Window frame mullion", site, new Vector3(x, 1.65f, depth * 0.5f + 0.055f),
                new Vector3(0.065f, 1.95f, 0.055f), ShopSteel, false);
            Box("Open entrance jamb", site, new Vector3(side * (opening * 0.5f + 0.04f), 1.43f, depth * 0.5f),
                new Vector3(0.14f, 2.86f, 0.22f), ShopInk, false);
        }
        Box("Ground floor entrance lintel", site, new Vector3(0f, (height + 2.7f) * 0.5f, depth * 0.5f - 0.10f),
            new Vector3(opening, height - 2.7f, 0.20f), wall, true);
    }

    void AddShopInterior(string id, ShopStyle style, Color accent, float width = 7.4f, float depth = 7.6f,
        float ceiling = 3.05f, float floor = 0.085f, float entryX = 0f)
    {
        Place place = Get(id);
        Transform site = id == Cafeteria ? place.transform.Find("Activity Center hall") : place.transform;
        Transform service = site.Find("Original service counter");
        if (service != null) service.localPosition += Vector3.up * floor;

        var hide = new List<Renderer>();
        foreach (var renderer in site.GetComponentsInChildren<Renderer>(true))
        {
            if (service != null && renderer.transform.IsChildOf(service)) continue;
            if (place.beacon != null && renderer.transform.IsChildOf(place.beacon.transform)) continue;
            hide.Add(renderer);
        }
        var blockers = new List<Collider>(site.GetComponentsInChildren<Collider>(true));

        // The cafeteria is inside the large activity center; its additional upper hall also
        // needs to disappear from the indoor camera so the dining floor can be seen.
        if (id == Cafeteria)
            foreach (Transform part in place.transform)
                if (part.name.StartsWith("Upper hall") || part.name == "Recessed upper hall")
                {
                    hide.AddRange(part.GetComponentsInChildren<Renderer>());
                    blockers.AddRange(part.GetComponentsInChildren<Collider>());
                }

        var room = new GameObject("Furnished shop interior").transform;
        room.SetParent(site, false);
        float halfWidth = width * 0.5f;
        float halfDepth = depth * 0.5f;
        BuildShopRoomSurfaces(room, width, depth, ceiling, floor, accent);
        BuildShopInnerFront(room, site, width, depth, ceiling, floor, id, accent);
        float counterZ = service != null ? -0.58f : -1.10f;
        float counterWidth = style == ShopStyle.Cafeteria ? 10.8f : style == ShopStyle.Bikes ? 3.5f : width - 0.85f;
        if (service == null) BuildShopCounter(room, counterWidth, counterZ, floor, accent, style);

        if (style == ShopStyle.Bikes)
        {
            BuildBikeShowroom(room, width, depth, floor, accent);
        }
        else
        {
            BuildShopKitchen(room, style, width, depth, floor, ceiling, accent);
            BuildShopSeating(room, style, width, floor, entryX, accent);
        }
        BuildShopMenuBoard(room, place, style, width, counterZ, ceiling, accent);

        if (id != ChungChengAirport)
        {
            var clerk = new GameObject("店員").transform;
            clerk.SetParent(room, false);
            clerk.localPosition = new Vector3(Mathf.Min(1.55f, counterWidth * 0.3f), floor, counterZ - 0.98f);
            BuildPerson(clerk, new PlayerAppearance(1, 0, 0, 6, 1, 1, 0), false);
        }

        var zone = site.gameObject.AddComponent<IndoorZone>();
        zone.site = site;
        zone.areas = new[] { Rect.MinMaxRect(-halfWidth + 0.17f, -halfDepth + 0.15f, halfWidth - 0.17f, halfDepth + 0.04f) };
        zone.hide = hide.ToArray();
        zone.cameraBlockers = blockers.ToArray();
        zone.interior = room.gameObject;
        zone.doorLeaves = new Transform[0];
        zone.doorCenter = new Vector3(entryX, 0f, halfDepth);
        indoorZones.Add(zone);
        place.indoorZone = zone;
        place.indoorCounter = site.TransformPoint(new Vector3(0f, floor, counterZ + 0.98f));
        if (entryX != 0f)
        {
            Vector3 door = site.InverseTransformPoint(place.door);
            door.x = entryX;
            place.door = site.TransformPoint(door);
            if (place.beacon != null)
                place.beacon.transform.Find("DoorRing").position = place.door + Vector3.up * 0.06f;
        }
    }

    void BuildShopInnerFront(Transform room, Transform site, float width, float depth, float ceiling,
        float floor, string id, Color accent)
    {
        bool solid = site.Find("Ground floor front wall") != null;
        bool dining = site.Find("Streetfront window frame") != null;
        if (solid || dining)
        {
            float opening = solid ? 2.4f : 2.2f;
            float panelWidth = (width - opening) * 0.5f - 0.15f;
            float height = ceiling - floor;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (opening * 0.5f + panelWidth * 0.5f);
                float z = depth * 0.5f - 0.18f;
                LibQuad("Interior front wall", room, new Vector3(x, floor + height * 0.5f, z),
                    new Vector2(panelWidth, height), 0f, ShopCream);
                LibQuad("Interior window", room, new Vector3(x, floor + 1.65f, z - 0.015f),
                    new Vector2(panelWidth - 0.20f, 1.72f), 0f, new Color32(143, 175, 179, 255));
                LibQuad("Interior window sill", room, new Vector3(x, floor + 0.78f, z - 0.025f),
                    new Vector2(panelWidth - 0.13f, 0.07f), 0f, ShopWood);
            }
        }
        else if (id == YangSoyMilk || id == MorningHill)
        {
            float x = id == YangSoyMilk ? 1.58f : 0.65f;
            float size = id == YangSoyMilk ? 3.09f : 4.7f;
            LibQuad("Service window interior", room, new Vector3(x, floor + 0.53f, depth * 0.5f - 0.04f),
                new Vector2(size, 0.90f), 0f, accent);
            LibQuad("Service window pane", room, new Vector3(x, floor + 1.72f, depth * 0.5f - 0.04f),
                new Vector2(size, 1.75f), 0f, new Color32(143, 175, 179, 255));
        }
    }

    void BuildShopRoomSurfaces(Transform room, float width, float depth, float ceiling, float floor, Color accent)
    {
        float halfWidth = width * 0.5f - 0.15f;
        float halfDepth = depth * 0.5f - 0.15f;
        float wallHeight = ceiling - floor;
        float midY = floor + wallHeight * 0.5f;
        var tiledFloor = Box("Interior tile floor", room, Vector3.up * floor * 0.5f,
            new Vector3(width - 0.20f, floor, depth), ShopCream, true);
        TextureBox(tiledFloor, Surface.Paving, new Color32(222, 211, 197, 255), 1.4f);

        LibQuad("Painted rear wall", room, new Vector3(0f, midY, -halfDepth), new Vector2(halfWidth * 2f, wallHeight), 180f, ShopCream);
        LibQuad("Rear wall tile band", room, new Vector3(0f, floor + 0.58f, -halfDepth + 0.014f),
            new Vector2(halfWidth * 2f, 1.16f), 180f, Color.Lerp(ShopCream, accent, 0.24f));
        foreach (float side in new[] { -1f, 1f })
        {
            LibQuad("Painted side wall", room, new Vector3(side * halfWidth, midY, 0f),
                new Vector2(halfDepth * 2f, wallHeight), side * 90f, ShopCream);
            LibQuad("Side wall dado", room, new Vector3(side * (halfWidth - 0.014f), floor + 0.47f, 0f),
                new Vector2(halfDepth * 2f, 0.94f), side * 90f, Color.Lerp(ShopCream, accent, 0.35f));
            LibQuad("Wooden dado cap", room, new Vector3(side * (halfWidth - 0.025f), floor + 0.94f, 0f),
                new Vector2(halfDepth * 2f, 0.055f), side * 90f, ShopWood);
        }
        var top = LibQuad("Interior ceiling", room, Vector3.up * (ceiling - 0.02f),
            new Vector2(width - 0.20f, depth - 0.20f), 0f, ShopCream);
        top.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        int lightColumns = Mathf.Clamp(Mathf.RoundToInt(width / 5f), 1, 4);
        for (int col = 0; col < lightColumns; col++)
        {
            float x = (col - (lightColumns - 1) * 0.5f) * width / lightColumns;
            foreach (float z in new[] { -1.85f, 1.8f })
            {
                var lightPanel = LibQuad("Warm ceiling light", room, new Vector3(x, ceiling - 0.04f, z), new Vector2(1.4f, 0.36f), 0f, ShopLamp, true);
                lightPanel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            }
            var lamp = new GameObject("Interior lighting", typeof(Light));
            lamp.transform.SetParent(room, false);
            lamp.transform.localPosition = new Vector3(x, ceiling - 0.35f, -0.1f);
            var light = lamp.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = ShopLamp;
            light.intensity = 2.3f;
            light.range = 5.9f;
            light.shadows = LightShadows.None;
        }
    }

    void BuildShopCounter(Transform room, float width, float z, float floor, Color accent, ShopStyle style)
    {
        LibCollidingBox("Ordering counter", room, new Vector3(0f, floor + 0.51f, z),
            new Vector3(width, 1.02f, 0.72f), accent, true);
        Box("Counter worktop", room, new Vector3(0f, floor + 1.04f, z),
            new Vector3(width + 0.12f, 0.08f, 0.82f), style == ShopStyle.Cafe ? ShopWood : ShopSteel, false);
        for (int segment = 0; segment < Mathf.FloorToInt(width); segment++)
        {
            float x = segment - (Mathf.FloorToInt(width) - 1) * 0.5f;
            Box("Counter cabinet panel", room, new Vector3(x, floor + 0.55f, z + 0.37f),
                new Vector3(0.77f, 0.71f, 0.04f), Color.Lerp(accent, ShopCream, 0.18f), false);
        }
        float tillX = width * 0.30f;
        Box("Cash register", room, new Vector3(tillX, floor + 1.18f, z), new Vector3(0.44f, 0.22f, 0.32f), ShopInk, false);
        Box("Register screen", room, new Vector3(tillX, floor + 1.38f, z - 0.09f), new Vector3(0.34f, 0.21f, 0.075f), ShopInk, false);
        Box("Register display", room, new Vector3(tillX, floor + 1.38f, z - 0.044f), new Vector3(0.29f, 0.16f, 0.014f),
            new Color32(118, 181, 179, 255), false);
        Box("Payment sign", room, new Vector3(-width * 0.30f, floor + 1.24f, z + 0.20f),
            new Vector3(0.37f, 0.30f, 0.04f), ShopCream, false);
        var payment = StorefrontText(room, "點餐", new Vector3(-width * 0.30f, floor + 1.24f, z + 0.23f),
            new Vector2(0.35f, 0.25f), 2.9f);
        payment.color = ShopInk;
        payment.fontSizeMin = 1f;
        payment.fontSizeMax = 2.9f;
        payment.enableAutoSizing = true;
    }

    void BuildShopSeating(Transform room, ShopStyle style, float width, float floor, float entryX, Color accent)
    {
        if (style == ShopStyle.Tea || style == ShopStyle.Chicken)
        {
            float x = width * 0.5f - 0.46f;
            LibCollidingBox("Waiting bench", room, new Vector3(x, floor + 0.25f, 1.75f),
                new Vector3(0.50f, 0.47f, 2.0f), ShopWood, true);
            return;
        }
        float tableX = Mathf.Min(width * 0.35f, 3.0f);
        foreach (float side in new[] { -1f, 1f })
        {
            if (entryX < -1f && side < 0f) continue;
            BuildShopTable(room, new Vector3(side * tableX, floor, 1.80f), accent);
            if (style == ShopStyle.Cafeteria)
            {
                BuildShopTable(room, new Vector3(side * 6.3f, floor, 1.8f), accent);
                BuildShopTable(room, new Vector3(side * 8.85f, floor, 1.8f), accent);
            }
        }
    }

    void BuildShopTable(Transform room, Vector3 center, Color accent)
    {
        LibCollidingBox("Dining tabletop", room, center + Vector3.up * 0.74f,
            new Vector3(1.16f, 0.09f, 0.80f), ShopWood, true);
        foreach (float x in new[] { -0.45f, 0.45f })
            foreach (float z in new[] { -0.30f, 0.30f })
                Box("Table leg", room, center + new Vector3(x, 0.35f, z), new Vector3(0.075f, 0.70f, 0.075f), ShopInk, false);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 chair = center + Vector3.forward * (side * 0.77f);
            LibCollidingBox("Chair seat", room, chair + Vector3.up * 0.43f, new Vector3(0.43f, 0.09f, 0.43f), accent, true);
            Box("Chair back", room, chair + new Vector3(0f, 0.67f, side * 0.18f), new Vector3(0.43f, 0.43f, 0.08f), accent, false);
            foreach (float x in new[] { -0.16f, 0.16f })
                foreach (float z in new[] { -0.16f, 0.16f })
                    Box("Chair leg", room, chair + new Vector3(x, 0.20f, z), new Vector3(0.045f, 0.40f, 0.045f), ShopInk, false);
        }
        Box("Napkin holder", room, center + new Vector3(-0.29f, 0.85f, 0.09f), new Vector3(0.17f, 0.14f, 0.13f), ShopCream, false);
        Prim(PrimitiveType.Cylinder, "Condiment jar", room, center + new Vector3(0.31f, 0.88f, -0.08f),
            new Vector3(0.095f, 0.095f, 0.095f), new Color32(148, 79, 45, 255), false);
    }

    void BuildShopKitchen(Transform room, ShopStyle style, float width, float depth, float floor, float ceiling, Color accent)
    {
        float z = -depth * 0.5f + 0.53f;
        float fridgeX = -width * 0.5f + 0.67f;
        LibCollidingBox("Commercial refrigerator", room, new Vector3(fridgeX, floor + 1.09f, z),
            new Vector3(0.90f, 2.18f, 0.78f), ShopSteel, true);
        Box("Refrigerator door panel", room, new Vector3(fridgeX, floor + 1.32f, z + 0.40f),
            new Vector3(0.79f, 1.65f, 0.05f), ShopCream, false);
        Box("Refrigerator handle", room, new Vector3(fridgeX + 0.29f, floor + 1.30f, z + 0.45f),
            new Vector3(0.055f, 0.53f, 0.055f), ShopInk, false);

        float benchWidth = Mathf.Min(5.0f, width - 2.35f);
        LibCollidingBox("Kitchen preparation bench", room, new Vector3(0.38f, floor + 0.46f, z),
            new Vector3(benchWidth, 0.92f, 0.74f), ShopSteel, true);
        Box("Stainless work surface", room, new Vector3(0.38f, floor + 0.94f, z),
            new Vector3(benchWidth + 0.08f, 0.08f, 0.80f), ShopSteel, false);
        Box("Lower cabinet seam", room, new Vector3(0.38f, floor + 0.48f, z + 0.379f),
            new Vector3(benchWidth - 0.08f, 0.04f, 0.018f), ShopInk, false);
        Box("Sink basin", room, new Vector3(1.9f, floor + 1.02f, z),
            new Vector3(0.62f, 0.065f, 0.46f), ShopInk, false);
        Box("Sink faucet stem", room, new Vector3(1.9f, floor + 1.16f, z - 0.19f), new Vector3(0.04f, 0.29f, 0.04f), ShopSteel, false);
        Box("Sink faucet spout", room, new Vector3(1.9f, floor + 1.30f, z - 0.10f), new Vector3(0.04f, 0.04f, 0.20f), ShopSteel, false);

        if (style == ShopStyle.Tea || style == ShopStyle.Dessert)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = -1.30f + i * 0.64f;
                Prim(PrimitiveType.Cylinder, "Tea urn", room, new Vector3(x, floor + 1.31f, z), new Vector3(0.43f, 0.32f, 0.43f), ShopSteel, false);
                Prim(PrimitiveType.Cylinder, "Urn lid", room, new Vector3(x, floor + 1.64f, z), new Vector3(0.47f, 0.035f, 0.47f), ShopInk, false);
                Box("Tea dispenser tap", room, new Vector3(x, floor + 1.12f, z + 0.24f), new Vector3(0.08f, 0.11f, 0.13f), ShopInk, false);
                Prim(PrimitiveType.Cylinder, "Paper cup stack", room, new Vector3(x, floor + 1.16f, z + 0.29f),
                    new Vector3(0.13f, 0.16f, 0.13f), ShopCream, false);
            }
        }
        else if (style == ShopStyle.Cafe)
        {
            Box("Espresso machine", room, new Vector3(-0.64f, floor + 1.26f, z), new Vector3(1.36f, 0.59f, 0.54f), ShopSteel, false);
            Box("Espresso machine control panel", room, new Vector3(-0.64f, floor + 1.40f, z + 0.286f), new Vector3(1.21f, 0.20f, 0.045f), ShopInk, false);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cylinder, "Coffee cup", room, new Vector3(-0.98f + i * 0.32f, floor + 1.08f, z + 0.30f),
                    new Vector3(0.17f, 0.12f, 0.17f), ShopCream, false);
        }
        else
        {
            Box("Cooking range", room, new Vector3(-0.75f, floor + 1.01f, z), new Vector3(1.95f, 0.10f, 0.67f), ShopInk, false);
            for (int burner = 0; burner < 2; burner++)
            {
                float x = -1.19f + burner * 0.88f;
                Color pot = style == ShopStyle.Dumplings ? new Color32(189, 145, 88, 255) : ShopSteel;
                float height = style == ShopStyle.Breakfast ? 0.045f : 0.20f;
                Prim(PrimitiveType.Cylinder, style == ShopStyle.Dumplings ? "Bamboo steamer" : style == ShopStyle.Chicken ? "Frying basket" : "Cooking pan",
                    room, new Vector3(x, floor + 1.07f + height, z), new Vector3(0.53f, height, 0.53f), pot, false);
                Prim(PrimitiveType.Cylinder, "Food or liquid", room, new Vector3(x, floor + 1.075f + height * 2f, z),
                    new Vector3(0.45f, 0.012f, 0.45f), new Color32(183, 133, 71, 255), false);
                Box("Pan handle", room, new Vector3(x, floor + 1.08f + height, z + 0.34f),
                    new Vector3(0.07f, 0.05f, 0.23f), ShopInk, false);
            }
            Box("Kitchen exhaust hood", room, new Vector3(-0.75f, ceiling - 0.40f, z),
                new Vector3(2.15f, 0.35f, 0.82f), ShopSteel, false);
        }
    }

    void BuildBikeShowroom(Transform room, float width, float depth, float floor, Color accent)
    {
        foreach (float side in new[] { -1f, 1f })
        {
            var display = BuildEBikeModel(room, side < 0f ? (Color)accent : ShopSteel);
            display.root.localPosition = new Vector3(side * (width * 0.5f - 1.30f), floor, 1.75f);
            display.root.localRotation = Quaternion.Euler(0f, side * 24f, 0f);
            MakeParked(display);
        }
        LibCollidingBox("Repair workbench", room, new Vector3(0f, floor + 0.46f, -depth * 0.5f + 0.55f),
            new Vector3(5.2f, 0.92f, 0.76f), ShopSteel, true);
        for (int i = 0; i < 5; i++)
            Box("Workshop tool case", room, new Vector3(-1.5f + i * 0.72f, floor + 1.12f, -depth * 0.5f + 0.55f),
                new Vector3(0.44f, 0.32f, 0.46f), i % 2 == 0 ? accent : ShopInk, false);
    }

    void BuildShopMenuBoard(Transform room, Place place, ShopStyle style, float width, float counterZ, float ceiling, Color accent)
    {
        float boardWidth = Mathf.Min(width - 1.45f, 5.8f);
        var menu = Campus3DGame.FoodMenuFor(place.id);
        string text = style == ShopStyle.Bikes ? "車款展示・購車櫃檯" : style == ShopStyle.Cafe ? "咖啡・點單櫃檯" : "餐點供應・點餐櫃檯";
        if (menu != null)
        {
            var lines = new List<string>();
            foreach (var item in menu) lines.Add(item.label + "　NT$" + -item.effect.money);
            text = string.Join("\n", lines);
        }
        var center = new Vector3(0.20f, ceiling - 0.55f, counterZ - 0.36f);
        Box("Interior menu board frame", room, center, new Vector3(boardWidth, 0.93f, 0.09f), accent, false);
        Box("Interior menu board", room, center + Vector3.forward * 0.055f,
            new Vector3(boardWidth - 0.14f, 0.80f, 0.035f), ShopCream, false);
        float fontSize = menu != null && menu.Count > 2 ? 3.4f : 4.0f;
        var lettering = StorefrontText(room, text, center + Vector3.forward * 0.082f,
            new Vector2(boardWidth - 0.25f, 0.74f), fontSize);
        lettering.color = ShopInk;
        lettering.fontSizeMin = 1.2f;
        lettering.fontSizeMax = fontSize;
        lettering.enableAutoSizing = true;
    }
}

using UnityEngine;

public partial class CampusWorld
{
    // Layout and silhouettes follow CCU's campus map and architecture guide.
    // https://ccu-navigation.ccu.edu.tw/?Lang=zh-tw
    static readonly Color CampusBrick = new Color32(153, 91, 75, 255);
    static readonly Color CampusStone = new Color32(194, 181, 158, 255);
    static readonly Color CampusRoof = new Color32(116, 73, 62, 255);
    static readonly Color CampusGlass = new Color32(49, 69, 70, 255);
    static readonly Vector3 LibraryCenter = FountainPosition + new Vector3(-29f, 0f, 2f);
    internal static readonly Vector3 AdministrationCenter = FountainPosition + new Vector3(31f, 0f, -15f);
    static readonly Vector3 ClassroomCenter = FountainPosition + new Vector3(30f, 0f, 39f);
    static readonly Vector3 AuditoriumCenter = FountainPosition + new Vector3(69.5f, 0f, -3f);
    static readonly Vector3 EngineeringCenter = FountainPosition + new Vector3(63f, 0f, 36.5f);
    static readonly Vector3 ActivityCenter = new Vector3(-22.8f, 0f, -38.5f);
    static readonly Vector3 GymCenter = FountainPosition + new Vector3(-57f, 0f, 15f);

    void BuildLibrary()
    {
        var site = CampusSite("圖書資訊大樓", LibraryCenter, Vector3.right);
        CampusBlock(site, "Library tower", new Vector2(0f, -1.7f), 11f, 10f, 19.2f, CampusBrick, CampusRoof, 2.15f);
        CampusBlock(site, "Reading wing", new Vector2(-8.5f, -0.8f), 6.4f, 11.8f, 8.8f, CampusBrick, CampusStone);
        CampusBlock(site, "Information wing", new Vector2(8.5f, -0.8f), 6.4f, 11.8f, 8.8f, CampusBrick, CampusStone);
        Box("Tower cornice", site, new Vector3(0f, 19.3f, -1.7f), new Vector3(11.4f, 0.36f, 10.4f), CampusStone, false);
        Box("Raised entrance terrace", site, new Vector3(0f, 0.16f, 5.3f), new Vector3(13.2f, 0.32f, 5.8f), CampusStone, true);
        Box("Low entrance step", site, new Vector3(0f, 0.074f, 8.34f), new Vector3(10f, 0.148f, 0.65f), CampusStone, true);
        Portico(site, 13.2f, 7.1f, 5.1f, 4.2f, 4, CampusBrick);
        GabledRoof(site, "Library glass pediment", 6.4f, 4.2f, 1.7f, new Vector3(0f, 6.19f, 6.3f), CampusGlass, CampusRoof);
        BuildLibraryInterior(site);   // walk-in interior, sliding doors (CampusLibrary.cs)
        RegisterCampusPlace(site, Library, "圖書館", "找位子讀書", new Vector3(0f, 0f, -2.2f), 20f);
    }

    void BuildAdministration()
    {
        var site = CampusSite("行政大樓", AdministrationCenter, Vector3.left);
        CampusBlock(site, "Stone podium", Vector2.zero, 17f, 11.7f, 4.5f, CampusStone, CampusRoof);
        for (int tier = 0; tier < 6; tier++)
        {
            float y = 4.5f + tier * 1.7f;
            float width = 16f - tier * 1.9f;
            float depth = 10.8f - tier * 1.32f;
            Box("Pyramid terrace", site, new Vector3(0f, y + 0.85f, 0f), new Vector3(width, 1.7f, depth), CampusStone, true);
            Box("Terrace cornice", site, new Vector3(0f, y + 1.54f, 0f), new Vector3(width + 0.42f, 0.19f, depth + 0.42f), CampusRoof, false);
            for (int bay = -1; bay <= 1; bay++)
                Box("Recessed terrace window", site, new Vector3(bay * width * 0.27f, y + 0.91f, depth * 0.5f + 0.04f),
                    new Vector3(width * 0.18f, 0.71f, 0.09f), CampusGlass, false);
        }
        foreach (float side in new[] { -1f, 1f })
        {
            Box("Rear bell and drum tower", site, new Vector3(side * 6.95f, 4.65f, -4.72f), new Vector3(2.75f, 9.3f, 2.1f), CampusStone, true);
            Box("Tower cap", site, new Vector3(side * 6.95f, 9.35f, -4.72f), new Vector3(3.02f, 0.28f, 2.45f), CampusRoof, false);
        }
        EntryGlass(site, 5.91f, 4.4f, 3.45f);
        Portico(site, 7.4f, 7.08f, 3.2f, 3f, 4, CampusStone);
        RegisterCampusPlace(site, Admin, "行政大樓", "進入行政大樓", new Vector3(0f, 0f, 8.3f), 16f);
    }

    void BuildClassrooms()
    {
        var site = CampusSite("共同教室大樓", ClassroomCenter, Vector3.left);
        CampusBlock(site, "Classroom rear wing", new Vector2(0f, -5.6f), 19.5f, 4.6f, 10.7f, CampusBrick, CampusStone, 2.05f);
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * 7.3f;
            CampusBlock(site, "Classroom side wing", new Vector2(x, 1.15f), 5f, 13f, 10.2f, CampusBrick, CampusStone, 2.05f);
            GabledRoof(site, "Classroom sloped roof", 5.55f, 13.3f, 1.44f, new Vector3(x, 10.2f, 1.15f), CampusBrick, CampusRoof);
        }
        CampusPaving(site, "Common classrooms courtyard", Vector2.zero, new Vector2(9.2f, 16.8f), 0.007f);
        Portico(site, 7.6f, 7.46f, 5.6f, 2.8f, 4, CampusBrick);
        GabledRoof(site, "Classroom entrance gable", 7.8f, 2.8f, 1.18f, new Vector3(0f, 6.59f, 6.27f), CampusStone, CampusRoof);
        RegisterCampusPlace(site, Hall, "共同教室大樓", "進入共同教室大樓", new Vector3(0f, 0f, 9.45f), 13f);
    }

    void BuildComputerScienceBuilding()
    {
        var site = CampusSite("資工館 · 工學院一館", EngineeringCenter, Vector3.back);
        Color engineeringWall = new Color32(184, 137, 109, 255);
        CampusBlock(site, "Engineering main wing", new Vector2(0f, -1.15f), 25f, 12.2f, 12.1f, engineeringWall, CampusStone, 2.1f);
        CampusBlock(site, "Engineering east wing", new Vector2(-9.2f, -8.2f), 7f, 5.4f, 12.1f, engineeringWall, CampusStone, 2.1f);
        Box("Glazed stair tower", site, new Vector3(-4.45f, 6.4f, 5.17f), new Vector3(2.5f, 11.2f, 0.53f), CampusGlass, false);
        for (int mullion = -2; mullion <= 2; mullion++)
            Box("Stair tower mullion", site, new Vector3(-4.45f + mullion * 0.48f, 6.4f, 5.47f),
                new Vector3(0.065f, 11.2f, 0.083f), CampusStone, false);
        Portico(site, 22f, 7.55f, 3.55f, 3.1f, 7, CampusStone);
        // 0.014: clearly above the frontage sidewalk (0.006) and west footpath it overlaps, so the two don't flicker
        CampusPaving(site, "Engineering entrance plaza", new Vector2(0f, 8.7f), new Vector2(25f, 7.6f), 0.014f);
        EntryGlass(site, 5.0f, 4.8f, 3.35f);
        RegisterCampusPlace(site, ComputerScience, "資工館", "進入資訊工程學系", new Vector3(0f, 0f, 9.75f), 13.1f);
    }

    void BuildActivityCenter()
    {
        var site = CampusSite("學生活動中心", ActivityCenter, Vector3.forward);
        var activityBrick = new Color32(177, 120, 98, 255);
        CampusBlock(site, "Activity Center hall", new Vector2(0f, -5f), 21.5f, 7.3f, 7f, activityBrick, CampusStone, 2.1f, shopGroundFloor: true);
        CampusBlock(site, "West terrace wing", new Vector2(-8.5f, 0.1f), 4.5f, 7.6f, 5.7f, activityBrick, CampusStone);
        CampusBlock(site, "East terrace wing", new Vector2(8.25f, -0.5f), 5f, 7.9f, 7.2f, activityBrick, CampusStone);
        Box("Recessed upper hall", site, new Vector3(0f, 8.5f, -5.85f), new Vector3(14.2f, 3f, 4.8f), activityBrick, true);
        Box("Upper hall green roof", site, new Vector3(0f, 10.09f, -5.85f), new Vector3(14.9f, 0.22f, 5.45f),
            new Color32(92, 123, 109, 255), false);
        for (int bay = -3; bay <= 3; bay++)
            Box("Upper hall glazing", site, new Vector3(bay * 1.78f, 8.58f, -3.42f), new Vector3(1.31f, 1.24f, 0.08f), CampusGlass, false);

        CampusPaving(site, "Activity Center B Plaza", new Vector2(1.15f, 11.4f), new Vector2(29.3f, 13.2f), 0.004f);
        CampusPaving(site, "Activity Center Courtyard", new Vector2(0f, 3.1f), new Vector2(12.3f, 6.65f), 0.002f);
        Color grayPaver = new Color32(145, 143, 132, 255);
        Color redPaver = new Color32(159, 114, 96, 255);
        foreach (float x in new[] { -10.9f, -5.4f, 0.1f, 5.6f, 11.1f })
        {
            var inlay = Box("Diamond paving inlay", site, new Vector3(x, 0.058f, 11.8f),
                new Vector3(2.75f, 0.006f, 2.75f), grayPaver, false);
            inlay.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Box("Terracotta paving band", site, new Vector3(x, 0.058f, 15.4f),
                new Vector3(2.1f, 0.006f, 0.4f), redPaver, false);
        }

        Box("Elevated entry landing", site, new Vector3(0f, 0.24f, 1.67f), new Vector3(10.7f, 0.48f, 6.2f), CampusStone, true);
        for (int step = 0; step < 3; step++)
        {
            float height = (step + 1) * 0.12f;
            Box("Activity Center step", site, new Vector3(0f, height * 0.5f, 5.83f - step * 0.44f),
                new Vector3(8.4f, height, 0.45f), CampusStone, true);
        }

        Color frame = new Color32(102, 131, 117, 255);
        Color glazedRoof = new Color32(155, 182, 169, 255);
        for (int panel = -2; panel <= 2; panel++)
        {
            Box("Canopy glazing panel", site, new Vector3(panel * 1.82f, 4.53f, 2.28f),
                new Vector3(1.72f, 0.085f, 5.5f), glazedRoof, false);
            Box("Canopy rafter", site, new Vector3(panel * 1.82f + 0.91f, 4.48f, 2.28f),
                new Vector3(0.12f, 0.18f, 5.74f), frame, false);
        }
        Box("Canopy west edge", site, new Vector3(-4.55f, 4.48f, 2.28f), new Vector3(0.12f, 0.18f, 5.74f), frame, false);
        foreach (float side in new[] { -1f, 1f })
            Prim(PrimitiveType.Cylinder, "Round entrance column", site, new Vector3(side * 4.13f, 2.42f, 4.58f),
                new Vector3(0.49f, 2.05f, 0.49f), CampusStone, true);
        Truss(site, 9.23f, 5.04f, 4.45f, 0.76f, 6, frame);
        RegisterCampusPlace(site, Cafeteria, "活動中心餐廳", "進入活動中心餐廳", new Vector3(0f, 0f, 7.05f), 10.9f);
    }

    void BuildGymnasium()
    {
        var site = CampusSite("體育館", GymCenter, Vector3.back);
        CampusBlock(site, "Sports hall", Vector2.zero, 19.5f, 13.8f, 9f, CampusBrick, CampusStone);
        Box("Gym glass wall", site, new Vector3(0f, 4.85f, 7.1f), new Vector3(13.6f, 6.3f, 0.28f), CampusGlass, false);
        foreach (float side in new[] { -1f, 1f })
        {
            Box("Gym masonry stair core", site, new Vector3(side * 8.9f, 5.18f, 6.4f), new Vector3(2.1f, 10.36f, 2.35f), CampusBrick, true);
            Box("Gym tower cap", site, new Vector3(side * 8.9f, 10.42f, 6.4f), new Vector3(2.28f, 0.28f, 2.58f), CampusStone, false);
        }
        for (int mullion = -3; mullion <= 3; mullion++)
            Box("Gym white structural column", site, new Vector3(mullion * 2.07f, 4.63f, 7.28f),
                new Vector3(0.24f, 8.55f, 0.36f), CampusStone, false);
        Color truss = new Color32(161, 51, 48, 255);
        Truss(site, 17f, 7.53f, 8.68f, 1.26f, 12, truss);
        Truss(site, 17f, -6.95f, 8.68f, 1.26f, 12, truss);
        EntryGlass(site, 7.36f, 4.6f, 3.45f);
        RegisterCampusPlace(site, "gym", "體育館", "體育館", new Vector3(0f, 0f, 9.1f), 11.2f);
    }

    void BuildAuditorium()
    {
        var site = CampusSite("大禮堂", AuditoriumCenter, Vector3.left);
        CampusBlock(site, "Auditorium main hall", Vector2.zero, 19f, 13.8f, 13.4f, CampusBrick, CampusStone, 2.4f);
        GabledRoof(site, "Auditorium upper pediment", 19.6f, 14.3f, 2.8f, new Vector3(0f, 13.35f, 0f), CampusStone, CampusRoof);
        EntryGlass(site, 6.97f, 8.3f, 5.4f);
        Portico(site, 13.5f, 8.45f, 6.1f, 3.3f, 5, CampusStone);
        GabledRoof(site, "Auditorium entry pediment", 13.7f, 3.3f, 2.5f, new Vector3(0f, 7.1f, 7.2f), CampusGlass, CampusStone);
        RegisterCampusPlace(site, "auditorium", "大禮堂", "大禮堂", new Vector3(0f, 0f, 10f), 17.2f);
    }

    void BuildDormitories()
    {
        var centers = new[]
        {
            new Vector3(-53.2f, 0f, -59f), new Vector3(-68f, 0f, -59f),
            new Vector3(-68f, 0f, -43.8f), new Vector3(-51f, 0f, -43.8f), new Vector3(-38f, 0f, -59f)
        };
        Color dormWall = new Color32(177, 124, 112, 255);
        for (int i = 0; i < centers.Length; i++)
        {
            string block = ((char)('A' + i)).ToString();
            string name = "學士班宿舍 " + block + " 棟";
            var site = CampusSite(i == 4 ? name + " · EB1 撞球部" : name, centers[i], Vector3.forward);
            CampusBlock(site, "Dormitory residential block", Vector2.zero, 8.6f, 9.8f, 18.9f, dormWall, CampusStone, 1.8f);
            Box("Dormitory stair tower", site, new Vector3(2.25f, 10.2f, 4.6f), new Vector3(2.2f, 20.4f, 1.35f), CampusStone, true);
            Box("Stair tower glazing", site, new Vector3(2.25f, 11.9f, 5.3f), new Vector3(0.97f, 13f, 0.065f), CampusGlass, false);
            Box("Overhanging stair tower roof", site, new Vector3(2.25f, 20.5f, 4.6f), new Vector3(3.1f, 0.38f, 2.1f), CampusRoof, false);
            Box("Dormitory roof coping", site, new Vector3(0f, 18.93f, 0f), new Vector3(8.87f, 0.27f, 10.1f), CampusStone, false);
            EntryGlass(site, 4.97f, 2.85f, 2.7f);
            Portico(site, 6.85f, 5.73f, 2.8f, 1.86f, 3, CampusStone);
            var entry = new Vector3(0f, 0f, 6.52f);
            if (i == 0)
                homes["worker"] = RegisterCampusPlace(site, Dormitory, "大學部宿舍", "回宿舍", entry, 21.4f);
            else if (i == 4)
                RegisterCampusPlace(site, Billiards, "EB1 撞球部", "跟 Kai 打撞球", entry, 21.4f);
            else
                RegisterCampusPlace(site, Dormitory + "_" + block, name, "", entry);
        }
    }

    Transform CampusSite(string name, Vector3 center, Vector3 facing)
    {
        var site = new GameObject(name).transform;
        site.SetParent(root, false);
        site.SetPositionAndRotation(center, Quaternion.LookRotation(facing));
        return site;
    }

    void CampusBlock(Transform site, string name, Vector2 offset, float width, float depth, float height,
                     Color wall, Color trim, float floorSpacing = 2.8f, bool shopGroundFloor = false)
    {
        var block = new GameObject(name).transform;
        block.SetParent(site, false);
        block.localPosition = new Vector3(offset.x, 0f, offset.y);
        float wallBottom = shopGroundFloor ? 3.6f : 0f;
        var walls = Box("Masonry", block, Vector3.up * ((height + wallBottom) * 0.5f), new Vector3(width, height - wallBottom, depth), wall, true);
        TextureBox(walls, Surface.Concrete, Color.Lerp(wall, Color.white, 0.23f), 1.65f);
        if (shopGroundFloor) BuildShopGroundShell(block, width, depth, wallBottom, wall);
        BuildFacade(block, walls.GetComponent<MeshFilter>().sharedMesh, width, depth, height, wall, trim, floorSpacing, shopGroundFloor);

        Rect footprint = CampusFootprint(site, offset, new Vector2(width, depth));
        buildingRects.Add(footprint);
        buildingAreas.Add(Rect.MinMaxRect(footprint.xMin - 1f, footprint.yMin - 1f, footprint.xMax + 1f, footprint.yMax + 1f));
    }

    static Rect CampusFootprint(Transform site, Vector2 offset, Vector2 size)
    {
        Vector3 center = site.TransformPoint(new Vector3(offset.x, 0f, offset.y));
        bool sideways = Mathf.Abs(site.forward.x) > 0.5f;
        var extent = (sideways ? new Vector2(size.y, size.x) : size) * 0.5f;
        return Rect.MinMaxRect(center.x - extent.x, center.z - extent.y, center.x + extent.x, center.z + extent.y);
    }

    void CampusPaving(Transform site, string name, Vector2 offset, Vector2 size, float surfaceOffset)
    {
        Rect area = CampusFootprint(site, offset, size);
        Road(name, new Vector3(area.center.x, 0f, area.center.y), area.size, Surface.Paving, surfaceOffset);
    }

    Place RegisterCampusPlace(Transform site, string id, string name, string action, Vector3 entry, float? markerHeight = null)
    {
        Vector3? marker = markerHeight.HasValue ? site.position + Vector3.up * markerHeight.Value : (Vector3?)null;
        var place = AddPlace(site.gameObject, id, name, action, site.TransformPoint(entry), marker);
        place.buildingName = site.name;
        if (markerHeight.HasValue) places[id] = place;
        else nameOnlyBuildings.Add(place);
        return place;
    }

    void EntryGlass(Transform site, float z, float width, float height)
    {
        Box("Entrance glazing", site, new Vector3(0f, height * 0.5f, z), new Vector3(width, height, 0.13f), CampusGlass, false);
        for (int mullion = -2; mullion <= 2; mullion++)
            Box("Entrance mullion", site, new Vector3(mullion * width / 5f, height * 0.5f, z + 0.076f),
                new Vector3(0.085f, height, 0.066f), CampusStone, false);
    }

    void Portico(Transform site, float width, float frontZ, float height, float depth, int columns, Color color)
    {
        // Keep trunks and crowns out of the portico and the walking space beyond its columns.
        buildingAreas.Add(CampusFootprint(site, new Vector2(0f, frontZ - depth * 0.5f + 1f),
            new Vector2(width + 1f, depth + 2f)));
        Box("Portico canopy", site, new Vector3(0f, height + 0.31f, frontZ - depth * 0.5f + 0.11f),
            new Vector3(width, 0.72f, depth), color, true);
        for (int bay = 0; bay < columns; bay++)
        {
            float x = Mathf.Lerp(-width * 0.46f, width * 0.46f, (float)bay / (columns - 1));
            // On an odd-column facade the center bay is left clear for the doorway.
            if (bay * 2 == columns - 1) continue;
            Box("Portico column", site, new Vector3(x, height * 0.5f, frontZ - 0.28f),
                new Vector3(0.48f, height, 0.59f), color, true);
            Box("Column plinth", site, new Vector3(x, 0.27f, frontZ - 0.28f),
                new Vector3(0.61f, 0.5f, 0.71f), CampusStone, false);
        }
    }

    void Truss(Transform site, float width, float z, float y, float height, int bays, Color steel)
    {
        Box("Truss bottom chord", site, new Vector3(0f, y, z), new Vector3(width, 0.17f, 0.26f), steel, false);
        Box("Truss top chord", site, new Vector3(0f, y + height, z), new Vector3(width, 0.17f, 0.26f), steel, false);
        float step = width / bays;
        for (int i = 0; i < bays; i++)
        {
            float x = -width * 0.5f + step * (i + 0.5f);
            var web = Box("Truss diagonal", site, new Vector3(x, y + height * 0.5f, z),
                new Vector3(Mathf.Sqrt(step * step + height * height), 0.15f, 0.22f), steel, false);
            web.transform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * Mathf.Atan2(height, step) * Mathf.Rad2Deg);
        }
    }

    void GabledRoof(Transform site, string name, float width, float depth, float rise, Vector3 at, Color gable, Color tile)
    {
        float x = width * 0.5f;
        float z = depth * 0.5f;
        var mesh = new Mesh { name = name };
        mesh.vertices = new[]
        {
            new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(0f, rise, z),
            new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z), new Vector3(0f, rise, -z)
        };
        mesh.triangles = new[] { 0, 1, 2, 3, 4, 5 };
        mesh.RecalculateNormals();
        detailMeshes.Add(mesh);
        var end = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        end.transform.SetParent(site, false);
        end.transform.localPosition = at;
        end.GetComponent<MeshFilter>().sharedMesh = mesh;
        end.GetComponent<MeshRenderer>().sharedMaterial = Mats.Get(gable);

        foreach (float side in new[] { -1f, 1f })
        {
            var slope = Box("Sloping roof panel", site, at + new Vector3(side * x * 0.5f, rise * 0.5f, 0f),
                new Vector3(Mathf.Sqrt(x * x + rise * rise) + 0.28f, 0.22f, depth + 0.32f), tile, false);
            slope.transform.localRotation = Quaternion.Euler(0f, 0f, -side * Mathf.Atan2(rise, x) * Mathf.Rad2Deg);
        }
    }
}

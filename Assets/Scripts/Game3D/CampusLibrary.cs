using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// The inside of the library (圖書資訊大樓): walk in through the sliding doors.
// Lobby with the circulation desk, a reading room in the middle, book stacks in the west wing,
// a computer area in the east wing, lockers, a closed staircase to 2F and a few students.
// While you are inside, the outer shell is hidden so the camera can see in (see IndoorZone).
public partial class CampusWorld
{
    readonly List<IndoorZone> indoorZones = new List<IndoorZone>();

    public bool IsIndoors(Vector3 position)
    {
        foreach (var zone in indoorZones)
            if (zone != null && zone.Contains(position)) return true;
        return false;
    }

    // all in the library site's local space (+z = out of the front door, +x = the east wing)
    const float LibFloor = 0.332f;        // a hair above the entrance terrace (0.32)
    const float LibHeight = 4.6f;         // floor to ceiling
    const float LibDoorHalf = 1.3f;       // half width of the doorway in the tower's front wall
    static readonly Color LibWall = new Color32(236, 229, 214, 255);
    static readonly Color LibWainscot = new Color32(132, 96, 66, 255);
    static readonly Color LibFloorTile = new Color32(201, 192, 176, 255);
    static readonly Color LibWood = new Color32(158, 113, 74, 255);
    static readonly Color LibWoodLight = new Color32(196, 156, 110, 255);
    static readonly Color LibSteel = new Color32(92, 98, 106, 255);
    static readonly Color LibCarpet = new Color32(78, 104, 112, 255);
    static readonly Color LibLamp = new Color32(255, 244, 214, 255);
    static readonly Color LibWindow = new Color32(196, 222, 236, 255);
    static readonly Color LibInk = new Color32(52, 44, 38, 255);
    static readonly Dictionary<int, Material> bookMaterials = new Dictionary<int, Material>();

    void BuildLibraryInterior(Transform site)
    {
        var doors = BuildLibraryDoors(site);   // part of the shell: they'd block the view from outside
        // Everything built so far is the outer shell: hidden while you're inside.
        var hide = new List<Renderer>();
        foreach (var r in site.GetComponentsInChildren<Renderer>())
            if (r.name != "Raised entrance terrace" && r.name != "Low entrance step") hide.Add(r);
        var blockers = new List<Collider>();
        foreach (var c in site.GetComponentsInChildren<Collider>())
        {
            if (c.name == "Masonry") { c.enabled = false; continue; }   // replaced by walls with a doorway
            if (c.name == "Raised entrance terrace" || c.name == "Low entrance step") continue;
            blockers.Add(c);
        }

        // a warm "lit room" behind the glass doors, seen from outside
        var glow = Prim(PrimitiveType.Quad, "Lit doorway", site, new Vector3(0f, LibFloor + 1.4f, 3.31f),
            new Vector3(LibDoorHalf * 2f, 2.8f, 1f), new Color32(232, 214, 176, 255), false, true);
        glow.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        hide.Add(glow.GetComponent<Renderer>());

        var structure = new GameObject("Library structure").transform;   // always on (floor and walls collide)
        structure.SetParent(site, false);
        var inside = new GameObject("Library interior").transform;       // only switched on when you're near
        inside.SetParent(site, false);

        BuildLibraryShell(structure, inside, blockers);
        BuildLibraryLobby(inside);
        BuildLibraryReadingRoom(inside);
        BuildLibraryStacks(inside);
        BuildLibraryComputers(inside);

        var zone = site.gameObject.AddComponent<IndoorZone>();
        zone.site = site;
        zone.areas = new[]
        {
            Rect.MinMaxRect(-11.7f, -6.7f, 11.7f, 3.0f),   // tower + wings
            Rect.MinMaxRect(-2.1f, 3.0f, 2.1f, 3.8f),      // doorway, up to the glass doors
            Rect.MinMaxRect(-11.7f, 3.0f, -5.3f, 5.1f),    // west wing front bay
            Rect.MinMaxRect(5.3f, 3.0f, 11.7f, 5.1f),      // east wing front bay
        };
        zone.hide = hide.ToArray();
        zone.cameraBlockers = blockers.ToArray();
        zone.interior = inside.gameObject;
        zone.doorLeaves = doors;
        zone.doorCenter = new Vector3(0f, 0f, 3.83f);
        indoorZones.Add(zone);
    }

    // ------------------------------------------------------------------ walls, floor, ceiling

    void BuildLibraryShell(Transform structure, Transform inside, List<Collider> blockers)
    {
        float top = LibFloor + LibHeight;

        // floor (the front bays are part of the wings)
        LibCollidingBox("Library floor", structure, new Vector3(0f, LibFloor * 0.5f, -1.7f), new Vector3(22.9f, LibFloor, 9.5f), LibFloorTile, false);
        foreach (float side in new[] { -1f, 1f })
            LibCollidingBox("Wing bay floor", structure, new Vector3(side * 8.5f, LibFloor * 0.5f, 3.95f), new Vector3(5.9f, LibFloor, 1.9f), LibFloorTile, false);

        // walls: (inner face start, end, which way it faces) — each gets a collider behind it and a one-sided face
        void Wall(Vector2 a, Vector2 b, Vector2 facing, float bottom = 0f, float height = LibHeight)
        {
            Vector2 along = b - a;
            float length = along.magnitude;
            Vector2 mid = (a + b) * 0.5f;
            float yaw = Mathf.Atan2(-facing.x, -facing.y) * Mathf.Rad2Deg;
            // collider: 0.3 m thick, behind the face
            Vector2 back = mid - facing * 0.15f;
            var col = new GameObject("Library wall");
            col.transform.SetParent(structure, false);
            col.transform.localPosition = new Vector3(back.x, LibFloor + bottom + height * 0.5f, back.y);
            col.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            col.AddComponent<BoxCollider>().size = new Vector3(length + 0.3f, height, 0.3f);
            blockers.Add(col.GetComponent<Collider>());

            LibQuad("Wall", inside, new Vector3(mid.x, LibFloor + bottom + height * 0.5f, mid.y), new Vector2(length, height), yaw, LibWall);
            if (bottom > 0f) return;
            Vector2 skirt = mid + facing * 0.012f;
            LibQuad("Wainscot", inside, new Vector3(skirt.x, LibFloor + 0.5f, skirt.y), new Vector2(length, 1f), yaw, LibWainscot);
            Vector2 rail = mid + facing * 0.02f;
            LibQuad("Wainscot rail", inside, new Vector3(rail.x, LibFloor + 1.0f, rail.y), new Vector2(length, 0.06f), yaw, LibWoodLight);
        }

        Wall(new Vector2(-11.4f, -6.4f), new Vector2(11.4f, -6.4f), Vector2.up);                // back
        Wall(new Vector2(-11.4f, -6.4f), new Vector2(-11.4f, 4.8f), Vector2.right);             // west
        Wall(new Vector2(11.4f, -6.4f), new Vector2(11.4f, 4.8f), Vector2.left);                // east
        Wall(new Vector2(-11.4f, 4.8f), new Vector2(-5.6f, 4.8f), Vector2.down);                // west bay front
        Wall(new Vector2(5.6f, 4.8f), new Vector2(11.4f, 4.8f), Vector2.down);                  // east bay front
        Wall(new Vector2(-5.6f, 3.0f), new Vector2(-5.6f, 4.8f), Vector2.left);                 // west bay side
        Wall(new Vector2(5.6f, 3.0f), new Vector2(5.6f, 4.8f), Vector2.right);                  // east bay side
        Wall(new Vector2(-5.6f, 3.0f), new Vector2(-LibDoorHalf, 3.0f), Vector2.down);          // front, left of the door
        Wall(new Vector2(LibDoorHalf, 3.0f), new Vector2(5.6f, 3.0f), Vector2.down);            // front, right of the door
        Wall(new Vector2(-LibDoorHalf, 3.0f), new Vector2(LibDoorHalf, 3.0f), Vector2.down, 2.8f, LibHeight - 2.8f);   // over the door
        Box("Door frame", inside, new Vector3(0f, LibFloor + 2.82f, 2.98f), new Vector3(LibDoorHalf * 2f + 0.2f, 0.08f, 0.06f), LibWood, false);
        foreach (float side in new[] { -1f, 1f })
            Box("Door frame", inside, new Vector3(side * (LibDoorHalf + 0.05f), LibFloor + 1.41f, 2.98f), new Vector3(0.1f, 2.82f, 0.06f), LibWood, false);

        // windows: bright panes on the outer walls
        for (int i = 0; i < 7; i++)
        {
            float x = -9.6f + i * 3.2f;
            LibWindowPane(inside, new Vector3(x, LibFloor + 2.55f, -6.385f), 180f, i == 3 ? 2.4f : 1.5f, 2.3f);
        }
        foreach (float z in new[] { -4.2f, -1.0f, 2.2f })
        {
            LibWindowPane(inside, new Vector3(-11.385f, LibFloor + 2.55f, z), -90f, 1.5f, 2.3f);
            LibWindowPane(inside, new Vector3(11.385f, LibFloor + 2.55f, z), 90f, 1.5f, 2.3f);
        }

        // the tower's columns where it meets the wings
        foreach (float side in new[] { -1f, 1f })
            foreach (float z in new[] { -4.4f, -1.0f, 2.4f })
            {
                var column = LibCollidingBox("Column", inside, new Vector3(side * 5.5f, LibFloor + LibHeight * 0.5f, z),
                    new Vector3(0.6f, LibHeight, 0.6f), LibWall, true);
                Box("Column base", column.transform.parent, new Vector3(side * 5.5f, LibFloor + 0.3f, z), new Vector3(0.66f, 0.6f, 0.66f), LibWainscot, false);
            }

        // ceiling: faces down only, so the camera can look in from above
        var ceiling = LibQuad("Ceiling", inside, new Vector3(0f, top, -0.8f), new Vector2(22.8f, 11.2f), 0f, new Color32(244, 241, 233, 255));
        ceiling.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        for (int row = 0; row < 4; row++)
            for (int col = -3; col <= 3; col++)
            {
                var panel = LibQuad("Ceiling light", inside, new Vector3(col * 3.2f, top - 0.01f, -5.2f + row * 2.6f),
                    new Vector2(1.9f, 0.35f), 0f, LibLamp, true);
                panel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            }
        foreach (float x in new[] { -8f, 0f, 8f })
        {
            var lamp = new GameObject("Room light").AddComponent<Light>();
            lamp.transform.SetParent(inside, false);
            lamp.transform.localPosition = new Vector3(x, top - 0.6f, -1.2f);
            lamp.type = LightType.Point;
            lamp.range = 11f;
            lamp.intensity = 1.1f;
            lamp.color = new Color(1f, 0.93f, 0.82f);
            lamp.shadows = LightShadows.None;
        }

        // signs
        LibSign(inside, "國立中正大學圖書館", new Vector3(0f, LibFloor + 3.5f, 2.97f), 0f, 7.5f, LibInk, new Vector2(6f, 0.7f));
        LibSign(inside, "請保持安靜  Quiet Please", new Vector3(0f, LibFloor + 4.05f, -6.37f), 180f, 4.2f, LibInk, new Vector2(6f, 0.4f));
    }

    Transform[] BuildLibraryDoors(Transform site)
    {
        // Glass front with two sliding leaves (replaces the plain entrance glazing on the other buildings)
        const float z = 3.83f, width = 4.3f, height = 3.4f, doorHeight = 2.6f;
        foreach (float side in new[] { -1f, 1f })
        {
            Box("Fixed glass", site, new Vector3(side * (width * 0.5f + 1.1f) * 0.5f, doorHeight * 0.5f + 0.32f, z),
                new Vector3(width * 0.5f - 1.1f, doorHeight, 0.08f), CampusGlass, false);
            Box("Door jamb", site, new Vector3(side * 1.1f, height * 0.5f + 0.16f, z + 0.03f), new Vector3(0.07f, height - 0.32f, 0.12f), CampusStone, false);
            Box("Glass edge", site, new Vector3(side * width * 0.5f, height * 0.5f + 0.16f, z + 0.03f), new Vector3(0.09f, height - 0.32f, 0.12f), CampusStone, false);
        }
        Box("Transom glass", site, new Vector3(0f, (doorHeight + 0.32f + height) * 0.5f + 0.08f, z), new Vector3(width, height - doorHeight - 0.16f, 0.08f), CampusGlass, false);
        Box("Door head", site, new Vector3(0f, doorHeight + 0.36f, z + 0.03f), new Vector3(width, 0.1f, 0.14f), CampusStone, false);
        var leaves = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var leaf = new GameObject(side < 0 ? "Sliding door (left)" : "Sliding door (right)").transform;
            leaf.SetParent(site, false);
            leaf.localPosition = new Vector3(side * 0.55f, 0.32f, z + 0.07f);
            Box("Door glass", leaf, new Vector3(0f, doorHeight * 0.5f, 0f), new Vector3(1.1f, doorHeight, 0.05f), new Color32(126, 158, 162, 255), false);
            Box("Door rail", leaf, new Vector3(0f, doorHeight - 0.05f, 0f), new Vector3(1.1f, 0.1f, 0.07f), CampusStone, false);
            Box("Door rail", leaf, new Vector3(0f, 0.05f, 0f), new Vector3(1.1f, 0.1f, 0.07f), CampusStone, false);
            Box("Door edge", leaf, new Vector3(-side * 0.53f, doorHeight * 0.5f, 0f), new Vector3(0.05f, doorHeight, 0.07f), CampusStone, false);
            leaves[i] = leaf;
        }
        return leaves;
    }

    // ------------------------------------------------------------------ rooms

    void BuildLibraryLobby(Transform inside)
    {
        float f = LibFloor;
        LibCarpetBox(inside, "Entrance mat", new Vector3(0f, 0f, 2.1f), new Vector2(2.4f, 1.4f), new Color32(70, 62, 58, 255));

        // circulation desk (west of the door)
        LibCollidingBox("Circulation desk", inside, new Vector3(-3.3f, f + 0.53f, 1.55f), new Vector3(2.9f, 1.06f, 0.6f), LibWood, true);
        Box("Desk top", inside, new Vector3(-3.3f, f + 1.08f, 1.6f), new Vector3(3.05f, 0.05f, 0.78f), LibWoodLight, false);
        LibCollidingBox("Desk return", inside, new Vector3(-4.8f, f + 0.53f, 0.9f), new Vector3(0.6f, 1.06f, 1.9f), LibWood, true);
        Box("Desk top", inside, new Vector3(-4.8f, f + 1.08f, 0.9f), new Vector3(0.75f, 0.05f, 2.0f), LibWoodLight, false);
        Box("Desk panel", inside, new Vector3(-3.3f, f + 0.6f, 1.87f), new Vector3(2.7f, 0.5f, 0.02f), new Color32(94, 132, 128, 255), false);
        LibMonitor(inside, new Vector3(-2.6f, f + 1.1f, 1.45f), 180f);
        LibMonitor(inside, new Vector3(-4.0f, f + 1.1f, 1.45f), 180f);
        Box("Book scanner", inside, new Vector3(-3.3f, f + 1.14f, 1.75f), new Vector3(0.3f, 0.06f, 0.22f), new Color32(40, 40, 44, 255), false);
        LibSign(inside, "借還書  Circulation", new Vector3(-3.3f, f + 2.7f, 1.6f), 180f, 3.6f, LibInk, new Vector2(3f, 0.4f));
        Box("Sign board", inside, new Vector3(-3.3f, f + 2.7f, 1.575f), new Vector3(2.8f, 0.5f, 0.03f), new Color32(232, 222, 198, 255), false);
        foreach (float x in new[] { -4.4f, -2.2f })
            Box("Sign wire", inside, new Vector3(x, f + 3.65f, 1.575f), new Vector3(0.01f, 1.4f, 0.01f), LibSteel, false);
        LibPerson(inside, new Vector3(-3.3f, f, 0.85f), 0f, null);   // librarian, facing the door

        // security gates
        foreach (float x in new[] { -1.05f, 1.05f })
        {
            LibCollidingBox("Security gate", inside, new Vector3(x, f + 0.55f, 2.25f), new Vector3(0.22f, 1.1f, 0.75f), new Color32(214, 216, 218, 255), true);
            Prim(PrimitiveType.Cube, "Gate light", inside, new Vector3(x, f + 1.11f, 2.25f), new Vector3(0.18f, 0.02f, 0.6f),
                new Color32(110, 230, 140, 255), false, true);
        }

        // new arrivals (east of the door)
        LibTable(inside, new Vector3(3.3f, f, 1.5f), 1.9f, 0.85f, true, 0.62f);
        var rng = new System.Random(7);
        for (int i = 0; i < 9; i++)
        {
            var book = Box("New book", inside, new Vector3(2.55f + i * 0.19f, f + 0.78f, 1.45f + (i % 2) * 0.12f),
                new Vector3(0.04f + (float)rng.NextDouble() * 0.03f, 0.27f + (float)rng.NextDouble() * 0.08f, 0.2f), LibBookColor(rng), false);
            book.transform.localRotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 16f - 8f);
        }
        LibSign(inside, "新書展示  New Arrivals", new Vector3(3.3f, f + 1.15f, 1.95f), 180f, 2.6f, LibInk, new Vector2(1.8f, 0.3f));
        Box("Sign stand", inside, new Vector3(3.3f, f + 1.15f, 1.93f), new Vector3(1.7f, 0.3f, 0.02f), new Color32(246, 240, 226, 255), false);

        // notice board next to the door
        Box("Notice board", inside, new Vector3(2.9f, f + 1.75f, 2.97f), new Vector3(1.8f, 1.1f, 0.04f), new Color32(178, 142, 98, 255), false);
        for (int i = 0; i < 6; i++)
            Box("Notice", inside, new Vector3(2.25f + (i % 3) * 0.6f, f + 1.5f + (i / 3) * 0.5f, 2.94f),
                new Vector3(0.36f, 0.42f, 0.01f), LibBookColor(rng) * 0.4f + Color.white * 0.6f, false);

        // lockers (west front bay)
        LibCollidingBox("Lockers", inside, new Vector3(-8.5f, f + 0.95f, 4.5f), new Vector3(5.4f, 1.9f, 0.5f), new Color32(120, 140, 156, 255), true);
        for (int i = 0; i <= 12; i++)
            Box("Locker seam", inside, new Vector3(-11.2f + i * 0.45f, f + 0.95f, 4.24f), new Vector3(0.015f, 1.9f, 0.01f), LibSteel, false);
        foreach (float y in new[] { 0.63f, 1.27f })
            Box("Locker seam", inside, new Vector3(-8.5f, f + y, 4.24f), new Vector3(5.4f, 0.015f, 0.01f), LibSteel, false);
        for (int i = 0; i < 12; i++)
            for (int j = 0; j < 3; j++)
                Box("Locker key", inside, new Vector3(-10.98f + i * 0.45f, f + 0.45f + j * 0.64f, 4.23f), new Vector3(0.05f, 0.05f, 0.02f),
                    new Color32(232, 196, 82, 255), false);
        LibSign(inside, "置物櫃  Lockers", new Vector3(-8.5f, f + 2.3f, 4.78f), 0f, 3.2f, LibInk, new Vector2(3f, 0.4f));
        LibPlant(inside, new Vector3(-5.95f, f, 3.4f));
        LibPlant(inside, new Vector3(5.95f, f, 2.6f));
    }

    void BuildLibraryReadingRoom(Transform inside)
    {
        float f = LibFloor;
        LibCarpetBox(inside, "Reading room carpet", new Vector3(0f, 0f, -2.6f), new Vector2(9.8f, 6.6f), LibCarpet);
        var rng = new System.Random(21);
        var seats = new List<(Transform chair, Vector3 tablePoint)>();
        foreach (float x in new[] { -2.4f, 2.4f })
            foreach (float z in new[] { -1.0f, -3.5f })
            {
                LibTable(inside, new Vector3(x, f, z), 3.3f, 1.25f, true, 0.75f);
                foreach (float lampX in new[] { -0.82f, 0.82f })
                    LibLampOnTable(inside, new Vector3(x + lampX, f + 0.775f, z));
                for (int s = -1; s <= 1; s++)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var chair = LibChair(inside, new Vector3(x + s * 1.05f, f, z + side * 0.9f), side > 0 ? 180f : 0f);
                        seats.Add((chair, new Vector3(x + s * 1.05f, f + 0.775f, z + side * 0.35f)));
                    }
                }
            }
        // a few students already studying
        for (int i = 0; i < 6; i++)
        {
            int pick = rng.Next(seats.Count);
            var seat = seats[pick];
            seats.RemoveAt(pick);
            LibPerson(inside, seat.chair.position, seat.chair.eulerAngles.y, seat.chair.Find("Seat anchor"));
            var open = new GameObject("Open book").transform;
            open.SetParent(inside, false);
            open.position = inside.TransformPoint(seat.tablePoint);
            open.rotation = seat.chair.rotation;
            if (rng.Next(3) == 0)
            {
                Box("Laptop base", open, new Vector3(0f, 0.01f, 0f), new Vector3(0.34f, 0.02f, 0.24f), new Color32(170, 172, 176, 255), false);
                var lid = Box("Laptop lid", open, new Vector3(0f, 0.12f, 0.12f), new Vector3(0.34f, 0.24f, 0.015f), new Color32(170, 172, 176, 255), false);
                lid.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            }
            else
            {
                Color cover = LibBookColor(rng);
                foreach (float side in new[] { -1f, 1f })
                {
                    var page = Box("Page", open, new Vector3(side * 0.1f, 0.012f, 0f), new Vector3(0.2f, 0.02f, 0.27f), new Color32(246, 242, 230, 255), false);
                    page.transform.localRotation = Quaternion.Euler(0f, 0f, side * -5f);
                }
                Box("Cover", open, new Vector3(0f, 0.002f, 0f), new Vector3(0.42f, 0.006f, 0.29f), cover, false);
            }
        }

        // lounge by the big back window
        foreach (float x in new[] { -2.1f, 2.1f })
            LibSofa(inside, new Vector3(x, f, -5.35f), 180f, x < 0 ? new Color32(196, 120, 78, 255) : new Color32(88, 132, 128, 255));
        Box("Coffee table", inside, new Vector3(0f, f + 0.4f, -5.45f), new Vector3(1.0f, 0.04f, 0.6f), LibWoodLight, false);
        Box("Coffee table leg", inside, new Vector3(0f, f + 0.19f, -5.45f), new Vector3(0.8f, 0.38f, 0.4f), LibWood, false);
        LibPlant(inside, new Vector3(-4.6f, f, -5.9f));
        LibPlant(inside, new Vector3(4.6f, f, -5.9f));
    }

    void BuildLibraryStacks(Transform inside)
    {
        float f = LibFloor;
        LibCarpetBox(inside, "Stacks carpet", new Vector3(-8.6f, 0f, -1.9f), new Vector2(5.4f, 8.6f), new Color32(120, 92, 82, 255));
        string[] labels = { "000 總類", "100 哲學", "300 社會科學", "400 自然科學", "500 應用科學", "800 文學" };
        float[] rows = { -6.15f, -4.55f, -2.95f, -1.35f, 0.25f, 1.85f };
        for (int i = 0; i < rows.Length; i++)
        {
            bool againstWall = i == 0;
            var shelf = LibBookshelf(inside, new Vector3(-8.95f, f, rows[i]), 4.1f, !againstWall, i);
            if (!againstWall)
                LibSign(shelf, labels[i], new Vector3(2.07f, 2.0f, 0f), -90f, 2.2f, Color.white, new Vector2(0.6f, 0.2f));
            Box("End panel label", shelf, new Vector3(2.065f, 2.0f, 0f), new Vector3(0.01f, 0.18f, 0.45f), new Color32(40, 70, 92, 255), false);
        }
        LibSign(inside, "書庫  Stacks", new Vector3(-6.1f, f + 3.2f, -1.2f), -90f, 3.6f, LibInk, new Vector2(3f, 0.4f));
        LibPerson(inside, new Vector3(-9.8f, f, -2.15f), 0f, null);
        LibPerson(inside, new Vector3(-7.9f, f, 1.05f), 180f, null);
    }

    void BuildLibraryComputers(Transform inside)
    {
        float f = LibFloor;
        LibCarpetBox(inside, "Computer area carpet", new Vector3(8.6f, 0f, -2.6f), new Vector2(5.4f, 7.2f), new Color32(92, 96, 112, 255));
        int seated = 0;
        foreach (float z in new[] { -5.3f, -3.0f, -0.7f })
        {
            LibTable(inside, new Vector3(8.8f, f, z), 4.3f, 0.75f, true, 0.74f);
            Box("Desk divider", inside, new Vector3(8.8f, f + 0.98f, z + 0.36f), new Vector3(4.3f, 0.45f, 0.03f), new Color32(150, 170, 160, 255), false);
            for (int s = 0; s < 4; s++)
            {
                float x = 7.2f + s * 1.07f;
                LibMonitor(inside, new Vector3(x, f + 0.765f, z + 0.18f), 0f);
                Box("Keyboard", inside, new Vector3(x, f + 0.775f, z - 0.12f), new Vector3(0.42f, 0.02f, 0.14f), new Color32(40, 40, 44, 255), false);
                var chair = LibChair(inside, new Vector3(x, f, z - 0.65f), 0f);
                if ((s + (int)(z * 10f)) % 3 == 0 && seated < 3)
                {
                    LibPerson(inside, chair.position, chair.eulerAngles.y, chair.Find("Seat anchor"));
                    seated++;
                }
            }
        }
        LibSign(inside, "電腦區  Computers", new Vector3(6.1f, f + 3.2f, -2.6f), 90f, 3.6f, LibInk, new Vector2(3f, 0.4f));

        // copier and water by the east wall
        LibCollidingBox("Copier", inside, new Vector3(10.7f, f + 0.55f, 1.6f), new Vector3(0.8f, 1.1f, 0.7f), new Color32(222, 222, 216, 255), true);
        Box("Copier lid", inside, new Vector3(10.7f, f + 1.13f, 1.6f), new Vector3(0.7f, 0.06f, 0.6f), new Color32(70, 72, 76, 255), false);
        LibCollidingBox("Water dispenser", inside, new Vector3(10.85f, f + 0.6f, 0.5f), new Vector3(0.4f, 1.2f, 0.4f), new Color32(214, 220, 226, 255), true);
        Prim(PrimitiveType.Cylinder, "Water bottle", inside, new Vector3(10.85f, f + 1.42f, 0.5f), new Vector3(0.28f, 0.22f, 0.28f),
            new Color32(150, 196, 230, 255), false);

        // staircase to 2F in the east front bay (roped off)
        for (int step = 0; step < 15; step++)
        {
            float rise = (step + 1) * 0.29f;
            Box("Stair", inside, new Vector3(6.6f + step * 0.3f, f + rise * 0.5f, 3.95f), new Vector3(0.3f, rise, 1.5f), new Color32(186, 178, 164, 255), false);
        }
        var stairRail = Box("Stair rail", inside, new Vector3(8.7f, f + 3.15f, 3.17f), new Vector3(4.7f, 0.05f, 0.05f), LibSteel, false);
        stairRail.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(0.29f, 0.3f) * Mathf.Rad2Deg);
        var block = new GameObject("Stairs (closed)");
        block.transform.SetParent(inside, false);
        block.transform.localPosition = new Vector3(8.6f, f + 2.3f, 3.95f);
        block.AddComponent<BoxCollider>().size = new Vector3(5.2f, 4.6f, 1.7f);
        block.layer = 2;
        foreach (float z in new[] { 3.25f, 4.65f })
        {
            Prim(PrimitiveType.Cylinder, "Rope post", inside, new Vector3(6.05f, f + 0.45f, z), new Vector3(0.08f, 0.45f, 0.08f), new Color32(200, 170, 80, 255), false);
            Prim(PrimitiveType.Sphere, "Post cap", inside, new Vector3(6.05f, f + 0.92f, z), Vector3.one * 0.11f, new Color32(200, 170, 80, 255), false);
        }
        var rope = Prim(PrimitiveType.Cylinder, "Rope", inside, new Vector3(6.05f, f + 0.82f, 3.95f), new Vector3(0.04f, 0.7f, 0.04f), new Color32(150, 30, 36, 255), false);
        rope.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        LibSign(inside, "2F 期刊區 · 整修中", new Vector3(6.0f, f + 1.35f, 3.95f), 90f, 2.4f, new Color32(150, 30, 36, 255), new Vector2(1.6f, 0.3f));
        Box("Sign plate", inside, new Vector3(6.03f, f + 1.35f, 3.95f), new Vector3(0.02f, 0.3f, 1.4f), new Color32(246, 240, 226, 255), false);
    }

    // ------------------------------------------------------------------ furniture

    static GameObject LibCollidingBox(string name, Transform parent, Vector3 pos, Vector3 size, Color color, bool cameraIgnores)
    {
        var box = Box(name, parent, pos, size, color, true);
        if (cameraIgnores) box.layer = 2;   // the camera's wall check skips "Ignore Raycast"
        return box;
    }

    static GameObject LibQuad(string name, Transform parent, Vector3 pos, Vector2 size, float yaw, Color color, bool unlit = false)
    {
        var quad = Prim(PrimitiveType.Quad, name, parent, pos, new Vector3(size.x, size.y, 1f), color, false, unlit);
        quad.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var r = quad.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        return quad;
    }

    static void LibWindowPane(Transform parent, Vector3 pos, float yawFacingIn, float width, float height)
    {
        // yaw: 180 = faces +z, -90 = faces +x, 90 = faces -x
        float yaw = yawFacingIn;
        LibQuad("Window", parent, pos, new Vector2(width, height), yaw, LibWindow, true);
        Vector3 inward = Quaternion.Euler(0f, yaw, 0f) * Vector3.back * 0.01f;
        LibQuad("Window mullion", parent, pos + inward, new Vector2(0.06f, height), yaw, LibWood);
        LibQuad("Window transom", parent, pos + inward + Vector3.up * height * 0.18f, new Vector2(width, 0.06f), yaw, LibWood);
        LibQuad("Window frame", parent, pos + inward + Vector3.up * (height * 0.5f), new Vector2(width + 0.1f, 0.08f), yaw, LibWood);
        LibQuad("Window sill", parent, pos + inward - Vector3.up * (height * 0.5f), new Vector2(width + 0.16f, 0.1f), yaw, LibWood);
    }

    static void LibCarpetBox(Transform parent, string name, Vector3 pos, Vector2 size, Color color)
    {
        var carpet = Box(name, parent, new Vector3(pos.x, LibFloor + 0.004f, pos.z), new Vector3(size.x, 0.008f, size.y), color, false);
        carpet.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static void LibTable(Transform parent, Vector3 floor, float length, float width, bool alongX, float height)
    {
        var table = new GameObject("Table").transform;
        table.SetParent(parent, false);
        table.localPosition = floor;
        table.localRotation = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
        var top = Box("Table top", table, new Vector3(0f, height - 0.025f, 0f), new Vector3(length, 0.05f, width), LibWoodLight, true);
        top.layer = 2;
        top.GetComponent<BoxCollider>().size = new Vector3(1f, (height + 0.05f) / 0.05f, 1f);
        top.GetComponent<BoxCollider>().center = new Vector3(0f, -height * 0.5f / 0.05f, 0f);
        foreach (float side in new[] { -1f, 1f })
            Box("Table end", table, new Vector3(side * (length * 0.5f - 0.12f), (height - 0.05f) * 0.5f, 0f),
                new Vector3(0.06f, height - 0.05f, width * 0.8f), LibWood, false);
        Box("Table rail", table, new Vector3(0f, height - 0.12f, 0f), new Vector3(length - 0.3f, 0.1f, 0.04f), LibWood, false);
    }

    static Transform LibChair(Transform parent, Vector3 floor, float yaw)
    {
        var chair = new GameObject("Chair").transform;
        chair.SetParent(parent, false);
        chair.localPosition = floor;
        chair.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Box("Seat", chair, new Vector3(0f, 0.45f, 0f), new Vector3(0.44f, 0.05f, 0.42f), LibWood, false);
        Box("Back", chair, new Vector3(0f, 0.74f, -0.2f), new Vector3(0.44f, 0.42f, 0.04f), LibWood, false);
        foreach (float x in new[] { -0.19f, 0.19f })
            foreach (float z in new[] { -0.18f, 0.18f })
                Box("Leg", chair, new Vector3(x, 0.215f, z), new Vector3(0.035f, 0.43f, 0.035f), LibWood, false);
        var anchor = new GameObject("Seat anchor").transform;
        anchor.SetParent(chair, false);
        anchor.localPosition = new Vector3(0f, 0.56f, -0.06f);
        return chair;
    }

    static void LibLampOnTable(Transform parent, Vector3 pos)
    {
        Box("Lamp base", parent, pos + Vector3.up * 0.01f, new Vector3(0.16f, 0.02f, 0.1f), new Color32(170, 140, 70, 255), false);
        Box("Lamp stem", parent, pos + Vector3.up * 0.16f, new Vector3(0.02f, 0.3f, 0.02f), new Color32(170, 140, 70, 255), false);
        Box("Lamp shade", parent, pos + Vector3.up * 0.32f, new Vector3(0.34f, 0.07f, 0.12f), new Color32(32, 104, 64, 255), false);
        Prim(PrimitiveType.Cube, "Lamp glow", parent, pos + Vector3.up * 0.285f, new Vector3(0.3f, 0.01f, 0.09f), LibLamp, false, true);
    }

    static void LibMonitor(Transform parent, Vector3 pos, float yaw)
    {
        var monitor = new GameObject("Monitor").transform;
        monitor.SetParent(parent, false);
        monitor.localPosition = pos;
        monitor.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Box("Stand", monitor, new Vector3(0f, 0.01f, 0f), new Vector3(0.2f, 0.02f, 0.16f), new Color32(36, 36, 40, 255), false);
        Box("Neck", monitor, new Vector3(0f, 0.12f, 0.02f), new Vector3(0.04f, 0.22f, 0.03f), new Color32(36, 36, 40, 255), false);
        Box("Screen body", monitor, new Vector3(0f, 0.34f, 0f), new Vector3(0.52f, 0.32f, 0.03f), new Color32(30, 30, 34, 255), false);
        var screen = Prim(PrimitiveType.Quad, "Screen", monitor, new Vector3(0f, 0.34f, -0.017f), new Vector3(0.48f, 0.28f, 1f),
            new Color32(150, 196, 232, 255), false, true);
        screen.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static void LibSofa(Transform parent, Vector3 floor, float yaw, Color fabric)
    {
        var sofa = new GameObject("Sofa").transform;
        sofa.SetParent(parent, false);
        sofa.localPosition = floor;
        sofa.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var seat = Box("Sofa seat", sofa, new Vector3(0f, 0.24f, 0f), new Vector3(1.8f, 0.42f, 0.8f), fabric, true);
        seat.layer = 2;
        Box("Sofa back", sofa, new Vector3(0f, 0.58f, -0.32f), new Vector3(1.8f, 0.5f, 0.18f), fabric * 0.88f + Color.black * 0.12f, false);
        foreach (float side in new[] { -1f, 1f })
            Box("Sofa arm", sofa, new Vector3(side * 0.86f, 0.42f, 0f), new Vector3(0.14f, 0.3f, 0.8f), fabric * 0.88f + Color.black * 0.12f, false);
    }

    static void LibPlant(Transform parent, Vector3 floor)
    {
        var pot = Prim(PrimitiveType.Cylinder, "Planter", parent, floor + Vector3.up * 0.25f, new Vector3(0.45f, 0.25f, 0.45f), new Color32(196, 188, 176, 255), true);
        pot.layer = 2;
        Prim(PrimitiveType.Sphere, "Foliage", parent, floor + Vector3.up * 0.85f, new Vector3(0.8f, 0.9f, 0.8f), new Color32(62, 118, 66, 255), false);
        Prim(PrimitiveType.Sphere, "Foliage", parent, floor + new Vector3(0.12f, 1.2f, 0.05f), new Vector3(0.55f, 0.6f, 0.55f), new Color32(78, 138, 76, 255), false);
    }

    static Transform LibBookshelf(Transform parent, Vector3 floor, float length, bool twoSided, int seed)
    {
        const float height = 2.1f;
        float depth = twoSided ? 0.52f : 0.34f;
        var shelf = new GameObject("Bookshelf").transform;
        shelf.SetParent(parent, false);
        shelf.localPosition = floor;
        var body = shelf.gameObject.AddComponent<BoxCollider>();
        body.center = new Vector3(0f, height * 0.5f, 0f);
        body.size = new Vector3(length, height, depth);
        shelf.gameObject.layer = 2;

        foreach (float side in new[] { -1f, 1f })
            Box("Shelf side", shelf, new Vector3(side * length * 0.5f, height * 0.5f, 0f), new Vector3(0.05f, height, depth), LibWood, false);
        Box("Shelf back", shelf, new Vector3(0f, height * 0.5f, 0f), new Vector3(length, height, 0.02f), LibWood * 0.8f + Color.black * 0.2f, false);
        for (int level = 0; level <= 5; level++)
            Box("Shelf board", shelf, new Vector3(0f, 0.06f + level * 0.4f, 0f), new Vector3(length, 0.03f, depth), LibWoodLight, false);
        for (int level = 0; level < 5; level++)
        {
            float y = 0.075f + level * 0.4f + 0.185f;
            foreach (float side in twoSided ? new[] { -1f, 1f } : new[] { 1f })
            {
                var books = Prim(PrimitiveType.Quad, "Books", shelf, new Vector3(0f, y, side * (depth * 0.5f - 0.04f)),
                    new Vector3(length - 0.06f, 0.37f, 1f), Color.white, false);
                books.transform.localRotation = Quaternion.Euler(0f, side > 0f ? 180f : 0f, 0f);
                books.GetComponent<Renderer>().sharedMaterial = BookMaterial((seed + level * 3 + (side > 0 ? 0 : 1)) % 4, length - 0.06f);
                books.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        return shelf;
    }

    static Color LibBookColor(System.Random rng)
    {
        Color[] palette =
        {
            new Color32(142, 42, 40, 255), new Color32(40, 66, 118, 255), new Color32(46, 98, 70, 255), new Color32(196, 160, 72, 255),
            new Color32(222, 214, 196, 255), new Color32(92, 56, 92, 255), new Color32(40, 40, 44, 255), new Color32(176, 94, 52, 255),
            new Color32(70, 120, 140, 255), new Color32(200, 86, 72, 255)
        };
        return palette[rng.Next(palette.Length)];
    }

    // Book spines painted into a small texture, tiled along each shelf (one quad per shelf level instead of hundreds of boxes)
    static Material BookMaterial(int variant, float length)
    {
        int key = variant * 1000 + Mathf.RoundToInt(length * 10f);
        if (bookMaterials.TryGetValue(key, out Material cached) && cached != null) return cached;
        const int w = 256, h = 64;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Book spines " + variant, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        var pixels = new Color32[w * h];
        var shadow = new Color32(34, 27, 23, 255);
        for (int i = 0; i < pixels.Length; i++) pixels[i] = shadow;
        var rng = new System.Random(100 + variant * 37);
        int x = 0;
        while (x < w)
        {
            int bookWidth = 4 + rng.Next(8);
            if (rng.Next(14) == 0) { x += 3 + rng.Next(8); continue; }   // a gap where a book is checked out
            int bookHeight = 38 + rng.Next(22);
            Color c = LibBookColor(rng) * (0.8f + (float)rng.NextDouble() * 0.3f);
            c.a = 1f;
            int band = 6 + rng.Next(Mathf.Max(1, bookHeight - 20));
            for (int px = x; px < Mathf.Min(w, x + bookWidth); px++)
            {
                bool edge = px == x || px == x + bookWidth - 1;
                for (int py = 0; py < bookHeight; py++)
                {
                    Color col = c;
                    if (edge) col *= 0.65f;
                    else if (py >= band && py < band + 3) col = Color.Lerp(c, new Color(0.95f, 0.88f, 0.6f), 0.6f);   // title band
                    else if (py >= bookHeight - 2) col *= 0.75f;
                    col.a = 1f;
                    pixels[py * w + px] = col;
                }
            }
            x += bookWidth + (rng.Next(3) == 0 ? 1 : 0);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true);
        var material = Mats.NewLit();
        material.name = "Book spines";
        material.mainTexture = texture;
        material.mainTextureScale = new Vector2(length, 1f);
        material.color = Color.white;
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.12f);
        bookMaterials[key] = material;
        return material;
    }

    static void LibSign(Transform parent, string text, Vector3 pos, float yaw, float size, Color color, Vector2 box)
    {
        var sign = new GameObject(text, typeof(RectTransform), typeof(TextMeshPro));
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = pos;
        sign.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var t = sign.GetComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = box;
        // one-sided, so a sign seen from behind (camera outside the room) isn't drawn mirrored
        var material = t.fontMaterial;
        if (material.HasProperty("_CullMode")) material.SetFloat("_CullMode", (float)CullMode.Back);
    }

    // a student or the librarian; seated when given a seat
    static void LibPerson(Transform parent, Vector3 floor, float yaw, Transform seat)
    {
        var person = new GameObject(seat != null ? "Student (studying)" : "Library visitor").transform;
        if (seat != null)
        {
            person.SetParent(seat.parent, false);
            person.localPosition = Vector3.zero;
            person.localRotation = Quaternion.identity;
        }
        else
        {
            person.SetParent(parent, false);
            person.localPosition = floor;
            person.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }
        PlayerAppearance.Build(person, PlayerAppearance.RandomPerson(), false);
        var rig = person.GetComponentInChildren<CampusAvatarRig>();
        if (rig != null && seat != null) rig.SetSeated(seat);
    }
}

// Hides a building's outer shell while the player is inside it, so the camera can see the room,
// switches the furnished interior on when the player is nearby, and slides the front doors open.
public class IndoorZone : MonoBehaviour
{
    public Transform site;
    public Rect[] areas;            // in the site's local x/z
    public Renderer[] hide;
    public Collider[] cameraBlockers;
    public GameObject interior;
    public Transform[] doorLeaves;
    public Vector3 doorCenter;

    Transform player;
    bool inside, initialized;
    int[] layers;
    Vector3[] closed;
    float open, doorTarget;

    public bool Contains(Vector3 world)
    {
        if (site == null || areas == null) return false;
        Vector3 local = site.InverseTransformPoint(world);
        if (local.y > 6f) return false;
        var p = new Vector2(local.x, local.z);
        foreach (var area in areas)
            if (area.Contains(p)) return true;
        return false;
    }

    void Start()
    {
        layers = new int[cameraBlockers.Length];
        for (int i = 0; i < cameraBlockers.Length; i++)
            layers[i] = cameraBlockers[i] != null ? cameraBlockers[i].gameObject.layer : 0;
        closed = new Vector3[doorLeaves.Length];
        for (int i = 0; i < doorLeaves.Length; i++) closed[i] = doorLeaves[i].localPosition;
        initialized = true;
    }

    void Update()
    {
        if (!initialized) return;
        if (player == null)
        {
            var pc = FindAnyObjectByType<PlayerController3D>();
            if (pc == null) return;
            player = pc.transform;
        }
        Vector3 pos = player.position;
        bool now = Contains(pos);
        if (now != inside) SetInside(now);

        Vector3 local = site.InverseTransformPoint(pos);
        bool near = new Vector2(local.x, local.z).magnitude < 42f;
        if (interior != null && interior.activeSelf != near) interior.SetActive(near);
        if (doorLeaves.Length == 0) return;

        // automatic doors
        float toDoor = new Vector2(local.x - doorCenter.x, local.z - doorCenter.z).magnitude;
        float wanted = toDoor < 3.4f ? 1f : 0f;
        if (wanted != doorTarget)
        {
            doorTarget = wanted;
            if (GameAudio.Instance != null) GameAudio.Instance.PlayAt(Synth.Door(), site.TransformPoint(doorCenter) + Vector3.up, 0.7f);
        }
        open = Mathf.MoveTowards(open, wanted, Time.deltaTime * 2.2f);
        float slide = Mathf.SmoothStep(0f, 1f, open) * 1.02f;
        for (int i = 0; i < doorLeaves.Length; i++)
            doorLeaves[i].localPosition = closed[i] + Vector3.right * (Mathf.Sign(closed[i].x) * slide);
    }

    void SetInside(bool now)
    {
        inside = now;
        foreach (var r in hide)
            if (r != null)
            {
                // TextMeshPro can re-enable its renderer when rebuilding the text mesh.
                // Deactivate exterior lettering for the duration of the indoor view.
                if (r.GetComponent<TMPro.TextMeshPro>() != null) r.gameObject.SetActive(!now);
                r.enabled = !now;
            }
        for (int i = 0; i < cameraBlockers.Length; i++)
            if (cameraBlockers[i] != null) cameraBlockers[i].gameObject.layer = now ? 2 : layers[i];
    }
}

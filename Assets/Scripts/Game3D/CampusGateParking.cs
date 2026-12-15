using System.Collections.Generic;
using UnityEngine;

public partial class CampusWorld
{
    public const string GateParkingName = "大門機車停車場";
    const float GateParkingEntranceMin = 53.2f;
    const float GateParkingEntranceMax = 58.4f;
    static readonly Rect GateParkingLot = Rect.MinMaxRect(29.5f, MainGateZ + 0.55f, 60.6f, MainGateZ + 19.15f);
    static readonly Rect GateParkingWestBays = Rect.MinMaxRect(17.4f, GateParkingLot.yMin, GateParkingLot.xMin, MainGateZ + 3.6f);

    public static Vector3 GateParkingPosition => new Vector3(GateParkingLot.center.x, 0f, GateParkingLot.center.y);

    readonly List<Rect> gateFenceFootprints = new List<Rect>();

    void BuildGateParking()
    {
        Road(GateParkingName, GateParkingPosition, GateParkingLot.size, Surface.Asphalt, 0.004f,
            new Color32(221, 222, 204, 255));
        Road("Gate parking west bays", new Vector3(GateParkingWestBays.center.x, 0f, GateParkingWestBays.center.y),
            GateParkingWestBays.size, Surface.Asphalt, 0.004f, new Color32(221, 222, 204, 255));

        float laneX = (GateParkingEntranceMin + GateParkingEntranceMax) * 0.5f;
        float drivewayStart = UniversityRoadCenter.z + UniversityRoadHalfWidth - 0.16f;
        float drivewayEnd = GateParkingLot.yMin + 0.15f;
        Road("Gate parking driveway", new Vector3(laneX, 0f, (drivewayStart + drivewayEnd) * 0.5f),
            new Vector2(GateParkingEntranceMax - GateParkingEntranceMin, drivewayEnd - drivewayStart), Surface.Asphalt, 0.006f);

        Color32[] paints =
        {
            new Color32(45, 53, 56, 255), new Color32(115, 53, 55, 255),
            new Color32(110, 123, 122, 255), new Color32(145, 143, 122, 255),
            new Color32(66, 88, 109, 255)
        };
        var stalls = new List<Vector3>();
        const float firstBay = 30.35f;
        const int bays = 19;
        var rows = new[] { 2.1f, 7.15f, 9.45f, 15.2f };
        for (int row = 0; row < rows.Length; row++)
            BuildGateParkingRow(stalls, paints, firstBay, MainGateZ + rows[row], bays, row);
        BuildGateParkingRow(stalls, paints, GateParkingWestBays.xMin + 0.55f, MainGateZ + 2.06f, 10, rows.Length);
        PaintStreet("Gate parking white bay markings", stalls, StreetPaint, 0.067f);

        const float shedX = 41.35f;
        BuildGateParkingShelter(new Vector3(shedX, 0f, MainGateZ + 2.05f), 22.9f, 2.72f, false);
        BuildGateParkingShelter(new Vector3(shedX, 0f, MainGateZ + 8.3f), 22.9f, 4.95f, true);
        BuildGateParkingShelter(new Vector3(shedX, 0f, MainGateZ + 15.15f), 22.9f, 2.72f, false);

        var rearWest = new Vector3(GateParkingLot.xMin, 0f, GateParkingLot.yMax);
        var rearEast = new Vector3(GateParkingLot.xMax, 0f, GateParkingLot.yMax);
        var bend = new Vector3(GateParkingLot.xMin, 0f, GateParkingWestBays.yMax);
        BuildGateParkingBoundary(rearWest, rearEast);
        BuildGateParkingBoundary(rearEast, new Vector3(GateParkingLot.xMax, 0f, MainGateZ));
        BuildGateParkingBoundary(rearWest, bend);
        BuildGateParkingBoundary(bend, new Vector3(GateParkingWestBays.xMin, 0f, GateParkingWestBays.yMax));
        BuildGateParkingBoundary(new Vector3(GateParkingWestBays.xMin, 0f, GateParkingWestBays.yMax),
            new Vector3(GateParkingWestBays.xMin, 0f, MainGateZ));

        var sign = CampusSite(GateParkingName + "路牌",
            new Vector3(GateParkingEntranceMax + 0.88f, 0f, MainGateZ - 0.54f), Vector3.back);
        Color32 signBlue = new Color32(36, 78, 116, 255);
        Box("Parking sign post", sign, Vector3.up * 1.08f, new Vector3(0.078f, 2.16f, 0.078f), StreetCurb, true);
        Box("Parking sign blue panel", sign, new Vector3(0f, 1.96f, 0.051f), new Vector3(1.82f, 0.92f, 0.075f),
            signBlue, false);
        StorefrontText(sign, "P", new Vector3(0f, 2.12f, 0.096f), new Vector2(1.77f, 0.42f), 7.9f).color = Color.white;
        StorefrontText(sign, "機車停車場", new Vector3(0f, 1.74f, 0.096f), new Vector2(1.73f, 0.24f), 3.45f).color = Color.white;
    }

    void BuildGateParkingRow(List<Vector3> marks, Color32[] paints, float firstBay, float z, int bays, int row)
    {
        const float pitch = 1.14f;
        const float depth = 2.12f;
        AddStreetMark(marks, new Vector3(firstBay + bays * pitch * 0.5f, 0f, z + depth * 0.5f),
            bays * pitch, 0.062f);
        for (int bay = 0; bay <= bays; bay++)
            AddStreetMark(marks, new Vector3(firstBay + bay * pitch, 0f, z), 0.062f, depth);

        for (int bay = 0; bay < bays; bay++)
        {
            if ((bay * 3 + row * 2) % 7 >= 4) continue;
            float yaw = (row % 2 == 0 ? 180f : 0f) + (bay % 3 - 1) * 4f;
            var scooter = BuildScooter(root, paints[(bay + row * 2) % paints.Length]);
            scooter.root.name = "Gate parking scooter";
            MakeParked(scooter);
            scooter.root.SetPositionAndRotation(new Vector3(firstBay + (bay + 0.5f) * pitch, 0.054f, z),
                Quaternion.Euler(0f, yaw, -5f));
        }
    }

    void BuildGateParkingShelter(Vector3 center, float width, float depth, bool doubleRow)
    {
        Color32 metal = new Color32(82, 99, 93, 255);
        Color32 roof = new Color32(131, 145, 137, 255);
        var shelter = CampusSite("Gate motorcycle parking shelter", center, Vector3.forward);
        Box("Corrugated shelter roof", shelter, new Vector3(0f, 2.58f, 0f),
            new Vector3(width, 0.12f, depth), roof, true);
        for (int bay = 0; bay < 6; bay++)
        {
            float x = (bay - 2.5f) * (width - 1.25f) / 5f;
            float postZ = doubleRow ? 0f : -depth * 0.5f + 0.17f;
            Box("Parking shelter column", shelter, new Vector3(x, 1.29f, postZ),
                new Vector3(0.14f, 2.58f, 0.14f), metal, true);
            Box("Parking shelter rafter", shelter, new Vector3(x, 2.47f, 0f),
                new Vector3(0.15f, 0.12f, depth + 0.08f), metal, false);
        }
        foreach (float z in new[] { -depth * 0.5f, depth * 0.5f })
            Box("Parking shelter gutter", shelter, new Vector3(0f, 2.55f, z), new Vector3(width + 0.08f, 0.17f, 0.10f), metal, false);
        for (int rib = 0; rib < 35; rib++)
            Box("Shelter roof rib", shelter, new Vector3((rib - 17) * 0.64f, 2.648f, 0f),
                new Vector3(0.055f, 0.034f, depth), metal, false);
    }

    void BuildGateParkingBoundary(Vector3 start, Vector3 end)
    {
        var center = (start + end) * 0.5f;
        float length = Vector3.Distance(start, end);
        var fence = CampusSite("Gate parking boundary", center, (end - start).normalized);
        Color32 metal = new Color32(86, 101, 91, 255);
        Box("Parking fence curb", fence, Vector3.up * 0.09f, new Vector3(0.18f, 0.18f, length), StreetCurb, true);
        Box("Parking fence upper rail", fence, Vector3.up * 0.9f, new Vector3(0.095f, 0.09f, length), metal, false);
        var barrier = Box("Parking boundary collision", fence, Vector3.up * 0.58f,
            new Vector3(0.16f, 1.25f, length), metal, true);
        barrier.GetComponent<Renderer>().enabled = false;
        for (float z = -length * 0.5f + 0.25f; z < length * 0.5f; z += 0.79f)
            Box("Parking fence upright", fence, new Vector3(0f, 0.55f, z), new Vector3(0.065f, 0.76f, 0.065f), metal, false);
        gateFenceFootprints.Add(CampusFootprint(fence, Vector2.zero, new Vector2(0.18f, length)));
    }
}

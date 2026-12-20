using System.Collections.Generic;
using UnityEngine;

public partial class CampusWorld
{
    const float EngineeringApproachX = 48f;
    const float EngineeringRoadHalfWidth = 3f;
    const float EngineeringFrontageEnd = 78.2f;
    const float EngineeringBendRadius = 6f;
    static readonly Rect ZhishanLawn = Rect.MinMaxRect(24f, 23.8f, 43.3f, 56.5f);

    public static Vector3 ZhishanPosition => new Vector3(ZhishanLawn.center.x, 0f, ZhishanLawn.center.y);

    void BuildEastCampusGround()
    {
        float streetZ = EngineeringCenter.z - 17f;
        var turnCenter = new Vector3(EngineeringApproachX + EngineeringBendRadius, 0f, streetZ - EngineeringBendRadius);
        float width = EngineeringRoadHalfWidth * 2f;
        float frontageLength = EngineeringFrontageEnd - turnCenter.x;
        float frontageCenter = (turnCenter.x + EngineeringFrontageEnd) * 0.5f;
        Road("East campus access road",
            new Vector3(EngineeringApproachX, 0f, (JiJiRoadZ + turnCenter.z) * 0.5f),
            new Vector2(width, turnCenter.z - JiJiRoadZ), Surface.Asphalt, 0.004f);
        Road("Engineering frontage road",
            new Vector3(frontageCenter, 0f, streetZ),
            new Vector2(frontageLength, width), Surface.Asphalt, 0.004f);

        var bend = BuildEngineeringBend("Engineering road curve", turnCenter,
            EngineeringBendRadius - EngineeringRoadHalfWidth, EngineeringBendRadius + EngineeringRoadHalfWidth,
            0.054f, new Color32(86, 85, 79, 255));
        ApplyStreetSurface(bend, bend.GetComponent<MeshFilter>().sharedMesh.vertices, Surface.Asphalt, Color.white);
        roadRects.Add(Rect.MinMaxRect(EngineeringApproachX - EngineeringRoadHalfWidth, turnCenter.z,
            turnCenter.x, streetZ + EngineeringRoadHalfWidth));

        BuildEngineeringBend("Engineering bend centerline", turnCenter, EngineeringBendRadius - 0.055f,
            EngineeringBendRadius + 0.055f, 0.067f, StreetPaint);

        var marks = new List<Vector3>();
        for (float z = JiJiRoadZ + 5.5f; z < turnCenter.z - 1f; z += 6f)
            if (Mathf.Abs(z - 31.8f) > 2.7f)
                AddStreetMark(marks, new Vector3(EngineeringApproachX, 0f, z), 0.11f, 2.4f);
        for (float x = turnCenter.x + 1.35f; x < EngineeringFrontageEnd - 1.1f; x += 5.2f)
            AddStreetMark(marks, new Vector3(x, 0f, streetZ), 2.7f, 0.11f);
        AddZebraAcrossZ(marks, new Vector3(EngineeringApproachX, 0f, 31.8f), 5.72f, 1.4f, 8);
        PaintStreet("East campus road markings", marks, StreetPaint, 0.069f);

        Road("Engineering frontage sidewalk", new Vector3(frontageCenter, 0f, streetZ + EngineeringRoadHalfWidth + 1f),
            new Vector2(frontageLength, 2f), Surface.Paving, 0.006f);
        Road("Engineering west footpath", new Vector3(49.7f, 0f, streetZ + 6f),
            new Vector2(11.4f, 2.4f), Surface.Paving, 0.010f);   // above the frontage sidewalk where they meet
        Road("Administration Forecourt", AdministrationCenter + Vector3.left * 9.9f,
            new Vector2(7f, 13.5f), Surface.Paving, 0.004f);
        Road("Classrooms Walk", new Vector3(20.6f, 0f, 59.5f), new Vector2(5.2f, 32f), Surface.Paving, 0.006f);

        var grass = Box("至善廣場草地", root, ZhishanPosition + Vector3.up * 0.014f,
            new Vector3(ZhishanLawn.width, 0.027f, ZhishanLawn.height), new Color32(138, 149, 100, 255), false);
        TextureBox(grass, Surface.Lawn, new Color32(221, 219, 189, 255), 2.8f);

        foreach (float z in new[] { ZhishanLawn.yMin, 31.8f, ZhishanLawn.yMax })
            Road("Zhishan pedestrian path", new Vector3(34f, 0f, z), new Vector2(22f, 2.25f), Surface.Paving, 0.007f);
        Road("Zhishan west sidewalk", new Vector3(22.65f, 0f, 40.1f), new Vector2(2.55f, 33f), Surface.Paving, 0.008f);
        Road("Zhishan east sidewalk", new Vector3(44.0f, 0f, 39.85f), new Vector2(2.0f, 33.4f), Surface.Paving, 0.007f);
        Road("Auditorium forecourt", AuditoriumCenter + new Vector3(-13.6f, 0f, 1.4f),
            new Vector2(9.8f, 16.6f), Surface.Paving, 0.006f, new Color32(201, 184, 160, 255));
        BuildAuditoriumRoundel(AuditoriumCenter + new Vector3(-14.3f, 0f, 4.25f));
    }

    GameObject BuildEngineeringBend(string name, Vector3 center, float inner, float outer, float height, Color color)
    {
        const int segments = 12;
        var vertices = new Vector3[(segments + 1) * 2];
        var triangles = new int[segments * 6];
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.PI * (1f - i * 0.5f / segments);
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            int v = i * 2;
            vertices[v] = center + direction * inner + Vector3.up * height;
            vertices[v + 1] = center + direction * outer + Vector3.up * height;
            if (i == segments) break;
            int t = i * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v + 2;
            triangles[t + 4] = v + 1;
            triangles[t + 5] = v + 3;
        }
        return BuildEntranceSurface(name, vertices, triangles, color);
    }

    void BuildAuditoriumRoundel(Vector3 center)
    {
        Color cream = new Color32(219, 207, 177, 255);
        Color mauve = new Color32(139, 97, 117, 255);
        Prim(PrimitiveType.Cylinder, "Auditorium floral plaza roundel", root, center + Vector3.up * 0.064f,
            new Vector3(4.85f, 0.014f, 4.85f), cream, false);
        Prim(PrimitiveType.Cylinder, "Mauve ring", root, center + Vector3.up * 0.077f,
            new Vector3(4.05f, 0.005f, 4.05f), mauve, false);
        Prim(PrimitiveType.Cylinder, "Inner stone field", root, center + Vector3.up * 0.083f,
            new Vector3(3.79f, 0.003f, 3.79f), cream, false);

        for (int i = 0; i < 5; i++)
        {
            var angle = Quaternion.Euler(0f, 72f * i, 0f);
            var petal = Prim(PrimitiveType.Sphere, "Floral inlay petal", root,
                center + angle * Vector3.forward * 0.78f + Vector3.up * 0.088f,
                new Vector3(0.97f, 0.008f, 1.45f), mauve, false);
            petal.transform.rotation = angle;
        }
        Prim(PrimitiveType.Cylinder, "Roundel flower center", root, center + Vector3.up * 0.09f,
            new Vector3(0.62f, 0.005f, 0.62f), cream, false);
    }

    void PlantZhishanSquare()
    {
        foreach (float x in new[] { ZhishanLawn.xMin + 1.65f, ZhishanLawn.xMax - 2f })
        {
            foreach (float z in new[] { 27.6f, 39.6f, 52.5f })
                PlantTree(new Vector3(x, 0f, z), CampusTreeSpecies.Bauhinia, 1.6f, 1.22f, true);
        }
    }
}

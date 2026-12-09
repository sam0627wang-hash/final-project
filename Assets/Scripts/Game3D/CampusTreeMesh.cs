using System.Collections.Generic;
using UnityEngine;

enum CampusTreeSpecies { Broadleaf, Flame, Bauhinia }

// Shared meshes use solid branches and layered foliage with no billboard dependency.
static class CampusTreeMesh
{
    const int Bark = 0;
    const int DarkLeaf = 1;
    const int Leaf = 2;
    const int SunlitLeaf = 3;
    const int Blossom = 4;

    public static Mesh Build(CampusTreeSpecies species, int variant, float radius)
    {
        var random = new System.Random((int)species * 463 + variant * 179 + 17);
        var model = new Geometry();
        bool spreading = species == CampusTreeSpecies.Flame;
        float height = (spreading ? 4.8f : species == CampusTreeSpecies.Bauhinia ? 4.35f : 4.5f) * Range(random, 0.94f, 1.06f);
        float baseRadius = spreading ? 0.25f : 0.19f;
        Vector3 fork = new Vector3(Range(random, -0.10f, 0.10f), height * 0.43f, Range(random, -0.11f, 0.11f));
        Vector3 upper = fork + new Vector3(0.12f, height * 0.24f, -0.08f);
        AddLimb(model, Vector3.zero, fork, baseRadius, baseRadius * 0.61f);
        AddLimb(model, fork, upper, baseRadius * 0.64f, baseRadius * 0.24f);

        int branches = spreading ? 6 : 5;
        float offset = Range(random, 0f, Mathf.PI * 2f);
        for (int i = 0; i < branches; i++)
        {
            float angle = offset + i * Mathf.PI * 2f / branches + Range(random, -0.22f, 0.22f);
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 start = Vector3.Lerp(fork, upper, Range(random, 0f, 0.62f));
            Vector3 elbow = direction * (radius * Range(random, 0.28f, 0.41f)) + Vector3.up * (height * Range(random, 0.62f, 0.72f));
            Vector3 tip = direction * (radius * Range(random, 0.59f, 0.70f)) + Vector3.up * (height * Range(random, 0.75f, 0.88f));
            AddLimb(model, start, elbow, baseRadius * 0.46f, baseRadius * 0.21f);
            AddLimb(model, elbow, tip, baseRadius * 0.23f, baseRadius * 0.045f);

            Vector3 tangent = Vector3.Cross(Vector3.up, direction);
            Vector3 twig = Vector3.Lerp(elbow, tip, 0.56f) + tangent * (radius * Range(random, 0.13f, 0.23f)) + Vector3.up * (height * 0.075f);
            AddLimb(model, elbow, twig, baseRadius * 0.17f, baseRadius * 0.035f);
            AddCluster(model, random, tip, radius * 0.27f, height * (spreading ? 0.103f : 0.138f), species, 33);
            AddCluster(model, random, twig, radius * 0.21f, height * 0.103f, species, 24);
        }
        AddCluster(model, random, upper + Vector3.up * (height * 0.22f), radius * (spreading ? 0.40f : 0.35f),
            height * (spreading ? 0.10f : 0.16f), species, 46);
        return model.ToMesh(species + " " + variant, radius);
    }

    static void AddLimb(Geometry model, Vector3 start, Vector3 end, float bottomRadius, float topRadius)
    {
        const int sides = 7;
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, (end - start).normalized);
        int first = model.vertices.Count;
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            float irregularity = 1f + 0.12f * Mathf.Sin(i * 2.34f);
            Vector3 outward = rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * irregularity;
            model.vertices.Add(start + outward * bottomRadius);
            model.vertices.Add(end + outward * topRadius);
        }
        for (int i = 0; i < sides; i++)
        {
            int a = first + i * 2;
            int b = first + (i + 1) % sides * 2;
            model.Triangle(Bark, a, a + 1, b);
            model.Triangle(Bark, b, a + 1, b + 1);
        }
    }

    static void AddCluster(Geometry model, System.Random random, Vector3 center, float width, float height,
        CampusTreeSpecies species, int leafCount)
    {
        AddClusterCore(model, random, center, width * 0.74f, height * 0.70f);
        for (int i = 0; i < leafCount; i++)
        {
            float azimuth = Range(random, 0f, Mathf.PI * 2f);
            float vertical = Range(random, -0.86f, 0.95f);
            float horizontal = Mathf.Sqrt(1f - vertical * vertical);
            float distance = Range(random, 0.70f, 1.17f);
            var offset = new Vector3(Mathf.Cos(azimuth) * horizontal * width, vertical * height,
                Mathf.Sin(azimuth) * horizontal * width) * distance;
            var rotation = Quaternion.Euler(Range(random, -40f, 40f), azimuth * Mathf.Rad2Deg, Range(random, -29f, 29f));
            bool flower = species != CampusTreeSpecies.Broadleaf && vertical > 0f &&
                random.NextDouble() < (species == CampusTreeSpecies.Flame ? 0.13 : 0.24);
            int group = flower ? Blossom : vertical > 0.32f ? SunlitLeaf : vertical < -0.31f ? DarkLeaf : Leaf;
            float size = width * Range(random, 0.20f, 0.43f);
            AddLeaf(model, center + offset, rotation, size, size * (species == CampusTreeSpecies.Flame ? 0.45f : 0.64f), group);
        }
    }

    static void AddClusterCore(Geometry model, System.Random random, Vector3 center, float width, float height)
    {
        const int slices = 9;
        const int rows = 4;
        int start = model.vertices.Count;
        for (int r = 0; r < rows; r++)
        {
            float latitude = Mathf.Lerp(0.29f, Mathf.PI - 0.29f, r / (rows - 1f));
            for (int i = 0; i < slices; i++)
            {
                float angle = (i + r * 0.25f) * Mathf.PI * 2f / slices;
                float size = Range(random, 0.83f, 1.15f);
                var offset = new Vector3(Mathf.Cos(angle) * Mathf.Sin(latitude) * width, Mathf.Cos(latitude) * height,
                    Mathf.Sin(angle) * Mathf.Sin(latitude) * width);
                model.vertices.Add(center + offset * size);
            }
        }

        int top = model.vertices.Count;
        model.vertices.Add(center + Vector3.up * height);
        int bottom = model.vertices.Count;
        model.vertices.Add(center - Vector3.up * height);
        for (int i = 0; i < slices; i++)
        {
            int next = (i + 1) % slices;
            model.Triangle(SunlitLeaf, top, start + next, start + i);
            for (int r = 0; r < rows - 1; r++)
            {
                int a = start + r * slices + i;
                int b = start + r * slices + next;
                int color = r == rows - 2 ? DarkLeaf : Leaf;
                model.Triangle(color, a, b, a + slices);
                model.Triangle(color, b, b + slices, a + slices);
            }
            model.Triangle(DarkLeaf, bottom, start + (rows - 1) * slices + i, start + (rows - 1) * slices + next);
        }
    }

    static void AddLeaf(Geometry model, Vector3 center, Quaternion rotation, float length, float width, int group)
    {
        Vector3 across = rotation * Vector3.right * width;
        Vector3 along = rotation * Vector3.forward * length;
        Vector3 ridge = rotation * Vector3.up * (length * 0.15f);
        for (int face = 0; face < 2; face++)
        {
            int v = model.vertices.Count;
            model.vertices.Add(center + ridge);
            model.vertices.Add(center - along);
            model.vertices.Add(center + across);
            model.vertices.Add(center + along);
            model.vertices.Add(center - across);
            for (int edge = 0; edge < 4; edge++)
            {
                int a = v + 1 + edge;
                int b = v + 1 + (edge + 1) % 4;
                model.Triangle(group, v, face == 0 ? a : b, face == 0 ? b : a);
            }
        }
    }

    static float Range(System.Random random, float min, float max)
    {
        return Mathf.Lerp(min, max, (float)random.NextDouble());
    }

    sealed class Geometry
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

        public void Triangle(int material, int a, int b, int c)
        {
            triangles[material].Add(a);
            triangles[material].Add(b);
            triangles[material].Add(c);
        }

        public Mesh ToMesh(string name, float radius)
        {
            for (int i = 0; i < vertices.Count; i++)
            {
                var vert = vertices[i];
                float planar = new Vector2(vert.x, vert.z).magnitude;
                if (planar <= radius) continue;
                float fit = radius / planar;
                vertices[i] = new Vector3(vert.x * fit, vert.y, vert.z * fit);
            }

            var mesh = new Mesh { name = name, subMeshCount = triangles.Length };
            mesh.SetVertices(vertices);
            for (int i = 0; i < triangles.Length; i++)
                mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

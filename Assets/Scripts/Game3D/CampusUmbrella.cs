using System.Collections.Generic;
using UnityEngine;

// A long, wooden-handled umbrella. All dimensions use the existing held item's origin:
// the middle of the straight grip is at local y = 0.06.
public sealed class CampusUmbrella : MonoBehaviour
{
    const int Panels = 16;
    const int RadialSteps = 12;
    const int ArcSteps = 8;
    const float Radius = 0.76f;
    const float Apex = 1.16f;
    const float Drop = 0.31f;

    readonly List<Mesh> meshes = new List<Mesh>();
    readonly List<Material> materials = new List<Material>();
    Texture2D woodGrain;

    void Awake()
    {
        BuildCanopy();
        BuildFrame();
        BuildHandle();
    }

    static Vector3 FabricPoint(int panel, float across, float along)
    {
        float halfAngle = Mathf.PI / Panels;
        float angle = (panel + across) * (2f * halfAngle);
        float betweenRibs = Mathf.Sin(Mathf.PI * across);
        float edgeRadius = Radius * Mathf.Cos(halfAngle) / Mathf.Cos((across * 2f - 1f) * halfAngle);
        // The fabric stretches between ribs, with a softly scalloped hem and shallow drape.
        float distance = (edgeRadius - 0.007f * betweenRibs * along) * along;
        float height = Apex - Drop * (0.20f * along + 0.80f * along * along)
            - 0.024f * betweenRibs * along * along * (1f - along)
            + 0.018f * betweenRibs * Mathf.Pow(along, 6f);
        return new Vector3(Mathf.Cos(angle) * distance, height, Mathf.Sin(angle) * distance);
    }

    void BuildCanopy()
    {
        var vertices = new List<Vector3>();
        var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
        for (int panel = 0; panel < Panels; panel++)
        {
            AddFabricPanel(vertices, faces[panel % 2], panel, false);
            AddFabricPanel(vertices, faces[2], panel, true);
        }

        var mesh = new Mesh { name = "Sixteen curved fabric panels", subMeshCount = faces.Length };
        mesh.SetVertices(vertices);
        for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
        Attach("Navy canopy", mesh, new[]
        {
            MakeMaterial("Navy fabric", new Color32(49, 60, 86, 255), 0.23f),
            MakeMaterial("Navy fabric alternate", new Color32(54, 65, 91, 255), 0.23f),
            MakeMaterial("Navy lining", new Color32(41, 50, 72, 255), 0.18f)
        });
    }

    static void AddFabricPanel(List<Vector3> vertices, List<int> faces, int panel, bool lining)
    {
        Vector3 offset = lining ? Vector3.down * 0.004f : Vector3.zero;
        int center = vertices.Count;
        vertices.Add(Vector3.up * Apex + offset);
        int rings = vertices.Count;
        for (int ring = 1; ring <= RadialSteps; ring++)
            for (int edge = 0; edge <= ArcSteps; edge++)
                vertices.Add(FabricPoint(panel, edge / (float)ArcSteps, ring / (float)RadialSteps) + offset);

        for (int edge = 0; edge < ArcSteps; edge++)
            Triangle(faces, center, rings + edge + 1, rings + edge, lining);

        int stride = ArcSteps + 1;
        for (int ring = 0; ring < RadialSteps - 1; ring++)
        {
            for (int edge = 0; edge < ArcSteps; edge++)
            {
                int a = rings + ring * stride + edge;
                int b = a + stride;
                Triangle(faces, a, a + 1, b, lining);
                Triangle(faces, a + 1, b + 1, b, lining);
            }
        }
    }

    static void Triangle(List<int> faces, int a, int b, int c, bool reverse = false)
    {
        faces.Add(a);
        faces.Add(reverse ? c : b);
        faces.Add(reverse ? b : c);
    }

    void BuildFrame()
    {
        var stitching = new TubeMesh();
        var steel = new TubeMesh();
        var fittings = new TubeMesh();
        var hem = new List<Vector3>();
        for (int panel = 0; panel < Panels; panel++)
        {
            var seam = new List<Vector3>();
            var rib = new List<Vector3>();
            for (int step = 0; step <= RadialSteps; step++)
            {
                float along = Mathf.Lerp(0.035f, 1f, step / (float)RadialSteps);
                Vector3 point = FabricPoint(panel, 0f, along);
                seam.Add(point + Vector3.up * 0.002f);
                rib.Add(point + Vector3.down * 0.010f);
            }
            stitching.AddTube(seam, 0.0021f);
            steel.AddTube(rib, 0.0036f);

            // A stretcher from the sliding runner to each main rib supports the open canopy.
            Vector3 joint = FabricPoint(panel, 0f, 0.55f) + Vector3.down * 0.018f;
            steel.AddTube(new[] { Vector3.up * 0.668f, joint }, 0.003f);
            for (int edge = 0; edge < ArcSteps; edge++)
                hem.Add(FabricPoint(panel, edge / (float)ArcSteps, 1f) + Vector3.down * 0.002f);

            Vector3 tip = FabricPoint(panel, 0f, 1f) + Vector3.down * 0.009f;
            Vector3 outward = Vector3.ProjectOnPlane(tip, Vector3.up).normalized;
            fittings.AddTube(new[] { tip - outward * 0.014f, tip + outward * 0.009f }, 0.0055f);
        }
        stitching.AddTube(hem, 0.0046f, closed: true);
        Attach("Stitched seams and bound hem", stitching.Build(), MakeMaterial("Navy binding", new Color32(38, 48, 69, 255), 0.21f));

        steel.AddTube(new[] { Vector3.up * 0.145f, Vector3.up * 1.171f }, 0.009f);
        Attach("Black shaft, ribs and stretchers", steel.Build(), MakeMaterial("Blackened steel", new Color32(45, 49, 55, 255), 0.49f, 0.48f));

        fittings.AddTube(new[] { Vector3.up * 0.64f, Vector3.up * 0.711f }, 0.021f);
        fittings.AddTube(new[] { Vector3.up * 1.144f, Vector3.up * 1.202f }, 0.012f);
        fittings.AddTube(new[] { Vector3.up * 1.151f, Vector3.up * 1.158f }, 0.024f);
        // Black ferrule around the straight section of the wooden handle.
        fittings.AddTube(new[] { Vector3.up * 0.012f, Vector3.up * 0.113f }, 0.0215f);
        Attach("Runner, tip caps and grip ferrule", fittings.Build(), MakeMaterial("Black fittings", new Color32(30, 33, 38, 255), 0.37f));
    }

    void BuildHandle()
    {
        const float bendRadius = 0.081f;
        const float bendStartY = -0.047f;
        var path = new List<Vector3> { Vector3.up * 0.166f };
        const int bendSteps = 24;
        for (int step = 0; step <= bendSteps; step++)
        {
            float angle = Mathf.PI * step / bendSteps;
            // The hook curves away from the user's body, beneath the fist.
            path.Add(new Vector3(0f, bendStartY - bendRadius * Mathf.Sin(angle),
                bendRadius * (1f - Mathf.Cos(angle))));
        }
        path.Add(new Vector3(0f, bendStartY + 0.017f, bendRadius * 2f));

        var handle = new TubeMesh();
        handle.AddTube(path, 0.019f, sides: 16);
        var wood = MakeMaterial("Varnished warm walnut", Color.white, 0.42f);
        woodGrain = BuildWoodGrain();
        wood.mainTexture = woodGrain;
        Attach("Wooden J-shaped handle", handle.Build(), wood);
    }

    static Texture2D BuildWoodGrain()
    {
        const int width = 64;
        const int height = 256;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "Handle wood grain" };
        var pixels = new Color32[width * height];
        Color dark = new Color32(104, 57, 34, 255);
        Color light = new Color32(177, 111, 66, 255);
        for (int y = 0; y < height; y++)
        {
            float along = (float)y / height;
            for (int x = 0; x < width; x++)
            {
                float angle = 2f * Mathf.PI * x / width;
                float grain = Mathf.Sin(angle * 7f + 0.43f * Mathf.Sin(along * 12f))
                    + 0.36f * Mathf.Sin(angle * 19f + along * 6f);
                pixels[y * width + x] = Color.Lerp(dark, light, 0.57f + grain * 0.23f);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    // Recolours the fabric (canopy panels, lining and hem binding); the frame and wooden handle stay as they are.
    public void SetFabricColor(Color fabric)
    {
        foreach (var material in materials)
        {
            if (material == null) continue;
            switch (material.name)
            {
                case "Navy fabric": material.color = fabric; break;
                case "Navy fabric alternate": material.color = Color.Lerp(fabric, Color.white, 0.06f); break;
                case "Navy lining": material.color = fabric * 0.82f; break;
                case "Navy binding": material.color = fabric * 0.75f; break;
            }
        }
    }

    Material MakeMaterial(string name, Color color, float smoothness, float metallic = 0f)
    {
        Material material = Mats.NewLit();
        material.name = name;
        material.color = color;
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        materials.Add(material);
        return material;
    }

    void Attach(string name, Mesh mesh, params Material[] surfaceMaterials)
    {
        mesh.name = name;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        meshes.Add(mesh);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(transform, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = surfaceMaterials;
    }

    void OnDestroy()
    {
        foreach (var mesh in meshes) Destroy(mesh);
        foreach (var material in materials) Destroy(material);
        if (woodGrain != null) Destroy(woodGrain);
    }

    sealed class TubeMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> faces = new List<int>();

        public void AddTube(IReadOnlyList<Vector3> path, float radius, bool closed = false, int sides = 8)
        {
            int start = vertices.Count;
            int rings = path.Count;
            int stride = sides + 1;
            float length = 0f;
            for (int i = 1; i < rings; i++) length += Vector3.Distance(path[i - 1], path[i]);
            Vector3 initialDirection = (path[1] - path[0]).normalized;
            Vector3 referenceAxis = Mathf.Abs(initialDirection.y) > 0.9f ? Vector3.right : Vector3.up;
            float distance = 0f;
            for (int i = 0; i < rings; i++)
            {
                Vector3 previous = path[i == 0 ? (closed ? rings - 1 : 0) : i - 1];
                Vector3 next = path[i == rings - 1 ? (closed ? 0 : rings - 1) : i + 1];
                Vector3 tangent = (next - previous).normalized;
                Vector3 normal = Vector3.Cross(tangent, referenceAxis).normalized;
                Vector3 binormal = Vector3.Cross(tangent, normal);
                if (i > 0) distance += Vector3.Distance(path[i - 1], path[i]);

                for (int side = 0; side <= sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / sides;
                    vertices.Add(path[i] + radius * (normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle)));
                    uv.Add(new Vector2(side / (float)sides, distance / length));
                }
            }

            int spans = closed ? rings : rings - 1;
            for (int i = 0; i < spans; i++)
            {
                int ring = start + i * stride;
                int next = start + ((i + 1) % rings) * stride;
                for (int side = 0; side < sides; side++)
                {
                    Triangle(faces, ring + side, ring + side + 1, next + side);
                    Triangle(faces, ring + side + 1, next + side + 1, next + side);
                }
            }
            if (closed) return;
            AddCap(path[0], start, sides, true);
            AddCap(path[rings - 1], start + (rings - 1) * stride, sides, false);
        }

        void AddCap(Vector3 position, int ring, int sides, bool reverse)
        {
            int center = vertices.Count;
            vertices.Add(position);
            uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < sides; i++) Triangle(faces, center, ring + i, ring + i + 1, reverse);
        }

        public Mesh Build()
        {
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces, 0);
            return mesh;
        }
    }
}

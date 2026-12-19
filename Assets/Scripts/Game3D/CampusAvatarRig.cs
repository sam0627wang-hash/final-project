using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Uses the Quaternius Humanoid rig for the visible student while the existing
// character controller remains responsible for movement and collisions.
public sealed class CampusAvatarRig : MonoBehaviour
{
    const string ResourcesPath = "Campus3D/Characters/";
    static readonly string[] Models = { "Superhero_Male_FullBody", "Superhero_Female_FullBody" };
    static readonly string[] SkinAlbedo = { "T_Superhero_Male_Ligh", "T_Superhero_Female_Light_BaseColor" };
    static readonly string[] SkinNormals = { "T_Superhero_Male_Normal", "T_Superhero_Female_Normal" };
    static readonly string[] Motions = { "Idle", "Walk", "Run", "Sit" };
    static readonly string[] HairModels = { "Hair_SimpleParted", "Hair_Long", null, "Hair_Buns", null, null, null, "Hair_Buzzed" };
    static readonly GameObject[] modelAssets = new GameObject[Models.Length];
    static readonly BodyMesh[] bodyMeshes = new BodyMesh[Models.Length];
    static readonly Dictionary<int, Mesh> shapedMeshes = new Dictionary<int, Mesh>();
    static readonly Material[] bodyMaterials = new Material[Models.Length];
    static readonly AnimationClip[] clips = new AnimationClip[Motions.Length];
    static Material eyeMaterial;

    static readonly int SkinTintId = Shader.PropertyToID("_SkinTint");
    static readonly int ShirtId = Shader.PropertyToID("_ShirtColor");
    static readonly int PantsId = Shader.PropertyToID("_PantsColor");
    static readonly int SleevelessId = Shader.PropertyToID("_Sleeveless");

    sealed class BodyMesh
    {
        public Mesh mesh;
        public float bottom, top;
    }

    readonly struct Limb
    {
        public readonly Transform upper, lower, tip;
        public readonly Quaternion tipRestRotation;

        public Limb(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones tip, Transform facing)
        {
            this.upper = animator.GetBoneTransform(upper);
            this.lower = animator.GetBoneTransform(lower);
            this.tip = animator.GetBoneTransform(tip);
            tipRestRotation = Quaternion.Inverse(facing.rotation) * this.tip.rotation;
        }
    }

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable walkClip, runClip;
    float stridePhase;   // 0..1, shared by the walk and run cycles so the feet stay in step when they blend

    // The Quaternius walk / run clips are "in place". To stop the feet sliding, the cycle is played
    // at the cadence that matches the ground speed: one walk cycle covers ~1.65 m, one run cycle ~3 m.
    const float WalkStride = 1.65f, RunStride = 2.6f;   // run: the clip's 3 m sprint stride, shortened by ShortenStride
    const float WalkNativeRate = 0.75f, RunNativeRate = 1.07f;   // cycles per second at clip speed 1
    Transform hips, spine, chest;
    float runAmount, moveAmount;
    Transform head;
    Quaternion hipsAverage, headAverage;   // running averages (relative to the figure) that hips and head are held near
    Vector3 hipsHeightAverage;
    bool averagesReady;
    Transform leftShoulder, rightShoulder;   // collarbones
    float leftShrug, rightShrug;             // their average height while running, to hold them at     // how much of the run cycle is playing (0..1), for steadying the shoulders
    Limb leftArm, rightArm, leftLeg, rightLeg;
    Transform leftToes, rightToes;
    Transform scooter;
    Transform seat;      // sitting on a chair (see SetSeated)

    internal static bool TryBuild(Transform root, PlayerAppearance look, bool backpack, float width, float height, float depth)
    {
        int index = Mathf.Clamp(look.model, 0, Models.Length - 1);
        if (modelAssets[index] == null) modelAssets[index] = Resources.Load<GameObject>(ResourcesPath + Models[index]);
        GameObject prefab = modelAssets[index];
        Material material = BodyMaterial(index);
        if (prefab == null || material == null || !LoadMotions()) return false;
        var prefabAnimator = prefab.GetComponent<Animator>();
        if (prefabAnimator == null || prefabAnimator.avatar == null || !prefabAnimator.avatar.isHuman || !prefabAnimator.avatar.isValid)
            return false;

        var model = Instantiate(prefab, root, false);
        model.name = "Quaternius Humanoid";
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var animator = model.GetComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var head = animator.GetBoneTransform(HumanBodyBones.Head);
        var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        Color skin = PlayerAppearance.SkinColors[Mathf.Clamp(look.skin, 0, PlayerAppearance.SkinColors.Length - 1)];
        Color hair = PlayerAppearance.HairColors[Mathf.Clamp(look.hairColor, 0, PlayerAppearance.HairColors.Length - 1)];
        Color shirt = Color.Lerp(look.ShirtColor, new Color(0.43f, 0.43f, 0.41f), 0.13f);
        Color pants = PlayerAppearance.PantsColors[Mathf.Clamp(look.pants, 0, PlayerAppearance.PantsColors.Length - 1)];

        SkinnedMeshRenderer body = null;
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (renderer.name == "Eyes") renderer.sharedMaterial = EyeMaterial();
            else if (renderer.name == "Eyebrows") renderer.sharedMaterial = Mats.Get(hair);
            else body = renderer;
        }
        if (body == null || !body.sharedMesh.isReadable)
        {
            model.SetActive(false);
            Destroy(model);
            return false;
        }

        if (bodyMeshes[index]?.mesh == null) bodyMeshes[index] = PrepareBodyMesh(root, body);
        var source = bodyMeshes[index];
        float girth = Mathf.Lerp(1f, width, 0.68f), belly = Mathf.Lerp(1f, depth, 0.58f);
        body.sharedMesh = ShapedMesh(index, root, body, source.mesh, girth, belly);
        body.sharedMaterial = material;
        var clothes = new MaterialPropertyBlock();
        clothes.SetColor(SkinTintId, new Color(skin.r / 0.95f, skin.g / 0.80f, skin.b / 0.67f));
        clothes.SetColor(ShirtId, shirt);
        clothes.SetColor(PantsId, pants);
        clothes.SetFloat(SleevelessId, look.IsSleeveless ? 1f : 0f);
        body.SetPropertyBlock(clothes);

        float scale = (index == 0 ? 1.81f : 1.72f) / (source.top - source.bottom);
        model.transform.localScale = Vector3.one * scale;
        model.transform.localPosition = Vector3.down * (source.bottom * scale);
        DressHead(root, model.transform, head, look, hair, shirt, index, source, scale);
        FitShoe(root, animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.LeftToes), index);
        FitShoe(root, animator.GetBoneTransform(HumanBodyBones.RightFoot), animator.GetBoneTransform(HumanBodyBones.RightToes), index);
        Transform carried = null;
        List<KeyValuePair<Transform, float>> packBones = null;
        if (backpack)
        {
            var pack = new GameObject("Backpack attachment").transform;
            pack.SetParent(root, false);
            pack.localScale = new Vector3((index == 0 ? 1f : 0.86f) * girth, index == 0 ? 0.98f : 0.92f, 0.94f * belly);
            PlayerAppearance.BuildBackpack(pack, 1f, 0.94f, new Color32(24, 25, 28, 255));
            // The stock straps were shaped for the old blocky body and cut through this one's chest and
            // shoulders. Swap them for straps traced over this body's own surface.
            if (FitStraps(root, pack, body, animator, girth) == 2)
                for (int i = pack.childCount - 1; i >= 0; i--)
                    if (pack.GetChild(i).name == "Backpack strap") Object.DestroyImmediate(pack.GetChild(i).gameObject);
            packBones = BackWeights(root, body, animator, girth);
            pack.SetParent(chest, true);
            carried = pack;
        }
        // Body width/depth live in the mesh (see ShapedMesh). Scaling the root unevenly would shear
        // every limb as it swings, which is what made the "Round" body break up while walking.
        root.localScale = Vector3.one * height;
        var rig = root.gameObject.AddComponent<CampusAvatarRig>();
        rig.Bind(animator);
        if (carried != null) rig.Carry(carried, packBones);
        return true;
    }

    static void FitShoe(Transform root, Transform foot, Transform toes, int body)
    {
        Vector3 size = body == 0 ? new Vector3(0.84f, 1f, 1.22f) : new Vector3(0.80f, 0.95f, 1.17f);
        Vector3 position = root.InverseTransformPoint(foot.position);
        Vector3 direction = toes == null ? Vector3.forward : root.InverseTransformVector(toes.position - foot.position);
        direction.y = 0f;
        direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        var attachment = new GameObject("Sneaker attachment").transform;
        attachment.SetParent(root, false);
        attachment.localPosition = new Vector3(position.x, 0.905f * size.y, position.z) + direction * 0.029f;
        attachment.localRotation = Quaternion.LookRotation(direction);
        attachment.localScale = size;
        PlayerAppearance.BuildWalkingShoe(attachment);
        attachment.SetParent(foot, true);
    }

    static BodyMesh PrepareBodyMesh(Transform root, SkinnedMeshRenderer body)
    {
        Mesh mesh = Instantiate(body.sharedMesh);
        mesh.name = "Campus outfit bind positions";
        var meshToRoot = root.worldToLocalMatrix * body.transform.localToWorldMatrix;
        var positions = new List<Vector3>(mesh.vertexCount);
        float bottom = float.PositiveInfinity;
        float top = float.NegativeInfinity;
        foreach (Vector3 vertex in mesh.vertices)
        {
            Vector3 position = meshToRoot.MultiplyPoint3x4(vertex);
            positions.Add(position);
            bottom = Mathf.Min(bottom, position.y);
            top = Mathf.Max(top, position.y);
        }
        float height = top - bottom;
        for (int i = 0; i < positions.Count; i++)
            positions[i] = (positions[i] - Vector3.up * bottom) / height;
        mesh.SetUVs(1, positions);
        return new BodyMesh { mesh = mesh, bottom = bottom, top = top };
    }

    // Makes a copy of the body mesh with a wider / deeper torso, thighs and upper arms, using the
    // skin weights so each part swells around its own bone instead of the whole figure being stretched.
    // Which bones move the skin under the bag, and how much each. Riding on one bone (the chest) the bag
    // drifted off the back whenever the run clip bent the spine, because the skin there is shared between
    // the spine, chest and upper chest. Blending the same way the skin does keeps the bag on the back.
    static List<KeyValuePair<Transform, float>> BackWeights(Transform root, SkinnedMeshRenderer body, Animator animator, float girth)
    {
        Mesh mesh = body.sharedMesh;
        Transform[] bones = body.bones;
        if (mesh == null || bones == null || !mesh.isReadable || mesh.bindposes.Length != bones.Length) return null;
        Matrix4x4[] bindposes = mesh.bindposes;
        var skin = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            skin[i] = bones[i] == null ? Matrix4x4.identity : root.worldToLocalMatrix * bones[i].localToWorldMatrix * bindposes[i];
        Vector3[] vertices = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        if (weights.Length != vertices.Length) return null;
        var total = new float[bones.Length];
        // torso centre line (front/back) at chest height, from the spine bones
        Transform chestBone = animator.GetBoneTransform(HumanBodyBones.Chest);
        float centreZ = chestBone != null ? root.InverseTransformPoint(chestBone.position).z : 0f;
        for (int v = 0; v < vertices.Length; v++)
        {
            BoneWeight w = weights[v];
            Vector3 p = skin[w.boneIndex0].MultiplyPoint3x4(vertices[v]) * w.weight0
                      + skin[w.boneIndex1].MultiplyPoint3x4(vertices[v]) * w.weight1
                      + skin[w.boneIndex2].MultiplyPoint3x4(vertices[v]) * w.weight2
                      + skin[w.boneIndex3].MultiplyPoint3x4(vertices[v]) * w.weight3;
            if (p.y < 1.05f || p.y > 1.50f || p.z > centreZ || Mathf.Abs(p.x) > 0.13f * girth) continue;
            total[w.boneIndex0] += w.weight0; total[w.boneIndex1] += w.weight1;
            total[w.boneIndex2] += w.weight2; total[w.boneIndex3] += w.weight3;
        }
        float sum = 0f;
        foreach (float t in total) sum += t;
        if (sum <= 0f) return null;
        var result = new List<KeyValuePair<Transform, float>>();
        float kept = 0f;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null && total[i] / sum > 0.05f) { result.Add(new KeyValuePair<Transform, float>(bones[i], total[i])); kept += total[i]; }
        for (int i = 0; i < result.Count; i++) result[i] = new KeyValuePair<Transform, float>(result[i].Key, result[i].Value / kept);
        return result.Count > 0 ? result : null;
    }

    // Traces each strap round the body in a side slice (front of the chest, over the shoulder, down the
    // back until it disappears behind the bag) using the skinned body as it stands right now, then lays a
    // thin band just outside that outline. Arm and head vertices are left out so the straps follow the torso.
    static int FitStraps(Transform root, Transform pack, SkinnedMeshRenderer body, Animator animator, float girth)
    {
        Mesh mesh = body.sharedMesh;
        Transform[] bones = body.bones;
        if (mesh == null || bones == null || !mesh.isReadable) return 0;
        Matrix4x4[] bindposes = mesh.bindposes;
        if (bindposes.Length != bones.Length) return 0;
        var skin = new Matrix4x4[bones.Length];
        var skip = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            skin[i] = bones[i] == null ? Matrix4x4.identity : root.worldToLocalMatrix * bones[i].localToWorldMatrix * bindposes[i];
        foreach (var b in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm,
                     HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Head })
        {
            int i = System.Array.IndexOf(bones, animator.GetBoneTransform(b));
            if (i >= 0) skip[i] = true;
        }
        Vector3[] vertices = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        if (weights.Length != vertices.Length) return 0;
        var points = new List<Vector3>(vertices.Length / 3);
        var skinPoints = new List<Vector3>(vertices.Length / 3);    // every body vertex near the straps, arms too,
        var skinWeights = new List<BoneWeight>(vertices.Length / 3); // so each strap point can move with the skin under it
        for (int v = 0; v < vertices.Length; v++)
        {
            BoneWeight w = weights[v];
            Vector3 p = skin[w.boneIndex0].MultiplyPoint3x4(vertices[v]) * w.weight0
                      + skin[w.boneIndex1].MultiplyPoint3x4(vertices[v]) * w.weight1
                      + skin[w.boneIndex2].MultiplyPoint3x4(vertices[v]) * w.weight2
                      + skin[w.boneIndex3].MultiplyPoint3x4(vertices[v]) * w.weight3;
            if (p.y < 0.95f || p.y > 1.75f) continue;
            if (Mathf.Abs(Mathf.Abs(p.x) - 0.112f * girth) < 0.07f) { skinPoints.Add(p); skinWeights.Add(w); }
            float limb = (skip[w.boneIndex0] ? w.weight0 : 0f) + (skip[w.boneIndex1] ? w.weight1 : 0f)
                       + (skip[w.boneIndex2] ? w.weight2 : 0f) + (skip[w.boneIndex3] ? w.weight3 : 0f);
            if (limb <= 0.5f) points.Add(p);
        }
        if (points.Count < 50) return 0;
        int made = 0;

        var material = Mats.Get(new Color32(38, 43, 50, 255));
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * 0.112f * girth;
            // slice centre: middle of the torso's depth around chest height
            float front = -9f, back = 9f;
            foreach (var p in points)
                if (Mathf.Abs(p.x - x) < 0.03f && p.y > 1.25f && p.y < 1.35f) { front = Mathf.Max(front, p.z); back = Mathf.Min(back, p.z); }
            if (front < back) continue;
            var centre = new Vector2(1.30f, (front + back) * 0.5f); // (y, z)

            const int Bins = 64;               // 4 degrees each, from front-low (-50) over the top to back-low (206)
            const float Start = -50f, Step = 4f;
            var radius = new float[Bins];
            foreach (var p in points)
            {
                if (Mathf.Abs(p.x - x) > 0.022f) continue;
                float dy = p.y - centre.x, dz = p.z - centre.y;
                float angle = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;   // 0 = straight ahead, 90 = up, 180 = straight back
                if (angle < Start - 2f) angle += 360f;
                int bin = Mathf.RoundToInt((angle - Start) / Step);
                if (bin < 0 || bin >= Bins) continue;
                radius[bin] = Mathf.Max(radius[bin], Mathf.Sqrt(dy * dy + dz * dz));
            }
            // fill empty bins, then never let the band dip into a hollow between two bulges
            for (int i = 0; i < Bins; i++)
                if (radius[i] <= 0f)
                {
                    int a = i - 1, b = i + 1;
                    while (a >= 0 && radius[a] <= 0f) a--;
                    while (b < Bins && radius[b] <= 0f) b++;
                    radius[i] = a < 0 ? (b < Bins ? radius[b] : 0.15f) : b >= Bins ? radius[a] : Mathf.Lerp(radius[a], radius[b], (i - a) / (float)(b - a));
                }
            var smooth = new float[Bins];
            for (int i = 0; i < Bins; i++)
            {
                float best = radius[i];
                for (int k = -2; k <= 2; k++) best = Mathf.Max(best, radius[Mathf.Clamp(i + k, 0, Bins - 1)]);
                smooth[i] = best;
            }
            // then even out the little bumps so the band runs in a clean curve
            for (int pass = 0; pass < 2; pass++)
            {
                var even = (float[])smooth.Clone();
                for (int i = 2; i < Bins - 2; i++)
                    even[i] = Mathf.Max(smooth[i], (smooth[i - 2] + smooth[i - 1] + smooth[i] + smooth[i + 1] + smooth[i + 2]) * 0.2f);
                smooth = even;
            }

            var path = new List<Vector3>();
            for (int i = 0; i < Bins; i++)
            {
                float angle = (Start + i * Step) * Mathf.Deg2Rad;
                float r = smooth[i] + 0.015f;
                var p = new Vector3(x, centre.x + Mathf.Sin(angle) * r, centre.y + Mathf.Cos(angle) * r);
                bool frontHalf = Mathf.Cos(angle) > 0f;
                if (frontHalf && p.y < 1.14f) continue;            // bottom of the front strap
                if (!frontHalf && p.y < 1.36f) break;              // tucked behind the bag
                path.Add(p);
            }
            if (path.Count < 4) continue;

            // Skin the strap like the body: each point of it takes the bone weights of the nearest body
            // vertex, so chest, collarbone and arm movement carry the strap along with the skin it lies on
            // instead of the skin swallowing a rigid strap.
            Mesh strapMesh = StrapMesh(path, 0.048f, 0.010f, centre);
            // weights from all skin within a few centimetres (nearer counts more), then smoothed along the
            // strap: one nearest vertex per point made neighbouring points ride different bones and zig-zag
            var raw = new float[path.Count][];
            for (int i = 0; i < path.Count; i++)
            {
                var acc = raw[i] = new float[bones.Length];
                int best = -1;
                float bestDistance = float.MaxValue;
                for (int k = 0; k < skinPoints.Count; k++)
                {
                    float d = (skinPoints[k] - path[i]).magnitude;
                    if (d < bestDistance) { bestDistance = d; best = k; }
                }
                if (best < 0) return made;
                float reach = bestDistance + 0.05f;
                for (int k = 0; k < skinPoints.Count; k++)
                {
                    float d = (skinPoints[k] - path[i]).magnitude;
                    if (d > reach) continue;
                    float f = 1f - d / reach;
                    BoneWeight w = skinWeights[k];
                    acc[w.boneIndex0] += w.weight0 * f; acc[w.boneIndex1] += w.weight1 * f;
                    acc[w.boneIndex2] += w.weight2 * f; acc[w.boneIndex3] += w.weight3 * f;
                }
            }
            var pointWeights = new BoneWeight[path.Count];
            var toBind = new Matrix4x4[path.Count];
            var mixed = new float[bones.Length];
            for (int i = 0; i < path.Count; i++)
            {
                System.Array.Clear(mixed, 0, mixed.Length);
                for (int j = Mathf.Max(0, i - 3); j <= Mathf.Min(path.Count - 1, i + 3); j++)
                {
                    float f = 1f / (1 + Mathf.Abs(i - j));
                    float total = 0f;
                    foreach (float a in raw[j]) total += a;
                    if (total <= 0f) continue;
                    for (int b = 0; b < mixed.Length; b++) mixed[b] += raw[j][b] / total * f;
                }
                BoneWeight w = TopFour(mixed);
                pointWeights[i] = w;
                var blend = new Matrix4x4();
                AddScaled(ref blend, skin[w.boneIndex0], w.weight0);
                AddScaled(ref blend, skin[w.boneIndex1], w.weight1);
                AddScaled(ref blend, skin[w.boneIndex2], w.weight2);
                AddScaled(ref blend, skin[w.boneIndex3], w.weight3);
                toBind[i] = blend.inverse;
            }
            var strapVertices = strapMesh.vertices;
            var strapWeights = new BoneWeight[strapVertices.Length];
            for (int k = 0; k < strapVertices.Length; k++)
            {
                int i = k / 6;
                strapVertices[k] = toBind[i].MultiplyPoint3x4(strapVertices[k]);
                strapWeights[k] = pointWeights[i];
            }
            strapMesh.vertices = strapVertices;
            strapMesh.boneWeights = strapWeights;
            strapMesh.bindposes = bindposes;
            strapMesh.RecalculateNormals();
            strapMesh.RecalculateBounds();

            var strap = new GameObject("Fitted backpack strap");
            strap.layer = body.gameObject.layer;
            strap.transform.SetParent(body.transform.parent, false);
            strap.transform.localPosition = body.transform.localPosition;
            strap.transform.localRotation = body.transform.localRotation;
            strap.transform.localScale = body.transform.localScale;
            var renderer = strap.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = strapMesh;
            renderer.bones = bones;
            renderer.rootBone = body.rootBone;
            renderer.quality = SkinQuality.Bone4;
            renderer.localBounds = body.localBounds;
            renderer.sharedMaterial = material;
            made++;
        }
        return made;
    }

    static BoneWeight TopFour(float[] weights)
    {
        var index = new int[4];
        var value = new float[4];
        for (int b = 0; b < weights.Length; b++)
        {
            float v = weights[b];
            for (int slot = 0; slot < 4; slot++)
                if (v > value[slot])
                {
                    for (int m = 3; m > slot; m--) { value[m] = value[m - 1]; index[m] = index[m - 1]; }
                    value[slot] = v; index[slot] = b;
                    break;
                }
        }
        float sum = value[0] + value[1] + value[2] + value[3];
        if (sum <= 0f) sum = 1f;
        return new BoneWeight
        {
            boneIndex0 = index[0], weight0 = value[0] / sum, boneIndex1 = index[1], weight1 = value[1] / sum,
            boneIndex2 = index[2], weight2 = value[2] / sum, boneIndex3 = index[3], weight3 = value[3] / sum
        };
    }

    static void AddScaled(ref Matrix4x4 sum, Matrix4x4 m, float weight)
    {
        if (weight <= 0f) return;
        for (int i = 0; i < 16; i++) sum[i] += m[i] * weight;
    }

    static Mesh StrapMesh(List<Vector3> path, float width, float thickness, Vector2 centre)
    {
        int n = path.Count;
        var vertices = new List<Vector3>(n * 8);
        var triangles = new List<int>(n * 18);
        var across = Vector3.right * (width * 0.5f);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = path[i];
            Vector3 outward = new Vector3(0f, p.y - centre.x, p.z - centre.y).normalized;
            Vector3 inner = p - outward * thickness;
            // outer face (2), left edge (2), right edge (2)
            vertices.Add(p - across); vertices.Add(p + across);
            vertices.Add(inner - across); vertices.Add(p - across);
            vertices.Add(p + across); vertices.Add(inner + across);
        }
        for (int i = 0; i + 1 < n; i++)
        {
            int a = i * 6, b = (i + 1) * 6;
            for (int f = 0; f < 3; f++)
            {
                int p0 = a + f * 2, p1 = p0 + 1, q0 = b + f * 2, q1 = q0 + 1;
                triangles.Add(p0); triangles.Add(q1); triangles.Add(q0);   // faces outward (Unity winds clockwise)
                triangles.Add(p0); triangles.Add(p1); triangles.Add(q1);
            }
        }
        var mesh = new Mesh { name = "Fitted backpack strap" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh ShapedMesh(int index, Transform root, SkinnedMeshRenderer body, Mesh baseMesh, float girth, float belly)
    {
        if (Mathf.Abs(girth - 1f) < 0.01f && Mathf.Abs(belly - 1f) < 0.01f) return baseMesh;
        int key = index * 1000000 + Mathf.RoundToInt(girth * 100f) * 1000 + Mathf.RoundToInt(belly * 100f);
        if (shapedMeshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        var animator = body.GetComponentInParent<Animator>();
        Transform[] bones = body.bones;
        Matrix4x4[] bindposes = baseMesh.bindposes;
        if (animator == null || bones == null || bones.Length != bindposes.Length) return baseMesh;
        Matrix4x4 meshToRoot = root.worldToLocalMatrix * body.transform.localToWorldMatrix;
        Matrix4x4 rootToMesh = meshToRoot.inverse;

        // which bone indices belong to which part, and where that bone sits in root space (bind pose)
        var part = new int[bones.Length];      // 0 none, 1 torso, 2 thigh, 3 upper arm
        var centre = new Vector3[bones.Length];
        var along = new Vector3[bones.Length];
        Vector3 BindPosition(Transform t)
        {
            int i = t == null ? -1 : System.Array.IndexOf(bones, t);
            return i < 0 ? meshToRoot.MultiplyPoint3x4(body.transform.InverseTransformPoint(t.position))
                         : meshToRoot.MultiplyPoint3x4(bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero));
        }
        void Mark(HumanBodyBones humanBone, HumanBodyBones childBone, int kind)
        {
            Transform t = animator.GetBoneTransform(humanBone);
            int i = t == null ? -1 : System.Array.IndexOf(bones, t);
            if (i < 0) return;
            part[i] = kind;
            centre[i] = BindPosition(t);
            Transform child = animator.GetBoneTransform(childBone);
            along[i] = child == null ? Vector3.down : (BindPosition(child) - centre[i]).normalized;
        }
        Mark(HumanBodyBones.Hips, HumanBodyBones.Spine, 1);
        Mark(HumanBodyBones.Spine, HumanBodyBones.Chest, 1);
        Mark(HumanBodyBones.Chest, HumanBodyBones.Neck, 1);
        Mark(HumanBodyBones.UpperChest, HumanBodyBones.Neck, 1);
        Mark(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 2);
        Mark(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 2);
        Mark(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 3);
        Mark(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 3);

        Mesh mesh = Instantiate(baseMesh);
        mesh.name = baseMesh.name + " (body shape)";
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        var weights = mesh.GetAllBoneWeights();
        var counts = mesh.GetBonesPerVertex();
        bool hasNormals = normals != null && normals.Length == vertices.Length;
        float torsoX = girth * 1.05f - 0.05f, torsoZ = belly * 1.1f - 0.1f;
        float limbX = 1f + (girth - 1f) * 0.8f, limbZ = 1f + (girth - 1f) * 0.55f;
        int w = 0;
        for (int v = 0; v < vertices.Length; v++)
        {
            Vector3 p = meshToRoot.MultiplyPoint3x4(vertices[v]);
            Vector3 offset = Vector3.zero;
            Vector3 normalScale = Vector3.zero;
            float total = 0f;
            for (int k = 0; k < counts[v]; k++, w++)
            {
                var bw = weights[w];
                int kind = part[bw.boneIndex];
                if (kind == 0 || bw.weight <= 0f) continue;
                Vector3 c = centre[bw.boneIndex];
                Vector3 d = p - c;
                if (kind == 1)
                {
                    // torso: wider and deeper around the body's centre line
                    d = new Vector3(p.x, 0f, d.z);
                    Vector3 scale = new Vector3(torsoX, 1f, torsoZ);
                    offset += Vector3.Scale(d, scale - Vector3.one) * bw.weight;
                    normalScale += new Vector3(1f / scale.x, 1f, 1f / scale.z) * bw.weight;
                }
                else
                {
                    // thigh / upper arm: thicker all round its own bone
                    Vector3 dir = along[bw.boneIndex];
                    Vector3 across = d - Vector3.Dot(d, dir) * dir;
                    offset += across * ((kind == 2 ? limbX : limbZ) - 1f) * bw.weight;
                    normalScale += Vector3.one * bw.weight;
                }
                total += bw.weight;
            }
            if (total <= 0f) continue;
            vertices[v] = rootToMesh.MultiplyPoint3x4(p + offset);
            if (hasNormals)
            {
                Vector3 n = meshToRoot.MultiplyVector(normals[v]);
                Vector3 inv = normalScale + Vector3.one * (1f - total);
                normals[v] = rootToMesh.MultiplyVector(Vector3.Scale(n, inv)).normalized;
            }
        }
        mesh.vertices = vertices;
        if (hasNormals) mesh.normals = normals;
        mesh.RecalculateBounds();
        shapedMeshes[key] = mesh;
        return mesh;
    }

    static Material BodyMaterial(int index)
    {
        if (bodyMaterials[index] != null) return bodyMaterials[index];
        Shader shader = Resources.Load<Shader>(ResourcesPath + "CampusAvatar");
        if (shader == null || !shader.isSupported) return null;
        var material = new Material(shader) { name = "Campus clothes and skin" };
        material.SetTexture("_BaseMap", Resources.Load<Texture2D>(ResourcesPath + SkinAlbedo[index]));
        material.SetTexture("_BumpMap", Resources.Load<Texture2D>(ResourcesPath + SkinNormals[index]));
        return bodyMaterials[index] = material;
    }

    static Material EyeMaterial()
    {
        if (eyeMaterial != null) return eyeMaterial;
        eyeMaterial = Mats.NewLit();
        eyeMaterial.name = "Quaternius eyes";
        eyeMaterial.mainTexture = Resources.Load<Texture2D>(ResourcesPath + "T_Eye_Brown");
        eyeMaterial.SetFloat("_Smoothness", 0.42f);
        return eyeMaterial;
    }

    static void DressHead(Transform root, Transform model, Transform head, PlayerAppearance look, Color hair, Color shirt,
        int index, BodyMesh body, float scale)
    {
        int style = Mathf.Clamp(look.hairStyle, 0, HairModels.Length - 1);
        string assetName = HairModels[style];
        GameObject hairAsset = assetName == null ? null : Resources.Load<GameObject>(ResourcesPath + assetName);
        if (hairAsset != null)
        {
            var groom = Instantiate(hairAsset, model, false);
            groom.name = assetName;
            float sourceScalp = style == 1 || style == 3 ? 1.76664f : 1.81008f;
            groom.transform.localPosition = Vector3.up * (body.top - sourceScalp);
            groom.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            // The buns file has a different authored up-axis from the other hair meshes.
            if (style == 3) groom.transform.localRotation = Quaternion.AngleAxis(-90f, Vector3.right) * groom.transform.localRotation;
            foreach (var renderer in groom.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = Mats.Get(hair);
            groom.transform.SetParent(head, true);
        }

        // Place the original accessory and specialty hair dimensions at the imported eye line.
        var details = new GameObject("Head accessories").transform;
        details.SetParent(root, false);
        details.localScale = new Vector3(0.49f, 0.58f, 0.57f);
        Vector3 eyes = new Vector3(0f, (index == 0 ? 1.698f : 1.655f) - body.bottom, index == 0 ? 0.075f : 0.069f);
        details.localPosition = eyes * scale - Vector3.Scale(details.localScale, new Vector3(0f, 1.91f, 0.177f));
        details.SetParent(head, true);
        if (hairAsset == null) PlayerAppearance.BuildHair(details, style, hair);
        PlayerAppearance.BuildAccessory(details, look.accessory, shirt, new Color32(24, 25, 28, 255));
    }

    static bool LoadMotions()
    {
        for (int i = 0; i < Motions.Length; i++)
        {
            if (clips[i] == null) clips[i] = Resources.Load<AnimationClip>(ResourcesPath + Motions[i]);
            if (clips[i] == null || !clips[i].isHumanMotion) return false;
        }
        return true;
    }

    void Bind(Animator animator)
    {
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
        leftArm = new Limb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, transform);
        rightArm = new Limb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, transform);
        leftLeg = new Limb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, transform);
        rightLeg = new Limb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, transform);
        gripFingers = new[]
        {
            new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
        }.Select(chain => chain.Select(b => animator.GetBoneTransform(b)).ToArray()).ToArray();
        gripThumb = new[] { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal }
            .Select(b => animator.GetBoneTransform(b)).ToArray();
        leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
        rightToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
        graph = PlayableGraph.Create("Campus Humanoid");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer = AnimationMixerPlayable.Create(graph, Motions.Length);
        for (int i = 0; i < Motions.Length; i++)
        {
            var clip = AnimationClipPlayable.Create(graph, clips[i]);
            clip.SetApplyFootIK(i == 1 || i == 2);
            if (i == 1 || i == 2) clip.SetSpeed(0.0);   // their time is driven by Locomote()
            graph.Connect(clip, 0, mixer, i);
            if (i == 1) walkClip = clip;
            if (i == 2) runClip = clip;
        }
        AnimationPlayableOutput.Create(graph, "Humanoid poses", animator).SetSourcePlayable(mixer);
        SetLocomotion(0f, 0f);
        graph.Play();
        graph.Evaluate(0f);
        // The FBX bind pose and the retargeted Humanoid pose use opposite travel axes.
        if (Vector3.Dot(leftArm.upper.position - rightArm.upper.position, transform.right) > 0f)
            animator.transform.Rotate(0f, 180f, 0f, Space.Self);
    }

    // Older callers: 0..1 movement and 0 = walk / 1 = run
    public void SetLocomotion(float movement, float jog)
    {
        Locomote(movement, movement > 0.01f ? Mathf.Lerp(1.3f, 5f, jog) : 0f);
    }

    // movement: 0 = standing, 1 = moving (smoothed). groundSpeed: how fast the body travels, in m/s.
    // Slow speeds use the walk cycle, ~4.5 m/s and up use the run cycle; both play at a matching cadence.
    // runWeight: 0 = walk cycle, 1 = run cycle; leave it out to pick by speed.
    public void Locomote(float movement, float groundSpeed, float runWeight = -1f)
    {
        if (scooter != null || seat != null)
        {
            scooter = null;
            seat = null;
            transform.localPosition = Vector3.zero;
        }
        float run = runWeight >= 0f ? Mathf.Clamp01(runWeight) : Mathf.InverseLerp(2.4f, 4.5f, groundSpeed);
        runAmount = movement * run;
        moveAmount = movement;
        mixer.SetInputWeight(0, 1f - movement);
        mixer.SetInputWeight(1, movement * (1f - run));
        mixer.SetInputWeight(2, movement * run);
        mixer.SetInputWeight(3, 0f);

        // walk and run share one step cycle, so a blend of the two is a real in-between gait (a jog):
        // its stride and natural pace are in between too, and the cycle is paced to the ground speed
        float stride = Mathf.Lerp(WalkStride, RunStride, run);
        float native = Mathf.Lerp(WalkNativeRate, RunNativeRate, run);
        float rate = movement > 0.01f ? Mathf.Clamp(groundSpeed / stride, native * 0.8f, native * 1.8f) : 0f;
        stridePhase = Mathf.Repeat(stridePhase + rate * Time.deltaTime, 1f);
        walkClip.SetTime(stridePhase * clips[1].length);
        runClip.SetTime(stridePhase * clips[2].length);
    }

    // Sits on a chair: the sit pose, with the hips kept on the seat anchor.
    public void SetSeated(Transform seatAnchor)
    {
        scooter = null;
        seat = seatAnchor;
        mixer.SetInputWeight(0, 0f);
        mixer.SetInputWeight(1, 0f);
        mixer.SetInputWeight(2, 0f);
        mixer.SetInputWeight(3, 1f);
    }

    public void SetRiding(Transform mountedScooter)
    {
        scooter = mountedScooter;
        seat = null;
        mixer.SetInputWeight(0, 0f);
        mixer.SetInputWeight(1, 0f);
        mixer.SetInputWeight(2, 0f);
        mixer.SetInputWeight(3, 1f);
    }

    Transform pack;
    Transform[] packBone;
    float[] packWeight;
    Vector3[] packOffset;
    Quaternion[] packTurn;

    void Carry(Transform bag, List<KeyValuePair<Transform, float>> bones)
    {
        if (bones == null || bones.Count == 0) return;   // stays on the chest
        pack = bag;
        pack.SetParent(transform, true);
        int n = bones.Count;
        packBone = new Transform[n]; packWeight = new float[n]; packOffset = new Vector3[n]; packTurn = new Quaternion[n];
        for (int i = 0; i < n; i++)
        {
            packBone[i] = bones[i].Key;
            packWeight[i] = bones[i].Value;
            packOffset[i] = packBone[i].InverseTransformPoint(pack.position);
            packTurn[i] = Quaternion.Inverse(packBone[i].rotation) * pack.rotation;
        }
    }

    // after every bone correction: place the bag where the skin under it went
    void CarryPack()
    {
        if (pack == null) return;
        Vector3 position = Vector3.zero;
        Vector4 sum = Vector4.zero;
        Quaternion first = packBone[0].rotation * packTurn[0];
        for (int i = 0; i < packBone.Length; i++)
        {
            position += packBone[i].TransformPoint(packOffset[i]) * packWeight[i];
            Quaternion q = packBone[i].rotation * packTurn[i];
            if (Quaternion.Dot(q, first) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            sum += new Vector4(q.x, q.y, q.z, q.w) * packWeight[i];
        }
        sum.Normalize();
        pack.SetPositionAndRotation(position, new Quaternion(sum.x, sum.y, sum.z, sum.w));
    }

    // An umbrella (or anything held up) in the right hand: the arm is bent with the hand in front of the
    // chest, and the item's origin (the bottom of its handle) is put in the palm, shaft straight up.
    public Transform heldUmbrella;
    Transform[][] gripFingers;   // right index, middle, ring, little: proximal, intermediate, distal
    Transform[] gripThumb;

    void LateUpdate()
    {
        PoseBones();
        HoldUmbrella();
        CarryPack();
    }

    void HoldUmbrella()
    {
        if (heldUmbrella == null || !heldUmbrella.gameObject.activeInHierarchy || seat != null) return;
        if (rightArm.upper == null || rightArm.lower == null || rightArm.tip == null) return;
        Vector3 ahead = transform.forward, up = transform.up, side = transform.right;
        float armLength = Vector3.Distance(rightArm.upper.position, rightArm.lower.position)
                        + Vector3.Distance(rightArm.lower.position, rightArm.tip.position);
        if (armLength < 0.01f) return;

        // arm: elbow down at the side, fist in front of the chest
        Vector3 shoulder = rightArm.upper.position;
        Vector3 target = shoulder + ahead * (0.34f * armLength) - up * (0.30f * armLength) - side * (0.10f * armLength);
        BendLimb(rightArm, target, side * 0.6f - up * 0.8f);

        Transform hand = rightArm.tip;
        Transform index = Finger(0, 0), middle = Finger(1, 0), little = Finger(3, 0) ?? Finger(2, 0);
        Vector3 grip = hand.position;
        if (middle != null && index != null && little != null)
        {
            // turn the hand into a fist around a vertical pole: fingers pointing forward,
            // index knuckle on top, little finger below (so the palm faces the body's middle)
            Vector3 fingers = middle.position - hand.position;
            hand.rotation = Quaternion.FromToRotation(fingers, ahead) * hand.rotation;
            Vector3 knuckles = Vector3.ProjectOnPlane(little.position - index.position, ahead);
            if (knuckles.sqrMagnitude > 1e-6f)
                hand.rotation = Quaternion.FromToRotation(knuckles, -up) * hand.rotation;

            float handLength = Vector3.Distance(hand.position, middle.position);
            Vector3 palm = -side;   // right hand, fingers forward, thumb up: the palm faces left
            for (int f = 0; f < gripFingers.Length; f++) CurlTowards(gripFingers[f], up, palm, 80f);
            CurlTowards(gripThumb, ahead, palm, 35f);
            // the shaft runs through the middle of the fist
            grip = hand.position + ahead * (0.45f * handLength) + palm * (0.22f * handLength);
        }

        // the umbrella's origin is the bottom of its handle: a little of the handle sticks out under the fist
        heldUmbrella.SetPositionAndRotation(grip - up * 0.06f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
    }

    Transform Finger(int finger, int joint)
    {
        if (gripFingers == null || finger >= gripFingers.Length) return null;
        return gripFingers[finger][joint];
    }

    // bends each joint of a finger by 'angle' about 'axis', whichever way brings the tip toward 'palm'
    static void CurlTowards(Transform[] chain, Vector3 axis, Vector3 palm, float angle)
    {
        if (chain == null) return;
        for (int i = 0; i < chain.Length - 1; i++)
        {
            Transform joint = chain[i], next = chain[i + 1];
            if (joint == null || next == null) continue;
            Vector3 bone = next.position - joint.position;
            float sign = Vector3.Dot(Vector3.Cross(axis, bone), palm) >= 0f ? 1f : -1f;
            joint.rotation = Quaternion.AngleAxis(sign * angle, axis) * joint.rotation;
        }
    }

    void PoseBones()
    {
        if (seat != null)
        {
            transform.position += seat.position - hips.position;
            return;
        }
        if (scooter == null)
        {
            // the clips walk slightly duck-footed: turn each leg about its own hip-ankle line
            // so the knee and toes point the way the student is going
            // the feet as the clip placed them, before anything above them moves
            Quaternion leftFoot = leftLeg.tip.rotation, rightFoot = rightLeg.tip.rotation;
            float walkAmount = Mathf.Max(0f, moveAmount - runAmount);
            SteadyHips(0.75f * runAmount + 0.35f * walkAmount);
            ShortenStride(leftLeg, 0.15f * runAmount);   // longer strides for the faster run
            ShortenStride(rightLeg, 0.15f * runAmount);
            StraightenLeg(leftLeg, leftToes, leftFoot);
            StraightenLeg(rightLeg, rightToes, rightFoot);
            SteadyShoulders(0.6f * runAmount);
            JogArm(leftArm, leftLeg, -1f, runAmount);
            JogArm(rightArm, rightLeg, 1f, runAmount);
            SteadyHead(0.85f * moveAmount);
            return;
        }
        transform.position += scooter.TransformPoint(new Vector3(0f, 0.83f, -0.09f)) - hips.position;
        Vector3 lean = scooter.TransformDirection(new Vector3(0f, 0.84f, 0.56f));
        spine.rotation = Quaternion.FromToRotation(chest.position - spine.position, lean) * spine.rotation;
        PoseRiderSide(-1f, leftArm, leftLeg);
        PoseRiderSide(1f, rightArm, rightLeg);
    }

    void PoseRiderSide(float side, Limb arm, Limb leg)
    {
        BendLimb(arm, scooter.TransformPoint(new Vector3(side * 0.30f, 1.14f, 0.67f)),
            scooter.right * (side * 0.55f) - scooter.up);
        BendLimb(leg, scooter.TransformPoint(new Vector3(side * 0.15f, 0.39f, 0.16f)), scooter.forward);
        leg.tip.rotation = scooter.rotation * leg.tipRestRotation;
    }

    // Keeps each leg swinging straight forward and back, like a real walk:
    //  1. the knee bends toward where the body is heading (turning the thigh about the hip-ankle line,
    //     only as much as the knee is actually bent, so a straight leg is never twisted);
    //  2. the foot stays under its hip instead of swinging out to the side;
    //  3. the foot keeps the clip's own angle (heel strike, roll, push-off); only while it is flat on the
    //     ground is it turned so the toes point ahead, with a few degrees of natural toe-out.
    // (An earlier version aimed the toes by twisting the whole leg, which flung the shin outward mid-swing.)
    void StraightenLeg(Limb leg, Transform toes, Quaternion animatedFoot)   // animatedFoot: the clip's own foot angle
    {
        Vector3 hip = leg.upper.position, knee = leg.lower.position, ankle = leg.tip.position;
        Vector3 axis = ankle - hip;
        float length = axis.magnitude;
        if (length < 0.01f) return;
        axis /= length;
        Vector3 forward = transform.forward;

        Vector3 kneeOut = Vector3.ProjectOnPlane(knee - hip, axis);
        Vector3 ahead = Vector3.ProjectOnPlane(forward, axis);
        float bend = Mathf.InverseLerp(0.02f, 0.10f, kneeOut.magnitude / length);
        if (bend > 0f && ahead.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Clamp(Vector3.SignedAngle(kneeOut, ahead, axis), -60f, 60f);   // the run swings wider than the walk
            leg.upper.rotation = Quaternion.AngleAxis(angle * bend, axis) * leg.upper.rotation;
        }

        // keep the foot travelling under its hip: pull any sideways swing of the leg back in
        Vector3 toAnkle = leg.tip.position - hip;
        float lateral = Vector3.Dot(toAnkle, transform.right);
        if (Mathf.Abs(lateral) < length * 0.5f)
        {
            Vector3 target = toAnkle - transform.right * (lateral * 0.9f);
            leg.upper.rotation = Quaternion.FromToRotation(toAnkle, target) * leg.upper.rotation;
        }

        // Moving the thigh also turned the foot with it: give the foot back exactly the angle the clip had
        // (heel strike, roll, push-off), so only the leg's path changes, never the foot's own motion.
        leg.tip.rotation = animatedFoot;

        // then, only while the foot is roughly flat on the ground, turn it so the toes point ahead
        if (toes == null) return;
        Vector3 toe = toes.position - leg.tip.position;
        float length2 = toe.magnitude;
        if (length2 < 0.001f) return;
        float flat = Mathf.InverseLerp(0.6f, 0.2f, Mathf.Abs(toe.y) / length2);   // 1 when level, 0 when pointing up or down
        toe.y = 0f;
        Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
        if (flat <= 0f || toe.sqrMagnitude < 0.0001f || flatForward.sqrMagnitude < 0.0001f) return;
        float side = Vector3.Dot(leg.upper.position - transform.position, transform.right) >= 0f ? 1f : -1f;
        Vector3 wanted = Quaternion.AngleAxis(side * 6f, Vector3.up) * flatForward;   // a little toe-out, like real feet
        float yaw = Mathf.Clamp(Vector3.SignedAngle(toe, wanted, Vector3.up), -20f, 20f);
        leg.tip.rotation = Quaternion.AngleAxis(yaw * 0.8f * flat, Vector3.up) * leg.tip.rotation;
    }

    // The run clip is a sprint: the thighs reach far forward and far back. Swing each thigh back toward
    // vertical by a fraction, so the stride is a jogger's, while everything that gives a run its rhythm
    // (the bounce, the moment both feet are off the ground, the knee lift, the heel kick, the arm drive) stays.
    void ShortenStride(Limb leg, float amount)
    {
        if (amount <= 0.001f || leg.upper == null || leg.lower == null) return;
        Vector3 side = transform.right;
        Vector3 thigh = Vector3.ProjectOnPlane(leg.lower.position - leg.upper.position, side);
        if (thigh.sqrMagnitude < 0.0001f) return;
        float swing = Vector3.SignedAngle(-transform.up, thigh, side);   // + forward, - back (or the reverse): either way, scaled toward 0
        leg.upper.rotation = Quaternion.AngleAxis(-swing * amount, side) * leg.upper.rotation;
    }

    // The run clip throws the shoulders around: the chest twists from side to side and dips left and right
    // with every stride. Take most of that back out of the chest (the arms still swing), so the upper body
    // stays square and level like a real runner's.
    void SteadyShoulders(float amount)
    {
        if (amount <= 0.001f || chest == null || leftArm.upper == null || rightArm.upper == null) return;
        Vector3 up = transform.up, ahead = transform.forward, side = transform.right;

        // lean: the sprint clip hunches far forward; stand the upper body up part of the way
        if (spine != null && hips != null)
        {
            Vector3 torso = Vector3.ProjectOnPlane(chest.position - hips.position, side);
            if (torso.sqrMagnitude > 0.0001f)
            {
                Vector3 upright = Vector3.Slerp(torso.normalized, up, 0.45f * amount);
                spine.rotation = Quaternion.FromToRotation(torso.normalized, upright) * spine.rotation;
            }
        }

        // twist (turning left and right)
        Vector3 line = rightArm.upper.position - leftArm.upper.position;
        Vector3 flat = Vector3.ProjectOnPlane(line, up);
        if (flat.sqrMagnitude > 0.0001f)
        {
            float twist = Mathf.Clamp(Vector3.SignedAngle(flat, side, up), -30f, 30f);
            chest.rotation = Quaternion.AngleAxis(twist * amount, up) * chest.rotation;
        }

        // roll (one shoulder dipping below the other)
        line = rightArm.upper.position - leftArm.upper.position;
        Vector3 across = Vector3.ProjectOnPlane(line, ahead);
        if (across.sqrMagnitude > 0.0001f)
        {
            float roll = Mathf.Clamp(Vector3.SignedAngle(across, side, ahead), -20f, 20f);
            chest.rotation = Quaternion.AngleAxis(roll * amount, ahead) * chest.rotation;
        }

        // shrug: the clip lifts and drops each collarbone with every stride; hold the shoulders at their
        // average height instead, so they stay level and still while the arms swing
        float follow = 1f - Mathf.Exp(-3f * Time.deltaTime);
        HoldShoulder(leftShoulder, leftArm.upper, ref leftShrug, follow, amount, up);
        HoldShoulder(rightShoulder, rightArm.upper, ref rightShrug, follow, amount, up);
    }

    // Arms while jogging. The sprint clip's arm drive (elbow yanked high behind, shoulder hiked to the ear)
    // is replaced by a relaxed jogger's swing: elbow bent about 90 degrees, hand travelling from beside the
    // hip up to the front of the chest, opposite to the leg on the same side, shoulders down.
    void JogArm(Limb arm, Limb leg, float sideSign, float amount)
    {
        if (amount <= 0.01f || arm.upper == null || arm.lower == null || arm.tip == null || hips == null) return;
        Vector3 ahead = transform.forward, up = transform.up, side = transform.right * sideSign;
        float armLength = Vector3.Distance(arm.upper.position, arm.lower.position) + Vector3.Distance(arm.lower.position, arm.tip.position);
        float legLength = Vector3.Distance(leg.upper.position, leg.tip.position);
        if (armLength < 0.01f || legLength < 0.01f) return;

        // how far forward this side's foot is: -1 back .. +1 forward; the arm does the opposite
        float foot = Vector3.Dot(leg.tip.position - hips.position, ahead) / (0.35f * legLength);
        float forward = Mathf.SmoothStep(0f, 1f, (1f - Mathf.Clamp(foot, -1f, 1f)) * 0.5f);   // 1 = hand in front

        Vector3 shoulder = arm.upper.position;
        Vector3 target = shoulder
            + ahead * (Mathf.Lerp(-0.20f, 0.38f, forward) * armLength)
            - up * (Mathf.Lerp(0.80f, 0.45f, forward) * armLength)
            // behind, the hand stays well out to the side so the arm never passes through the backpack;
            // in front it drifts in toward the middle of the chest
            + side * (Mathf.Lerp(0.34f, 0.02f, forward) * armLength);
        Vector3 elbowOut = -ahead * 0.6f + side * 0.8f - up * 0.2f;

        Quaternion upperBefore = arm.upper.rotation, lowerBefore = arm.lower.rotation;
        BendLimb(arm, target, elbowOut);
        if (amount < 0.999f)
        {
            arm.upper.rotation = Quaternion.Slerp(upperBefore, arm.upper.rotation, amount);
            arm.lower.rotation = Quaternion.Slerp(lowerBefore, arm.lower.rotation, amount);
        }
    }

    // Hips: the run clip rocks the pelvis (turning, tilting side to side) and bounces it up and down.
    // Hold the hips near their running average, relative to the figure: the gait keeps its rhythm,
    // but the pelvis stays level and steady, as a good runner's does.
    void SteadyHips(float amount)
    {
        if (hips == null) return;
        Quaternion relative = Quaternion.Inverse(transform.rotation) * hips.rotation;
        Vector3 height = transform.InverseTransformPoint(hips.position);
        float follow = 1f - Mathf.Exp(-1.5f * Time.deltaTime);
        if (!averagesReady)
        {
            hipsAverage = relative;
            headAverage = head != null ? Quaternion.Inverse(transform.rotation) * head.rotation : Quaternion.identity;
            hipsHeightAverage = height;
            averagesReady = true;
        }
        hipsAverage = Quaternion.Slerp(hipsAverage, relative, follow);
        hipsHeightAverage = Vector3.Lerp(hipsHeightAverage, height, follow);
        if (amount <= 0.001f) return;
        hips.rotation = transform.rotation * Quaternion.Slerp(relative, hipsAverage, amount);
        float bounce = height.y - hipsHeightAverage.y;   // up and down only: the stride itself is left alone
        hips.position -= transform.up * (bounce * amount * 0.6f);
    }

    // Head: keep it level and facing where you're going instead of nodding and wobbling with each step.
    void SteadyHead(float amount)
    {
        if (head == null || !averagesReady) return;
        Quaternion relative = Quaternion.Inverse(transform.rotation) * head.rotation;
        headAverage = Quaternion.Slerp(headAverage, relative, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
        if (amount <= 0.001f) return;
        head.rotation = transform.rotation * Quaternion.Slerp(relative, headAverage, amount);
    }

    static void HoldShoulder(Transform collarbone, Transform arm, ref float average, float follow, float amount, Vector3 up)
    {
        if (collarbone == null || arm == null) return;
        Vector3 reach = arm.position - collarbone.position;
        float height = Vector3.Dot(reach, up);
        average = average == 0f ? height : Mathf.Lerp(average, height, follow);
        Vector3 held = reach - up * ((height - average) * amount);
        collarbone.rotation = Quaternion.FromToRotation(reach, held) * collarbone.rotation;
    }

    static void BendLimb(Limb limb, Vector3 target, Vector3 bendDirection)
    {
        Vector3 origin = limb.upper.position;
        Vector3 reach = target - origin;
        float upperLength = Vector3.Distance(origin, limb.lower.position);
        float lowerLength = Vector3.Distance(limb.lower.position, limb.tip.position);
        float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);
        Vector3 forward = reach.normalized;
        Vector3 bend = Vector3.ProjectOnPlane(bendDirection, forward).normalized;
        float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * distance);
        float across = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 middle = origin + forward * along + bend * across;
        limb.upper.rotation = Quaternion.FromToRotation(limb.lower.position - origin, middle - origin) * limb.upper.rotation;
        limb.lower.rotation = Quaternion.FromToRotation(limb.tip.position - limb.lower.position, target - limb.lower.position) * limb.lower.rotation;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}

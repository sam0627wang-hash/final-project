using System.Collections.Generic;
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
    Transform hips, spine, chest;
    Limb leftArm, rightArm, leftLeg, rightLeg;
    Transform scooter;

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
        body.sharedMesh = source.mesh;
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
        if (backpack)
        {
            var pack = new GameObject("Backpack attachment").transform;
            pack.SetParent(root, false);
            pack.localScale = new Vector3(index == 0 ? 1f : 0.86f, index == 0 ? 0.98f : 0.92f, 0.94f);
            PlayerAppearance.BuildBackpack(pack, 1f, 0.94f, new Color32(24, 25, 28, 255));
            pack.SetParent(chest, true);
        }
        root.localScale = new Vector3(Mathf.Lerp(1f, width, 0.68f), height, Mathf.Lerp(1f, depth, 0.58f));
        root.gameObject.AddComponent<CampusAvatarRig>().Bind(animator);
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
        leftArm = new Limb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, transform);
        rightArm = new Limb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, transform);
        leftLeg = new Limb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, transform);
        rightLeg = new Limb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, transform);
        graph = PlayableGraph.Create("Campus Humanoid");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer = AnimationMixerPlayable.Create(graph, Motions.Length);
        for (int i = 0; i < Motions.Length; i++)
        {
            var clip = AnimationClipPlayable.Create(graph, clips[i]);
            clip.SetApplyFootIK(i == 1 || i == 2);
            graph.Connect(clip, 0, mixer, i);
        }
        AnimationPlayableOutput.Create(graph, "Humanoid poses", animator).SetSourcePlayable(mixer);
        SetLocomotion(0f, 0f);
        graph.Play();
        graph.Evaluate(0f);
        // The FBX bind pose and the retargeted Humanoid pose use opposite travel axes.
        if (Vector3.Dot(leftArm.upper.position - rightArm.upper.position, transform.right) > 0f)
            animator.transform.Rotate(0f, 180f, 0f, Space.Self);
    }

    public void SetLocomotion(float movement, float jog)
    {
        if (scooter != null)
        {
            scooter = null;
            transform.localPosition = Vector3.zero;
        }
        mixer.SetInputWeight(0, 1f - movement);
        mixer.SetInputWeight(1, movement * (1f - jog));
        mixer.SetInputWeight(2, movement * jog);
        mixer.SetInputWeight(3, 0f);
    }

    public void SetRiding(Transform mountedScooter)
    {
        scooter = mountedScooter;
        mixer.SetInputWeight(0, 0f);
        mixer.SetInputWeight(1, 0f);
        mixer.SetInputWeight(2, 0f);
        mixer.SetInputWeight(3, 1f);
    }

    void LateUpdate()
    {
        if (scooter == null) return;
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

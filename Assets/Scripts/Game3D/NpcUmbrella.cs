using UnityEngine;

// Opens an umbrella over a standing NPC (friends, event figures, "?" strangers) whenever it rains
// and the NPC is outdoors. The crowd's walkers and riders use the same colours (see CampusCrowd).
public sealed class NpcUmbrella : MonoBehaviour
{
    public static bool Raining;                              // set by the game every frame
    public static System.Func<Vector3, bool> IsSheltered;    // e.g. inside the library

    // Umbrella fabrics for NPCs; the player's own umbrella is navy, so none of these are.
    static readonly Color[] Colors =
    {
        new Color(0.78f, 0.16f, 0.18f),   // red
        new Color(0.95f, 0.72f, 0.12f),   // yellow
        new Color(0.18f, 0.55f, 0.35f),   // green
        new Color(0.92f, 0.55f, 0.68f),   // pink
        new Color(0.10f, 0.10f, 0.11f),   // black
        new Color(0.55f, 0.35f, 0.70f),   // purple
        new Color(0.30f, 0.68f, 0.85f),   // sky blue
        new Color(0.88f, 0.88f, 0.84f),   // white
        new Color(0.93f, 0.45f, 0.15f),   // orange
    };

    public static Color RandomColor() => Colors[Random.Range(0, Colors.Length)];

    // Builds a closed umbrella under 'holder' and hands it to the rig's right hand.
    public static Transform Give(Transform holder, CampusAvatarRig rig)
    {
        var umbrella = new GameObject("Umbrella").transform;
        umbrella.SetParent(holder, false);
        var shape = new GameObject("Shape").transform;
        shape.SetParent(umbrella, false);
        shape.gameObject.AddComponent<CampusUmbrella>().SetFabricColor(RandomColor());
        if (rig != null) rig.heldUmbrella = umbrella;
        umbrella.gameObject.SetActive(false);
        return umbrella;
    }

    CampusAvatarRig rig;
    Transform umbrella;
    float checkTimer;
    bool sheltered;

    void Update()
    {
        // the indoor test is cheap but not free: a few times a second is plenty for someone standing still
        checkTimer -= Time.deltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = 0.5f + Random.value * 0.2f;
            sheltered = IsSheltered != null && IsSheltered(transform.position);
        }
        bool show = Raining && !sheltered;
        if (show && umbrella == null)
        {
            if (rig == null) rig = GetComponentInChildren<CampusAvatarRig>();
            if (rig == null) return;   // the body isn't built yet
            umbrella = Give(transform, rig);
        }
        if (umbrella != null && umbrella.gameObject.activeSelf != show) umbrella.gameObject.SetActive(show);
    }
}

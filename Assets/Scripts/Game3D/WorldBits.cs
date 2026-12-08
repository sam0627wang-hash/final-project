using UnityEngine;

// A spot the player can walk up to and interact with (a building door, or today's event marker).
public class Place : MonoBehaviour
{
    public string id;
    public string displayName;
    public string action;      // shown in the "[E] ..." prompt
    public Vector3 door;       // where the player has to stand
    public GameObject beacon;  // yellow marker shown when this place is a destination

    public void SetHighlighted(bool on)
    {
        if (beacon != null && beacon.activeSelf != on) beacon.SetActive(on);
    }
}

// Keeps a world-space label facing the camera.
public class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;
    }
}

// Spins and bobs up and down (used by the destination markers).
public class Bob : MonoBehaviour
{
    public float height = 0.35f;
    public float speed = 2.2f;
    public float spin = 90f;
    Vector3 start;
    bool started;

    void Start()
    {
        start = transform.localPosition;
        started = true;
    }

    void Update()
    {
        if (!started) return;
        transform.localPosition = start + Vector3.up * Mathf.Sin(Time.time * speed) * height;
        if (spin != 0f && GetComponent<Billboard>() == null)
            transform.Rotate(Vector3.up, spin * Time.deltaTime, Space.World);
    }
}

// A water jet that rises and falls (the fountain)
public class FountainJet : MonoBehaviour
{
    float baseY, height, phase;
    Vector3 basePos, baseScale;

    public void Init(float baseOffset, float jetHeight, float phaseOffset)
    {
        baseY = baseOffset;
        height = jetHeight;
        phase = phaseOffset;
        basePos = transform.localPosition;
        baseScale = transform.localScale;
    }

    void Update()
    {
        float h = height * (0.75f + 0.25f * Mathf.Sin(Time.time * 2.2f + phase));
        transform.localScale = new Vector3(baseScale.x, h * 0.5f, baseScale.z);
        transform.localPosition = new Vector3(basePos.x, basePos.y - baseScale.y + h * 0.5f, basePos.z);   // bottom stays put
    }
}

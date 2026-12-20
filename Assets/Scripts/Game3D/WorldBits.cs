using UnityEngine;

// A spot the player can walk up to and interact with (a building door, or today's event marker).
public class Place : MonoBehaviour
{
    public string id;
    public string displayName;
    public string buildingName;
    public string action;      // shown in the "[E] ..." prompt
    public Vector3 door;       // where the player has to stand
    public GameObject beacon;  // yellow marker shown when this place is a destination
    public IndoorZone indoorZone;
    public Vector3 indoorCounter;
    Rect buildingBounds;

    public string NearbyName => string.IsNullOrEmpty(buildingName) ? displayName : buildingName;

    public void CacheBuildingBounds()
    {
        // The visible footprint catches approaches from the sides as well as the door.
        var bounds = new Bounds(door, Vector3.zero);
        foreach (var buildingPart in GetComponentsInChildren<Renderer>())
            bounds.Encapsulate(buildingPart.bounds);
        buildingBounds = Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
    }

    public float BuildingDistanceSquared(Vector3 position)
    {
        float dx = position.x - Mathf.Clamp(position.x, buildingBounds.xMin, buildingBounds.xMax);
        float dz = position.z - Mathf.Clamp(position.z, buildingBounds.yMin, buildingBounds.yMax);
        return dx * dx + dz * dz;
    }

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

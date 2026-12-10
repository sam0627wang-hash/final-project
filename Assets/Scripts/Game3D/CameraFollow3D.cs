using UnityEngine;
using UnityEngine.InputSystem;

// Third-person camera. Hold the right mouse button and drag to look around, scroll to zoom.
// If a wall or roof gets between the player and the camera, the camera moves in front of it
// right away (so it never ends up inside a building), then eases back out when the view is clear.
public class CameraFollow3D : MonoBehaviour
{
    public Transform target;
    public float distance = 11f;
    public float minDistance = 5f;
    public float maxDistance = 20f;
    public float yaw = 90f;
    public float pitch = 45f;          // high enough to look over the campus trees
    public bool autoFollow = true;     // swing round behind the player while they walk
    Vector3 lastTargetPos;
    float manualTimer;                 // pause auto-follow for a moment after the player turns the camera
    PlayerController3D player;
    public float lookHeight = 1.5f;
    public float smooth = 10f;
    public bool allowInput = true;
    public float collisionRadius = 0.3f;    // keep the camera this far from walls
    public float minCollisionDistance = 0.3f;
    public Transform hideWhenClose;         // the player's figure: hidden when the camera is pushed right up to it
    bool hidden;
    public LayerMask collisionMask = ~(1 << 2);   // everything except "Ignore Raycast" (the player is on that layer)

    float currentDistance = -1f;
    Vector3 smoothFocus;
    bool hasFocus;

    void LateUpdate()
    {
        if (target == null) return;

        var mouse = Mouse.current;
        if (allowInput && mouse != null)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue();
                yaw += d.x * 0.2f;
                pitch = Mathf.Clamp(pitch - d.y * 0.2f, 8f, 75f);
                manualTimer = 1.2f;
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 1.2f, minDistance, maxDistance);
        }

        // slowly swing behind the player while they are moving
        Vector3 moved = target.position - lastTargetPos;
        moved.y = 0f;
        lastTargetPos = target.position;
        manualTimer -= Time.deltaTime;
        if (player == null) player = target.GetComponent<PlayerController3D>();
        bool onScooter = player != null && player.riding;
        if (onScooter)
        {
            // on the scooter the camera stays firmly behind it (also while reversing),
            // so A / D always turns the way you expect
            if (autoFollow && manualTimer <= 0f)
                yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }
        else if (autoFollow && manualTimer <= 0f && Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 1.5f
            && Mathf.Abs(Mathf.DeltaAngle(yaw, target.eulerAngles.y)) < 100f)   // not when walking towards the camera
            yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, 1f - Mathf.Exp(-1.2f * Time.deltaTime));

        Vector3 focus = target.position + Vector3.up * lookHeight;
        if (!hasFocus) { smoothFocus = focus; hasFocus = true; }
        smoothFocus = Vector3.Lerp(smoothFocus, focus, 1f - Mathf.Exp(-smooth * Time.deltaTime));

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 back = rot * Vector3.back;
        float allowed = ClearDistance(smoothFocus, back, distance);

        // move in instantly when blocked, ease back out when the way is clear
        if (currentDistance < 0f || allowed < currentDistance) currentDistance = allowed;
        else currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-4f * Time.deltaTime));

        transform.position = smoothFocus + back * currentDistance;
        transform.LookAt(smoothFocus);
        SetHidden(currentDistance < 1.1f);
    }

    void SetHidden(bool hide)
    {
        if (hide == hidden || hideWhenClose == null) return;
        hidden = hide;
        foreach (var r in hideWhenClose.GetComponentsInChildren<Renderer>(true)) r.enabled = !hide;
    }

    void OnDisable()
    {
        SetHidden(false);
    }

    // How far back the camera can go from 'focus' before it would touch a wall, roof or tree trunk
    float ClearDistance(Vector3 focus, Vector3 back, float wanted)
    {
        float best = wanted;
        RaycastHit hit;
        // a sphere keeps the camera's near plane away from the wall...
        if (Physics.SphereCast(focus, collisionRadius, back, out hit, wanted, collisionMask, QueryTriggerInteraction.Ignore))
            best = Mathf.Min(best, hit.distance - 0.05f);
        // ...and a thin ray catches walls the sphere starts too close to see
        if (Physics.Raycast(focus, back, out hit, wanted, collisionMask, QueryTriggerInteraction.Ignore))
            best = Mathf.Min(best, hit.distance - collisionRadius);
        return Mathf.Max(minCollisionDistance, best);
    }

    public void SnapToTarget()
    {
        if (target == null) return;
        lastTargetPos = target.position;
        Vector3 focus = target.position + Vector3.up * lookHeight;
        smoothFocus = focus;
        hasFocus = true;
        Vector3 back = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
        currentDistance = ClearDistance(focus, back, distance);
        transform.position = focus + back * currentDistance;
        transform.LookAt(focus);
    }
}

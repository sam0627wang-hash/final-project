using UnityEngine;

// The guardhouse's automatic barrier: it lifts for the player and for e-bike riders waiting at it,
// and riders must not cross the line until it is up (see IsOpen / RiderMustWait).
public sealed class CampusGateBarrier : MonoBehaviour
{
    const float ArmReach = 4.9f;     // half-width covered by the two arms
    const float LineZ = -0.27f;      // the arms' hinge line, local to this object
    readonly Transform[] arms = new Transform[2];
    Transform traveler;
    float angle, requestTimer;

    public void SetArm(int lane, Transform arm) => arms[lane] = arm;

    public void Track(Transform target) => traveler = target;

    public bool IsOpen => angle > 72f;

    // Signed distance (along z) from a world position to the barrier line, and whether it is within the arms' span.
    public float DistanceToLine(Vector3 worldPos, out bool inSpan)
    {
        Vector3 local = worldPos - transform.position;
        inSpan = Mathf.Abs(local.x) < ArmReach;
        return local.z - LineZ;
    }

    // Called every frame by a rider waiting at (or approaching) the barrier.
    public void RequestOpen() => requestTimer = 0.4f;

    void Update()
    {
        requestTimer -= Time.deltaTime;
        bool forPlayer = false;
        if (traveler != null)
        {
            Vector3 offset = traveler.position - transform.position;
            forPlayer = Mathf.Abs(offset.x) < 6.1f && Mathf.Abs(offset.z) < 7.5f;
        }
        bool wanted = forPlayer || requestTimer > 0f;
        // the player's lift is quick; for a waiting rider it rises at a normal, visible pace
        angle = Mathf.MoveTowards(angle, wanted ? 82f : 0f, (forPlayer ? 300f : wanted ? 110f : 95f) * Time.deltaTime);
        if (arms[0] != null) arms[0].localRotation = Quaternion.Euler(0f, 0f, -angle);
        if (arms[1] != null) arms[1].localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}

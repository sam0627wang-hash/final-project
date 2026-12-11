using UnityEngine;

public sealed class CampusGateBarrier : MonoBehaviour
{
    readonly Transform[] arms = new Transform[2];
    Transform traveler;
    float angle;

    public void SetArm(int lane, Transform arm) => arms[lane] = arm;

    public void Track(Transform target) => traveler = target;

    void Update()
    {
        if (traveler == null) return;
        Vector3 offset = traveler.position - transform.position;
        bool inApproach = Mathf.Abs(offset.x) < 6.1f && Mathf.Abs(offset.z) < 7.5f;
        angle = Mathf.MoveTowards(angle, inApproach ? 82f : 0f, (inApproach ? 300f : 95f) * Time.deltaTime);
        arms[0].localRotation = Quaternion.Euler(0f, 0f, -angle);
        arms[1].localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}

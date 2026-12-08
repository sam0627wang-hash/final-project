using UnityEngine;
using UnityEngine.InputSystem;

// Third-person movement: WASD / arrow keys to walk (relative to the camera), Shift to run.
[RequireComponent(typeof(CharacterController))]
public class PlayerController3D : MonoBehaviour
{
    public float walkSpeed = 6f;
    public float runSpeed = 10f;
    public float turnSpeed = 12f;
    public float gravity = -20f;
    public bool canMove = true;
    public Transform cameraTransform;
    public Transform visual;   // the body, bobs a little while walking

    [Header("Scooter")]
    public bool riding;
    public float rideSpeed = 16f;        // hold Shift for full throttle (x1.3)
    public float rideAccel = 9f;
    public float rideTurnSpeed = 3.5f;
    public Transform[] wheels;           // spun while riding
    Vector3 rideVelocity;
    float lean;
    public float Speed { get { return riding ? rideVelocity.magnitude : lastSpeed; } }
    float lastSpeed;

    CharacterController cc;
    float verticalSpeed;
    float walkCycle;
    float moveBlend;      // 0 = standing, 1 = walking / running (smoothed)
    float runBlend;       // 0 = walking, 1 = running (smoothed)
    Transform hipL, hipR, shoulderL, shoulderR;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        Vector2 input = Vector2.zero;
        bool run = false;

        if (canMove && kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
            run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        }

        Vector3 forward = Vector3.forward, right = Vector3.right;
        if (cameraTransform != null)
        {
            forward = cameraTransform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            right = new Vector3(forward.z, 0f, -forward.x);
        }

        Vector3 move = forward * input.y + right * input.x;
        if (move.sqrMagnitude > 1f) move.Normalize();

        if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;

        if (riding)
        {
            RideUpdate(move, run);
            return;
        }

        Vector3 velocity = move * (run ? runSpeed : walkSpeed);
        lastSpeed = velocity.magnitude;
        velocity.y = verticalSpeed;
        cc.Move(velocity * Time.deltaTime);

        bool moving = move.sqrMagnitude > 0.01f;
        if (moving)
        {
            Quaternion target = Quaternion.LookRotation(move);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
        }
        Animate(moving, run && moving);
    }

    // Scooter: speeds up and slows down smoothly, turns more slowly, leans into corners
    void RideUpdate(Vector3 move, bool throttle)
    {
        float dt = Time.deltaTime;
        Vector3 wanted = move * rideSpeed * (throttle ? 1.3f : 1f);
        float rate = wanted.sqrMagnitude > 0.01f ? rideAccel : rideAccel * 1.4f;   // braking is a bit stronger
        rideVelocity = Vector3.MoveTowards(rideVelocity, wanted, rate * dt);

        float yawBefore = transform.eulerAngles.y;
        if (rideVelocity.sqrMagnitude > 0.2f)
        {
            Quaternion target = Quaternion.LookRotation(rideVelocity.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, rideTurnSpeed * dt);
            // only move the way the scooter is facing (it can't slide sideways)
            rideVelocity = transform.forward * Vector3.Dot(rideVelocity, transform.forward);
        }
        float turnRate = dt > 0f ? Mathf.DeltaAngle(yawBefore, transform.eulerAngles.y) / dt : 0f;

        Vector3 v = rideVelocity;
        v.y = verticalSpeed;
        CollisionFlags flags = cc.Move(v * dt);
        if ((flags & CollisionFlags.Sides) != 0) rideVelocity *= 0.5f;   // bumped into something

        float speed = rideVelocity.magnitude;
        lean = Mathf.Lerp(lean, Mathf.Clamp(-turnRate * speed * 0.012f, -18f, 18f), 1f - Mathf.Exp(-6f * dt));

        if (wheels != null)
            foreach (var w in wheels)
                if (w != null) w.Rotate(Vector3.right, speed / 0.24f * Mathf.Rad2Deg * dt, Space.Self);

        RidePose();
    }

    void RidePose()
    {
        if (visual == null) return;
        FindLimbs();
        moveBlend = 0f;
        walkCycle = 0f;
        // sitting: thighs forward, arms reaching for the handlebar
        if (hipL != null) hipL.localRotation = Quaternion.Euler(-78f, 0f, 6f);
        if (hipR != null) hipR.localRotation = Quaternion.Euler(-78f, 0f, -6f);
        if (shoulderL != null) shoulderL.localRotation = Quaternion.Euler(-62f, 0f, 10f);
        if (shoulderR != null) shoulderR.localRotation = Quaternion.Euler(-62f, 0f, -10f);
        visual.localPosition = new Vector3(0f, -0.12f, -0.28f);
        visual.localRotation = Quaternion.Euler(6f, 0f, 0f);
        if (rideRoot != null) rideRoot.localRotation = Quaternion.Euler(0f, 0f, lean);
    }

    // the scooter (and rider) lean together around this transform
    Transform rideRoot;

    public void StartRiding(Transform scooterRoot, Transform[] scooterWheels)
    {
        riding = true;
        wheels = scooterWheels;
        rideVelocity = Vector3.zero;
        lean = 0f;
        rideRoot = scooterRoot;
        scooterRoot.SetParent(transform, false);
        scooterRoot.localPosition = Vector3.zero;
        scooterRoot.localRotation = Quaternion.identity;
        visual.SetParent(scooterRoot, true);
    }

    // Returns the scooter's transform so the game can park it where the player got off
    public Transform StopRiding()
    {
        riding = false;
        rideVelocity = Vector3.zero;
        var scooter = rideRoot;
        rideRoot = null;
        wheels = null;
        visual.SetParent(transform, false);
        visual.localPosition = Vector3.zero;
        visual.localRotation = Quaternion.identity;
        return scooter;
    }

    // Walk cycle: legs swing from the hips, arms swing the other way, a small bob on every step,
    // a slight forward lean when running. Everything eases back to a neutral pose when you stop.
    void Animate(bool moving, bool running)
    {
        if (visual == null) return;
        FindLimbs();

        float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
        moveBlend = Mathf.Lerp(moveBlend, moving ? 1f : 0f, k);
        runBlend = Mathf.Lerp(runBlend, running ? 1f : 0f, k);

        if (moving) walkCycle += Time.deltaTime * Mathf.Lerp(9f, 13f, runBlend);
        else if (moveBlend < 0.02f) walkCycle = 0f;

        float legAmp = Mathf.Lerp(30f, 45f, runBlend) * moveBlend;
        float armAmp = Mathf.Lerp(24f, 50f, runBlend) * moveBlend;
        float swing = Mathf.Sin(walkCycle);

        if (hipL != null) hipL.localRotation = Quaternion.Euler(swing * legAmp, 0f, 0f);
        if (hipR != null) hipR.localRotation = Quaternion.Euler(-swing * legAmp, 0f, 0f);
        // arms bend a bit forward when running
        float armBase = -12f * runBlend * moveBlend;
        if (shoulderL != null) shoulderL.localRotation = Quaternion.Euler(armBase - swing * armAmp, 0f, 0f);
        if (shoulderR != null) shoulderR.localRotation = Quaternion.Euler(armBase + swing * armAmp, 0f, 0f);

        float bob = Mathf.Abs(Mathf.Cos(walkCycle)) * Mathf.Lerp(0.035f, 0.07f, runBlend) * moveBlend;
        visual.localPosition = new Vector3(0f, bob, 0f);
        visual.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 9f, runBlend) * moveBlend, 0f, swing * 2f * moveBlend);
    }

    // the figure can be rebuilt (appearance changes), so look the joints up again when needed
    void FindLimbs()
    {
        if (hipL != null && hipL.gameObject.activeInHierarchy) return;
        var avatar = visual.Find("Avatar");
        if (avatar == null) { hipL = hipR = shoulderL = shoulderR = null; return; }
        hipL = avatar.Find("HipL");
        hipR = avatar.Find("HipR");
        shoulderL = avatar.Find("ShoulderL");
        shoulderR = avatar.Find("ShoulderR");
    }

    public void Teleport(Vector3 position, float yaw)
    {
        cc.enabled = false;
        transform.position = position;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        verticalSpeed = 0f;
        cc.enabled = true;
    }
}

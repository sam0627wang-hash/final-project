using UnityEngine;
using UnityEngine.InputSystem;

// Third-person movement: WASD / arrow keys to walk (relative to the camera), Shift to run.
// On the scooter: W throttle, S brake/reverse, A/D steer, Shift full throttle, Space hard brake.
[RequireComponent(typeof(CharacterController))]
public class PlayerController3D : MonoBehaviour
{
    public float walkSpeed = 1.6f;  // a real walking pace (people walk about 1.3-1.6 m/s), same as the students on campus
    public float runSpeed = 4.8f;   // Shift: a proper run
    public float turnSpeed = 12f;
    public float gravity = -20f;
    public bool canMove = true;
    public Transform cameraTransform;
    public Transform visual;   // the body, bobs a little while walking

    [Header("Scooter")]
    // Vehicle-style controls: W = throttle, S = brake (then slow reverse), A / D = steer,
    // Shift = full throttle, Space = hard brake. Steering is relative to the scooter, not the camera.
    public bool riding;
    public float rideSpeed = 16f;        // top speed; hold Shift for full throttle (x1.3)
    public float rideAccel = 8f;         // m/s^2 when holding W
    public float rideBrake = 20f;        // m/s^2 when holding S (or Space) while moving forward
    public float rideCoastDrag = 3f;     // slows down by itself when you let go of W
    public float rideReverseSpeed = 3.5f;
    public float rideMaxTurn = 110f;     // degrees per second at low/medium speed
    public float grip = 1f;              // 1 = dry road; lower on wet roads (slower steering and braking)
    public Transform[] wheels;           // spun while riding
    float rideSpeedNow;                  // signed: + forward, - reverse
    float steerSmooth;
    float lean;
    public float Speed { get { return riding ? Mathf.Abs(rideSpeedNow) : lastSpeed; } }
    float lastSpeed;

    CharacterController cc;
    float verticalSpeed;
    float walkCycle;
    float moveBlend;      // 0 = standing, 1 = walking / running (smoothed)
    float runBlend;       // 0 = walking, 1 = running (smoothed)
    float animSpeed;      // smoothed ground speed for the humanoid rig
    Transform animatedAvatar;
    CampusAvatarRig avatarRig;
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
            bool brake = canMove && kb != null && kb.spaceKey.isPressed;
            RideUpdate(input, run, brake);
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

    // Scooter: W throttle, S brake / reverse, A-D steer the handlebar. The scooter only ever moves
    // the way it is facing, turns faster at low speed and a bit wider at top speed, and leans into corners.
    void RideUpdate(Vector2 input, bool fullThrottle, bool handBrake)
    {
        float dt = Time.deltaTime;
        float top = rideSpeed * (fullThrottle ? 1.3f : 1f);

        // --- speed ---
        float brake = rideBrake * Mathf.Lerp(0.55f, 1f, grip);   // wet roads: longer braking distance
        if (handBrake)
            rideSpeedNow = Mathf.MoveTowards(rideSpeedNow, 0f, brake * 1.3f * dt);
        else if (input.y > 0.1f)
        {
            // throttle: if rolling backwards, brake first
            float a = rideSpeedNow < 0f ? brake : rideAccel;
            rideSpeedNow = Mathf.MoveTowards(rideSpeedNow, top, a * dt);
        }
        else if (input.y < -0.1f)
        {
            // brake while going forward, then creep backwards
            if (rideSpeedNow > 0.3f) rideSpeedNow = Mathf.MoveTowards(rideSpeedNow, 0f, brake * dt);
            else rideSpeedNow = Mathf.MoveTowards(rideSpeedNow, -rideReverseSpeed, 4f * dt);
        }
        else
            rideSpeedNow = Mathf.MoveTowards(rideSpeedNow, 0f, rideCoastDrag * dt);

        // --- steering (relative to the scooter) ---
        steerSmooth = Mathf.MoveTowards(steerSmooth, input.x, 6f * dt);      // handlebar doesn't snap
        float abs = Mathf.Abs(rideSpeedNow);
        float lowSpeedGrip = Mathf.Clamp01(abs / 2.5f);                       // can't turn while standing still
        float highSpeedDamp = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(abs / (rideSpeed * 1.3f)));
        float turnRate = steerSmooth * rideMaxTurn * Mathf.Lerp(0.7f, 1f, grip) * lowSpeedGrip * highSpeedDamp * Mathf.Sign(rideSpeedNow == 0f ? 1f : rideSpeedNow);
        transform.Rotate(0f, turnRate * dt, 0f, Space.World);

        // --- move ---
        Vector3 v = transform.forward * rideSpeedNow;
        v.y = verticalSpeed;
        CollisionFlags flags = cc.Move(v * dt);
        if ((flags & CollisionFlags.Sides) != 0) rideSpeedNow *= 0.5f;   // bumped into something

        lean = Mathf.Lerp(lean, Mathf.Clamp(-turnRate * abs * 0.012f, -18f, 18f), 1f - Mathf.Exp(-6f * dt));

        if (wheels != null)
            foreach (var w in wheels)
                if (w != null) w.Rotate(Vector3.right, rideSpeedNow / 0.24f * Mathf.Rad2Deg * dt, Space.Self);

        RidePose();
    }

    void RidePose()
    {
        if (visual == null) return;
        FindLimbs();
        moveBlend = 0f;
        walkCycle = 0f;
        if (avatarRig != null)
            avatarRig.SetRiding(rideRoot);
        else
        {
            if (hipL != null) hipL.localRotation = Quaternion.Euler(-78f, 0f, 6f);
            if (hipR != null) hipR.localRotation = Quaternion.Euler(-78f, 0f, -6f);
            if (shoulderL != null) shoulderL.localRotation = Quaternion.Euler(-62f, 0f, 10f);
            if (shoulderR != null) shoulderR.localRotation = Quaternion.Euler(-62f, 0f, -10f);
        }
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
        rideSpeedNow = 0f;
        steerSmooth = 0f;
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
        rideSpeedNow = 0f;
        var scooter = rideRoot;
        rideRoot = null;
        wheels = null;
        visual.SetParent(transform, false);
        visual.localPosition = Vector3.zero;
        visual.localRotation = Quaternion.identity;
        if (avatarRig != null) avatarRig.SetLocomotion(0f, 0f);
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

        if (avatarRig != null)
        {
            // speed up and slow down the step cadence with the actual movement speed
            animSpeed = Mathf.Lerp(animSpeed, moving ? lastSpeed : 0f, k);
            // the full run cycle (keeps its bounce and rhythm); the rig shortens its stride and straightens
            // the upper body so it reads as a jog rather than a sprint
            avatarRig.Locomote(moveBlend, Mathf.Max(animSpeed, moveBlend * 1.2f), runBlend);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            return;
        }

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
        if (animatedAvatar != null && animatedAvatar.gameObject.activeInHierarchy) return;
        var avatar = animatedAvatar = visual.Find("Avatar");
        avatarRig = avatar != null ? avatar.GetComponent<CampusAvatarRig>() : null;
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

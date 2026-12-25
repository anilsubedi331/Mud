using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Animates the guest from its movement, with no animation clips. Each planted foot stays put
/// on the ground while the body passes over it, and the knees bend to reach. On top of that the
/// arms swing, the body leans into turns, squashes on landing, and breathes when idle.
/// </summary>
public class GuestAnimator : MonoBehaviour
{
    [Serializable]
    struct Side
    {
        public Transform thigh, shin, foot, arm, forearm;
    }

    [Header("Skeleton")]
    [SerializeField] Transform model;
    [SerializeField] Transform hips;
    [SerializeField] Transform spine;
    [SerializeField] Transform head;
    [SerializeField] GameObject eyes;
    [SerializeField] GameObject eyelids;
    [SerializeField] Side left;
    [SerializeField] Side right;

    [Header("Steps (slowest to fastest)")]
    [Tooltip("How far in front of and behind the hips a foot is on the ground, in metres.")]
    [SerializeField] Vector2 reach = new(0.12f, 0.28f);
    [Tooltip("Share of each stride that a foot spends on the ground. Under half means running.")]
    [SerializeField] Vector2 groundTime = new(0.6f, 0.25f);
    [Tooltip("How high a foot lifts as it swings forward, in metres.")]
    [SerializeField] Vector2 footLift = new(0.08f, 0.27f);
    [SerializeField] Vector2 armSwing = new(22f, 58f);
    [SerializeField] float bounce = 0.045f;

    [Header("Body")]
    [SerializeField] float runLean = 12f;
    [SerializeField] float accelerationLean = 0.35f;
    [SerializeField] float turnLean = 0.03f;
    [SerializeField] float jumpStretch = 2.4f;
    [SerializeField] float landingSquash = 0.28f;

    const float ThrowTime = 0.32f;
    const float FullTurn = 2f * Mathf.PI;
    const float CheerBeat = 13f;

    CharacterMotor motor;
    MudHands hands;
    Guest guest;
    Vector3 hipsRest;
    float footRestWidth, ankleRest;
    float thighLength, shinLength;
    float phase;
    float moving;
    float airborne;
    float stooped;
    float windup;
    float cheering;
    float throwAge = ThrowTime;
    Vector2 travel = Vector2.up;
    float crouched;
    float squash, squashVelocity;
    Vector3 lastVelocity;
    float lastYaw;
    Vector2 lean;
    float headYaw;
    float nextBlink;

    /// <summary>Raised each time a foot comes down on the ground.</summary>
    public event Action Stepped;

    void Awake()
    {
        motor = GetComponent<CharacterMotor>();
        hands = GetComponent<MudHands>();
        guest = GetComponent<Guest>();
        hipsRest = hips.localPosition;
        Vector3 ankle = model.InverseTransformPoint(right.foot.position);
        footRestWidth = ankle.x;
        ankleRest = ankle.y;
        thighLength = right.shin.localPosition.magnitude;
        shinLength = right.foot.localPosition.magnitude;
        lastYaw = transform.eulerAngles.y;
        nextBlink = Time.time + 2f;
    }

    void OnEnable()
    {
        motor.Jumped += OnJumped;
        motor.Landed += OnLanded;
        motor.Shoved += OnShoved;
        hands.Threw += OnThrew;
    }

    void OnDisable()
    {
        motor.Jumped -= OnJumped;
        motor.Landed -= OnLanded;
        motor.Shoved -= OnShoved;
        hands.Threw -= OnThrew;
    }

    void OnJumped() => squashVelocity += jumpStretch;
    void OnLanded(float speed) => squashVelocity -= Mathf.Clamp(speed, 0f, 16f) * landingSquash;

    void OnShoved() => squashVelocity -= 2.4f;
    void OnThrew() => throwAge = 0f;

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 velocity = motor.HorizontalVelocity;
        float speed = velocity.magnitude;
        float pace = Mathf.Pow(Mathf.Clamp01(speed / motor.SprintSpeed), 0.65f);
        float stepReach = Mathf.Lerp(reach.x, reach.y, pace);
        float planted = Mathf.Lerp(groundTime.x, groundTime.y, pace);

        // A planted foot travels from +reach to -reach while the body covers the same distance,
        // so this stride length is what stops the feet from sliding.
        float strideLength = 2f * stepReach / planted;
        float nextPhase = phase + speed * dt / strideLength;

        // One foot comes down at the start of each stride and the other halfway through.
        bool stepped = Mathf.Floor(nextPhase * 2f) > Mathf.Floor(phase * 2f);
        phase = Mathf.Repeat(nextPhase, 1f);
        if (stepped && motor.Grounded && speed > 0.8f) Stepped?.Invoke();

        moving = Damp(moving, Mathf.Clamp01(speed / 1.2f), 16f, dt);
        airborne = Damp(airborne, motor.Grounded ? 0f : 1f, 16f, dt);
        crouched = motor.CrouchAmount;
        stooped = Damp(stooped, hands.IsScooping ? 1f : 0f, 14f, dt);
        windup = Damp(windup, hands.IsCharging ? 1f : 0f, hands.IsCharging ? 16f : 30f, dt);
        cheering = Damp(cheering, guest.IsCheering ? 1f : 0f, 10f, dt);
        throwAge = Mathf.Min(throwAge + dt, ThrowTime);

        // Steps go the way the body travels, which can be sideways or backwards while aiming.
        if (speed > 0.3f)
        {
            Vector3 local = transform.InverseTransformDirection(velocity / speed);
            travel = Vector2.Lerp(travel, new Vector2(local.x, local.z), 1f - Mathf.Exp(-22f * dt));
        }

        PoseBody(velocity, pace, stepReach, planted, dt);
        PoseLeg(left, -1f, phase, stepReach, planted, pace);
        PoseLeg(right, 1f, Mathf.Repeat(phase + 0.5f, 1f), stepReach, planted, pace);
        PoseArm(left, -1f, Mathf.Cos(phase * FullTurn), pace);
        PoseArm(right, 1f, -Mathf.Cos(phase * FullTurn), pace);
        PoseHead(dt);
    }

    void PoseBody(Vector3 velocity, float pace, float stepReach, float planted, float dt)
    {
        Vector3 acceleration = transform.InverseTransformDirection((velocity - lastVelocity) / dt);
        float yaw = transform.eulerAngles.y;
        float turnRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastVelocity = velocity;
        lastYaw = yaw;

        var target = new Vector2(
            pace * moving * runLean * travel.y + Mathf.Clamp(acceleration.z * accelerationLean, -9f, 9f),
            Mathf.Clamp(-turnRate * turnLean, -12f, 12f) * moving - travel.x * pace * moving * 8f);
        lean = Vector2.Lerp(lean, target, 1f - Mathf.Exp(-10f * dt));

        squashVelocity += (-squash * 340f - squashVelocity * 17f) * dt;
        squash = Mathf.Clamp(squash + squashVelocity * dt, -0.3f, 0.25f);
        model.localScale = new Vector3(1f - squash * 0.5f, 1f + squash, 1f - squash * 0.5f);

        float onFoot = moving * (1f - airborne);
        float twist = Mathf.Cos(phase * FullTurn) * onFoot * travel.y;
        float followThrough = Mathf.Sin(throwAge / ThrowTime * Mathf.PI);
        float shoulders = windup * 32f - followThrough * 34f;
        float breath = Mathf.Sin(Time.time * 2.4f);
        float sway = Mathf.Sin(Time.time * 1.1f) * (1f - moving);

        // Sink far enough for the legs to reach their full stride, dip as each foot takes the
        // weight, and rise between steps.
        float legLength = thighLength + shinLength;
        float sink = legLength - Mathf.Sqrt(legLength * legLength - stepReach * stepReach);
        float rise = -Mathf.Cos((phase - planted * 0.5f) * 2f * FullTurn) * bounce * pace;
        hips.localPosition = hipsRest + Vector3.up * ((rise - sink) * onFoot - 0.012f - stooped * 0.17f - crouched * 0.24f * (1f - stooped)
            - cheering * (0.05f + 0.045f * Mathf.Sin(Time.time * CheerBeat)));

        hips.localRotation = Quaternion.Euler(lean.x * 0.4f + stooped * 14f, twist * 9f, lean.y * 0.5f);
        spine.localRotation = Quaternion.Euler(
            lean.x * 0.6f + breath * 0.8f * (1f - moving) + stooped * 44f + crouched * 26f * (1f - stooped) - windup * 9f + followThrough * 16f,
            twist * -19f + shoulders,
            lean.y * 0.5f + sway * 1.2f + cheering * 7f * Mathf.Sin(Time.time * CheerBeat * 0.5f));
        spine.localScale = new Vector3(1f + breath * 0.008f, 1f + breath * 0.012f, 1f + breath * 0.016f);
    }

    void PoseLeg(Side side, float sign, float stride, float stepReach, float planted, float pace)
    {
        float forward, up = 0f, toeDown = 0f;
        if (stride < planted)
        {
            forward = Mathf.Lerp(stepReach, -stepReach, stride / planted);
        }
        else
        {
            // Swing: peel off behind, tuck up, and reach forward for the next step.
            float swing = (stride - planted) / (1f - planted);
            float arc = Mathf.Sin(Mathf.Pow(swing, 0.75f) * Mathf.PI);
            forward = Mathf.Lerp(-stepReach, stepReach, Mathf.SmoothStep(0f, 1f, swing)) - arc * 0.1f * pace;
            up = arc * Mathf.Lerp(footLift.x, footLift.y, pace);
            toeDown = arc * Mathf.Lerp(65f, -10f, swing) * pace;
        }

        // In the air one knee tucks up and the other leg trails.
        bool leading = sign < 0f;
        var step = new Vector3(travel.x * forward, up, travel.y * forward) * moving;
        step = Vector3.Lerp(step, leading ? new Vector3(0f, 0.27f, 0.16f) : new Vector3(0f, 0.1f, -0.15f), airborne);
        toeDown = Mathf.Lerp(toeDown * moving, leading ? 12f : 48f, airborne);

        Vector3 ankle = model.TransformPoint(new Vector3(sign * footRestWidth, ankleRest, 0f) + step);
        ReachWithLeg(side, ankle);
        side.foot.rotation = model.rotation * Quaternion.Euler(toeDown, 0f, 0f);
    }

    /// <summary>Bends the hip and knee so that the ankle ends up at a world-space point.</summary>
    void ReachWithLeg(Side side, Vector3 ankle)
    {
        Vector3 toAnkle = hips.InverseTransformPoint(ankle) - side.thigh.localPosition;
        float a = thighLength, b = shinLength;
        float distance = Mathf.Clamp(toAnkle.magnitude, 0.12f, a + b - 0.001f);

        float hipAngle = Mathf.Acos((a * a + distance * distance - b * b) / (2f * a * distance)) * Mathf.Rad2Deg;
        float kneeAngle = 180f - Mathf.Acos((a * a + b * b - distance * distance) / (2f * a * b)) * Mathf.Rad2Deg;

        side.thigh.localRotation = Quaternion.FromToRotation(Vector3.down, toAnkle) * Quaternion.Euler(-hipAngle, 0f, 0f);
        side.shin.localRotation = Quaternion.Euler(kneeAngle, 0f, 0f);
    }

    void PoseArm(Side side, float sign, float swing, float pace)
    {
        // A positive x rotation swings the arm backwards, opposite to the leg on the same side.
        float arm = swing * Mathf.Lerp(armSwing.x, armSwing.y, pace) * moving * travel.y;
        float elbow = -Mathf.Lerp(14f, Mathf.Lerp(25f, 88f, pace), moving);
        float outwards = Mathf.Lerp(11f, 14f, moving);

        // In the air the arms fly out for balance.
        arm = Mathf.Lerp(arm, sign < 0f ? 12f : -28f, airborne);
        elbow = Mathf.Lerp(elbow, -26f, airborne);
        outwards = Mathf.Lerp(outwards, 80f, airborne);

        // Both hands dig when scooping.
        float dig = Mathf.Sin(Time.time * 15f + (sign < 0f ? 0f : 1.6f)) * 16f;
        arm = Mathf.Lerp(arm, -34f + dig, stooped);
        elbow = Mathf.Lerp(elbow, -16f, stooped);
        outwards = Mathf.Lerp(outwards, 5f, stooped);

        if (sign > 0f)
            PoseThrowingArm(ref arm, ref elbow, ref outwards);

        // Both fists pump in the air to celebrate.
        float pump = Mathf.Sin(Time.time * CheerBeat);
        arm = Mathf.Lerp(arm, -172f, cheering);
        elbow = Mathf.Lerp(elbow, -24f - pump * 20f, cheering);
        outwards = Mathf.Lerp(outwards, 34f + pump * 5f, cheering);

        side.arm.localRotation = Quaternion.Euler(arm, 0f, sign * outwards);
        side.forearm.localRotation = Quaternion.Euler(elbow, 0f, 0f);
    }

    void PoseThrowingArm(ref float arm, ref float elbow, ref float outwards)
    {
        if (hands.Handfuls > 0)
        {
            // Carry the mud out in front, well away from the shirt.
            float carry = 0.75f * (1f - stooped);
            arm = Mathf.Lerp(arm, -28f, carry);
            elbow = Mathf.Lerp(elbow, -62f, carry);
            outwards = Mathf.Lerp(outwards, 16f, carry);
        }

        // Wind up with the hand behind the head, trembling as the throw reaches full power.
        float tremble = Mathf.Sin(Time.time * 45f) * 3f * hands.ChargeAmount;
        arm = Mathf.Lerp(arm, -158f + tremble, windup);
        elbow = Mathf.Lerp(elbow, -80f, windup);
        outwards = Mathf.Lerp(outwards, 24f, windup);

        // Whip forwards and down, then settle back into whatever the arm was doing.
        float t = throwAge / ThrowTime;
        float whip = 1f - (1f - t) * (1f - t);
        float hold = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, t));
        arm = Mathf.Lerp(arm, Mathf.Lerp(-158f, -28f, whip), hold);
        elbow = Mathf.Lerp(elbow, Mathf.Lerp(-80f, -6f, whip), hold);
        outwards = Mathf.Lerp(outwards, 12f, hold);
    }

    void PoseHead(float dt)
    {
        float target = hands.IsCharging ? 0f : motor.MoveInput.sqrMagnitude > 0.01f
            ? Mathf.Clamp(Vector3.SignedAngle(transform.forward, motor.MoveInput, Vector3.up), -50f, 50f)
            : (Mathf.PerlinNoise1D(Time.time * 0.35f) - 0.5f) * 60f;
        headYaw = Damp(headYaw, target, 7f, dt);

        // Cancel most of the body's lean so the face stays up.
        head.localRotation = Quaternion.Euler(-lean.x * 0.75f - squash * 40f - stooped * 26f - crouched * 20f, headYaw - windup * 32f, -lean.y * 0.6f);

        // Eyes close for a blink, and squeeze shut with joy when cheering.
        if (Time.time > nextBlink + 0.12f)
            nextBlink = Time.time + Random.Range(1.6f, 4.5f);
        bool closed = Time.time > nextBlink || cheering > 0.5f;
        if (eyelids.activeSelf != closed)
        {
            eyelids.SetActive(closed);
            eyes.SetActive(!closed);
        }
    }

    static float Damp(float from, float to, float rate, float dt) =>
        Mathf.Lerp(from, to, 1f - Mathf.Exp(-rate * dt));
}

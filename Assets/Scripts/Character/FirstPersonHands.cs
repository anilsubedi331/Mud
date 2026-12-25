using System;
using UnityEngine;

/// <summary>
/// The arms the player sees in front of them. Each hand moves between poses, the elbows bend to
/// follow, and everything sways with walking and turning. The sleeves show the same mud as the
/// player's real shirt.
/// </summary>
[DefaultExecutionOrder(20)]
public class FirstPersonHands : MonoBehaviour
{
    [Serializable]
    struct Arm
    {
        public Transform upper, forearm, hand, fingers, tips, thumb;
    }

    /// <summary>Where a hand is and how it is held, seen from the eyes. Written for the right hand and mirrored for the left.</summary>
    struct Pose
    {
        public Vector3 Wrist;
        /// <summary>The way the fingers point.</summary>
        public Vector3 Pointing;
        /// <summary>The way the palm faces.</summary>
        public Vector3 Palm;
        public float Curl, TipCurl, Thumb;

        public Pose(Vector3 wrist, Vector3 pointing, Vector3 palm, float curl, float tipCurl, float thumb)
        {
            Wrist = wrist;
            Pointing = pointing.normalized;
            Palm = palm.normalized;
            Curl = curl;
            TipCurl = tipCurl;
            Thumb = thumb;
        }

        public static Pose Lerp(Pose a, Pose b, float t) => new(
            Vector3.LerpUnclamped(a.Wrist, b.Wrist, t),
            Vector3.Slerp(a.Pointing, b.Pointing, t),
            Vector3.Slerp(a.Palm, b.Palm, t),
            Mathf.Lerp(a.Curl, b.Curl, t), Mathf.Lerp(a.TipCurl, b.TipCurl, t), Mathf.Lerp(a.Thumb, b.Thumb, t));
    }

    static readonly Pose Relaxed = new(new(0.25f, -0.215f, 0.54f), new(-0.3f, 0.12f, 1f), new(-1f, -0.35f, 0.1f), 34f, 38f, 12f);
    static readonly Pose Carry = new(new(0.235f, -0.165f, 0.55f), new(-0.5f, 0.28f, 1f), new(-0.35f, 1f, 0.05f), 40f, 42f, 20f);
    static readonly Pose Windup = new(new(0.34f, -0.1f, 0.5f), new(0.05f, 1f, -0.25f), new(-0.35f, 0.2f, 1f), 42f, 42f, 20f);
    static readonly Pose Release = new(new(0.13f, -0.05f, 0.62f), new(-0.2f, 0.35f, 1f), new(-0.3f, -1f, 0.2f), 6f, 6f, 0f);
    static readonly Pose FollowThrough = new(new(-0.03f, -0.29f, 0.55f), new(-0.55f, -0.55f, 0.8f), new(-0.5f, -0.6f, -0.6f), 22f, 22f, 8f);
    static readonly Pose Below = new(new(0.27f, -0.6f, 0.42f), new(-0.2f, -0.2f, 1f), new(-0.6f, 0.8f, 0f), 40f, 40f, 15f);
    static readonly Pose Steady = new(new(0.23f, -0.19f, 0.56f), new(-0.35f, 0.42f, 1f), new(-0.35f, -0.9f, 0.3f), 10f, 14f, 0f);
    static readonly Pose Dig = new(new(0.13f, -0.29f, 0.53f), new(-0.3f, -0.75f, 0.7f), new(-0.45f, 0.5f, 0.6f), 36f, 34f, 10f);
    static readonly Pose Lift = new(new(0.125f, -0.22f, 0.54f), new(-0.45f, 0.1f, 1f), new(-0.35f, 1f, 0f), 34f, 34f, 14f);

    const float ThrowTime = 0.3f;
    const float Reach = 0.33f;

    [SerializeField] Guest player;
    [SerializeField] PlayerView view;
    [SerializeField] SkinnedMeshRenderer skin;
    [SerializeField] Renderer mud;
    [SerializeField] Arm left;
    [SerializeField] Arm right;
    [Tooltip("Field of view the arms are drawn with, so they keep their shape however wide the world is.")]
    [SerializeField] float armsView = 54f;
    [Tooltip("Half the size of a full handful, in metres.")]
    [SerializeField] Vector2 mudSize = new(0.036f, 0.052f);

    static readonly int InHandId = Shader.PropertyToID("_InHand");

    Camera eye;
    MaterialPropertyBlock block;
    float upperLength, foreLength;
    float holding, winding, scooping, sprinting;
    float throwAge = ThrowTime;
    Vector2 sway;
    float lastYaw, lastPitch;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        upperLength = right.forearm.localPosition.magnitude;
        foreLength = right.hand.localPosition.magnitude;
        player.Dirt.AlsoShowOn(skin);
    }

    void OnEnable()
    {
        player.Hands.Threw += OnThrew;
        throwAge = ThrowTime;
        holding = winding = scooping = sprinting = 0f;
        lastYaw = view.Yaw;
        lastPitch = view.transform.eulerAngles.x;
    }

    void OnDisable() => player.Hands.Threw -= OnThrew;

    void OnThrew() => throwAge = 0f;

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        MudHands hands = player.Hands;
        throwAge += dt;
        holding = Damp(holding, hands.IsReady ? 1f : 0f, 13f, dt);
        winding = Damp(winding, hands.IsCharging ? 1f : 0f, 26f, dt);
        scooping = Damp(scooping, hands.IsScooping ? 1f : 0f, 16f, dt);
        bool fast = player.Motor.Grounded && player.Motor.HorizontalVelocity.magnitude > player.Motor.WalkSpeed * 1.08f;
        sprinting = Damp(sprinting, fast ? 1f : 0f, 9f, dt);

        Sway(dt);
        PoseArm(right, 1f, RightPose(hands));
        PoseArm(left, -1f, LeftPose(hands));
        ShowMud(hands);
        KeepShape();
    }

    /// <summary>Drags the arms a little behind the view, and swings them in time with each step.</summary>
    void Sway(float dt)
    {
        float pitch = view.transform.eulerAngles.x;
        var turned = new Vector2(Mathf.DeltaAngle(lastYaw, view.Yaw), Mathf.DeltaAngle(lastPitch, pitch)) / dt;
        lastYaw = view.Yaw;
        lastPitch = pitch;
        sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(turned * 0.012f, 5f), 1f - Mathf.Exp(-12f * dt));

        float step = view.Stride * Mathf.PI, size = view.Moving * (1f + sprinting);
        float breath = Mathf.Sin(Time.time * 1.9f) * 0.0025f;
        float rise = Mathf.Clamp(-player.Motor.Velocity.y * 0.004f, -0.03f, 0.03f) * (player.Motor.Grounded ? 0f : 1f);
        transform.localPosition = new Vector3(Mathf.Sin(step) * 0.007f * size, breath + rise - Mathf.Abs(Mathf.Cos(step)) * 0.008f * size, 0f);
        transform.localRotation = Quaternion.Euler(-sway.y, -sway.x, -sway.x * 0.6f);
    }

    // ---------------------------------------------------------------- Poses

    Pose RightPose(MudHands hands)
    {
        Pose pose = Pose.Lerp(Relaxed, Carry, holding);
        // An empty hand goes down for the next handful before coming back up with it.
        if (hands.Handfuls > 0 && !hands.IsReady) pose = Below;
        pose = Run(pose, 1f);
        pose = Pose.Lerp(pose, Scooping(0f), scooping);

        Pose back = Windup;
        back.Wrist += new Vector3(0.012f, 0.012f, -0.03f) * hands.ChargeAmount
            + Vector3.one * (Mathf.Sin(Time.time * 47f) * 0.0022f * hands.ChargeAmount);
        pose = Pose.Lerp(pose, back, winding);

        if (throwAge >= ThrowTime) return pose;
        float t = throwAge / ThrowTime;
        Pose thrown = t < 0.3f
            ? Pose.Lerp(back, Release, Mathf.SmoothStep(0f, 1f, t / 0.3f))
            : Pose.Lerp(Release, FollowThrough, Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.45f));
        return Pose.Lerp(thrown, pose, Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f));
    }

    Pose LeftPose(MudHands hands)
    {
        Pose rest = Relaxed;
        rest.Wrist += new Vector3(0.03f, -0.03f, 0f) * holding;
        Pose pose = Run(rest, -1f);
        pose = Pose.Lerp(pose, Scooping(1.7f), scooping);
        // The empty hand points at the target.
        return Pose.Lerp(pose, Steady, winding * Mathf.Clamp01(hands.ChargeAmount * 5f));
    }

    Pose Run(Pose pose, float side)
    {
        float swing = Mathf.Sin(view.Stride * Mathf.PI) * side;
        pose.Wrist += new Vector3(-0.03f * swing, 0.035f * swing - 0.02f, 0.06f * swing) * sprinting;
        return pose;
    }

    static Pose Scooping(float delay)
    {
        float beat = Mathf.Sin(Time.time * 15f + delay) * 0.5f + 0.5f;
        return Pose.Lerp(Dig, Lift, beat);
    }

    // ---------------------------------------------------------------- Bones

    void PoseArm(Arm arm, float side, Pose pose)
    {
        Vector3 Mirror(Vector3 v) => new(v.x * side, v.y, v.z);
        Vector3 wrist = Mirror(pose.Wrist);
        Vector3 pointing = Mirror(pose.Pointing), palm = Mirror(pose.Palm);

        // The shoulder leans in when the hand has to reach further than the arm is long.
        var shoulder = new Vector3(0.42f * side, -0.38f, 0.2f);
        Vector3 reach = wrist - shoulder;
        if (reach.magnitude > Reach) shoulder = wrist - reach.normalized * Reach;
        reach = wrist - shoulder;

        // Bend the elbow outwards and down.
        float length = reach.magnitude;
        float along = (upperLength * upperLength - foreLength * foreLength + length * length) / (2f * length);
        float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 outwards = Vector3.ProjectOnPlane(new Vector3(1f * side, -0.7f, -0.2f), reach).normalized;
        Vector3 elbow = shoulder + reach / length * along + outwards * bend;

        Vector3 fromPalm = -palm * side;
        arm.upper.localPosition = shoulder;
        arm.upper.rotation = Rotate(elbow - shoulder, fromPalm);
        // The forearm takes most of the wrist's twist, as real ones do.
        arm.forearm.rotation = Rotate(wrist - elbow, fromPalm);
        arm.hand.rotation = Rotate(pointing, fromPalm);
        arm.fingers.localRotation = Quaternion.Euler(0f, 0f, -pose.Curl * side);
        arm.tips.localRotation = Quaternion.Euler(0f, 0f, -pose.TipCurl * side);
        arm.thumb.localRotation = Quaternion.Euler(pose.Thumb, 0f, -pose.Thumb * 0.8f * side);
    }

    /// <summary>A turn that points a limb, which hangs down at rest, along a direction in the view.</summary>
    Quaternion Rotate(Vector3 along, Vector3 sideways)
    {
        Vector3 up = -along.normalized;
        Vector3 across = Vector3.ProjectOnPlane(sideways, up);
        return transform.rotation * Quaternion.LookRotation(Vector3.Cross(across, up), up);
    }

    void ShowMud(MudHands hands)
    {
        float amount = hands.IsReady ? hands.Handfuls : hands.IsScooping ? hands.Handfuls + hands.ScoopProgress : 0f;
        if (mud.gameObject.activeSelf != amount > 0f) mud.gameObject.SetActive(amount > 0f);
        mud.transform.localScale = Vector3.one * Mathf.Lerp(mudSize.x, mudSize.y, amount / hands.MaxHandfuls);
    }

    /// <summary>Tells the arms how much to shrink or grow to undo the camera's zoom.</summary>
    void KeepShape()
    {
        if (eye == null) eye = Camera.main;
        if (eye == null) return;
        float ratio = Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(armsView * 0.5f * Mathf.Deg2Rad);
        SetInHand(skin, ratio);
        SetInHand(mud, ratio);
    }

    void SetInHand(Renderer part, float ratio)
    {
        part.GetPropertyBlock(block);
        block.SetFloat(InHandId, ratio);
        part.SetPropertyBlock(block);
    }

    static float Damp(float from, float to, float rate, float dt) =>
        Mathf.Lerp(from, to, 1f - Mathf.Exp(-rate * dt));
}

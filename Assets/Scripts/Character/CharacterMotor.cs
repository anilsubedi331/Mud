using System;
using UnityEngine;

/// <summary>
/// Moves a guest. It only knows about intentions (MoveInput, Sprint, Jump), so a player,
/// a bot or a network message can all drive the same character.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class CharacterMotor : MonoBehaviour
{
    [Header("Running")]
    [SerializeField] float walkSpeed = 4.8f;
    [SerializeField] float sprintSpeed = 7f;
    [SerializeField] float acceleration = 60f;
    [SerializeField] float braking = 60f;
    [SerializeField] float airAcceleration = 14f;
    [SerializeField] float turnSpeed = 720f;

    [Header("Jumping")]
    [SerializeField] float jumpHeight = 1.15f;
    [SerializeField] float riseGravity = 24f;
    [SerializeField] float fallGravity = 34f;
    [Tooltip("How long after leaving a ledge a jump still counts.")]
    [SerializeField] float coyoteTime = 0.1f;
    [Tooltip("How early before landing a jump press still counts.")]
    [SerializeField] float jumpBuffer = 0.12f;

    [Header("Crouching")]
    [SerializeField] float crouchedHeight = 1.15f;
    [Tooltip("Height of the eyes while crouched and while standing.")]
    [SerializeField] Vector2 eyeHeight = new(0.9f, 1.36f);
    [SerializeField] float crouchTime = 0.14f;
    [Tooltip("Share of normal speed while crouched.")]
    [SerializeField, Range(0f, 1f)] float crouchedPace = 0.5f;

    [Header("Mud")]
    [Tooltip("Speed of a completely filthy guest compared with a clean one.")]
    [SerializeField, Range(0.2f, 1f)] float filthySpeed = 0.6f;

    const float StickToGround = 6f;

    CharacterController controller;
    ClothingDirt dirt;
    float standingHeight;
    Vector3 horizontal;
    float vertical;
    float lastGroundedTime = float.NegativeInfinity;
    float lastJumpPressTime = float.NegativeInfinity;

    /// <summary>World-space direction to move in, with a length from 0 to 1.</summary>
    public Vector3 MoveInput { get; set; }
    public bool Sprint { get; set; }
    public bool Crouch { get; set; }
    /// <summary>Slows the guest down while their hands are busy. 1 is full speed and 0 is rooted to the spot.</summary>
    public float PaceLimit { get; set; } = 1f;
    /// <summary>Direction to face while moving another way, or zero to face the way they run.</summary>
    public Vector3 FaceDirection { get; set; }
    /// <summary>The compass angle to face at every moment, for someone seeing through these eyes. Overrides FaceDirection.</summary>
    public float? LookYaw { get; set; }

    /// <summary>Ignores running and jumping, for example before a round starts.</summary>
    public bool Frozen { get; set; }

    public bool Grounded { get; private set; }
    public Vector3 Velocity => horizontal + Vector3.up * vertical;
    public Vector3 HorizontalVelocity => horizontal;
    /// <summary>0 standing and 1 fully crouched.</summary>
    public float CrouchAmount { get; private set; }
    public float EyeHeight => Mathf.Lerp(eyeHeight.y, eyeHeight.x, CrouchAmount);
    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;

    public event Action Jumped;
    /// <summary>Raised on landing with the downward speed of the impact.</summary>
    public event Action<float> Landed;
    public event Action Shoved;

    public void Jump()
    {
        if (!Frozen) lastJumpPressTime = Time.time;
    }

    /// <summary>Knocks the guest sideways.</summary>
    public void Shove(Vector3 push)
    {
        horizontal += new Vector3(push.x, 0f, push.z);
        Shoved?.Invoke();
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        // The controller overwrites outside position changes unless it is switched off first.
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        horizontal = Vector3.zero;
        vertical = 0f;
        Grounded = true; // Arriving is not a landing, which could splash mud.
        lastJumpPressTime = float.NegativeInfinity;
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        standingHeight = controller.height;
        dirt = GetComponent<ClothingDirt>();
    }

    void Update()
    {
        UpdateCrouch();
        UpdateHorizontal();
        float rise = UpdateVertical();

        bool wasGrounded = Grounded;
        float fallSpeed = -vertical;
        CollisionFlags hits = controller.Move(horizontal * Time.deltaTime + Vector3.up * rise);
        Grounded = controller.isGrounded;

        if ((hits & CollisionFlags.Sides) != 0)
        {
            Vector3 actual = controller.velocity;
            horizontal = Vector3.ClampMagnitude(new Vector3(actual.x, 0f, actual.z), horizontal.magnitude);
        }

        if ((hits & CollisionFlags.Above) != 0 && vertical > 0f)
            vertical = 0f;

        if (Grounded)
        {
            lastGroundedTime = Time.time;
            if (!wasGrounded)
                Landed?.Invoke(fallSpeed);
        }
        else if (wasGrounded && vertical < 0f)
        {
            // Walking off a ledge: start falling from rest, not from the stick-to-ground push.
            vertical = 0f;
        }
    }

    void UpdateCrouch()
    {
        bool down = (Crouch && !Frozen) || (CrouchAmount > 0f && !HasRoomToStand());
        float amount = Mathf.MoveTowards(CrouchAmount, down ? 1f : 0f, Time.deltaTime / crouchTime);
        if (amount == CrouchAmount) return;

        CrouchAmount = amount;
        controller.height = Mathf.Lerp(standingHeight, crouchedHeight, amount);
        controller.center = Vector3.up * (controller.height * 0.5f + controller.skinWidth);
    }

    bool HasRoomToStand()
    {
        float radius = controller.radius * 0.9f;
        return !Physics.SphereCast(transform.position + Vector3.up * (radius + 0.1f), radius, Vector3.up, out _,
            standingHeight - radius * 2f - 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    void UpdateHorizontal()
    {
        Vector3 input = Frozen ? Vector3.zero : Vector3.ClampMagnitude(new Vector3(MoveInput.x, 0f, MoveInput.z), 1f);
        float topSpeed = (Sprint && PaceLimit >= 1f && CrouchAmount <= 0f ? sprintSpeed : walkSpeed) * PaceLimit;
        topSpeed *= Mathf.Lerp(1f, crouchedPace, CrouchAmount);
        if (dirt != null)
            topSpeed *= Mathf.Lerp(filthySpeed, 1f, dirt.Cleanliness);

        Vector3 target = input * topSpeed;
        bool slowing = target.sqrMagnitude < horizontal.sqrMagnitude;
        float rate = !Grounded ? airAcceleration : slowing ? braking : acceleration;
        horizontal = Vector3.MoveTowards(horizontal, target, rate * Time.deltaTime);

        if (LookYaw is float yaw)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return;
        }

        var face = new Vector3(FaceDirection.x, 0f, FaceDirection.z);
        if (face.sqrMagnitude < 0.01f && PaceLimit > 0f)
            face = input;
        if (face.sqrMagnitude > 0.01f)
        {
            Quaternion facing = Quaternion.LookRotation(face);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
        }
    }

    /// <summary>Returns the height to move this frame.</summary>
    float UpdateVertical()
    {
        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        bool wantsJump = Time.time - lastJumpPressTime <= jumpBuffer;

        if (canJump && wantsJump)
        {
            vertical = Mathf.Sqrt(2f * riseGravity * jumpHeight);
            Grounded = false;
            lastGroundedTime = lastJumpPressTime = float.NegativeInfinity;
            Jumped?.Invoke();
        }
        else if (Grounded)
        {
            vertical = -StickToGround;
            return vertical * Time.deltaTime;
        }

        // Moving by the average speed keeps jumps the same height at any frame rate.
        float before = vertical;
        vertical -= (vertical > 0f ? riseGravity : fallGravity) * Time.deltaTime;
        return (before + vertical) * 0.5f * Time.deltaTime;
    }
}

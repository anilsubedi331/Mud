using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// The world through the player's eyes. Turns with the mouse or right stick, zooms in to aim, and
/// reacts to running, landing, throwing and being hit. While it is on, the player's own body is
/// hidden apart from its shadow, and they see their arms instead.
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CinemachineCamera))]
public class PlayerView : MonoBehaviour
{
    [SerializeField] InputActionAsset actions;
    [SerializeField] Guest player;
    [SerializeField] FirstPersonHands arms;

    [Header("Looking")]
    [Tooltip("Degrees turned per pixel of mouse movement, at a mouse speed of 1.")]
    [SerializeField] float mouseSensitivity = 0.09f;
    [Tooltip("Degrees turned per second with the stick fully pushed.")]
    [SerializeField] float stickSpeed = 200f;
    [SerializeField] float steepest = 86f;

    [Header("Field of view, top to bottom")]
    [SerializeField] float normalView = 68f;
    [SerializeField] float zoomedView = 44f;
    [SerializeField] float sprintingView = 75f;

    [Header("Feel")]
    [SerializeField] float stepBob = 0.022f;
    [SerializeField] float throwKick = 26f;
    [SerializeField] float hitKick = 95f;
    [SerializeField] float landingDip = 0.09f;

    const string MouseSpeedKey = "MouseSpeed";
    const float StrideLength = 2.3f;

    CinemachineCamera lens;
    Renderer[] body;
    InputAction look, aim;
    float pitch;
    float stride;
    float moving;
    Vector3 kick, kickSpeed;
    float dip, dipSpeed;

    /// <summary>Compass direction of the view, in degrees.</summary>
    public float Yaw { get; private set; }
    public bool IsZoomed { get; private set; }
    /// <summary>From the eyes through the crosshair.</summary>
    public Ray Sight => new(Eyes, Quaternion.Euler(pitch, Yaw, 0f) * Vector3.forward);
    /// <summary>How many steps have been taken, counting smoothly, for anything that sways in time.</summary>
    public float Stride => stride;
    public float Moving => moving;
    /// <summary>The player's own setting for how fast the mouse turns the view.</summary>
    public float MouseSpeed { get; private set; }
    public float MouseSpeedChangedAt { get; private set; } = float.NegativeInfinity;

    Vector3 Eyes => player.transform.position + Vector3.up * player.Motor.EyeHeight;

    void Awake()
    {
        lens = GetComponent<CinemachineCamera>();
        body = player.GetComponentsInChildren<Renderer>(true);
        look = actions.FindAction("Player/Look", true);
        aim = actions.FindAction("Player/Aim", true);
        MouseSpeed = PlayerPrefs.GetFloat(MouseSpeedKey, 1f);
        Yaw = player.transform.eulerAngles.y;
    }

    void OnEnable()
    {
        actions.FindActionMap("Player", true).Enable();
        player.Hands.Threw += OnThrew;
        player.Motor.Landed += OnLanded;
        Guest.Splatted += OnSplatted;
        ShowBody(false);
        SetCursorLocked(true);
        LookAhead();
    }

    void OnDisable()
    {
        player.Hands.Threw -= OnThrew;
        player.Motor.Landed -= OnLanded;
        Guest.Splatted -= OnSplatted;
        player.Motor.LookYaw = null;
        ShowBody(true);
        SetCursorLocked(false);
    }

    /// <summary>Looks straight ahead, the way the player is facing.</summary>
    public void LookAhead()
    {
        Yaw = player.transform.eulerAngles.y;
        pitch = 0f;
        kick = kickSpeed = Vector3.zero;
        dip = dipSpeed = 0f;
        player.Motor.LookYaw = Yaw;
        Place();
    }

    // Turning happens before anything reads the aim, so throws go exactly where the crosshair is now.
    void Update()
    {
        ReadCursor();
        ReadMouseSpeed();
        IsZoomed = aim.IsPressed() && !player.Hands.IsScooping && !player.Hands.Frozen;

        Vector2 turn = look.ReadValue<Vector2>();
        bool fromPointer = look.activeControl?.device is Pointer;

        // Mouse movement is already a per-frame distance; a stick is a speed.
        if (!fromPointer)
            turn *= stickSpeed * Time.deltaTime * turn.magnitude;
        else if (Cursor.lockState == CursorLockMode.Locked)
            turn *= mouseSensitivity * MouseSpeed;
        else
            turn = Vector2.zero;

        // Slower while zoomed in, so the crosshair crosses the screen at the same rate.
        turn *= Mathf.Tan(lens.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(normalView * 0.5f * Mathf.Deg2Rad);

        Yaw = Mathf.Repeat(Yaw + turn.x, 360f);
        pitch = Mathf.Clamp(pitch - turn.y, -steepest, steepest);
        player.Motor.LookYaw = Yaw;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        CharacterMotor motor = player.Motor;
        float speed = motor.Grounded ? motor.HorizontalVelocity.magnitude : 0f;
        stride += speed * dt / StrideLength;
        moving = Mathf.Lerp(moving, Mathf.Clamp01(speed / motor.WalkSpeed), 1f - Mathf.Exp(-12f * dt));

        bool sprinting = speed > motor.WalkSpeed * 1.08f;
        float width = IsZoomed ? zoomedView : sprinting ? sprintingView : normalView;
        lens.Lens.FieldOfView = Mathf.Lerp(lens.Lens.FieldOfView, width, 1f - Mathf.Exp(-(IsZoomed ? 20f : 11f) * dt));

        Settle(ref kick, ref kickSpeed, dt);
        dipSpeed += (-dip * 260f - dipSpeed * 24f) * dt;
        dip += dipSpeed * dt;
        Place();
    }

    static void Settle(ref Vector3 value, ref Vector3 speed, float dt)
    {
        speed += (-value * 220f - speed * 20f) * dt;
        value += speed * dt;
    }

    void Place()
    {
        float bob = -Mathf.Abs(Mathf.Sin(stride * Mathf.PI)) * stepBob * moving;
        transform.SetPositionAndRotation(
            Eyes + Vector3.up * (bob + dip),
            Quaternion.Euler(pitch, Yaw, 0f) * Quaternion.Euler(kick));
    }

    // ---------------------------------------------------------------- Reactions

    void OnThrew() => kickSpeed += new Vector3(throwKick, -throwKick * 0.4f, 0f);

    void OnLanded(float speed) => dipSpeed -= Mathf.Clamp(speed, 0f, 14f) * landingDip * 2f;

    void OnSplatted(Guest thrower, Guest victim, int lost)
    {
        if (victim != player) return;
        Vector3 from = thrower != null ? thrower.transform.position - player.transform.position : player.transform.forward;
        Vector3 local = Quaternion.Euler(0f, -Yaw, 0f) * from.normalized;
        kickSpeed += new Vector3(-local.z, 0f, local.x) * hitKick;
    }

    void ShowBody(bool visible)
    {
        // Even unseen, the body keeps its shadow on the grass.
        foreach (Renderer part in body)
            part.shadowCastingMode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
        arms.gameObject.SetActive(!visible);
    }

    // ---------------------------------------------------------------- Mouse

    static void ReadCursor()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            SetCursorLocked(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            SetCursorLocked(true);
    }

    void ReadMouseSpeed()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        int change = (keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame ? 1 : 0)
            - (keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame ? 1 : 0);
        if (change == 0) return;

        MouseSpeed = Mathf.Clamp(Mathf.Round((MouseSpeed + change * 0.1f) * 10f) / 10f, 0.1f, 5f);
        MouseSpeedChangedAt = Time.time;
        PlayerPrefs.SetFloat(MouseSpeedKey, MouseSpeed);
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}

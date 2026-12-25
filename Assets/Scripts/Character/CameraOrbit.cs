using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The point the camera follows. It sits by the player's head and turns with the mouse or
/// right stick, so the camera stays steady however quickly the character spins around.
/// </summary>
[DefaultExecutionOrder(-50)]
public class CameraOrbit : MonoBehaviour
{
    [SerializeField] InputActionAsset actions;
    [SerializeField] Transform player;
    [SerializeField] float height = 1.3f;
    [Tooltip("Degrees turned per pixel of mouse movement.")]
    [SerializeField] float mouseSensitivity = 0.12f;
    [Tooltip("Degrees turned per second with the stick fully pushed.")]
    [SerializeField] float stickSpeed = 200f;
    [SerializeField] float lowestPitch = -25f;
    [SerializeField] float highestPitch = 60f;
    [SerializeField] float startPitch = 12f;

    InputAction look;
    float yaw;
    float pitch;

    void Awake()
    {
        look = actions.FindAction("Player/Look", true);
        LookAhead();
    }

    /// <summary>Turns the camera to look the same way as the player.</summary>
    public void LookAhead()
    {
        yaw = player.eulerAngles.y;
        pitch = startPitch;
        Follow();
    }

    void OnEnable()
    {
        look.Enable();
        SetCursorLocked(true);
    }

    void OnDisable() => SetCursorLocked(false);

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            SetCursorLocked(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            SetCursorLocked(true);
    }

    void LateUpdate()
    {
        Vector2 input = look.ReadValue<Vector2>();
        bool fromPointer = look.activeControl?.device is Pointer;

        // Mouse movement is already a per-frame distance; a stick is a speed.
        if (!fromPointer)
            input *= stickSpeed * Time.deltaTime;
        else if (Cursor.lockState == CursorLockMode.Locked)
            input *= mouseSensitivity;
        else
            input = Vector2.zero;

        yaw += input.x;
        pitch = Mathf.Clamp(pitch - input.y, lowestPitch, highestPitch);
        Follow();
    }

    void Follow() =>
        transform.SetPositionAndRotation(player.position + Vector3.up * height, Quaternion.Euler(pitch, yaw, 0f));

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}

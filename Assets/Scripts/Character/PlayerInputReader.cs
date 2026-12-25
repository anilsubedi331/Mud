using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Turns keyboard, mouse and gamepad input into intentions for a CharacterMotor and MudHands.</summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(CharacterMotor), typeof(MudHands))]
public class PlayerInputReader : MonoBehaviour
{
    [SerializeField] InputActionAsset actions;
    [SerializeField] PlayerView view;
    [Tooltip("How far away the crosshair aims when there is nothing under it.")]
    [SerializeField] float farAim = 26f;

    CharacterMotor motor;
    MudHands hands;
    InputAction move;
    InputAction sprint;
    InputAction crouch;
    InputAction jump;
    InputAction attack;
    InputAction interact;
    bool cursorWasLocked;
    bool wantsThrow;

    void Awake()
    {
        motor = GetComponent<CharacterMotor>();
        hands = GetComponent<MudHands>();
        move = actions.FindAction("Player/Move", true);
        sprint = actions.FindAction("Player/Sprint", true);
        crouch = actions.FindAction("Player/Crouch", true);
        jump = actions.FindAction("Player/Jump", true);
        attack = actions.FindAction("Player/Attack", true);
        interact = actions.FindAction("Player/Interact", true);
    }

    void OnEnable() => actions.FindActionMap("Player", true).Enable();

    void OnDisable()
    {
        motor.MoveInput = Vector3.zero;
        motor.Sprint = motor.Crouch = false;
        hands.Scoop = hands.Charge = false;
        wantsThrow = false;
    }

    void Update()
    {
        Vector2 stick = move.ReadValue<Vector2>();
        motor.MoveInput = Quaternion.Euler(0f, view.Yaw, 0f) * new Vector3(stick.x, 0f, stick.y);
        motor.Sprint = sprint.IsPressed() && stick.y > 0.1f && !view.IsZoomed; // Nobody sprints backwards.
        motor.Crouch = crouch.IsPressed();

        if (jump.WasPressedThisFrame())
            motor.Jump();

        ReadHands();
    }

    void ReadHands()
    {
        // The click that captures the mouse should not also start a throw.
        bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
        bool usable = attack.activeControl?.device is not Pointer || (cursorLocked && cursorWasLocked);
        cursorWasLocked = cursorLocked;

        // A quick click still counts if it comes a moment before the hand is ready again.
        if (attack.WasPressedThisFrame() && usable && hands.Handfuls > 0 && !hands.Frozen)
            wantsThrow = true;
        else if (!attack.IsPressed() && (hands.IsCharging || hands.Handfuls == 0 || hands.Frozen))
            wantsThrow = false;

        hands.Charge = wantsThrow;
        hands.Scoop = interact.IsPressed();
        hands.AimPoint = FindAimPoint();
    }

    /// <summary>The spot under the crosshair. The ray starts inside the player, so it never hits them.</summary>
    Vector3 FindAimPoint()
    {
        Ray ray = view.Sight;
        return Physics.Raycast(ray, out RaycastHit hit, farAim, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point
            : ray.GetPoint(farAim);
    }
}

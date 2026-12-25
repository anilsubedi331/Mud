using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Turns keyboard, mouse and gamepad input into intentions for a CharacterMotor and MudHands.</summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(CharacterMotor), typeof(MudHands))]
public class PlayerInputReader : MonoBehaviour
{
    [SerializeField] InputActionAsset actions;
    [Tooltip("How far away the crosshair aims when there is nothing under it.")]
    [SerializeField] float farAim = 22f;

    CharacterMotor motor;
    MudHands hands;
    Transform view;
    InputAction move;
    InputAction sprint;
    InputAction jump;
    InputAction attack;
    InputAction interact;
    bool cursorWasLocked;

    void Awake()
    {
        motor = GetComponent<CharacterMotor>();
        hands = GetComponent<MudHands>();
        move = actions.FindAction("Player/Move", true);
        sprint = actions.FindAction("Player/Sprint", true);
        jump = actions.FindAction("Player/Jump", true);
        attack = actions.FindAction("Player/Attack", true);
        interact = actions.FindAction("Player/Interact", true);
    }

    void OnEnable() => actions.FindActionMap("Player", true).Enable();

    void OnDisable()
    {
        motor.MoveInput = Vector3.zero;
        motor.Sprint = false;
        hands.Scoop = false;
        hands.Charge = false;
    }

    void Update()
    {
        if (view == null)
        {
            if (Camera.main == null) return;
            view = Camera.main.transform;
        }

        // "Forward" means away from the camera, flattened onto the ground.
        Vector2 stick = move.ReadValue<Vector2>();
        Quaternion heading = Quaternion.Euler(0f, view.eulerAngles.y, 0f);
        motor.MoveInput = heading * new Vector3(stick.x, 0f, stick.y);
        motor.Sprint = sprint.IsPressed();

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

        if (attack.WasPressedThisFrame() && usable)
            hands.Charge = true;
        else if (!attack.IsPressed())
            hands.Charge = false;

        hands.Scoop = interact.IsPressed();
        hands.AimPoint = FindAimPoint();
    }

    /// <summary>The spot under the crosshair, starting beyond the player so they never aim at themselves.</summary>
    Vector3 FindAimPoint()
    {
        float past = Vector3.Distance(view.position, transform.position) + 0.5f;
        var ray = new Ray(view.position + view.forward * past, view.forward);
        return Physics.Raycast(ray, out RaycastHit hit, farAim, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point
            : ray.GetPoint(farAim);
    }
}

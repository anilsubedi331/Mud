using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>For practising alone without a clock: press R to be clean and back in place.</summary>
public class PracticeMatch : MonoBehaviour
{
    [SerializeField] InputActionAsset actions;

    InputAction restart;

    void Awake() => restart = actions.FindAction("Player/Restart", true);

    void Update()
    {
        if (restart.WasPressedThisFrame())
            Guest.StartAllOver();
    }
}

using Unity.Cinemachine;
using UnityEngine;

/// <summary>Swings the view round to the winner when a round ends, and back to the player for the next one.</summary>
[RequireComponent(typeof(CinemachineCamera))]
public class WinnerCamera : MonoBehaviour
{
    [SerializeField] MudFightRound round;
    [SerializeField] Guest player;
    [SerializeField] PlayerView playerView;
    [SerializeField] CinemachineCamera playerCamera;
    [SerializeField] CinemachineBrain brain;
    [SerializeField] float distance = 3.8f;
    [SerializeField] float height = 1.25f;
    [Tooltip("How far to look past the winner, which leaves room for the results beside them.")]
    [SerializeField] float roomForResults = 0.8f;

    const float BodyClearance = 0.3f;

    CinemachineCamera view;

    void Awake()
    {
        view = GetComponent<CinemachineCamera>();
        view.enabled = false;
    }

    void OnEnable() => round.PhaseChanged += OnPhaseChanged;
    void OnDisable() => round.PhaseChanged -= OnPhaseChanged;

    void OnPhaseChanged(MudFightRound.Phase phase)
    {
        if (phase == MudFightRound.Phase.GetReady) ReturnToPlayer();
        else if (phase == MudFightRound.Phase.Finished) ShowWinner();
    }

    void ReturnToPlayer()
    {
        view.enabled = false;
        playerView.enabled = true;
        playerView.LookAhead();

        // Everyone has jumped back to their starting spots, so cut there instead of gliding.
        playerCamera.PreviousStateIsValid = false;
        brain.ResetState();
    }

    void ShowWinner()
    {
        // Leaving the player's eyes also shows their body and frees the mouse for the rematch button.
        playerView.enabled = false;

        Guest star = round.Winners[0];
        foreach (Guest winner in round.Winners)
            if (winner == player) star = player;

        Vector3 side = ClearestSide(star);
        star.Motor.FaceDirection = side;

        Vector3 spot = star.transform.position + side * distance + Vector3.up * height;
        Vector3 focus = star.Chest + Vector3.Cross(Vector3.up, -side) * roomForResults;
        transform.SetPositionAndRotation(spot, Quaternion.LookRotation(focus - spot));
        view.PreviousStateIsValid = false;
        view.enabled = true;
    }

    /// <summary>The direction with the most open space to film from, as close as possible to where the guest looks.</summary>
    Vector3 ClearestSide(Guest star)
    {
        const int Directions = 16;
        Vector3 best = star.transform.forward;
        float bestSpace = 0f;
        for (int i = 0; i < Directions; i++)
        {
            // Try straight ahead first, then further and further to each side.
            float turn = (i + 1) / 2 * (i % 2 == 0 ? 1f : -1f) * 360f / Directions;
            Vector3 side = Quaternion.Euler(0f, turn, 0f) * star.transform.forward;
            float space = Space(star, side);
            if (space <= bestSpace + 0.01f) continue;
            best = side;
            bestSpace = space;
            if (space >= distance) break;
        }
        return best;
    }

    float Space(Guest star, Vector3 side)
    {
        int mask = LayerMask.GetMask("Default");
        return Physics.SphereCast(star.Chest, BodyClearance, side, out RaycastHit hit, distance + BodyClearance, mask, QueryTriggerInteraction.Ignore)
            ? hit.distance
            : distance;
    }
}

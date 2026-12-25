using UnityEngine;

/// <summary>Plays a guest's footsteps, landings, throws and scoops from where they stand.</summary>
[RequireComponent(typeof(Guest), typeof(GuestAnimator))]
public class GuestSounds : MonoBehaviour
{
    [SerializeField] AudioSource feet;
    [SerializeField] AudioSource arms;
    [SerializeField] SoundSet grassSteps = new(0.3f, 0.1f);
    [SerializeField] SoundSet mudSteps = new(0.45f, 0.12f);
    [SerializeField] SoundSet throws = new(0.4f, 0.1f);
    [Tooltip("The squelch of pulling a handful of mud out of a puddle.")]
    [SerializeField] SoundSet scoops = new(0.5f, 0.12f);
    [Tooltip("Loudness of a slow step compared with a sprinting one.")]
    [SerializeField, Range(0f, 1f)] float slowStepLoudness = 0.45f;

    const float SoftestLanding = 3f, HardestLanding = 10f;

    CharacterMotor motor;
    MudHands hands;
    GuestAnimator body;

    void Awake()
    {
        motor = GetComponent<CharacterMotor>();
        hands = GetComponent<MudHands>();
        body = GetComponent<GuestAnimator>();
    }

    void OnEnable()
    {
        body.Stepped += OnStepped;
        motor.Landed += OnLanded;
        hands.Threw += OnThrew;
        hands.Scooped += OnScooped;
    }

    void OnDisable()
    {
        body.Stepped -= OnStepped;
        motor.Landed -= OnLanded;
        hands.Threw -= OnThrew;
        hands.Scooped -= OnScooped;
    }

    void OnStepped() =>
        PlayStep(Mathf.Lerp(slowStepLoudness, 1f, motor.HorizontalVelocity.magnitude / motor.SprintSpeed));

    void OnLanded(float speed)
    {
        // Running down steps lands softly all the time, and footsteps already cover that.
        if (speed > SoftestLanding)
            PlayStep(Mathf.Lerp(1f, 1.8f, Mathf.InverseLerp(SoftestLanding, HardestLanding, speed)));
    }

    void PlayStep(float loudness) =>
        (MudPuddle.IsUnderfoot(transform.position) ? mudSteps : grassSteps).Play(feet, loudness);

    void OnThrew() => throws.Play(arms);
    void OnScooped() => scoops.Play(arms);
}

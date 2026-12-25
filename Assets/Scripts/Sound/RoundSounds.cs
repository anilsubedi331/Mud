using UnityEngine;

/// <summary>Counts a round in and out, blows the whistle at the end, and cheers for the winner.</summary>
[RequireComponent(typeof(MudFightRound), typeof(AudioSource))]
public class RoundSounds : MonoBehaviour
{
    [SerializeField] SoundSet count = new(0.4f);
    [SerializeField] SoundSet go = new(0.5f);
    [SerializeField] SoundSet tick = new(0.35f);
    [SerializeField] SoundSet whistle = new(0.35f);
    [SerializeField] SoundSet cheer = new(0.7f);
    [Tooltip("Seconds before the end when the clock starts ticking out loud.")]
    [SerializeField] int tickFrom = 10;

    MudFightRound round;
    AudioSource source;
    int lastSecond;

    void Awake()
    {
        round = GetComponent<MudFightRound>();
        source = GetComponent<AudioSource>();
    }

    void OnEnable() => round.PhaseChanged += OnPhaseChanged;
    void OnDisable() => round.PhaseChanged -= OnPhaseChanged;

    void OnPhaseChanged(MudFightRound.Phase phase)
    {
        lastSecond = int.MaxValue;
        switch (phase)
        {
            case MudFightRound.Phase.GetReady:
                source.Stop(); // A rematch can start in the middle of the cheering.
                break;
            case MudFightRound.Phase.Fighting:
                go.Play(source);
                break;
            case MudFightRound.Phase.TimeUp:
                whistle.Play(source);
                break;
            case MudFightRound.Phase.Finished:
                cheer.Play(source);
                break;
        }
    }

    void LateUpdate()
    {
        if (round.Current == MudFightRound.Phase.GetReady)
            PlayOnNewSecond(round.CountdownLeft, count, int.MaxValue);
        else if (round.Current == MudFightRound.Phase.Fighting)
            PlayOnNewSecond(round.TimeLeft, tick, tickFrom);
    }

    // Uses the same rounding as the numbers on screen, so sound and picture change together.
    void PlayOnNewSecond(float timeLeft, SoundSet sound, int from)
    {
        int second = Mathf.CeilToInt(timeLeft);
        if (second == lastSecond) return;
        lastSecond = second;
        if (second > 0 && second <= from) sound.Play(source);
    }
}

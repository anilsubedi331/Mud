using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Runs a round: a short countdown, a timed mud fight, a moment for the last mud to land,
/// and then the cleanest guest wins. Restart begins a fresh round at any time.
/// </summary>
public class MudFightRound : MonoBehaviour
{
    public enum Phase { GetReady, Fighting, TimeUp, Finished }

    [SerializeField] InputActionAsset actions;
    [Tooltip("Length of the fight in seconds.")]
    [SerializeField] float roundLength = 120f;
    [SerializeField] float countdown = 3f;
    [Tooltip("Shortest and longest wait for flying mud to land before the winner is named, in seconds.")]
    [SerializeField] Vector2 lastMudWait = new(1.4f, 2.6f);

    readonly List<Guest> standings = new();
    readonly List<Guest> winners = new();
    InputAction restart;

    public Phase Current { get; private set; }
    /// <summary>Seconds since the current phase began.</summary>
    public float PhaseAge { get; private set; }
    /// <summary>Seconds of fighting left.</summary>
    public float TimeLeft { get; private set; }
    /// <summary>Seconds until the fight starts.</summary>
    public float CountdownLeft => Mathf.Max(0f, countdown - PhaseAge);
    /// <summary>Everyone from cleanest to dirtiest, once the round is finished.</summary>
    public IReadOnlyList<Guest> Standings => standings;
    /// <summary>The cleanest guest, or several if they are equally clean.</summary>
    public IReadOnlyList<Guest> Winners => winners;

    public event Action<Phase> PhaseChanged;

    void Awake() => restart = actions.FindAction("Player/Restart", true);

    void Start() => Begin();

    /// <summary>Washes everyone, clears the garden and counts down to a new fight.</summary>
    public void Begin()
    {
        Guest.StartAllOver();
        standings.Clear();
        winners.Clear();
        TimeLeft = roundLength;
        FreezeEveryone(true);
        Enter(Phase.GetReady);
    }

    void Update()
    {
        if (restart.WasPressedThisFrame())
        {
            Begin();
            return;
        }

        PhaseAge += Time.deltaTime;
        switch (Current)
        {
            case Phase.GetReady when PhaseAge >= countdown:
                FreezeEveryone(false);
                Enter(Phase.Fighting);
                break;

            case Phase.Fighting:
                TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
                if (TimeLeft > 0f) break;
                FreezeEveryone(true);
                Enter(Phase.TimeUp);
                break;

            // Mud thrown before the end still counts.
            case Phase.TimeUp when PhaseAge >= (MudWorld.Instance.IsMudFlying ? lastMudWait.y : lastMudWait.x):
                MudWorld.Instance.StopFlyingMud();
                NameWinners();
                Enter(Phase.Finished);
                break;
        }
    }

    void Enter(Phase phase)
    {
        Current = phase;
        PhaseAge = 0f;
        PhaseChanged?.Invoke(phase);
    }

    void NameWinners()
    {
        Guest.RankByCleanliness(standings);
        foreach (Guest guest in standings)
        {
            // Judge by the whole percentages that players see, so equal numbers are a real draw.
            if (guest.CleanPercent < standings[0].CleanPercent) break;
            winners.Add(guest);
            guest.IsCheering = true;
        }
    }

    static void FreezeEveryone(bool frozen)
    {
        foreach (Guest guest in Guest.All)
            guest.SetFrozen(frozen);
    }
}

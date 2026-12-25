using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Shows the clock, the countdown and, at the end of a round, who won and a rematch button.</summary>
[RequireComponent(typeof(UIDocument))]
public class RoundHud : MonoBehaviour
{
    const string Hidden = "hidden";

    [SerializeField] MudFightRound round;
    [SerializeField] Guest player;
    [SerializeField] float hurryTime = 10f;
    [SerializeField] float goMessageTime = 0.9f;

    VisualElement play, aiming, controls, results;
    Label clock, announcement, resultTitle, resultDetail;
    Button rematch;
    StandingsList finalStandings;

    void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        play = root.Q("play");
        aiming = root.Q("aiming");
        controls = root.Q("controls");
        results = root.Q("results");
        clock = root.Q<Label>("clock");
        announcement = root.Q<Label>("announcement");
        resultTitle = root.Q<Label>("resultTitle");
        resultDetail = root.Q<Label>("resultDetail");
        rematch = root.Q<Button>("rematch");
        finalStandings = new StandingsList(root.Q("finalStandings"));

        clock.RemoveFromClassList(Hidden);
        rematch.clicked += round.Begin;
        round.PhaseChanged += OnPhaseChanged;
    }

    void OnDisable()
    {
        rematch.clicked -= round.Begin;
        round.PhaseChanged -= OnPhaseChanged;
    }

    void OnPhaseChanged(MudFightRound.Phase phase)
    {
        bool finished = phase == MudFightRound.Phase.Finished;
        play.EnableInClassList(Hidden, finished);
        results.EnableInClassList(Hidden, !finished);
        aiming.EnableInClassList(Hidden, phase != MudFightRound.Phase.Fighting);
        controls.EnableInClassList(Hidden, phase != MudFightRound.Phase.GetReady);
        if (finished) ShowResults();
    }

    void LateUpdate()
    {
        int seconds = Mathf.CeilToInt(round.TimeLeft);
        StandingsList.SetText(clock, $"{seconds / 60}:{seconds % 60:00}");

        bool hurry = round.Current == MudFightRound.Phase.Fighting && round.TimeLeft <= hurryTime;
        clock.EnableInClassList("clock--hurry", hurry);
        clock.style.scale = Pop(hurry ? 1f - Mathf.Repeat(round.TimeLeft, 1f) : 1f, 0.18f);

        ShowAnnouncement();
    }

    void ShowAnnouncement()
    {
        string message = "";
        float age = round.PhaseAge;
        switch (round.Current)
        {
            case MudFightRound.Phase.GetReady:
                message = Mathf.CeilToInt(round.CountdownLeft).ToString();
                age = 1f - Mathf.Repeat(round.CountdownLeft, 1f);
                break;
            case MudFightRound.Phase.Fighting when age < goMessageTime:
                message = "Get muddy!";
                break;
            case MudFightRound.Phase.TimeUp:
                message = "Time's up!";
                break;
        }

        announcement.EnableInClassList(Hidden, message.Length == 0);
        if (message.Length == 0) return;
        StandingsList.SetText(announcement, message);
        announcement.style.scale = Pop(age, 0.5f);
    }

    void ShowResults()
    {
        Guest winner = round.Winners[0];
        if (round.Winners.Count > 1)
            resultTitle.text = "It's a draw!";
        else
            resultTitle.text = winner == player ? "You win!" : winner.DisplayName + " wins!";

        resultDetail.text = $"Cleanest at the party: {winner.CleanPercent}%";
        finalStandings.Show(round.Standings);
    }

    /// <summary>Starts big and settles to normal size over a quarter of a second.</summary>
    static Scale Pop(float age, float extra)
    {
        float left = 1f - Mathf.Clamp01(age / 0.25f);
        return new Scale(Vector3.one * (1f + extra * left * left));
    }
}

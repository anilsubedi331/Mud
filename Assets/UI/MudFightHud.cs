using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Shows how clean everyone is, how much mud you are holding, and how hard you are about to throw.</summary>
[RequireComponent(typeof(UIDocument))]
public class MudFightHud : MonoBehaviour
{
    const string Hidden = "hidden";

    [SerializeField] Guest player;

    readonly List<Guest> ranked = new();
    readonly List<VisualElement> handfuls = new();
    Label shirtPercent;
    Label promptLabel;
    VisualElement prompt, meter, meterFill, standings;
    StandingsList standingsList;

    void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        shirtPercent = root.Q<Label>("shirtPercent");
        promptLabel = root.Q<Label>("promptLabel");
        prompt = root.Q("prompt");
        meter = root.Q("meter");
        meterFill = root.Q("meterFill");
        standings = root.Q("standings");
        standingsList = new StandingsList(standings);

        handfuls.Clear();
        for (int i = 1; i <= player.GetComponent<MudHands>().MaxHandfuls; i++)
            handfuls.Add(root.Q("handful" + i));
    }

    void LateUpdate()
    {
        MudHands hands = player.Hands;
        StandingsList.SetText(shirtPercent, player.CleanPercent + "%");
        for (int i = 0; i < handfuls.Count; i++)
            handfuls[i].EnableInClassList("handful--full", i < hands.Handfuls);

        float progress = hands.IsCharging ? hands.ChargeAmount : hands.ScoopProgress;
        meter.EnableInClassList(Hidden, !hands.IsCharging && !hands.IsScooping);
        meterFill.style.width = Length.Percent(progress * 100f);

        ShowPrompt(hands);

        Guest.RankByCleanliness(ranked);
        standings.EnableInClassList(Hidden, ranked.Count < 2);
        standingsList.Show(ranked);
    }

    void ShowPrompt(MudHands hands)
    {
        bool nearMud = MudPuddle.InReach(player.transform.position);
        string message = hands.IsScooping || hands.IsCharging ? ""
            : nearMud && hands.Handfuls < hands.MaxHandfuls ? "Hold E to scoop mud"
            : !nearMud && hands.Handfuls == 0 ? "Find a puddle to get mud"
            : "";

        prompt.EnableInClassList(Hidden, message.Length == 0);
        if (message.Length > 0) StandingsList.SetText(promptLabel, message);
    }
}

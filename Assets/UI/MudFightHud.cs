using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The crosshair, how clean you are, how much mud you are holding, and how everyone else is doing.</summary>
[RequireComponent(typeof(UIDocument))]
public class MudFightHud : MonoBehaviour
{
    const string Hidden = "hidden";

    static readonly (string key, string use)[] Controls =
    {
        ("Mouse", "look"), ("Left click", "throw, hold for power"),
        ("W A S D", "move"), ("Right click", "zoom in"),
        ("Shift", "sprint"), ("Hold R or E", "scoop mud"),
        ("Space", "jump"), ("Ctrl or C", "crouch"),
        ("- and =", "mouse speed"), ("Backspace", "start again"),
    };

    [SerializeField] Guest player;
    [SerializeField] PlayerView view;
    [Tooltip("Gap in the middle of the crosshair standing still, and how much running widens it.")]
    [SerializeField] Vector2 crosshairGap = new(14f, 8f);

    readonly List<Guest> ranked = new();
    Label shirtPercent, ammoCount, promptLabel;
    VisualElement ammo, prompt, meter, meterFill, standings, clickToPlay;
    VisualElement barLeft, barRight, barUp, barDown;
    StandingsList standingsList;
    float gap;

    void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        shirtPercent = root.Q<Label>("shirtPercent");
        ammo = root.Q("ammo");
        ammoCount = root.Q<Label>("ammoCount");
        promptLabel = root.Q<Label>("promptLabel");
        prompt = root.Q("prompt");
        meter = root.Q("meter");
        meterFill = root.Q("meterFill");
        standings = root.Q("standings");
        clickToPlay = root.Q("clickToPlay");
        standingsList = new StandingsList(standings);
        (barLeft, barRight, barUp, barDown) = (root.Q("barLeft"), root.Q("barRight"), root.Q("barUp"), root.Q("barDown"));
        root.Q<Label>("ammoMax").text = $"/ {player.GetComponent<MudHands>().MaxHandfuls} mud";
        gap = crosshairGap.x;
        ListControls(root.Q("controls"));
    }

    static void ListControls(VisualElement panel)
    {
        panel.Clear();
        foreach ((string key, string use) in Controls)
        {
            var row = new VisualElement();
            row.AddToClassList("control");
            var name = new Label(key);
            name.AddToClassList("control__key");
            var meaning = new Label(use);
            meaning.AddToClassList("control__use");
            row.Add(name);
            row.Add(meaning);
            panel.Add(row);
        }
    }

    void LateUpdate()
    {
        MudHands hands = player.Hands;
        StandingsList.SetText(shirtPercent, player.CleanPercent + "%");
        StandingsList.SetText(ammoCount, hands.Handfuls.ToString());
        ammo.EnableInClassList("ammo--empty", hands.Handfuls == 0);

        // A quick throw needs no meter, so it only appears once the button is really held.
        bool holding = hands.IsCharging && hands.ChargeAmount > 0.15f;
        meter.EnableInClassList(Hidden, !holding && !hands.IsScooping);
        meterFill.style.width = Length.Percent((hands.IsScooping ? hands.ScoopProgress : hands.ChargeAmount) * 100f);

        ShowCrosshair(hands);
        ShowPrompt(hands);

        // Without this, a click on another window looks as if the player is stuck.
        bool listening = Application.isFocused && UnityEngine.Cursor.lockState == CursorLockMode.Locked;
        clickToPlay.EnableInClassList(Hidden, listening || !view.isActiveAndEnabled);

        Guest.RankByCleanliness(ranked);
        standings.EnableInClassList(Hidden, ranked.Count < 2);
        standingsList.Show(ranked);
    }

    void ShowCrosshair(MudHands hands)
    {
        float wanted = crosshairGap.x + crosshairGap.y * Mathf.Clamp01(player.Motor.HorizontalVelocity.magnitude / player.Motor.SprintSpeed);
        if (!player.Motor.Grounded) wanted += crosshairGap.y;
        wanted = Mathf.Lerp(wanted, crosshairGap.x * 0.8f, view.IsZoomed ? 1f : hands.ChargeAmount);
        gap = Mathf.Lerp(gap, wanted, 1f - Mathf.Exp(-18f * Time.deltaTime));
        Spread(barLeft, barRight, barUp, barDown, gap);
    }

    /// <summary>Moves four bars out from the middle.</summary>
    public static void Spread(VisualElement left, VisualElement right, VisualElement up, VisualElement down, float distance)
    {
        left.style.translate = new Translate(-distance, 0f);
        right.style.translate = new Translate(distance, 0f);
        up.style.translate = new Translate(0f, -distance);
        down.style.translate = new Translate(0f, distance);
    }

    void ShowPrompt(MudHands hands)
    {
        bool nearMud = MudPuddle.InReach(player.transform.position);
        string message = Time.time - view.MouseSpeedChangedAt < 1.5f ? $"Mouse speed {view.MouseSpeed:0.0}"
            : hands.IsScooping || hands.IsCharging ? ""
            : nearMud && hands.Handfuls < hands.MaxHandfuls ? "Hold R to scoop mud"
            : !nearMud && hands.Handfuls == 0 ? "Out of mud! Find a puddle"
            : "";

        prompt.EnableInClassList(Hidden, message.Length == 0);
        if (message.Length > 0) StandingsList.SetText(promptLabel, message);
    }
}

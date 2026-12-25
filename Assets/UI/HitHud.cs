using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Shows who is hitting whom: a marker on the crosshair when the player lands a throw, mud on the
/// screen when they are hit, and a list of every hit in the corner.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class HitHud : MonoBehaviour
{
    const string Hidden = "hidden";

    [SerializeField] Guest player;
    [SerializeField] PlayerView view;
    [SerializeField] float markerTime = 0.28f;
    [SerializeField] float scoreTime = 0.8f;
    [SerializeField] float feedTime = 5f;
    [SerializeField] int feedLength = 5;

    readonly List<(VisualElement row, float shownAt)> rows = new();
    VisualElement marker, hitLeft, hitRight, hitUp, hitDown, feed;
    Label score;
    ScreenMud screenMud;
    float hitAt = float.NegativeInfinity;

    void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        marker = root.Q("hitMarker");
        (hitLeft, hitRight, hitUp, hitDown) = (root.Q("hitLeft"), root.Q("hitRight"), root.Q("hitUp"), root.Q("hitDown"));
        score = root.Q<Label>("hitScore");
        feed = root.Q("feed");
        feed.Clear();
        rows.Clear();
        screenMud = new ScreenMud(root.Q("screenMud"));
        Guest.Splatted += OnSplatted;
        Guest.AllStartedOver += Clear;
    }

    void OnDisable()
    {
        Guest.Splatted -= OnSplatted;
        Guest.AllStartedOver -= Clear;
    }

    void Clear()
    {
        feed.Clear();
        rows.Clear();
        screenMud.Clear();
        hitAt = float.NegativeInfinity;
    }

    void OnSplatted(Guest thrower, Guest victim, int lost)
    {
        if (thrower == null) return;
        if (thrower == player)
        {
            hitAt = Time.time;
            score.text = lost > 0 ? $"-{lost}%" : "";
        }
        if (victim == player)
            screenMud.Add(thrower.transform.position);
        AddRow(thrower, victim, lost);
    }

    void AddRow(Guest thrower, Guest victim, int lost)
    {
        var row = new VisualElement();
        row.AddToClassList("panel");
        row.AddToClassList("feed__row");
        if (thrower == player) row.AddToClassList("feed__row--mine");
        if (victim == player) row.AddToClassList("feed__row--hurt");

        AddName(row, thrower);
        AddWord(row, "hit", "feed__word");
        AddName(row, victim);
        if (lost > 0) AddWord(row, $"-{lost}%", "feed__lost");
        feed.Add(row);
        rows.Add((row, Time.time));
        if (rows.Count > feedLength) RemoveOldest();
    }

    static void AddName(VisualElement row, Guest guest)
    {
        var swatch = new VisualElement();
        swatch.AddToClassList("standing__color");
        swatch.style.backgroundColor = guest.Color;
        row.Add(swatch);
        row.Add(new Label(guest.DisplayName));
    }

    static void AddWord(VisualElement row, string text, string style)
    {
        var label = new Label(text);
        label.AddToClassList(style);
        row.Add(label);
    }

    void RemoveOldest()
    {
        rows[0].row.RemoveFromHierarchy();
        rows.RemoveAt(0);
    }

    void LateUpdate()
    {
        while (rows.Count > 0 && Time.time - rows[0].shownAt > feedTime) RemoveOldest();
        foreach ((VisualElement row, float shownAt) in rows)
            row.style.opacity = Mathf.Clamp01((feedTime - (Time.time - shownAt)) * 2f);

        float age = Time.time - hitAt;
        marker.EnableInClassList(Hidden, age > markerTime);
        score.EnableInClassList(Hidden, age > scoreTime);
        if (age <= markerTime)
        {
            float pop = 1f - Mathf.Clamp01(age / 0.1f);
            MudFightHud.Spread(hitLeft, hitRight, hitUp, hitDown, 17f + pop * 13f);
            marker.style.opacity = Mathf.Clamp01((markerTime - age) / 0.1f);
        }
        if (age <= scoreTime)
        {
            score.style.translate = new Translate(0f, -age * 34f);
            score.style.opacity = Mathf.Clamp01((scoreTime - age) * 4f);
        }

        screenMud.Update(view.Sight.origin, view.Yaw);
    }
}

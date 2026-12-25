using System.Collections.Generic;
using UnityEngine.UIElements;

/// <summary>A list of guests with their colour, name and how clean they are.</summary>
public class StandingsList
{
    const string Hidden = "hidden";

    class Row
    {
        public readonly VisualElement Root = new(), Swatch = new();
        public readonly Label Name = new(), Percent = new();
    }

    readonly VisualElement parent;
    readonly List<Row> rows = new();

    public StandingsList(VisualElement parent)
    {
        this.parent = parent;
        parent.Clear();
    }

    public void Show(IReadOnlyList<Guest> guests)
    {
        while (rows.Count < guests.Count) rows.Add(AddRow());

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            row.Root.EnableInClassList(Hidden, i >= guests.Count);
            if (i >= guests.Count) continue;

            row.Swatch.style.backgroundColor = guests[i].Color;
            SetText(row.Name, guests[i].DisplayName);
            SetText(row.Percent, guests[i].CleanPercent + "%");
        }
    }

    Row AddRow()
    {
        var row = new Row();
        row.Root.AddToClassList("standing");
        row.Swatch.AddToClassList("standing__color");
        row.Name.AddToClassList("standing__name");
        row.Root.Add(row.Swatch);
        row.Root.Add(row.Name);
        row.Root.Add(row.Percent);
        parent.Add(row.Root);
        return row;
    }

    /// <summary>Changes a label only when needed, so the screen is not laid out again every frame.</summary>
    public static void SetText(Label label, string text)
    {
        if (label.text != text) label.text = text;
    }
}

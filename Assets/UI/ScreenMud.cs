using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Paints mud round the edges of the screen when the player is hit, which slides down and fades,
/// and a curve near the crosshair that points to whoever threw it.
/// </summary>
public class ScreenMud
{
    const float MudTime = 2.6f;
    const float PointerTime = 1.6f;
    const int EdgePoints = 26;
    const int Drops = 7;
    const int Layers = 7;

    class Splat
    {
        public float Age;
        public Vector3 From;
        public Vector2 Place; // From 0 to 1 across the screen.
        public float Size;
        public readonly float[] Edge = new float[EdgePoints];
        public readonly Vector3[] Drop = new Vector3[Drops];
    }

    readonly VisualElement surface;
    readonly List<Splat> splats = new();
    Vector3 eyes;
    float yaw;

    public ScreenMud(VisualElement surface)
    {
        this.surface = surface;
        surface.generateVisualContent += Paint;
    }

    public void Clear()
    {
        splats.Clear();
        surface.MarkDirtyRepaint();
    }

    public void Add(Vector3 from)
    {
        // Two blobs on the side it came from, kept away from the middle so the player can still see.
        float side = Vector3.Dot(Quaternion.Euler(0f, yaw, 0f) * Vector3.right, (from - eyes).normalized);
        for (int i = 0; i < 2; i++)
        {
            bool onRight = Random.value < 0.5f + side * 0.5f;
            var splat = new Splat { From = from, Size = Random.Range(0.1f, 0.19f) * (i == 0 ? 1f : 0.6f) };
            splat.Place = new Vector2(onRight ? Random.Range(0.8f, 0.97f) : Random.Range(0.03f, 0.2f), Random.Range(0.12f, 0.72f));

            float seed = Random.Range(0f, 100f);
            for (int p = 0; p < EdgePoints; p++)
            {
                float a = p * 2f * Mathf.PI / EdgePoints;
                float bump = Mathf.PerlinNoise(seed + Mathf.Cos(a) * 1.7f, seed + Mathf.Sin(a) * 1.7f);
                splat.Edge[p] = 0.62f + bump * 0.62f;
            }
            for (int d = 0; d < Drops; d++)
            {
                float a = Random.Range(0f, 2f * Mathf.PI), far = Random.Range(1.15f, 1.75f);
                splat.Drop[d] = new Vector3(Mathf.Cos(a) * far, Mathf.Sin(a) * far, Random.Range(0.05f, 0.15f));
            }
            splats.Add(splat);
        }
    }

    public void Update(Vector3 eyes, float yaw)
    {
        this.eyes = eyes;
        this.yaw = yaw;
        if (splats.Count == 0) return;

        foreach (Splat splat in splats) splat.Age += Time.deltaTime;
        splats.RemoveAll(splat => splat.Age > MudTime);
        surface.MarkDirtyRepaint();
    }

    void Paint(MeshGenerationContext context)
    {
        Painter2D pen = context.painter2D;
        Vector2 screen = surface.contentRect.size;
        foreach (Splat splat in splats)
        {
            PaintMud(pen, splat, screen);
            PaintPointer(pen, splat, screen * 0.5f);
        }
    }

    static void PaintMud(Painter2D pen, Splat splat, Vector2 screen)
    {
        float arrive = 1f - Mathf.Pow(1f - Mathf.Clamp01(splat.Age / 0.09f), 3f);
        float slide = Mathf.Max(0f, splat.Age - 0.3f);
        float fade = Mathf.Clamp01((MudTime - splat.Age) / 1.2f);
        float radius = splat.Size * screen.y * Mathf.Lerp(0.55f, 1f, arrive);
        Vector2 middle = Vector2.Scale(splat.Place, screen) + Vector2.up * (slide * slide * 0.012f * screen.y);
        float sag = 1f + slide * 0.12f;

        // Layers that get lighter towards the top left, with two wet glints, so it looks thick.
        for (int i = 0; i < Layers; i++)
        {
            float up = i / (Layers - 1f);
            Color colour = Palette.Mud * Mathf.Lerp(0.5f, 1.12f, up);
            colour.a = fade;
            PaintBlob(pen, splat, middle - new Vector2(0.11f, 0.15f) * (radius * up), radius * Mathf.Lerp(1f, 0.52f, up), sag, colour, i == 0);
        }
        PaintGlint(pen, middle - new Vector2(0.3f, 0.36f) * radius, radius, 0.2f, 0.45f * fade);
        PaintGlint(pen, middle + new Vector2(0.24f, 0.1f) * radius, radius, 0.1f, 0.22f * fade);
    }

    static void PaintGlint(Painter2D pen, Vector2 at, float radius, float length, float strength)
    {
        pen.strokeColor = new Color(1f, 0.95f, 0.86f, strength);
        pen.lineWidth = radius * 0.05f;
        pen.lineCap = LineCap.Round;
        pen.BeginPath();
        pen.MoveTo(at + new Vector2(-0.5f, 0.35f) * (length * radius));
        pen.QuadraticCurveTo(at + new Vector2(-0.2f, -0.3f) * (length * radius), at + new Vector2(0.6f, -0.4f) * (length * radius));
        pen.Stroke();
    }

    static void PaintBlob(Painter2D pen, Splat splat, Vector2 middle, float radius, float sag, Color color, bool withDrops)
    {
        pen.fillColor = color;
        pen.BeginPath();
        Vector2 Point(int i)
        {
            float a = i * 2f * Mathf.PI / EdgePoints, far = splat.Edge[i % EdgePoints] * radius, down = Mathf.Sin(a);
            return middle + new Vector2(Mathf.Cos(a) * far, down * far * (down > 0f ? sag : 1f));
        }
        pen.MoveTo((Point(0) + Point(1)) * 0.5f);
        for (int i = 1; i <= EdgePoints; i++)
            pen.QuadraticCurveTo(Point(i), (Point(i) + Point(i + 1)) * 0.5f);
        pen.ClosePath();
        if (withDrops) foreach (Vector3 drop in splat.Drop)
        {
            Vector2 at = middle + (Vector2)drop * radius;
            float size = drop.z * radius;
            pen.MoveTo(at + Vector2.right * size);
            pen.Arc(at, size, 0f, 360f);
            pen.ClosePath();
        }
        pen.Fill();
    }

    void PaintPointer(Painter2D pen, Splat splat, Vector2 centre)
    {
        float left = 1f - splat.Age / PointerTime;
        if (left <= 0f) return;

        Vector3 toThrower = splat.From - eyes;
        float angle = Mathf.Atan2(toThrower.x, toThrower.z) * Mathf.Rad2Deg - yaw - 90f;
        pen.strokeColor = new Color(0.93f, 0.3f, 0.22f, Mathf.Clamp01(left * 2f) * 0.9f);
        pen.lineWidth = 11f;
        pen.lineCap = LineCap.Butt;
        pen.BeginPath();
        pen.Arc(centre, 172f, angle - 17f, angle + 17f);
        pen.Stroke();
    }
}

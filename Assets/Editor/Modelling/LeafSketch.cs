using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Covers rounded shapes with small cards of leaves, for trees, bushes and hedges.</summary>
public class LeafSketch
{
    readonly List<Vector3> vertices = new();
    readonly List<Vector3> normals = new();
    readonly List<Vector2> uvs = new();
    readonly List<Color> tints = new();
    readonly List<int> triangles = new();
    readonly System.Random random;

    public LeafSketch(int seed) => random = new System.Random(seed);

    public float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

    /// <summary>A crown made of overlapping balls. Leaves inside another ball are left out.</summary>
    public void Crown(IReadOnlyList<Vector4> balls, float cardsPerMetre, float cardSize)
    {
        Vector3 middle = Vector3.zero;
        float lowest = float.PositiveInfinity, highest = float.NegativeInfinity;
        foreach (Vector4 ball in balls)
        {
            middle += (Vector3)ball / balls.Count;
            lowest = Mathf.Min(lowest, ball.y - ball.w);
            highest = Mathf.Max(highest, ball.y + ball.w);
        }

        foreach (Vector4 ball in balls)
        {
            Vector3 centre = ball;
            int count = Mathf.CeilToInt(4f * Mathf.PI * ball.w * ball.w * cardsPerMetre);
            for (int i = 0; i < count; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / count, round = i * 2.39996f, flat = Mathf.Sqrt(1f - y * y);
                Vector3 outwards = new(Mathf.Cos(round) * flat, y, Mathf.Sin(round) * flat);
                float depth = Range(0.82f, 1.04f);
                Vector3 point = centre + outwards * (ball.w * depth);

                bool buried = false;
                foreach (Vector4 other in balls)
                    if (other != ball && Vector3.Distance(point, other) < other.w * 0.8f) buried = true;
                if (buried) continue;

                Vector3 normal = (outwards * 0.65f + (point - middle).normalized * 0.5f + Vector3.up * 0.15f).normalized;
                float height = Mathf.InverseLerp(lowest, highest, point.y);
                float open = Mathf.Clamp01(Mathf.Lerp(0.15f, 1.05f, height) * Mathf.Lerp(0.45f, 1f, (depth - 0.82f) / 0.2f));
                Card(point, normal, cardSize * Range(0.75f, 1.25f), open, 0.55f);
            }
        }
    }

    /// <summary>A clipped hedge with rounded edges, standing on the ground.</summary>
    public void Hedge(Vector3 centre, Vector3 size, float cardsPerMetre, float cardSize)
    {
        Vector3 half = size * 0.5f;
        for (int face = 0; face < 6; face++)
        {
            if (face == 3) continue; // Nobody sees underneath.
            int axis = face / 2, u = (axis + 1) % 3, v = (axis + 2) % 3;
            float side = face % 2 == 0 ? 1f : -1f;
            int count = Mathf.CeilToInt(size[u] * size[v] * cardsPerMetre);
            for (int i = 0; i < count; i++)
            {
                Vector3 local = default;
                local[axis] = side * half[axis];
                local[u] = Range(-half[u], half[u]);
                local[v] = Range(-half[v], half[v]);

                // Round the edges off, and lean the light with them.
                const float edge = 0.22f;
                Vector3 inner = Vector3.Max(half - Vector3.one * edge, Vector3.zero);
                Vector3 core = new(Mathf.Clamp(local.x, -inner.x, inner.x), Mathf.Clamp(local.y, -half.y, inner.y), Mathf.Clamp(local.z, -inner.z, inner.z));
                Vector3 outwards = (local - core).normalized;
                Vector3 point = centre + core + outwards * edge * Range(0.7f, 1.12f);
                float height = Mathf.InverseLerp(-half.y, half.y, local.y);
                Card(point, (outwards + Vector3.up * 0.2f).normalized, cardSize * Range(0.75f, 1.25f), Mathf.Lerp(0.18f, 1f, Mathf.Pow(height, 0.7f)), 0.5f);
            }
        }
    }

    public void Card(Vector3 point, Vector3 normal, float size, float open, float tilt, Color? paint = null)
    {
        Vector3 facing = (normal + new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f)) * tilt).normalized;
        Quaternion turn = Quaternion.LookRotation(facing) * Quaternion.Euler(0f, 0f, Range(0f, 360f));
        float light = Range(0.82f, 1.16f), warm = Range(-0.08f, 0.1f);
        var tint = new Color(light * (1f + warm), light, light * (1f - warm), open);
        if (paint is Color p) tint = new Color(p.r * light, p.g * light, p.b * light, open);
        int first = vertices.Count;
        for (int i = 0; i < 4; i++)
        {
            var corner = new Vector2(i & 1, i >> 1);
            vertices.Add(point + turn * new Vector3((corner.x - 0.5f) * size, (corner.y - 0.5f) * size, 0f));
            normals.Add(normal);
            uvs.Add(corner);
            tints.Add(tint);
        }
        triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
    }

    public void WriteTo(Mesh mesh)
    {
        mesh.Clear();
        mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(tints);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    /// <summary>Paints a sprig of leaves: how light each spot is, and where there is a leaf at all.</summary>
    public static Texture2D PaintSprig(int resolution, int leaves, float leafLength, float leafWidth, int seed)
    {
        var random = new System.Random(seed);
        float Next(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
        var shade = new float[resolution * resolution];
        var cover = new float[resolution * resolution];
        for (int leaf = 0; leaf < leaves; leaf++)
        {
            // Later leaves lie on top, so they are lighter and closer to the middle.
            float order = leaf / (float)leaves, angle = Next(0f, Mathf.PI * 2f);
            float reach = Mathf.Lerp(0.33f, 0.05f, order) * Next(0.7f, 1.1f);
            Vector2 middle = new Vector2(0.5f, 0.5f) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
            float lean = angle + Next(-0.7f, 0.7f), length = leafLength * Next(0.8f, 1.2f), width = leafWidth * Next(0.8f, 1.2f), light = Mathf.Lerp(0.45f, 0.95f, order) + Next(-0.08f, 0.08f);
            Vector2 along = new(Mathf.Cos(lean), Mathf.Sin(lean)), across = new(-along.y, along.x);
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    Vector2 local = new Vector2((x + 0.5f) / resolution, (y + 0.5f) / resolution) - middle;
                    float l = Vector2.Dot(local, along) / length, w = Vector2.Dot(local, across) / width;
                    if (Mathf.Abs(l) >= 1f) continue;
                    float edge = Mathf.Pow(1f - l * l, 0.75f) * (1f - l * 0.35f);
                    float inside = Mathf.Clamp01((edge - Mathf.Abs(w)) * width * resolution * 0.5f + 0.5f);
                    if (inside <= 0f) continue;
                    float vein = Mathf.SmoothStep(0.78f, 1f, Mathf.Clamp01(Mathf.Abs(w) * 9f)), half = w > 0f ? 1f : 0.87f;
                    int i = y * resolution + x;
                    shade[i] = Mathf.Lerp(shade[i], light * vein * half, inside);
                    cover[i] = Mathf.Max(cover[i], inside);
                }
        }

        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        var pixels = new Color[shade.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            float s = cover[i] > 0f ? shade[i] : 0.5f;
            pixels[i] = new Color(s, s, s, cover[i]);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    /// <summary>Paints one round flower seen from the front.</summary>
    public static Texture2D PaintBloom(int resolution)
    {
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / resolution - Vector2.one * 0.5f;
                float r = p.magnitude * 2f, angle = Mathf.Atan2(p.y, p.x);
                float outer = 0.72f + 0.2f * Mathf.Abs(Mathf.Cos(angle * 3.5f)), inner = 0.42f + 0.14f * Mathf.Abs(Mathf.Cos(angle * 3.5f + 1.57f));
                float shade = r < inner ? Mathf.Lerp(0.55f, 1f, r / inner) : Mathf.Lerp(0.55f, 0.95f, (r - inner) / 0.3f);
                if (r < 0.17f) shade = 0.25f;
                texture.SetPixel(x, y, new Color(shade, shade, shade, Mathf.Clamp01((outer - r) * resolution * 0.25f + 0.5f)));
            }
        texture.Apply();
        return texture;
    }
}

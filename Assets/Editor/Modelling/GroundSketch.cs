using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

/// <summary>The shape of the land: a gentle lawn with mud pits sunk into it, and hills all round.</summary>
public class GroundSketch
{
    public struct Pit
    {
        public Vector2 Centre, Radii;
        public float Turn;
    }

    public readonly List<Pit> Pits = new();
    public readonly List<Vector2[]> Paths = new();
    /// <summary>Places where nothing grows, as centre, half size and turn in degrees.</summary>
    public readonly List<(Vector2 centre, Vector2 half, float turn)> Bare = new();

    const float PitDepth = 0.13f;

    static float Smooth(float from, float to, float value)
    {
        float t = Clamp01((value - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    static float Rough(float x, float z, float size) => PerlinNoise(x / size + 211.3f, z / size + 87.1f) * 2f - 1f;

    /// <summary>1 in the middle of a pit, 0 at its rim, and negative on the grass.</summary>
    float Muddiness(float x, float z)
    {
        float most = -10f;
        foreach (Pit pit in Pits)
        {
            Vector2 local = Quaternion.Euler(0f, 0f, pit.Turn) * (new Vector2(x, z) - pit.Centre);
            float around = Atan2(local.y, local.x);
            float edge = 1f + 0.1f * Sin(around * 2f + pit.Centre.x) + 0.08f * Sin(around * 3f + pit.Centre.y) + 0.05f * Sin(around * 5f + 1f);
            most = Max(most, 1f - new Vector2(local.x / pit.Radii.x, local.y / pit.Radii.y).magnitude / edge);
        }
        return most;
    }

    float PathAmount(float x, float z)
    {
        float nearest = 100f;
        var p = new Vector2(x, z);
        foreach (Vector2[] path in Paths)
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector2 a = path[i], along = path[i + 1] - a;
                nearest = Min(nearest, (p - a - along * Clamp01(Vector2.Dot(p - a, along) / along.sqrMagnitude)).magnitude);
            }
        return Smooth(1f, 0.45f, nearest + Rough(x, z, 0.8f) * 0.18f);
    }

    public float Height(float x, float z)
    {
        float fromMiddle = Max(Abs(x), Abs(z)), far = new Vector2(x, z).magnitude;
        float height = 0.035f * Rough(x, z, 5f) * Smooth(15f, 9f, fromMiddle);

        float mud = Muddiness(x, z);
        height -= PitDepth * Smooth(0.02f, 0.38f, mud);
        height += 0.03f * Smooth(-0.22f, -0.04f, mud) * Smooth(0.1f, -0.02f, mud);
        height += 0.018f * Rough(x, z, 0.45f) * Smooth(0f, 0.2f, mud);

        // Meadows roll away beyond the hedge.
        height += Smooth(18f, 75f, far) * (4f + 5f * Rough(x, z, 38f)) + Smooth(16f, 40f, far) * 0.7f * Rough(x, z, 13f);
        return height + Smooth(80f, 150f, far) * (9f + 7f * Rough(x, z, 60f));
    }

    Color Paint(float x, float z)
    {
        float mud = Muddiness(x, z), path = PathAmount(x, z) * Smooth(0.05f, -0.1f, mud);
        float grass = Smooth(-0.02f, -0.16f, mud) * (1f - path);
        foreach (var (centre, half, turn) in Bare)
        {
            Vector2 local = Quaternion.Euler(0f, 0f, turn) * (new Vector2(x, z) - centre);
            if (Abs(local.x) < half.x && Abs(local.y) < half.y) grass = 0f;
        }
        return new Color(grass, Clamp01(mud * 1.9f + 0.42f), path, 1f);
    }

    public void WriteTo(Mesh mesh)
    {
        // Small squares where people play, growing towards the horizon.
        const float inner = 15.6f, step = 0.2f;
        var lines = new List<float>();
        for (int i = 0; i <= RoundToInt(inner * 2f / step); i++) lines.Add(-inner + i * step);
        for (float at = inner, gap = 0.35f; at < 190f; gap *= 1.2f)
        {
            at += gap;
            lines.Add(at);
            lines.Insert(0, -at);
        }

        int n = lines.Count;
        var vertices = new Vector3[n * n];
        var normals = new Vector3[n * n];
        var colors = new Color32[n * n];
        var triangles = new List<int>();
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = lines[i], z = lines[j];
                const float e = 0.06f;
                vertices[j * n + i] = new Vector3(x, Height(x, z), z);
                normals[j * n + i] = new Vector3(Height(x - e, z) - Height(x + e, z), 2f * e, Height(x, z - e) - Height(x, z + e)).normalized;
                colors[j * n + i] = Paint(x, z);
                if (i == n - 1 || j == n - 1) continue;
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                triangles.AddRange((i + j) % 2 == 0 ? new[] { a, c, d, a, d, b } : new[] { a, c, b, b, c, d });
            }

        mesh.Clear();
        mesh.indexFormat = vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.colors32 = colors;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }
}

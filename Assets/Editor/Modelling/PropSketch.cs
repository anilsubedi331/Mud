using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds furniture, walls and other made things into one mesh with a submesh for each material.
/// Texture coordinates run along the grain of each piece, which the Prop shader paints wood and
/// stone with, and each piece gets its own stretch of it so no two planks match.
/// </summary>
public class PropSketch
{
    readonly List<Vector3> vertices = new();
    readonly List<Vector3> normals = new();
    readonly List<Vector3> grain = new();
    readonly List<Color> tints = new();
    readonly List<Material> materials = new();
    readonly List<List<int>> triangles = new();
    readonly System.Random random;

    /// <summary>Moves everything added from now on.</summary>
    public Matrix4x4 Place = Matrix4x4.identity;
    /// <summary>How much pieces differ in brightness.</summary>
    public float Variety = 0.12f;

    public PropSketch(int seed = 1) => random = new System.Random(seed);

    public Material[] Materials => materials.ToArray();
    public float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

    /// <summary>A block with softened edges. Jitter knocks it out of square, for stones and old timber.</summary>
    public void Block(Material material, Vector3 centre, Vector3 size, float bevel, Quaternion turn = default, Color? tint = null, float jitter = 0f)
    {
        if (turn == default) turn = Quaternion.identity;
        Vector3 half = size * 0.5f, inner = Vector3.Max(half - Vector3.one * bevel, Vector3.zero);
        bevel = Mathf.Min(bevel, Mathf.Min(half.x, Mathf.Min(half.y, half.z)));
        inner = half - Vector3.one * bevel;

        var knock = new Vector3[8];
        for (int i = 0; i < 8; i++) knock[i] = new Vector3(Range(-jitter, jitter), Range(-jitter, jitter), Range(-jitter, jitter));
        int longest = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        var offset = new Vector3(Range(0f, 40f), Range(0f, 40f), Range(0f, 40f));
        Color color = Vary(tint ?? Color.white);
        int start = vertices.Count;
        List<int> faces = TrianglesFor(material);

        const int n = 6; // Points along each side of a face: three round each edge.
        for (int face = 0; face < 6; face++)
        {
            int axis = face / 2, u = (axis + 1) % 3, v = (axis + 2) % 3;
            float side = face % 2 == 0 ? 1f : -1f;
            int first = vertices.Count;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    Vector3 corner = default, round = default;
                    corner[axis] = side * inner[axis];
                    corner[u] = Step(i, n) * inner[u];
                    corner[v] = Step(j, n) * inner[v];
                    round[axis] = side;
                    round[u] = Edge(i, n);
                    round[v] = Edge(j, n);
                    round.Normalize();
                    Vector3 local = corner + round * bevel;

                    Vector3 blend = new(local.x / size.x + 0.5f, local.y / size.y + 0.5f, local.z / size.z + 0.5f);
                    Vector3 nudge = Vector3.zero;
                    for (int k = 0; k < 8; k++)
                        nudge += knock[k] * ((k & 1) == 0 ? 1f - blend.x : blend.x) * ((k & 2) == 0 ? 1f - blend.y : blend.y) * ((k & 4) == 0 ? 1f - blend.z : blend.z);

                    Vector3 along = new(local[longest], local[(longest + 1) % 3], local[(longest + 2) % 3]);
                    Add(centre + turn * (local + nudge), turn * round, along + offset, color);
                }
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int a = first + j * n + i, b = a + 1, c = a + n, d = c + 1;
                    faces.AddRange(side > 0f ? new[] { a, b, d, a, d, c } : new[] { a, d, b, a, c, d });
                }
        }
    }

    static float Step(int i, int n) => i < n / 2 ? -1f : 1f;
    // How far the surface leans over the edge: right over, half way, not at all.
    static float Edge(int i, int n) => i switch { 0 => -1f, 1 => -0.414f, 2 => 0f, 3 => 0f, 4 => 0.414f, _ => 1f };

    /// <summary>A round shape turned on a lathe, from a list of radius and height.</summary>
    public void Turned(Material material, Vector3 centre, Color? tint, int sides, params Vector2[] outline) =>
        Turned(material, centre, Quaternion.identity, tint, sides, outline);

    public void Turned(Material material, Vector3 centre, Quaternion turn, Color? tint, int sides, params Vector2[] outline)
    {
        Color color = Vary(tint ?? Color.white);
        var offset = new Vector3(Range(0f, 40f), Range(0f, 40f), Range(0f, 40f));
        List<int> faces = TrianglesFor(material);
        for (int segment = 0; segment < outline.Length - 1; segment++)
        {
            Vector2 low = outline[segment], high = outline[segment + 1], along = high - low;
            var flat = new Vector2(along.y, -along.x).normalized;
            // Smooth over gentle bends, and keep sharp ones crisp.
            Vector2 startNormal = segment > 0 ? Soften(flat, outline[segment] - outline[segment - 1]) : flat;
            Vector2 endNormal = segment < outline.Length - 2 ? Soften(flat, outline[segment + 2] - outline[segment + 1]) : flat;
            int first = vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * 2f * Mathf.PI / sides;
                var outwards = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Add(centre + turn * (outwards * low.x + Vector3.up * low.y), turn * (outwards * startNormal.x + Vector3.up * startNormal.y), new Vector3(low.y, outwards.x * low.x, outwards.z * low.x) + offset, color);
                Add(centre + turn * (outwards * high.x + Vector3.up * high.y), turn * (outwards * endNormal.x + Vector3.up * endNormal.y), new Vector3(high.y, outwards.x * high.x, outwards.z * high.x) + offset, color);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = first + i * 2, b = a + 1, c = a + 2, d = a + 3;
                faces.AddRange(new[] { a, c, b, b, c, d });
            }
        }
    }

    static Vector2 Soften(Vector2 normal, Vector2 neighbour)
    {
        var other = new Vector2(neighbour.y, -neighbour.x).normalized;
        return Vector2.Dot(normal, other) > 0.55f ? (normal + other).normalized : normal;
    }

    public void Ball(Material material, Vector3 centre, Vector3 radii, Color? tint = null, int rows = 9)
    {
        var outline = new Vector2[rows + 1];
        for (int i = 0; i <= rows; i++)
        {
            float tilt = Mathf.PI * (i / (float)rows - 0.5f);
            outline[i] = new Vector2(Mathf.Cos(tilt) * radii.x, Mathf.Sin(tilt) * radii.y);
        }
        Turned(material, centre, tint, rows * 2, outline);
    }

    /// <summary>A rope, pole or stem along a path.</summary>
    public void Rope(Material material, float radius, Color? tint, int sides, params Vector3[] path)
    {
        Color color = Vary(tint ?? Color.white);
        List<int> faces = TrianglesFor(material);
        int first = vertices.Count;
        float travelled = Range(0f, 40f);
        Quaternion frame = Quaternion.LookRotation((path[1] - path[0]).normalized);
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 along = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            frame = Quaternion.FromToRotation(frame * Vector3.forward, along) * frame;
            if (i > 0) travelled += Vector3.Distance(path[i], path[i - 1]);
            for (int s = 0; s <= sides; s++)
            {
                float angle = s * 2f * Mathf.PI / sides;
                Vector3 outwards = frame * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Add(path[i] + outwards * radius, outwards, new Vector3(travelled, Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius), color);
            }
        }
        for (int i = 0; i < path.Length - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = first + i * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                faces.AddRange(new[] { a, b, c, b, d, c });
            }
    }

    /// <summary>A sheet of cloth. Its shape is a position for each spot from 0 to 1 across and down.</summary>
    public void Sheet(Material material, int across, int down, Func<float, float, Vector3> shape, Func<float, float, Color> tint = null)
    {
        int first = vertices.Count;
        List<int> faces = TrianglesFor(material);
        for (int j = 0; j <= down; j++)
            for (int i = 0; i <= across; i++)
            {
                float u = i / (float)across, v = j / (float)down;
                const float e = 0.004f;
                Vector3 du = shape(Mathf.Min(u + e, 1f), v) - shape(Mathf.Max(u - e, 0f), v), dv = shape(u, Mathf.Min(v + e, 1f)) - shape(u, Mathf.Max(v - e, 0f));
                Add(shape(u, v), Vector3.Cross(du, dv).normalized, new Vector3(u, v, 0f), tint?.Invoke(u, v) ?? Color.white);
            }
        for (int j = 0; j < down; j++)
            for (int i = 0; i < across; i++)
            {
                int a = first + j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
                faces.AddRange(new[] { a, b, c, b, d, c });
            }
    }

    /// <summary>Darkens everything added so far near a surface below it, as if light could not get in.</summary>
    public void Ground(float level, float reach, float strength = 0.45f)
    {
        for (int i = 0; i < vertices.Count; i++)
        {
            Color tint = tints[i];
            tint.a *= Mathf.Lerp(1f - strength, 1f, Mathf.SmoothStep(0f, 1f, (vertices[i].y - level) / reach));
            tints[i] = tint;
        }
    }

    Color Vary(Color tint)
    {
        float light = 1f + Range(-Variety, Variety), warm = Range(-Variety, Variety) * 0.25f;
        return new Color(tint.r * light * (1f + warm), tint.g * light, tint.b * light * (1f - warm), tint.a);
    }

    void Add(Vector3 position, Vector3 normal, Vector3 along, Color tint)
    {
        vertices.Add(Place.MultiplyPoint3x4(position));
        normals.Add(Place.MultiplyVector(normal).normalized);
        grain.Add(along);
        tints.Add(tint);
    }

    List<int> TrianglesFor(Material material)
    {
        int slot = materials.IndexOf(material);
        if (slot < 0)
        {
            slot = materials.Count;
            materials.Add(material);
            triangles.Add(new List<int>());
        }
        return triangles[slot];
    }

    public void WriteTo(Mesh mesh)
    {
        mesh.Clear();
        mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, grain);
        mesh.SetColors(tints);
        mesh.subMeshCount = triangles.Count;
        for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateBounds();
    }
}

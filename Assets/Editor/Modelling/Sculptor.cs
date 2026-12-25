using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

/// <summary>Turns sculpted fields into meshes, with a submesh for each material.</summary>
public class Sculptor
{
    public struct Vertex
    {
        public float3 Position, Normal;
        public Color Tint; // Alpha is how open to the sky the spot is.
        public BoneWeight Bones;
    }

    readonly List<Vertex> vertices = new();
    readonly List<Material> materials = new();
    readonly List<List<int>> triangles = new();

    /// <summary>The whole object, used to darken places that other parts crowd.</summary>
    public Sdf.Field Surroundings;
    /// <summary>Which bones move a spot.</summary>
    public Func<float3, BoneWeight> Bones;

    public Material[] Materials => materials.ToArray();
    public int VertexCount => vertices.Count;

    /// <summary>Covers a field's surface with triangles about as big as the given detail, in metres.</summary>
    public void Add(Material material, Sdf.Field field, float3 from, float3 to, float detail, Func<float3, float3, Color> tint = null)
    {
        int3 cells = (int3)ceil((to - from) / detail) + 1;
        int3 corners = cells + 1;
        int Index(int x, int y, int z) => x + corners.x * (y + corners.y * z);
        var values = new float[corners.x * corners.y * corners.z];

        // Measure coarse blocks first, and only fill in the ones the surface might cross.
        const int block = 6;
        float blockReach = detail * block * 0.5f * sqrt(3f) * 1.7f;
        int3 blocks = (corners + block - 1) / block;
        Parallel.For(0, blocks.x * blocks.y * blocks.z, i =>
        {
            int3 low = new int3(i % blocks.x, i / blocks.x % blocks.y, i / blocks.x / blocks.y) * block;
            int3 high = min(low + block, corners);
            float middle = field(from + ((float3)low + block * 0.5f) * detail);
            bool near = abs(middle) < blockReach;
            for (int z = low.z; z < high.z; z++)
                for (int y = low.y; y < high.y; y++)
                    for (int x = low.x; x < high.x; x++)
                        values[Index(x, y, z)] = near ? field(from + new float3(x, y, z) * detail) : middle;
        });

        // One vertex in each cell the surface passes through.
        var cellVertex = new int[values.Length];
        var points = new List<float3>();
        for (int z = 0; z < cells.z; z++)
            for (int y = 0; y < cells.y; y++)
                for (int x = 0; x < cells.x; x++)
                {
                    float3 sum = 0f;
                    int crossings = 0;
                    for (int edge = 0; edge < 12; edge++)
                    {
                        int axis = edge / 4;
                        int3 a = 0;
                        a[(axis + 1) % 3] = edge & 1;
                        a[(axis + 2) % 3] = edge >> 1 & 1;
                        int3 b = a;
                        b[axis] = 1;
                        float va = values[Index(x + a.x, y + a.y, z + a.z)], vb = values[Index(x + b.x, y + b.y, z + b.z)];
                        if (va < 0f == vb < 0f) continue;
                        sum += lerp(a, b, va / (va - vb));
                        crossings++;
                    }
                    if (crossings == 0) continue;
                    cellVertex[Index(x, y, z)] = points.Count + 1;
                    points.Add(from + (new float3(x, y, z) + sum / crossings) * detail);
                }

        var faces = new List<int>();
        for (int z = 1; z < cells.z; z++)
            for (int y = 1; y < cells.y; y++)
                for (int x = 1; x < cells.x; x++)
                {
                    bool inside = values[Index(x, y, z)] < 0f;
                    if (inside != values[Index(x + 1, y, z)] < 0f)
                        Quad(faces, inside, cellVertex[Index(x, y - 1, z - 1)], cellVertex[Index(x, y, z - 1)], cellVertex[Index(x, y, z)], cellVertex[Index(x, y - 1, z)]);
                    if (inside != values[Index(x, y + 1, z)] < 0f)
                        Quad(faces, inside, cellVertex[Index(x - 1, y, z - 1)], cellVertex[Index(x - 1, y, z)], cellVertex[Index(x, y, z)], cellVertex[Index(x, y, z - 1)]);
                    if (inside != values[Index(x, y, z + 1)] < 0f)
                        Quad(faces, inside, cellVertex[Index(x - 1, y - 1, z)], cellVertex[Index(x, y - 1, z)], cellVertex[Index(x, y, z)], cellVertex[Index(x - 1, y, z)]);
                }

        var shaped = new Vertex[points.Count];
        Parallel.For(0, points.Count, i =>
        {
            float3 p = points[i], start = p;
            for (int step = 0; step < 3; step++)
            {
                float3 slope = Slope(field, p, detail * 0.35f);
                p -= slope * clamp(field(p) / max(dot(slope, slope), 0.2f), -detail * 0.6f, detail * 0.6f);
            }
            if (distance(p, start) > detail * 1.2f) p = start;

            float3 normal = normalizesafe(Slope(field, p, detail * 0.45f), up());
            Color color = tint?.Invoke(p, normal) ?? Color.white;
            color.a = Openness(p, normal);
            shaped[i] = new Vertex { Position = p, Normal = normal, Tint = color, Bones = Bones?.Invoke(p) ?? default };
        });

        int offset = vertices.Count;
        vertices.AddRange(shaped);
        List<int> list = TrianglesFor(material);
        foreach (int face in faces) list.Add(face + offset);
    }

    static void Quad(List<int> faces, bool inside, int a, int b, int c, int d)
    {
        if (a == 0 || b == 0 || c == 0 || d == 0) return;
        if (inside) (b, d) = (d, b);
        faces.AddRange(new[] { a - 1, c - 1, b - 1, a - 1, d - 1, c - 1 });
    }

    static float3 Slope(Sdf.Field field, float3 p, float step) => new float3(
        field(p + new float3(step, 0f, 0f)) - field(p - new float3(step, 0f, 0f)),
        field(p + new float3(0f, step, 0f)) - field(p - new float3(0f, step, 0f)),
        field(p + new float3(0f, 0f, step)) - field(p - new float3(0f, 0f, step))) / (2f * step);

    float Openness(float3 p, float3 normal)
    {
        if (Surroundings == null) return 1f;
        float crowded = 0f, weight = 1f;
        for (int i = 1; i <= 5; i++)
        {
            float reach = 0.014f * i * i * 0.6f + 0.004f;
            crowded += weight * max(0f, reach - Surroundings(p + normal * reach)) / reach;
            weight *= 0.8f;
        }
        // Limbs that touch while standing move apart in play, so nothing is ever fully black.
        return clamp(1f - crowded * 0.32f, 0.4f, 1f);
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

    /// <summary>
    /// Writes the mesh with its pivot at the given spot. Texture channel 1 keeps where each
    /// vertex sits on the undeformed model, so mud can find it however the body bends. Upright
    /// props also get a wood grain that runs up them.
    /// </summary>
    public void WriteTo(Mesh mesh, float3 pivot, Matrix4x4[] bindposes = null, bool upright = false)
    {
        var positions = new Vector3[vertices.Count];
        var normals = new Vector3[vertices.Count];
        var rest = new Vector3[vertices.Count];
        var tints = new Color32[vertices.Count];
        var weights = new BoneWeight[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            Vertex v = vertices[i];
            positions[i] = v.Position - pivot;
            normals[i] = v.Normal;
            rest[i] = v.Position;
            tints[i] = v.Tint;
            weights[i] = v.Bones;
        }

        mesh.Clear();
        mesh.indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = positions;
        mesh.normals = normals;
        mesh.colors32 = tints;
        if (upright) mesh.SetUVs(0, rest.Select(p => new Vector3(p.y, p.x, p.z)).ToArray());
        else mesh.SetUVs(1, rest);
        if (bindposes != null)
        {
            mesh.boneWeights = weights;
            mesh.bindposes = bindposes;
        }
        mesh.subMeshCount = triangles.Count;
        for (int i = 0; i < triangles.Count; i++)
            mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateBounds();
        mesh.Optimize();
    }
}

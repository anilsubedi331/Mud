using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Builds one smooth mesh out of simple rounded shapes, with a submesh for each material.</summary>
public class MeshSketch
{
    /// <summary>One cross-section of a Loft: its height, its half-width and half-depth, and how far it sits forward.</summary>
    public readonly struct Ring
    {
        public readonly float Y, X, Z, Forward;
        public Ring(float y, float x, float z, float forward = 0f) { Y = y; X = x; Z = z; Forward = forward; }

        public static Ring Smooth(Ring a, Ring b, Ring c, Ring d, float t) => new(
            Curve(a.Y, b.Y, c.Y, d.Y, t), Mathf.Max(0f, Curve(a.X, b.X, c.X, d.X, t)),
            Mathf.Max(0f, Curve(a.Z, b.Z, c.Z, d.Z, t)), Curve(a.Forward, b.Forward, c.Forward, d.Forward, t));

        static float Curve(float a, float b, float c, float d, float t) => 0.5f * (2f * b + (c - a) * t
            + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
    }

    const int Sides = 28;
    const int StepsPerRing = 5;

    readonly List<Vector3> vertices = new();
    readonly List<Vector3> normals = new();
    readonly List<Material> materials = new();
    readonly List<List<int>> triangles = new();

    public Material[] Materials => materials.ToArray();

    /// <summary>A closed, rounded shape through a stack of rings, listed from bottom to top.</summary>
    public void Loft(Material material, Matrix4x4 place, params Ring[] rings)
    {
        var smooth = new List<Ring>();
        for (int i = 0; i < rings.Length - 1; i++)
        {
            Ring before = rings[Mathf.Max(0, i - 1)], after = rings[Mathf.Min(rings.Length - 1, i + 2)];
            for (int step = 0; step < StepsPerRing; step++)
                smooth.Add(Ring.Smooth(before, rings[i], rings[i + 1], after, step / (float)StepsPerRing));
        }
        smooth.Add(rings[^1]);

        Grid(material, place, smooth.Count, (row, angle) =>
        {
            Ring ring = smooth[row];
            return new Vector3(Mathf.Sin(angle) * ring.X, ring.Y, Mathf.Cos(angle) * ring.Z + ring.Forward);
        });
    }

    /// <summary>An ellipsoid whose surface can be pushed around by an optional shaping function.</summary>
    public void Blob(Material material, Matrix4x4 place, Vector3 radii, Func<Vector3, Vector3> shape = null)
    {
        int rows = shape != null ? 49 : 21;
        Grid(material, place, rows, (row, angle) =>
        {
            float tilt = Mathf.PI * (row / (rows - 1f) - 0.5f);
            var direction = new Vector3(Mathf.Sin(angle) * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Cos(angle) * Mathf.Cos(tilt));
            return Vector3.Scale(shape != null ? shape(direction) : direction, radii);
        }, shape != null ? 72 : Sides);
    }

    /// <summary>A round-ended tube along a smooth path.</summary>
    public void Tube(Material material, float radius, params Vector3[] path)
    {
        const int capRows = 5;
        int last = path.Length - 1;
        Grid(material, Matrix4x4.identity, path.Length + capRows * 2, (row, angle) =>
        {
            int i = Mathf.Clamp(row - capRows, 0, last);
            Vector3 along = (path[Mathf.Min(i + 1, last)] - path[Mathf.Max(i - 1, 0)]).normalized;

            // Rows before the first point and after the last one close the tube with half a ball.
            float beyond = row < capRows ? (row - capRows) / (float)capRows
                : row > last + capRows ? (row - last - capRows) / (float)capRows : 0f;
            float tilt = beyond * Mathf.PI * 0.5f;

            Quaternion turn = Quaternion.FromToRotation(Vector3.up, along);
            var round = new Vector3(Mathf.Sin(angle) * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Cos(angle) * Mathf.Cos(tilt));
            return path[i] + turn * round * radius;
        });
    }

    public void WriteTo(Mesh mesh)
    {
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.subMeshCount = triangles.Count;
        for (int i = 0; i < triangles.Count; i++)
            mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateBounds();
    }

    void Grid(Material material, Matrix4x4 place, int rows, Func<int, float, Vector3> point, int sides = Sides)
    {
        var shape = new List<Vector3>();
        var faces = new List<int>();

        for (int row = 0; row < rows; row++)
            for (int side = 0; side < sides; side++)
                shape.Add(place.MultiplyPoint3x4(point(row, side * 2f * Mathf.PI / sides)));

        for (int row = 0; row < rows - 1; row++)
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                int a = row * sides + side, b = row * sides + next;
                int c = a + sides, d = b + sides;
                faces.AddRange(new[] { a, b, c, b, d, c });
            }

        Cap(shape, faces, 0, sides, false);
        Cap(shape, faces, (rows - 1) * sides, sides, true);
        Append(material, shape, faces);
    }

    static void Cap(List<Vector3> shape, List<int> faces, int firstVertex, int sides, bool top)
    {
        Vector3 centre = Vector3.zero;
        for (int side = 0; side < sides; side++)
            centre += shape[firstVertex + side] / sides;

        int middle = shape.Count;
        shape.Add(centre);
        for (int side = 0; side < sides; side++)
        {
            int a = firstVertex + side, b = firstVertex + (side + 1) % sides;
            faces.AddRange(top ? new[] { a, b, middle } : new[] { b, a, middle });
        }
    }

    void Append(Material material, List<Vector3> shape, List<int> faces)
    {
        var shapeNormals = new Vector3[shape.Count];
        for (int i = 0; i < faces.Count; i += 3)
        {
            Vector3 a = shape[faces[i]], b = shape[faces[i + 1]], c = shape[faces[i + 2]];
            Vector3 normal = Vector3.Cross(b - a, c - a);
            for (int corner = 0; corner < 3; corner++)
                shapeNormals[faces[i + corner]] += normal;
        }

        int slot = materials.IndexOf(material);
        if (slot < 0)
        {
            slot = materials.Count;
            materials.Add(material);
            triangles.Add(new List<int>());
        }

        int offset = vertices.Count;
        vertices.AddRange(shape);
        foreach (Vector3 normal in shapeNormals)
            normals.Add(normal.normalized);
        foreach (int index in faces)
            triangles[slot].Add(index + offset);
    }
}

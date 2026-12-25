using Unity.Mathematics;
using static Unity.Mathematics.math;

/// <summary>
/// Building blocks for sculpting. Each one returns how far a point is from a shape's surface,
/// negative inside, so shapes can be blended together like clay.
/// </summary>
public static class Sdf
{
    public delegate float Field(float3 p);

    public static float Sphere(float3 p, float3 centre, float radius) => length(p - centre) - radius;

    public static float Ellipsoid(float3 p, float3 centre, float3 radii)
    {
        p -= centre;
        float near = length(p / radii);
        float slope = length(p / (radii * radii));
        return slope < 1e-6f ? -cmin(radii) : near * (near - 1f) / slope;
    }

    /// <summary>A rounded stick that can be thicker at one end.</summary>
    public static float Limb(float3 p, float3 a, float3 b, float radiusA, float radiusB)
    {
        float3 along = b - a;
        float t = saturate(dot(p - a, along) / max(dot(along, along), 1e-8f));
        return length(p - a - along * t) - lerp(radiusA, radiusB, t);
    }

    public static float Box(float3 p, float3 centre, float3 halfSize, float rounding)
    {
        float3 q = abs(p - centre) - halfSize + rounding;
        return length(max(q, 0f)) + min(cmax(q), 0f) - rounding;
    }

    public static float Ring(float3 p, float3 centre, float2 radii, float thickness)
    {
        p -= centre;
        float2 flat = p.xz / radii;
        float scale = cmin(radii);
        return length(new float2((length(flat) - 1f) * scale, p.y)) - thickness;
    }

    /// <summary>An upright cylinder with softened rims.</summary>
    public static float Drum(float3 p, float3 centre, float radius, float halfHeight, float rounding)
    {
        p -= centre;
        float2 q = new float2(length(p.xz) - radius, abs(p.y) - halfHeight) + rounding;
        return length(max(q, 0f)) + min(max(q.x, q.y), 0f) - rounding;
    }

    public static float Join(float a, float b) => min(a, b);

    /// <summary>Joins two shapes with a soft seam of roughly the given width.</summary>
    public static float Blend(float a, float b, float width)
    {
        float h = max(width - abs(a - b), 0f) / width;
        return min(a, b) - h * h * width * 0.25f;
    }

    public static float Cut(float shape, float tool, float width) => -Blend(-shape, tool, width);
    public static float Overlap(float a, float b, float width) => -Blend(-a, -b, width);

    /// <summary>Turns a solid into a thin layer lying on its surface.</summary>
    public static float Layer(float shape, float height, float thickness) => abs(shape - height) - thickness;

    public static float3 Turn(float3 p, float3 pivot, float3 degrees) =>
        mul(inverse(Unity.Mathematics.quaternion.Euler(radians(degrees))), p - pivot);

    public static float3 Mirror(float3 p) => new(abs(p.x), p.y, p.z);

    /// <summary>Smooth random bumps from about -1 to 1.</summary>
    public static float Bumps(float3 p, float3 frequency) => noise.snoise(p * frequency);
}

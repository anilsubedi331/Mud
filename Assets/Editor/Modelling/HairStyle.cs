using System.Collections.Generic;
using Unity.Mathematics;
using static Unity.Mathematics.math;
using static Sdf;

/// <summary>A head of hair made from a close cap and thick locks that follow the scalp.</summary>
public class HairStyle
{
    static readonly float3 Centre = new(0f, 1.32f, -0.012f);
    static readonly float3 Scalp = new(0.238f, 0.234f, 0.232f);
    const int Steps = 11;

    readonly List<Lock> locks = new();
    float capHeight = 0.014f;
    float hairline = 1.425f, nape = 1.155f;
    float grooves = 0.017f;

    /// <summary>Something colourful that holds the hair, or null.</summary>
    public Field Tie { get; private set; }

    class Lock
    {
        public readonly float3[] Points = new float3[Steps];
        public readonly float[] Widths = new float[Steps];
        public float3 Middle;
        public float Reach;

        public float Distance(float3 p)
        {
            float rough = distance(p, Middle) - Reach;
            if (rough > 0.05f) return rough;
            float d = 1f;
            for (int i = 0; i < Steps - 1; i++)
                d = min(d, Limb(p, Points[i], Points[i + 1], Widths[i], Widths[i + 1]));
            return d;
        }

        public void Measure()
        {
            Middle = (Points[0] + Points[Steps / 2] + Points[Steps - 1]) / 3f;
            for (int i = 0; i < Steps; i++) Reach = max(Reach, distance(Middle, Points[i]) + Widths[i]);
        }
    }

    public float Shape(float3 p, float head)
    {
        // The cap covers everything above a line from the forehead to the nape.
        float across = saturate((p.z + 0.2f) / 0.4f);
        float line = lerp(nape, hairline, across * across * (3f - 2f * across));
        float d = Overlap(head - capHeight, (line - p.y) * 0.8f, 0.02f);
        foreach (Lock strand in locks)
            d = Blend(d, strand.Distance(p), grooves);
        return d + 0.0016f * Bumps(p, float3(38f, 9f, 38f));
    }

    /// <summary>A point over the scalp. 0 degrees round is the front, 90 the right ear, and 90 up is the crown.</summary>
    static float3 Over(float round, float up, float lift)
    {
        float a = radians(round), e = radians(up);
        return Centre + float3(sin(a) * cos(e), sin(e), cos(a) * cos(e)) * (Scalp + lift);
    }

    void Add(float2 root, float2 tip, float width, float tipWidth, float lift = 0.012f, float puff = 0.012f, float tipLift = 0f)
    {
        var strand = new Lock();
        for (int i = 0; i < Steps; i++)
        {
            float t = i / (Steps - 1f);
            float2 at = lerp(root, tip, t);
            strand.Points[i] = Over(at.x, at.y, lift + sin(t * PI) * puff + t * t * tipLift);
            strand.Widths[i] = lerp(width, tipWidth, pow(t, 1.6f)) * lerp(0.7f, 1f, saturate(t * 4f));
        }
        strand.Measure();
        locks.Add(strand);
    }

    void AddFree(float width, float tipWidth, params float3[] path)
    {
        var strand = new Lock();
        for (int i = 0; i < Steps; i++)
        {
            float t = i / (Steps - 1f), at = t * (path.Length - 1);
            int k = min((int)at, path.Length - 2);
            float3 before = path[max(k - 1, 0)], a = path[k], b = path[k + 1], after = path[min(k + 2, path.Length - 1)];
            float u = at - k;
            strand.Points[i] = 0.5f * (2f * a + (b - before) * u + (2f * before - 5f * a + 4f * b - after) * u * u + (3f * a - before - 3f * b + after) * u * u * u);
            strand.Widths[i] = lerp(width, tipWidth, t * t);
        }
        strand.Measure();
        locks.Add(strand);
    }

    static float Vary(int i, float amount) => (frac(sin(i * 12.9898f) * 43758.547f) - 0.5f) * 2f * amount;

    /// <summary>Short at the sides with a big tousled sweep in front.</summary>
    public static HairStyle Swept()
    {
        var hair = new HairStyle();
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < 9; i++)
            {
                float round = 92f + (i + layer * 0.5f) * 21f;
                hair.Add(float2(round, 78f - layer * 34f), float2(round + 14f + Vary(i, 8f), 8f - layer * 28f + Vary(i + 20, 7f)), 0.046f, 0.012f, 0.002f, 0.012f, 0.014f);
            }
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 3; i++)
                hair.Add(float2(side * (60f + i * 14f), 60f), float2(side * (74f + i * 14f), 13f - i * 5f), 0.036f, 0.011f, 0f, 0.01f, 0.006f);

        // The sweep starts at a parting on the left and rolls over to the right.
        for (int i = 0; i < 8; i++)
        {
            float back = i / 7f;
            hair.Add(float2(-48f - back * 60f, 50f + back * 28f), float2(44f + back * 26f + Vary(i, 5f), 34f + back * 34f), lerp(0.045f, 0.04f, back), 0.016f, 0.02f, lerp(0.062f, 0.04f, back), 0.018f);
        }
        hair.Add(float2(-46f, 48f), float2(18f, 27f), 0.036f, 0.01f, 0.014f, 0.04f, 0.022f);
        hair.Add(float2(-50f, 46f), float2(-24f, 25f), 0.028f, 0.009f, 0.01f, 0.02f, 0.016f);
        return hair;
    }

    /// <summary>A round cloud of tight curls.</summary>
    public static HairStyle Curls()
    {
        var hair = new HairStyle { capHeight = 0.03f, grooves = 0.014f, hairline = 1.43f, nape = 1.17f };
        const int count = 150;
        for (int i = 0; i < count; i++)
        {
            float y = 1f - (i + 0.5f) / count * 1.45f, round = i * 137.508f % 360f;
            float up = degrees(asin(y));
            float front = cos(radians(round));
            if (up < lerp(-22f, 34f, smoothstep(-0.35f, 0.75f, front))) continue;
            float size = 0.034f + Vary(i, 0.007f);
            hair.Add(float2(round, up), float2(round + 7f, up + 4f), size, size * 0.9f, 0.036f + Vary(i + 50, 0.012f), 0.004f);
        }
        return hair;
    }

    /// <summary>Combed back into a bouncy ponytail, with a loose fringe.</summary>
    public static HairStyle Ponytail()
    {
        var hair = new HairStyle { grooves = 0.014f, hairline = 1.44f, nape = 1.17f };
        for (int i = 0; i < 20; i++)
        {
            float round = -180f + i * 18f, front = cos(radians(round));
            float start = lerp(-16f, 40f, smoothstep(-0.7f, 0.8f, front));
            float turn = round < 0f ? -180f : 180f;
            hair.Add(float2(round, start), float2(lerp(round, turn, 0.85f), 60f), 0.036f, 0.028f, -0.004f, 0.018f);
        }
        float3 knot = float3(0f, 1.545f, -0.17f);
        for (int i = 0; i < 7; i++)
        {
            float a = i * 2f * PI / 6f;
            float3 spread = i == 6 ? 0f : float3(cos(a), sin(a) * 0.4f, sin(a)) * 0.034f;
            hair.AddFree(0.034f, 0.009f, knot + spread * 0.5f, knot + spread * 1.7f + float3(0f, 0.085f, -0.07f), knot + spread * 2.1f + float3(0f, -0.02f, -0.19f), knot + spread * 1.7f + float3(Vary(i, 0.02f), -0.24f + Vary(i + 9, 0.03f), -0.2f), knot + spread * 0.7f + float3(Vary(i + 3, 0.03f), -0.41f, -0.13f));
        }
        for (int i = 0; i < 5; i++)
            hair.Add(float2(22f - i * 6f, 62f), float2(48f - i * 25f, 24f + i % 2 * 4f), 0.032f, 0.01f, 0.01f, 0.03f, 0.014f);
        hair.Add(float2(50f, 45f), float2(68f, -12f), 0.02f, 0.007f, 0.006f, 0.014f, 0.012f);
        hair.Add(float2(-42f, 48f), float2(-66f, -8f), 0.022f, 0.007f, 0.006f, 0.014f, 0.012f);
        hair.Tie = p => Ring(Turn(p, knot + float3(0f, 0.022f, -0.012f), float3(38f, 0f, 0f)), 0f, 0.04f, 0.021f) + 0.004f * sin(atan2(p.x, p.y - knot.y) * 9f);
        return hair;
    }

    /// <summary>A chin-length bob with a full fringe.</summary>
    public static HairStyle Bob()
    {
        var hair = new HairStyle { grooves = 0.026f, hairline = 1.42f, nape = 1.12f };
        for (int i = 0; i < 25; i++)
        {
            float round = 55f + i * 10.4f, thick = 0.036f + Vary(i, 0.006f);
            float3 crown = Over(round, 76f, 0.01f), side = Over(round, 30f, 0.034f + Vary(i + 7, 0.004f)), low = Over(round, -12f, 0.052f), tip = Over(round, -34f, 0.026f);
            tip.y = 1.12f + Vary(i, 0.012f);
            hair.AddFree(thick, 0.02f, crown, side, low, tip);
        }
        for (int i = 0; i < 12; i++)
        {
            float t = i / 11f * 2f - 1f;
            hair.Add(float2(t * 34f - 8f, 80f), float2(t * 49f, 23f - abs(t) * 8f + Vary(i, 2f)), 0.034f, 0.013f, 0.012f, 0.026f, 0.006f);
        }
        return hair;
    }
}

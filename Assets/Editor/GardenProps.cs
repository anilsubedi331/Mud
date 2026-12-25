using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using static Unity.Mathematics.math;
using Random = System.Random;

/// <summary>Models everything that stands in the garden, each with simple solid shapes for walking into.</summary>
public class GardenProps
{
    const string Folder = "Assets/World";

    readonly Transform garden;
    readonly GroundSketch ground;

    public readonly Material Mud, WhitePaint, Timber, DarkTimber, Bark, Stone, Straw, Terracotta, Linen, Cloth, Icing, Sweet, Metal, Bulb, Leaves, HedgeLeaves, Blooms, LeafShade;

    public GardenProps(Transform garden, GroundSketch ground)
    {
        this.garden = garden;
        this.ground = ground;
        Mud = Paint("Thrown Mud", Palette.Mud, 0.72f, 0.35f);
        WhitePaint = Paint("White Paint", Palette.WhitePaint, 0.25f, wood: 0.22f);
        Timber = Paint("Timber", Palette.Timber, 0.2f, wood: 1f);
        DarkTimber = Paint("Dark Timber", Palette.DarkTimber, 0.2f, wood: 1f);
        Bark = Paint("Bark", Palette.Bark, 0.08f, wood: 1f);
        Stone = Paint("Stone", Palette.Stone, 0.12f, stone: 1f);
        Straw = Paint("Straw", Palette.Straw, 0.1f, fuzz: 0.4f, straw: 1f);
        Terracotta = Paint("Terracotta", Palette.Terracotta, 0.2f, stone: 0.35f);
        Linen = Paint("Linen", Palette.Linen, 0.1f, fuzz: 0.4f, glow: new Color(0.3f, 0.26f, 0.2f), twoSided: true);
        Cloth = Paint("Coloured Cloth", Color.white, 0.1f, fuzz: 0.2f, glow: new Color(0.42f, 0.3f, 0.24f), twoSided: true);
        Icing = Paint("Icing", Palette.Icing, 0.5f, glow: new Color(0.3f, 0.18f, 0.18f));
        Sweet = Paint("Glossy", Color.white, 0.7f, 0.5f);
        Metal = Paint("Metal", Palette.Metal, 0.55f, 0.6f);
        Bulb = Paint("Bulb", new Color(0.5f, 0.3f, 0.15f), 0.6f, shine: new Color(1.5f, 0.72f, 0.22f));
        LeafShade = Paint("Leaf Shade", new Color(0.24f, 0.4f, 0.17f), 0f, 0f);
        Texture2D sprig = SaveTexture("Leaves", () => LeafSketch.PaintSprig(256, 34, 0.155f, 0.068f, 4));
        Texture2D bloom = SaveTexture("Bloom", () => LeafSketch.PaintBloom(128));
        Leaves = PaintLeaves("Tree Leaves", Palette.Leaf, Palette.SunnyLeaf, sprig, 1f);
        HedgeLeaves = PaintLeaves("Hedge Leaves", Palette.HedgeLeaf, Palette.SunnyHedge, sprig, 0.25f);
        Blooms = PaintLeaves("Blooms", Color.white, Color.white, bloom, 0.4f);
    }

    // ---------------------------------------------------------------- Hedges, trees and flowers

    public void Hedges(float halfSize, float height)
    {
        const float piece = 4f, thickness = 1.1f;
        Mesh[] leaves = { HedgeMesh("Hedge A", 1), HedgeMesh("Hedge B", 2) };
        Mesh HedgeMesh(string name, int seed) => SaveMesh(name, mesh =>
        {
            var sketch = new LeafSketch(seed);
            sketch.Hedge(new Vector3(0f, height * 0.5f, 0f), new Vector3(piece + 0.3f, height, thickness), 78f, 0.36f);
            sketch.WriteTo(mesh);
        });
        Mesh shade = SaveProp("Hedge Shade", new PropSketch(), sketch => sketch.Block(LeafShade, new Vector3(0f, height * 0.5f - 0.1f, 0f), new Vector3(piece + 0.05f, height - 0.05f, thickness - 0.34f), 0.1f));

        int pieces = Mathf.RoundToInt(halfSize * 2f / piece);
        for (int side = 0; side < 4; side++)
        {
            Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
            Solid("Hedge", turn * new Vector3(0f, height * 0.5f, halfSize), new Vector3(halfSize * 2f, height, thickness), turn);
            for (int i = 0; i < pieces; i++)
            {
                if (side == 2 && i == pieces / 2) continue; // The gate stands here.
                Vector3 spot = turn * new Vector3(-halfSize + piece * (i + 0.5f), 0f, halfSize);
                GameObject hedge = Show("Hedge Leaves", leaves[(i + side) % 2], spot, turn * Quaternion.Euler(0f, i % 3 == 0 ? 180f : 0f, 0f), HedgeLeaves);
                Show("Hedge Shade", shade, spot, turn, LeafShade).transform.SetParent(hedge.transform, true);
            }

            // A stone pillar with a clipped ball on every corner.
            Vector3 corner = turn * new Vector3(halfSize - 0.35f, 0f, halfSize - 0.35f);
            Solid("Pillar", corner + Vector3.up * 1.2f, new Vector3(1.75f, 2.4f, 1.75f), turn);
            Prop("Corner Pillar", corner, side * 90f, 3, sketch =>
            {
                sketch.Place = Matrix4x4.Scale(new Vector3(1.36f, 1.12f, 1.36f));
                for (int row = 0; row < 6; row++)
                    for (int k = 0; k < 4; k++)
                    {
                        Quaternion q = Quaternion.Euler(0f, k * 90f, 0f);
                        float split = row % 2 == 0 ? 0.36f : 0.18f;
                        sketch.Block(Stone, q * new Vector3(0.3f, 0.18f + row * 0.335f, 0.62f - split), new Vector3(0.66f, 0.325f, split * 2f), 0.045f, q, null, 0.012f);
                    }
                sketch.Block(Stone, new Vector3(0f, 1f, 0f), new Vector3(1.1f, 1.95f, 1.1f), 0.02f);
                sketch.Block(Stone, new Vector3(0f, 2.1f, 0f), new Vector3(1.5f, 0.17f, 1.5f), 0.05f);
                sketch.Turned(Terracotta, new Vector3(0f, 2.18f, 0f), null, 20, new Vector2(0.24f, 0f), new Vector2(0.34f, 0.3f), new Vector2(0.4f, 0.31f), new Vector2(0.4f, 0.39f), new Vector2(0.3f, 0.39f));
                sketch.Ground(0f, 0.6f);
            });
            Bush("Clipped Ball", corner + Vector3.up * 3.35f, 0.66f, side);
        }
    }

    Mesh ballLeaves;

    void Bush(string name, Vector3 centre, float radius, int seed)
    {
        ballLeaves = ballLeaves != null ? ballLeaves : SaveMesh("Clipped Ball", mesh =>
        {
            var sketch = new LeafSketch(5);
            sketch.Crown(new[] { new Vector4(0f, 0f, 0f, 1f) }, 26f, 0.52f);
            sketch.WriteTo(mesh);
        });
        Show(name, ballLeaves, centre, Quaternion.Euler(0f, seed * 77f, 0f), HedgeLeaves).transform.localScale = Vector3.one * radius;
        Mesh inside = SaveProp("Ball Shade", new PropSketch(), sketch => sketch.Ball(LeafShade, Vector3.zero, Vector3.one * 0.86f));
        Show(name + " Shade", inside, centre, Quaternion.identity, LeafShade).transform.localScale = Vector3.one * radius;
    }

    /// <summary>A clipped hedge to hide behind.</summary>
    public void Screen(string name, Vector2 at, Vector3 size, float yaw)
    {
        Vector3 spot = OnGround(at);
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Show(name, SaveMesh(name, mesh =>
        {
            var sketch = new LeafSketch(name.GetHashCode() % 100);
            sketch.Hedge(new Vector3(0f, size.y * 0.5f, 0f), size, 105f, 0.32f);
            sketch.WriteTo(mesh);
        }), spot, turn, HedgeLeaves);
        Show(name + " Shade", SaveProp(name + " Shade", new PropSketch(), sketch => sketch.Block(LeafShade, new Vector3(0f, size.y * 0.5f - 0.09f, 0f), size - new Vector3(0.3f, 0.12f, 0.3f), 0.1f)), spot, turn, LeafShade);
        Solid(name, spot + Vector3.up * size.y * 0.5f, size, turn);
        Clear(at, size, yaw);
    }

    /// <summary>The old oak that the lights and flags are tied to.</summary>
    public void Oak(Vector2 at)
    {
        Vector3 spot = OnGround(at);
        float3[] tips = { new(1.7f, 4.1f, 0.5f), new(-1.5f, 4.3f, 0.9f), new(0.3f, 4.6f, -1.7f), new(-0.9f, 4.8f, -1.0f), new(0.5f, 5f, 1.4f) };
        float Trunk(float3 p)
        {
            float d = Sdf.Limb(p, float3(0f, -0.2f, 0f), float3(0.08f, 1.4f, 0.05f), 0.46f, 0.33f);
            d = Sdf.Blend(d, Sdf.Limb(p, float3(0.08f, 1.4f, 0.05f), float3(0f, 2.7f, 0f), 0.33f, 0.3f), 0.2f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f + 0.4f, reach = 0.75f + 0.25f * sin(i * 2.6f);
                d = Sdf.Blend(d, Sdf.Limb(p, float3(cos(a) * 0.2f, 0.4f, sin(a) * 0.2f), float3(cos(a + 0.2f) * reach, -0.08f, sin(a + 0.2f) * reach), 0.2f, 0.07f), 0.22f);
            }
            foreach (float3 tip in tips)
            {
                float3 middle = lerp(float3(0f, 2.5f, 0f), tip, 0.5f) + float3(tip.x * 0.12f, -0.12f, tip.z * 0.12f);
                d = Sdf.Blend(d, Sdf.Limb(p, float3(0f, 2.4f, 0f), middle, 0.2f, 0.14f), 0.16f);
                d = Sdf.Blend(d, Sdf.Limb(p, middle, tip, 0.14f, 0.06f), 0.05f);
            }
            float around = atan2(p.x, p.z);
            return d + 0.022f * sin(around * 13f + p.y * 1.7f + Sdf.Bumps(p, 1.6f) * 2f) * smoothstep(0.12f, 0.3f, length(p.xz)) + 0.02f * Sdf.Bumps(p, float3(7f, 2.2f, 7f));
        }
        Mesh trunk = SaveMesh("Oak Trunk", mesh =>
        {
            var sculptor = new Sculptor { Surroundings = p => min(Trunk(p), p.y) };
            sculptor.Add(Bark, Trunk, float3(-2f, -0.15f, -2f), float3(2f, 5.1f, 2f), 0.05f);
            sculptor.WriteTo(mesh, 0f, null, true);
        });
        Show("Oak Trunk", trunk, spot, Quaternion.identity, Bark);

        var balls = tips.Select((tip, i) => new Vector4(tip.x * 1.15f, tip.y + 0.55f, tip.z * 1.15f, 1.3f + 0.12f * sin(i * 2f))).Append(new Vector4(0f, 6.1f, 0f, 1.55f)).ToArray();
        Show("Oak Leaves", CrownMesh("Oak Leaves", balls, 15f, 0.82f, 7), spot, Quaternion.identity, Leaves);
        var trunkShape = new GameObject("Oak") { layer = 0 };
        trunkShape.transform.SetParent(garden, false);
        trunkShape.transform.position = spot;
        var capsule = trunkShape.AddComponent<CapsuleCollider>();
        capsule.radius = 0.42f;
        capsule.height = 4f;
        capsule.center = new Vector3(0f, 1.7f, 0f);
        Clear(at, Vector3.one * 0.9f, 0f);
    }

    Mesh CrownMesh(string name, Vector4[] balls, float cards, float size, int seed) => SaveMesh(name, mesh =>
    {
        var sketch = new LeafSketch(seed);
        sketch.Crown(balls, cards, size);
        sketch.WriteTo(mesh);
    });

    /// <summary>Woods and copses out in the meadows.</summary>
    public void FarTrees(int count)
    {
        var random = new Random(12);
        float Range(float low, float high) => lerp(low, high, (float)random.NextDouble());
        var crowns = new Mesh[4];
        for (int kind = 0; kind < crowns.Length; kind++)
        {
            var balls = new List<Vector4>();
            bool tall = kind == 3;
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.05f + kind, reach = i == 5 ? 0f : tall ? 0.16f : 1.15f;
                balls.Add(new Vector4(cos(a) * reach, tall ? 1.7f + i * 0.72f : 3.3f + Range(-0.4f, 0.5f) + (i == 5 ? 1f : 0f), sin(a) * reach, tall ? 1.05f - 0.16f * abs(i - 1.5f) : Range(1.15f, 1.5f)));
            }
            crowns[kind] = CrownMesh("Far Tree " + (kind + 1), balls.ToArray(), 11f, 0.85f, 20 + kind);
        }
        Mesh trunk = SaveProp("Far Trunk", new PropSketch(8), sketch => sketch.Turned(Bark, Vector3.zero, null, 10, new Vector2(0.42f, -0.5f), new Vector2(0.27f, 0.4f), new Vector2(0.2f, 1.8f), new Vector2(0.13f, 3.6f)));

        for (int i = 0, planted = 0; planted < count && i < count * 8; i++)
        {
            float a = Range(0f, 2f * PI), far = lerp(19f, 95f, pow(Range(0f, 1f), 1.5f));
            var at = new Vector2(sin(a) * far, cos(a) * far);
            // Trees grow in clumps, and leave a view through to the cottage.
            if (Mathf.PerlinNoise(at.x / 17f + 40f, at.y / 17f + 9f) < 0.47f || Vector2.Distance(at, CottageSpot) < 9f || Abs(at.x - at.y * CottageSpot.x / CottageSpot.y) < 5f && at.y > 0f) continue;
            float size = Range(0.9f, 1.55f);
            Quaternion turn = Quaternion.Euler(0f, Range(0f, 360f), 0f);
            Vector3 spot = OnGround(at);
            Show("Far Trunk", trunk, spot, turn, Bark).transform.localScale = Vector3.one * size;
            Show("Far Tree", crowns[planted % 4], spot, turn, Leaves).transform.localScale = Vector3.one * size;
            planted++;
        }
    }

    static float Abs(float x) => math.abs(x);

    /// <summary>A bed of flowers, given as a line along the ground.</summary>
    public void Flowers(string name, Vector2 from, Vector2 to, int seed, params Color[] colors)
    {
        var greens = new LeafSketch(seed);
        var blooms = new LeafSketch(seed + 1);
        float length = Vector2.Distance(from, to);
        Vector2 across = new Vector2(from.y - to.y, to.x - from.x).normalized;
        for (int i = 0; i < length * 7f; i++)
        {
            Vector2 at = Vector2.Lerp(from, to, greens.Range(0f, 1f)) + across * greens.Range(-0.26f, 0.26f);
            Vector3 root = OnGround(at);
            float tall = greens.Range(0.16f, 0.4f);
            for (int k = 0; k < 4; k++)
                greens.Card(root + new Vector3(greens.Range(-0.1f, 0.1f), tall * (k + 0.5f) / 4.5f, greens.Range(-0.1f, 0.1f)), new Vector3(greens.Range(-0.6f, 0.6f), 1f, greens.Range(-0.6f, 0.6f)).normalized, 0.24f, 0.3f + k * 0.2f, 0.7f);
            Color color = colors[(int)greens.Range(0f, colors.Length - 0.001f)];
            int heads = greens.Range(0f, 1f) > 0.5f ? 3 : 2;
            for (int k = 0; k < heads; k++)
                blooms.Card(root + new Vector3(blooms.Range(-0.13f, 0.13f), tall + blooms.Range(0f, 0.09f), blooms.Range(-0.13f, 0.13f)), new Vector3(blooms.Range(-0.5f, 0.5f), 0.9f, blooms.Range(-0.5f, 0.5f)).normalized, blooms.Range(0.1f, 0.16f), 1f, 0.3f, color);
        }
        Show(name + " Leaves", SaveMesh(name + " Leaves", greens.WriteTo), Vector3.zero, Quaternion.identity, HedgeLeaves);
        Show(name, SaveMesh(name, blooms.WriteTo), Vector3.zero, Quaternion.identity, Blooms);
    }

    public void PottedBall(Vector3 spot, float size, int seed)
    {
        Prop("Terracotta Pot", spot, seed * 40f, 4, sketch =>
        {
            sketch.Turned(Terracotta, Vector3.zero, null, 24, new Vector2(0.001f, 0f), new Vector2(0.21f, 0f), new Vector2(0.3f, 0.36f), new Vector2(0.345f, 0.37f), new Vector2(0.35f, 0.46f), new Vector2(0.3f, 0.46f), new Vector2(0.29f, 0.41f), new Vector2(0.001f, 0.41f));
            sketch.Turned(Bark, Vector3.zero, null, 8, new Vector2(0.03f, 0.38f), new Vector2(0.03f, 0.75f));
            sketch.Ground(0f, 0.3f);
        });
        Bush("Clipped Bush", spot + Vector3.up * (0.52f + size * 0.75f), size, seed);
        Round("Pot", spot, 0.36f, 1.3f);
    }

    // ---------------------------------------------------------------- Buildings

    public const float DeckHeight = 0.6f;

    /// <summary>A white wooden stage under a striped awning, with steps in front and a ramp to one side.</summary>
    public void Pavilion(Vector3 centre)
    {
        const float width = 6.4f, depth = 3.8f, eaves = 3.05f, peak = 4.35f;
        Solid("Deck", centre + Vector3.up * DeckHeight * 0.5f, new Vector3(width, DeckHeight, depth), Quaternion.identity);
        for (int i = 0; i < 2; i++)
        {
            float top = DeckHeight * (2 - i) / 3f;
            Solid("Step", centre + new Vector3(0f, top * 0.5f, -depth * 0.5f - 0.2f - i * 0.4f), new Vector3(2.6f, top, 0.4f), Quaternion.identity);
        }
        const float run = 2.4f;
        Quaternion slope = Quaternion.Euler(0f, 0f, -Mathf.Atan2(DeckHeight, run) * Mathf.Rad2Deg);
        Vector3 ramp = new Vector3(width * 0.5f + run * 0.5f, DeckHeight * 0.5f, 0.3f) - slope * new Vector3(0f, 0.06f, 0f);
        float rampLength = new Vector2(run, DeckHeight).magnitude + 0.06f;
        Solid("Ramp", centre + ramp, new Vector3(rampLength, 0.12f, 1.8f), slope);
        Clear(new Vector2(centre.x, centre.z), new Vector3(width, 0f, depth), 0f);
        Clear(new Vector2(centre.x, centre.z - depth * 0.5f - 0.4f), new Vector3(2.6f, 0f, 0.9f), 0f);
        Clear(new Vector2(centre.x + ramp.x, centre.z + ramp.z), new Vector3(run, 0f, 1.8f), 0f);

        var posts = new List<Vector3>();
        foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
                posts.Add(new Vector3(x * (width * 0.5f - 0.18f), 0f, z * (depth * 0.5f - 0.18f)));
        foreach (Vector3 post in posts)
            Solid("Post", centre + post + Vector3.up * (DeckHeight + 1.2f), new Vector3(0.16f, 2.4f, 0.16f), Quaternion.identity);

        Prop("Pavilion", centre, 0f, 6, sketch =>
        {
            const int planks = 16;
            float board = width / planks;
            for (int i = 0; i < planks; i++)
                sketch.Block(Timber, new Vector3(-width * 0.5f + board * (i + 0.5f), DeckHeight - 0.035f, 0f), new Vector3(board - 0.018f, 0.07f, depth + 0.08f), 0.012f);
            sketch.Block(DarkTimber, new Vector3(0f, DeckHeight * 0.5f - 0.05f, 0f), new Vector3(width - 0.25f, DeckHeight - 0.1f, depth - 0.25f), 0.02f);
            for (int side = 0; side < 4; side++)
            {
                Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
                float along = side % 2 == 0 ? width : depth, out_ = side % 2 == 0 ? depth : width;
                for (int row = 0; row < 3; row++)
                    sketch.Block(WhitePaint, q * new Vector3(0f, 0.09f + row * 0.165f, out_ * 0.5f - 0.05f), new Vector3(along - 0.04f, 0.155f, 0.05f), 0.012f, q);
            }
            for (int i = 0; i < 2; i++)
            {
                float top = DeckHeight * (2 - i) / 3f, z = -depth * 0.5f - 0.2f - i * 0.4f;
                sketch.Block(Timber, new Vector3(0f, top - 0.03f, z - 0.02f), new Vector3(2.66f, 0.06f, 0.44f), 0.014f);
                sketch.Block(WhitePaint, new Vector3(0f, top * 0.5f - 0.03f, z), new Vector3(2.56f, top - 0.06f, 0.38f), 0.01f);
            }
            for (int i = 0; i < 8; i++)
                sketch.Block(Timber, ramp + slope * new Vector3(-rampLength * 0.5f + rampLength / 8f * (i + 0.5f), 0.03f, 0f), new Vector3(rampLength / 8f - 0.015f, 0.06f, 1.8f), 0.012f, slope);
            foreach (float z in new[] { -0.8f, 0.8f })
                sketch.Block(WhitePaint, ramp + slope * new Vector3(0f, -0.06f, z), new Vector3(rampLength, 0.1f, 0.08f), 0.012f, slope);

            foreach (Vector3 post in posts)
            {
                sketch.Block(WhitePaint, post + Vector3.up * (DeckHeight + (eaves - DeckHeight) * 0.5f), new Vector3(0.13f, eaves - DeckHeight, 0.13f), 0.022f);
                sketch.Block(WhitePaint, post + Vector3.up * (DeckHeight + 0.09f), new Vector3(0.2f, 0.18f, 0.2f), 0.025f);
                sketch.Block(WhitePaint, post + Vector3.up * (eaves - 0.12f), new Vector3(0.2f, 0.1f, 0.2f), 0.025f);
            }
            // Railings along the back and one side.
            foreach (var (a, b) in new[] { (posts[1], posts[3]), (posts[0], posts[1]) })
            {
                Vector3 along = b - a;
                Quaternion q = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
                foreach (float y in new[] { 0.16f, 0.82f })
                    sketch.Block(WhitePaint, (a + b) * 0.5f + Vector3.up * (DeckHeight + y), new Vector3(along.magnitude, 0.07f, 0.07f), 0.015f, q);
                int bars = Mathf.RoundToInt(along.magnitude / 0.21f);
                for (int i = 1; i < bars; i++)
                    sketch.Block(WhitePaint, Vector3.Lerp(a, b, i / (float)bars) + Vector3.up * (DeckHeight + 0.49f), new Vector3(0.045f, 0.62f, 0.045f), 0.01f, q);
            }

            Awning(sketch, width + 0.5f, depth + 0.5f, eaves, peak);
            sketch.Turned(WhitePaint, new Vector3(0f, peak - 0.06f, 0f), null, 14, new Vector2(0.09f, 0f), new Vector2(0.1f, 0.08f), new Vector2(0.03f, 0.13f), new Vector2(0.03f, 0.5f), new Vector2(0.001f, 0.52f));
            sketch.Ball(Bulb, new Vector3(0f, peak + 0.52f, 0f), Vector3.one * 0.085f);
        });
        Solid("Railing", centre + new Vector3(0f, DeckHeight + 0.43f, depth * 0.5f - 0.18f), new Vector3(width - 0.3f, 0.86f, 0.09f), Quaternion.identity);
        Solid("Railing", centre + new Vector3(-width * 0.5f + 0.18f, DeckHeight + 0.43f, 0f), new Vector3(0.09f, 0.86f, depth - 0.3f), Quaternion.identity);
    }

    void Awning(PropSketch sketch, float width, float depth, float eaves, float peak)
    {
        for (int side = 0; side < 4; side++)
        {
            bool wide = side % 2 == 0;
            float along = wide ? width : depth, out_ = wide ? depth : width;
            Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
            int stripes = wide ? 14 : 8;
            for (int i = 0; i < stripes; i++)
            {
                float left = i / (float)stripes - 0.5f, right = (i + 1) / (float)stripes - 0.5f;
                Color color = (i + side / 2) % 2 == 0 ? Palette.Stripe : Palette.Linen;
                // The roof sags between its peak and its edges.
                sketch.Sheet(Cloth, 3, 9, (u, v) =>
                {
                    float x = lerp(left, right, u) * along, t = v;
                    float height = lerp(peak, eaves, pow(t, 0.72f)) - 0.05f * sin(t * PI) * (1f - 2f * abs(lerp(left, right, u)));
                    return q * new Vector3(x * t, height, out_ * 0.5f * t);
                }, (u, v) => new Color(color.r, color.g, color.b, lerp(1f, 0.92f, v)));
                // Scallops hang from the edge.
                sketch.Sheet(Cloth, 6, 4, (u, v) =>
                {
                    float drop = 0.12f + 0.2f * sqrt(saturate(1f - pow(u * 2f - 1f, 2f)));
                    return q * new Vector3(lerp(left, right, u) * along, eaves - v * drop, out_ * 0.5f + 0.02f + 0.015f * sin(u * PI) * v);
                }, (u, v) => color);
            }
        }
    }

    static readonly Vector2 CottageSpot = new(-13f, 43f);

    /// <summary>The house the party belongs to, seen over the hedge.</summary>
    public void Cottage() => Prop("Cottage", OnGround(CottageSpot) - Vector3.up * 0.3f, 166f, 9, sketch =>
    {
        const float w = 9f, d = 6f, wall = 3.6f, peak = 6.6f;
        sketch.Variety = 0.03f;
        sketch.Block(WhitePaint, new Vector3(0f, wall * 0.5f, 0f), new Vector3(w, wall, d), 0.05f);
        for (int i = 0; i < 12; i++)
        {
            float t = i / 12f;
            sketch.Block(WhitePaint, new Vector3(0f, wall + (peak - wall) * (t + 0.04f), 0f), new Vector3(w, (peak - wall) / 12f + 0.02f, d * (1f - t)), 0.01f);
        }
        sketch.Variety = 0.2f;
        float pitch = Mathf.Atan2(peak - wall, d * 0.5f) * Mathf.Rad2Deg, slope = new Vector2(peak - wall, d * 0.5f).magnitude + 0.5f;
        for (int side = 0; side < 2; side++)
            for (int row = 0; row < 11; row++)
                for (int k = 0; k < 20; k++)
                {
                    Quaternion q = Quaternion.Euler(0f, side * 180f, 0f) * Quaternion.Euler(pitch + 5f, 0f, 0f);
                    Vector3 down = Quaternion.Euler(0f, side * 180f, 0f) * new Vector3(0f, -Mathf.Sin(pitch * Mathf.Deg2Rad), Mathf.Cos(pitch * Mathf.Deg2Rad));
                    float x = (k + 0.5f + (row % 2) * 0.5f) / 20.5f * (w + 0.8f) - (w + 0.8f) * 0.5f;
                    sketch.Block(Terracotta, new Vector3(0f, peak + 0.12f, 0f) + down * (slope * (row + 0.5f) / 11f) + Vector3.right * x, new Vector3(0.47f, 0.09f, slope / 11f + 0.12f), 0.03f, q);
                }
        sketch.Block(Stone, new Vector3(2.6f, 6.4f, 0.6f), new Vector3(0.9f, 2.4f, 0.8f), 0.05f);
        sketch.Block(Stone, new Vector3(2.6f, 7.6f, 0.6f), new Vector3(1.1f, 0.2f, 1f), 0.04f);
        void Window(float x, float y)
        {
            sketch.Block(DarkTimber, new Vector3(x, y, d * 0.5f), new Vector3(1.15f, 1.25f, 0.12f), 0.02f, default, new Color(0.35f, 0.45f, 0.55f));
            sketch.Block(WhitePaint, new Vector3(x, y, d * 0.5f + 0.06f), new Vector3(0.07f, 1.2f, 0.07f), 0.01f);
            sketch.Block(WhitePaint, new Vector3(x, y, d * 0.5f + 0.06f), new Vector3(1.1f, 0.07f, 0.07f), 0.01f);
            foreach (float s in new[] { -1f, 1f }) sketch.Block(Timber, new Vector3(x + s * 0.82f, y, d * 0.5f + 0.05f), new Vector3(0.44f, 1.3f, 0.07f), 0.02f, default, new Color(0.35f, 0.62f, 0.66f));
        }
        Window(-2.8f, 1.9f); Window(2.8f, 1.9f);
        sketch.Block(Timber, new Vector3(0f, 1.15f, d * 0.5f + 0.03f), new Vector3(1.15f, 2.3f, 0.12f), 0.04f, default, new Color(0.85f, 0.4f, 0.32f));
    });

    /// <summary>The white garden gate that guests came in by, under an arch of roses.</summary>
    public void Gate(float z)
    {
        Prop("Gate", new Vector3(0f, 0f, z), 0f, 11, sketch =>
        {
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float k in new[] { -0.32f, 0.32f })
                    sketch.Block(WhitePaint, new Vector3(s * 1.95f, 1.25f, k), new Vector3(0.12f, 2.5f, 0.12f), 0.02f);
                for (int i = 0; i < 8; i++)
                    sketch.Block(WhitePaint, new Vector3(s * 1.95f, 0.35f + i * 0.28f, 0f), new Vector3(0.05f, 0.05f, 0.62f), 0.01f);
                for (int i = 0; i < 9; i++)
                {
                    float x = s * (0.12f + i * 0.21f), tall = 1.15f + 0.28f * (1f - pow(abs(x) / 1.9f, 2f));
                    sketch.Block(WhitePaint, new Vector3(x, tall * 0.5f + 0.06f, 0f), new Vector3(0.14f, tall, 0.05f), 0.014f);
                    sketch.Block(WhitePaint, new Vector3(x, tall + 0.06f, 0f), new Vector3(0.1f, 0.1f, 0.048f), 0.014f, Quaternion.Euler(0f, 0f, 45f));
                }
                foreach (float y in new[] { 0.32f, 0.98f })
                    sketch.Block(WhitePaint, new Vector3(s * 0.96f, y, -0.05f), new Vector3(1.82f, 0.11f, 0.05f), 0.014f);
            }
            for (int i = 0; i <= 12; i++)
            {
                float a = i / 12f * PI;
                sketch.Block(WhitePaint, new Vector3(cos(a) * 1.95f, 2.5f + sin(a) * 0.75f, 0f), new Vector3(0.06f, 0.05f, 0.8f), 0.01f, Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
            }
            foreach (float k in new[] { -0.32f, 0.32f })
                sketch.Rope(WhitePaint, 0.05f, null, 8, Enumerable.Range(0, 21).Select(i => new Vector3(cos(i / 20f * PI) * 1.95f, 2.5f + sin(i / 20f * PI) * 0.75f, k)).ToArray());
        });
        var leaves = new LeafSketch(31);
        var roses = new LeafSketch(32);
        for (int i = 0; i < 420; i++)
        {
            float t = leaves.Range(0f, 1f), a = lerp(-0.55f, PI + 0.55f, t);
            Vector3 along = a < 0f ? new Vector3(1.95f, 2.5f + a * 3.4f, 0f) : a > PI ? new Vector3(-1.95f, 2.5f - (a - PI) * 3.4f, 0f) : new Vector3(cos(a) * 1.95f, 2.5f + sin(a) * 0.75f, 0f);
            Vector3 outwards = new Vector3(leaves.Range(-1f, 1f), leaves.Range(-0.3f, 1f), leaves.Range(-1f, 1f)).normalized;
            Vector3 point = along + Vector3.Scale(outwards, new Vector3(0.2f, 0.2f, 0.42f));
            leaves.Card(point, outwards, 0.27f, leaves.Range(0.5f, 1f), 0.6f);
            if (i % 5 == 0) roses.Card(point + outwards * 0.09f, outwards, roses.Range(0.13f, 0.2f), 1f, 0.2f, i % 2 == 0 ? new Color(0.95f, 0.35f, 0.42f) : new Color(1f, 0.72f, 0.72f));
        }
        Show("Gate Leaves", SaveMesh("Gate Leaves", leaves.WriteTo), new Vector3(0f, 0f, z), Quaternion.identity, HedgeLeaves);
        Show("Gate Roses", SaveMesh("Gate Roses", roses.WriteTo), new Vector3(0f, 0f, z), Quaternion.identity, Blooms);
    }

    // ---------------------------------------------------------------- Things to hide behind

    /// <summary>A dry stone wall of uneven blocks under flat capping stones.</summary>
    public void StoneWall(string name, Vector2 at, float length, float height, float yaw)
    {
        const float thickness = 0.5f;
        Vector3 spot = OnGround(at);
        Solid(name, spot + Vector3.up * height * 0.5f, new Vector3(length, height, thickness), Quaternion.Euler(0f, yaw, 0f));
        Clear(at, new Vector3(length, 0f, thickness), yaw);
        Prop(name, spot, yaw, name.Length + 12, sketch =>
        {
            sketch.Variety = 0.16f;
            const float cap = 0.1f;
            int rows = Mathf.Max(2, Mathf.RoundToInt((height - cap) / 0.19f));
            float row = (height - cap) / rows;
            sketch.Block(Stone, new Vector3(0f, (height - cap) * 0.5f, 0f), new Vector3(length - 0.1f, height - cap, thickness - 0.1f), 0.02f, default, new Color(0.4f, 0.38f, 0.35f));
            for (int j = 0; j < rows; j++)
                foreach (float side in new[] { -1f, 1f })
                    for (float x = -length * 0.5f; x < length * 0.5f - 0.02f;)
                    {
                        float w = Mathf.Min(sketch.Range(0.2f, 0.48f), length * 0.5f - x);
                        if (length * 0.5f - x - w < 0.12f) w = length * 0.5f - x;
                        sketch.Block(Stone, new Vector3(x + w * 0.5f, (j + 0.5f) * row, side * (thickness * 0.25f + 0.005f)), new Vector3(w - 0.014f, row - 0.012f, thickness * 0.5f + sketch.Range(-0.02f, 0.02f)), 0.034f, default, null, 0.013f);
                        x += w;
                    }
            for (float x = -length * 0.5f - 0.04f; x < length * 0.5f;)
            {
                float w = Mathf.Min(sketch.Range(0.42f, 0.7f), length * 0.5f + 0.04f - x);
                sketch.Block(Stone, new Vector3(x + w * 0.5f, height - cap * 0.5f, 0f), new Vector3(w - 0.015f, cap, thickness + 0.1f), 0.028f, Quaternion.Euler(0f, 0f, sketch.Range(-0.8f, 0.8f)), new Color(1.1f, 1.08f, 1.04f), 0.008f);
                x += w;
            }
            sketch.Ground(0f, 0.4f);
        });
    }

    public void PartyTable(string name, Vector2 at, float yaw, bool cake)
    {
        const float length = 2.8f, width = 1f, height = 0.88f;
        Vector3 spot = OnGround(at);
        Solid(name, spot + Vector3.up * height * 0.5f, new Vector3(length + 0.06f, height, width + 0.06f), Quaternion.Euler(0f, yaw, 0f));
        Clear(at, new Vector3(length, 0f, width), yaw);
        Prop(name, spot, yaw, cake ? 14 : 15, sketch =>
        {
            // The cloth falls in folds that grow towards the hem.
            Vector3 Edge(float round)
            {
                // Walks evenly round a rectangle with soft corners.
                const float corner = 0.07f, arc = PI * 0.5f * corner, sideX = length - 2f * corner, sideZ = width - 2f * corner;
                float far = frac(round) * 2f * (sideX + sideZ + 2f * arc), turn = 0f;
                for (int side = 0; ; side++, turn -= 90f)
                {
                    float straight = side % 2 == 0 ? sideX : sideZ, depth = side % 2 == 0 ? width : length;
                    Quaternion q = Quaternion.Euler(0f, turn, 0f);
                    if (far <= straight) return q * new Vector3(far - straight * 0.5f, 0f, -depth * 0.5f);
                    far -= straight;
                    float a = min(far, arc) / corner;
                    if (far <= arc || side == 3) return q * new Vector3(straight * 0.5f + corner * sin(a), 0f, -depth * 0.5f + corner * (1f - cos(a)));
                    far -= arc;
                }
            }
            sketch.Sheet(Linen, 300, 12, (u, v) =>
            {
                Vector3 edge = Edge(u), core = new(Mathf.Clamp(edge.x, -length * 0.5f + 0.07f, length * 0.5f - 0.07f), 0f, Mathf.Clamp(edge.z, -width * 0.5f + 0.07f, width * 0.5f - 0.07f));
                Vector3 outwards = (edge - core).normalized;
                float fold = sin(u * 2f * PI * 21f + sin(u * 2f * PI * 4f) * 1.6f) * (0.7f + 0.3f * sin(u * 2f * PI * 5f + 1f));
                float spread = v * v * 0.02f + pow(v, 1.3f) * 0.036f * fold;
                float curl = v < 0.06f ? 0.025f * (1f - v / 0.06f) : 0f;
                return edge - outwards * curl + outwards * spread + Vector3.up * lerp(height, 0.06f + 0.015f * fold, max(0f, v - 0.02f));
            }, (u, v) => new Color(1f, 1f, 1f, lerp(1f, 0.62f, v)));
            sketch.Block(Linen, new Vector3(0f, height - 0.02f, 0f), new Vector3(length - 0.02f, 0.045f, width - 0.02f), 0.02f);
            // A coloured runner down the middle.
            sketch.Block(Cloth, new Vector3(0f, height + 0.006f, 0f), new Vector3(length + 0.02f, 0.008f, 0.34f), 0.003f, default, cake ? Palette.Blue : Palette.Gold);

            void Plate(float x, float z, float r) => sketch.Turned(Sweet, new Vector3(x, height + 0.004f, z), Palette.Linen, 22, new Vector2(r * 0.6f, 0f), new Vector2(r, 0.02f), new Vector2(r, 0.026f), new Vector2(r * 0.62f, 0.008f), new Vector2(0.001f, 0.008f));
            void Cupcake(float x, float z, Color icing)
            {
                Vector3 p = new(x, height + 0.012f, z);
                sketch.Turned(Cloth, p, Palette.Stripe, 14, new Vector2(0.032f, 0f), new Vector2(0.045f, 0.05f));
                sketch.Turned(Icing, p, icing, 14, new Vector2(0.05f, 0.048f), new Vector2(0.054f, 0.062f), new Vector2(0.046f, 0.078f), new Vector2(0.036f, 0.082f), new Vector2(0.036f, 0.094f), new Vector2(0.02f, 0.102f), new Vector2(0.016f, 0.114f), new Vector2(0.001f, 0.124f));
                sketch.Ball(Sweet, p + Vector3.up * 0.13f, Vector3.one * 0.014f, Palette.Berry, 6);
            }
            void Bottle(float x, float z, Color color) => sketch.Turned(Sweet, new Vector3(x, height + 0.01f, z), color, 16, new Vector2(0.001f, 0f), new Vector2(0.045f, 0f), new Vector2(0.05f, 0.01f), new Vector2(0.05f, 0.15f), new Vector2(0.036f, 0.19f), new Vector2(0.018f, 0.215f), new Vector2(0.018f, 0.265f), new Vector2(0.022f, 0.268f), new Vector2(0.022f, 0.285f), new Vector2(0.001f, 0.286f));

            if (cake)
            {
                Plate(0f, 0f, 0.34f);
                float y = height + 0.03f;
                foreach (var (r, tall) in new[] { (0.27f, 0.2f), (0.195f, 0.17f), (0.12f, 0.14f) })
                {
                    sketch.Turned(Sweet, new Vector3(0f, y, 0f), Palette.Sponge, 32, new Vector2(r - 0.004f, 0f), new Vector2(r - 0.004f, tall * 0.4f));
                    sketch.Turned(Icing, new Vector3(0f, y, 0f), null, 32, new Vector2(r, tall * 0.34f), new Vector2(r + 0.006f, tall * 0.4f), new Vector2(r + 0.004f, tall - 0.02f), new Vector2(r - 0.018f, tall), new Vector2(0.001f, tall));
                    int drips = Mathf.RoundToInt(r * 62f);
                    for (int i = 0; i < drips; i++)
                    {
                        float a = i * 2f * PI / drips, drop = sketch.Range(0.05f, 0.11f);
                        var outwards = new Vector3(sin(a), 0f, cos(a));
                        sketch.Ball(Icing, new Vector3(0f, y + tall * 0.42f, 0f) + outwards * r, new Vector3(0.017f, drop * 0.6f, 0.017f), null, 6);
                        if (i % 2 == 0) sketch.Ball(Sweet, new Vector3(0f, y + tall + 0.012f, 0f) + outwards * (r - 0.03f), Vector3.one * 0.02f, Palette.Berry, 6);
                    }
                    y += tall;
                }
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 1.257f;
                    Vector3 p = new(sin(a) * 0.06f, y, cos(a) * 0.06f);
                    sketch.Turned(Sweet, p, i % 2 == 0 ? Palette.Blue : Palette.Gold, 8, new Vector2(0.008f, 0f), new Vector2(0.008f, 0.1f), new Vector2(0.001f, 0.101f));
                    sketch.Ball(Bulb, p + Vector3.up * 0.12f, new Vector3(0.009f, 0.02f, 0.009f), null, 6);
                }
            }
            else
            {
                Plate(0f, 0f, 0.27f);
                foreach (var (x, z, k) in new[] { (0f, 0f, 0), (0.11f, 0.03f, 1), (-0.1f, 0.06f, 2), (0.03f, -0.11f, 0), (0.05f, 0.13f, 2), (-0.09f, -0.07f, 1) })
                    Cupcake(x, z, k == 0 ? Palette.Icing : k == 1 ? Palette.Lemonade : new Color(0.75f, 0.9f, 1f));
            }
            Bottle(-0.62f, 0.1f, Palette.Lemonade); Bottle(-0.74f, -0.05f, Palette.Berry); Bottle(0.68f, 0.06f, Palette.Lemonade);
            foreach (float x in new[] { -1.12f, 1.12f })
                foreach (float z in new[] { -0.3f, 0.3f }) Plate(x, z, 0.12f);
            Cupcake(-1.12f, 0.3f, Palette.Icing); Cupcake(1.12f, -0.3f, Palette.Lemonade);
            sketch.Turned(Terracotta, new Vector3(0.95f, height + 0.01f, 0f), Color.white, 14, new Vector2(0.001f, 0f), new Vector2(0.05f, 0f), new Vector2(0.075f, 0.09f), new Vector2(0.05f, 0.17f), new Vector2(0.058f, 0.19f));
        });
        var posy = new LeafSketch(17);
        var petals = new LeafSketch(18);
        for (int i = 0; i < 26; i++)
        {
            Vector3 outwards = new Vector3(posy.Range(-1f, 1f), posy.Range(0.1f, 1f), posy.Range(-1f, 1f)).normalized;
            Vector3 p = new Vector3(0.95f, height + 0.24f, 0f) + outwards * 0.12f;
            posy.Card(p - outwards * 0.03f, outwards, 0.15f, 0.8f, 0.5f);
            petals.Card(p + outwards * 0.02f, outwards, 0.085f, 1f, 0.2f, i % 3 == 0 ? new Color(1f, 0.82f, 0.3f) : i % 3 == 1 ? new Color(0.96f, 0.45f, 0.5f) : Color.white);
        }
        Show(name + " Posy Leaves", SaveMesh("Posy Leaves", posy.WriteTo), spot, Quaternion.Euler(0f, yaw, 0f), HedgeLeaves);
        Show(name + " Posy", SaveMesh("Posy", petals.WriteTo), spot, Quaternion.Euler(0f, yaw, 0f), Blooms);
    }

    public void HayBales(Vector2 at, float yaw)
    {
        Vector3 spot = OnGround(at);
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        var size = new Vector3(1.35f, 0.62f, 0.7f);
        (Vector3 at, float yaw)[] bales = { (new Vector3(-0.02f, 0.31f, -0.37f), 2f), (new Vector3(0.05f, 0.31f, 0.37f), -3f), (new Vector3(-0.05f, 0.93f, 0.02f), 8f), (new Vector3(1.35f, 0.31f, 0.1f), 84f) };
        Mesh bale = SaveProp("Hay Bale", new PropSketch(19), sketch =>
        {
            sketch.Block(Straw, Vector3.zero, size, 0.07f, default, null, 0.02f);
            // Loose stalks poke out of every side.
            for (int i = 0; i < 230; i++)
            {
                int axis = (int)sketch.Range(0f, 2.99f);
                Vector3 p = new(sketch.Range(-0.5f, 0.5f), sketch.Range(-0.5f, 0.5f), sketch.Range(-0.5f, 0.5f));
                p[axis] = sketch.Range(0f, 1f) > 0.5f ? 0.5f : -0.5f;
                p = Vector3.Scale(p, size * 0.985f);
                sketch.Block(Straw, p, new Vector3(sketch.Range(0.1f, 0.22f), 0.007f, 0.007f), 0.003f, Quaternion.Euler(sketch.Range(-25f, 25f), sketch.Range(-45f, 45f), sketch.Range(-25f, 25f)), new Color(1.1f, 1.08f, 1f));
            }
            foreach (float x in new[] { -0.32f, 0.32f })
                sketch.Block(DarkTimber, new Vector3(x, 0f, 0f), new Vector3(0.018f, size.y + 0.014f, size.z + 0.014f), 0.06f, default, new Color(1.2f, 0.7f, 0.5f));
        });
        foreach (var (local, twist) in bales)
        {
            Quaternion q = turn * Quaternion.Euler(0f, twist, 0f);
            Show("Hay Bale", bale, spot + turn * local, q, Straw, DarkTimber);
            Solid("Hay Bale", spot + turn * local, size, q);
        }
        Clear(at + new Vector2(0f, 0f), new Vector3(1.5f, 0f, 1.5f), yaw);
    }

    public void BarrelAndCrates(Vector2 at, float yaw)
    {
        Vector3 spot = OnGround(at);
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Prop("Barrel And Crates", spot, yaw, 21, sketch =>
        {
            var barrel = new Vector3(0.52f, 0f, 0.05f);
            for (int i = 0; i < 16; i++)
            {
                Quaternion q = Quaternion.Euler(0f, i * 22.5f, 0f);
                for (int k = 0; k < 4; k++)
                {
                    float y = 0.12f + k * 0.235f, bulge = 0.335f - 0.07f * pow((y - 0.47f) / 0.47f, 2f);
                    float lean = Mathf.Atan(-0.14f * (y - 0.47f) / 0.22f) * Mathf.Rad2Deg * -0.5f;
                    sketch.Variety = 0.03f;
                    sketch.Block(Timber, barrel + q * new Vector3(0f, y, bulge), new Vector3(0.137f, 0.245f, 0.04f), 0.01f, q * Quaternion.Euler(lean, 0f, 0f), new Color(1f, 0.93f, 0.85f) * (0.85f + 0.07f * (i * 7 % 5)));
                }
            }
            foreach (float y in new[] { 0.1f, 0.33f, 0.61f, 0.85f })
            {
                float r = 0.362f - 0.07f * pow((y - 0.47f) / 0.47f, 2f);
                sketch.Turned(Metal, barrel, null, 32, new Vector2(r, y - 0.028f), new Vector2(r + 0.006f, y - 0.024f), new Vector2(r + 0.006f, y + 0.024f), new Vector2(r, y + 0.028f));
            }
            sketch.Turned(DarkTimber, barrel, null, 24, new Vector2(0.3f, 0.88f), new Vector2(0.001f, 0.881f));
            sketch.Variety = 0.12f;
            Crate(sketch, new Vector3(-0.42f, 0f, 0f), 0.74f, 6f);
            Crate(sketch, new Vector3(-0.38f, 0.74f, 0.03f), 0.52f, -14f);
            sketch.Ground(0f, 0.35f);
        });
        Solid("Crate", spot + turn * new Vector3(-0.42f, 0.37f, 0f), Vector3.one * 0.74f, turn * Quaternion.Euler(0f, 6f, 0f));
        Solid("Crate", spot + turn * new Vector3(-0.38f, 1f, 0.03f), Vector3.one * 0.52f, turn * Quaternion.Euler(0f, -14f, 0f));
        Round("Barrel", spot + turn * new Vector3(0.52f, 0f, 0.05f), 0.35f, 0.95f);
        Clear(at, new Vector3(1.6f, 0f, 0.8f), yaw);
    }

    void Crate(PropSketch sketch, Vector3 at, float size, float yaw)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        float half = size * 0.5f, board = size / 5f;
        Vector3 middle = at + Vector3.up * half;
        sketch.Block(DarkTimber, middle, Vector3.one * (size - 0.08f), 0.01f, turn, new Color(0.45f, 0.42f, 0.4f));
        for (int side = 0; side < 5; side++)
        {
            Quaternion q = turn * (side < 4 ? Quaternion.Euler(0f, side * 90f, 0f) : Quaternion.Euler(-90f, 0f, 0f));
            for (int i = 0; i < 5; i++)
                sketch.Block(Timber, middle + q * new Vector3(0f, -half + board * (i + 0.5f), half - 0.03f), new Vector3(size - 0.03f, board - 0.014f, 0.03f), 0.008f, q);
            foreach (float s in new[] { -1f, 1f })
                sketch.Block(Timber, middle + q * new Vector3(s * (half - 0.045f), 0f, half - 0.006f), new Vector3(0.09f, size, 0.034f), 0.009f, q, new Color(0.9f, 0.86f, 0.82f));
            if (side < 4) sketch.Block(Timber, middle + q * new Vector3(0f, 0f, half - 0.008f), new Vector3(size * 1.2f, 0.085f, 0.026f), 0.008f, q * Quaternion.Euler(0f, 0f, side % 2 == 0 ? 45f : -45f), new Color(0.9f, 0.86f, 0.82f));
        }
    }

    // ---------------------------------------------------------------- Party decorations

    public void Pole(Vector3 spot, float height)
    {
        Prop("Party Pole", spot, 0f, 23, sketch =>
        {
            sketch.Turned(WhitePaint, Vector3.zero, null, 12, new Vector2(0.09f, 0f), new Vector2(0.085f, 0.12f), new Vector2(0.05f, 0.16f), new Vector2(0.042f, height), new Vector2(0.001f, height));
            sketch.Ball(Sweet, new Vector3(0f, height + 0.05f, 0f), Vector3.one * 0.085f, Palette.Gold);
        });
        Round("Party Pole", spot, 0.1f, height);
    }

    static Vector3[] Hang(Vector3 from, Vector3 to, float sag, int steps) =>
        Enumerable.Range(0, steps + 1).Select(i => { float t = i / (float)steps; return Vector3.Lerp(from, to, t) - Vector3.up * (4f * sag * t * (1f - t)); }).ToArray();

    public void Bunting(string name, Vector3 from, Vector3 to, float sag)
    {
        Color[] colors = { Palette.Stripe, Palette.Linen, Palette.Gold, Palette.Blue, Palette.Linen, Palette.Plum };
        Prop(name, Vector3.zero, 0f, 25, sketch =>
        {
            Vector3[] line = Hang(from, to, sag, 48);
            sketch.Rope(Linen, 0.008f, null, 5, line);
            int flags = Mathf.RoundToInt(Vector3.Distance(from, to) / 0.36f);
            Vector3 along = (to - from).normalized, side = Vector3.Cross(along, Vector3.up);
            for (int i = 0; i < flags; i++)
            {
                float t = (i + 0.5f) / flags;
                Vector3 top = Vector3.Lerp(from, to, t) - Vector3.up * (4f * sag * t * (1f - t));
                float swing = sketch.Range(-0.05f, 0.07f), curl = sketch.Range(-0.02f, 0.02f);
                sketch.Sheet(Cloth, 4, 4, (u, v) => top + along * ((u - 0.5f) * 0.25f * (1f - v * 0.985f)) + Vector3.down * (0.29f * v) + side * (swing * v * v + curl * sin(u * PI)), (u, v) => colors[i % colors.Length]);
            }
        });
    }

    public void Lights(string name, Vector3 from, Vector3 to, float sag) => Prop(name, Vector3.zero, 0f, 27, sketch =>
    {
        sketch.Rope(Metal, 0.009f, null, 5, Hang(from, to, sag, 48));
        int bulbs = Mathf.RoundToInt(Vector3.Distance(from, to) / 0.6f);
        foreach (Vector3 spot in Hang(from, to, sag, bulbs).Skip(1).SkipLast(1))
        {
            sketch.Turned(Metal, spot, null, 8, new Vector2(0.02f, -0.05f), new Vector2(0.02f, 0.005f));
            sketch.Ball(Bulb, spot + Vector3.down * 0.09f, new Vector3(0.042f, 0.052f, 0.042f), null, 7);
        }
    });

    /// <summary>Flat stones set into the path.</summary>
    public void SteppingStones(Vector2[] path) => Prop("Stepping Stones", Vector3.zero, 0f, 29, sketch =>
    {
        for (int i = 0; i < path.Length - 1; i++)
            for (float at = 0.3f, length = Vector2.Distance(path[i], path[i + 1]); at < length; at += sketch.Range(0.55f, 0.72f))
            {
                Vector2 spot = Vector2.Lerp(path[i], path[i + 1], at / length) + new Vector2(sketch.Range(-0.16f, 0.16f), sketch.Range(-0.1f, 0.1f));
                sketch.Block(Stone, OnGround(spot) - Vector3.up * 0.012f, new Vector3(sketch.Range(0.42f, 0.62f), 0.06f, sketch.Range(0.36f, 0.5f)), 0.026f, Quaternion.Euler(0f, sketch.Range(-40f, 40f), 0f), null, 0.03f);
            }
    });

    // ---------------------------------------------------------------- Mud

    public Mesh MudBall() => SaveMesh("Mud Ball", mesh =>
    {
        var sculptor = new Sculptor();
        GuestBuilder.SculptMud(sculptor, Mud);
        sculptor.WriteTo(mesh, 0f, null, true);
    });

    /// <summary>A thick splat with fingers and stray drops, about 1 across from its middle.</summary>
    public Mesh MudSplat() => SaveMesh("Mud Splat", mesh =>
    {
        const float flatten = 12f; // Sculpted thick, then pressed flat.
        var random = new Random(3);
        float Range(float low, float high) => lerp(low, high, (float)random.NextDouble());
        var fingers = Enumerable.Range(0, 13).Select(i => (angle: i * 0.483f + Range(-0.15f, 0.15f), reach: Range(0.6f, 1f), width: Range(0.07f, 0.13f))).ToArray();
        var sculptor = new Sculptor();
        sculptor.Add(Mud, p =>
        {
            float d = Sdf.Ellipsoid(p, 0f, float3(0.56f, 0.3f, 0.56f));
            foreach (var (angle, reach, width) in fingers)
            {
                float3 tip = float3(sin(angle), 0f, cos(angle)) * reach;
                d = Sdf.Blend(d, Sdf.Limb(p, tip * 0.4f, tip * 0.86f, width, width * 0.45f), 0.13f);
                d = Sdf.Blend(d, Sdf.Sphere(p, tip * 0.93f, width * 0.85f), 0.05f);
            }
            return d + 0.03f * Sdf.Bumps(p, 4f);
        }, float3(-1.15f, -0.06f, -1.15f), float3(1.15f, 0.4f, 1.15f), 0.036f);
        sculptor.WriteTo(mesh, 0f, null, true);
        mesh.vertices = mesh.vertices.Select(v => new Vector3(v.x, v.y / flatten * 1.5f, v.z)).ToArray();
        mesh.normals = mesh.normals.Select(n => new Vector3(n.x * 0.55f, n.y + 0.35f, n.z * 0.55f).normalized).ToArray();
        mesh.RecalculateBounds();
    });

    public Mesh LandingRing() => SaveProp("Landing Ring", new PropSketch(), sketch =>
        sketch.Turned(WhitePaint, Vector3.zero, Color.white, 40, new Vector2(0.8f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.03f), new Vector2(0.8f, 0.03f), new Vector2(0.8f, 0f)));

    /// <summary>A few curved blades that share one root, 1 high.</summary>
    public Mesh GrassTuft() => SaveMesh("Grass Tuft", mesh =>
    {
        var random = new Random(6);
        float Range(float low, float high) => lerp(low, high, (float)random.NextDouble());
        var vertices = new List<Vector3>();
        var roots = new List<Vector3>();
        var triangles = new List<int>();
        for (int blade = 0; blade < 10; blade++)
        {
            float a = Range(0f, 2f * PI), far = Range(0f, 0.13f), facing = Range(0f, 2f * PI), lean = Range(0.01f, 0.07f), tall = Range(0.6f, 1f), width = Range(0.006f, 0.0095f), number = Range(0f, 1f);
            Vector3 root = new(cos(a) * far, 0f, sin(a) * far), across = new(cos(facing), 0f, sin(facing)), forward = new(-sin(facing), 0f, cos(facing));
            int first = vertices.Count;
            for (int k = 0; k < 5; k++)
            {
                float h = k == 4 ? 1f : k / 2 * 0.5f, side = k == 4 ? 0f : k % 2 == 0 ? -1f : 1f;
                vertices.Add(root + across * (side * width * (1f - h * 0.35f)) + forward * (lean * h * h) + Vector3.up * (h * tall));
                roots.Add(new Vector3(root.x, root.z, number));
            }
            triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3, first + 2, first + 4, first + 3 });
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, roots);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    });

    // ---------------------------------------------------------------- Helpers

    public Vector3 OnGround(Vector2 at) => new(at.x, ground.Height(at.x, at.y), at.y);

    void Clear(Vector2 at, Vector3 size, float yaw) => ground.Bare.Add((at, new Vector2(size.x, size.z) * 0.5f, yaw));

    void Solid(string name, Vector3 centre, Vector3 size, Quaternion turn)
    {
        var solid = new GameObject(name);
        solid.transform.SetParent(garden, false);
        solid.transform.SetPositionAndRotation(centre, turn);
        solid.AddComponent<BoxCollider>().size = size;
    }

    void Round(string name, Vector3 foot, float radius, float height)
    {
        var solid = new GameObject(name);
        solid.transform.SetParent(garden, false);
        solid.transform.position = foot;
        var capsule = solid.AddComponent<CapsuleCollider>();
        capsule.radius = radius;
        capsule.height = height + radius;
        capsule.center = new Vector3(0f, (height - radius) * 0.5f, 0f);
    }

    readonly Dictionary<string, Material[]> materialsOf = new();

    GameObject Prop(string name, Vector3 spot, float yaw, int seed, System.Action<PropSketch> sculpt)
    {
        Mesh mesh = SaveProp(name, new PropSketch(seed), sculpt);
        return Show(name, mesh, spot, Quaternion.Euler(0f, yaw, 0f), materialsOf[name]);
    }

    Mesh SaveProp(string name, PropSketch sketch, System.Action<PropSketch> sculpt)
    {
        if (materialsOf.ContainsKey(name)) return AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath(name));
        return SaveMesh(name, mesh =>
        {
            sculpt(sketch);
            sketch.WriteTo(mesh);
            materialsOf[name] = sketch.Materials;
        });
    }

    GameObject Show(string name, Mesh mesh, Vector3 spot, Quaternion turn, params Material[] materials)
    {
        var shown = new GameObject(name);
        shown.transform.SetParent(garden, false);
        shown.transform.SetPositionAndRotation(spot, turn);
        shown.AddComponent<MeshFilter>().sharedMesh = mesh;
        shown.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return shown;
    }

    static string MeshPath(string name) => $"{Folder}/Meshes/{name}.asset";

    public static Mesh SaveMesh(string name, System.Action<Mesh> sculpt)
    {
        Directory.CreateDirectory(Folder + "/Meshes");
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath(name));
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, MeshPath(name));
        }
        sculpt(mesh);
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static Texture2D SaveTexture(string name, System.Func<Texture2D> paint)
    {
        Directory.CreateDirectory(Folder + "/Textures");
        string path = $"{Folder}/Textures/{name}.png";
        Texture2D painted = paint();
        File.WriteAllBytes(path, painted.EncodeToPNG());
        Object.DestroyImmediate(painted);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.alphaIsTransparency = true;
        importer.mipMapsPreserveCoverage = true;
        importer.alphaTestReferenceValue = 0.42f;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    public static Material LoadMaterial(string name, string shader)
    {
        Directory.CreateDirectory(Folder + "/Materials");
        string path = $"{Folder}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
        }
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material PaintLeaves(string name, Color shade, Color sunlit, Texture2D texture, float sway)
    {
        Material material = LoadMaterial(name, "Clean White Shirt/Foliage");
        material.SetColor("_BaseColor", shade);
        material.SetColor("_SunColor", sunlit);
        material.SetTexture("_MainTex", texture);
        material.SetFloat("_Sway", sway);
        return material;
    }

    static Material Paint(string name, Color color, float smoothness, float reflection = 0.3f, float fuzz = 0f, float wood = 0f, float stone = 0f, float straw = 0f, Color glow = default, Color shine = default, bool twoSided = false)
    {
        Material material = LoadMaterial(name, "Clean White Shirt/Prop");
        material.SetColor("_BaseColor", color);
        material.SetColor("_Glow", glow);
        material.SetColor("_Shine", shine);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Reflection", reflection);
        material.SetFloat("_Fuzz", fuzz);
        material.SetFloat("_Wood", wood);
        material.SetFloat("_Stone", stone);
        material.SetFloat("_Straw", straw);
        material.SetFloat("_Cull", twoSided ? 0f : 2f);
        return material;
    }
}

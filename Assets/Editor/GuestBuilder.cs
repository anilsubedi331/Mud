using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using static Unity.Mathematics.math;
using static Sdf;

/// <summary>
/// Sculpts the party guests and saves them as prefabs, one for each look. Change a shape here and
/// run Clean White Shirt > Build Guests again; anything using the prefabs updates with it.
/// Everything is sculpted standing up with the arms held out, then bent by the skeleton.
/// </summary>
public static partial class GuestBuilder
{
    const string Folder = "Assets/Characters";

    // The skeleton, in metres.
    const float HipY = 0.545f, LegX = 0.098f, KneeY = 0.32f, AnkleY = 0.095f;
    const float SpineY = 0.6f, HeadY = 1.03f;
    const float UpperArm = 0.18f, Forearm = 0.165f, ArmsOut = 50f;
    static readonly float3 Shoulder = new(0.148f, 0.912f, -0.005f);

    enum Bone { Hips, Spine, Head, LeftArm, LeftForearm, LeftThigh, LeftShin, LeftFoot, RightArm, RightForearm, RightThigh, RightShin, RightFoot }

    /// <summary>What tells one guest from another.</summary>
    public readonly struct Look
    {
        public readonly string Name;
        public readonly Color Accent, Skin, Hair, Eyes;
        public readonly System.Func<HairStyle> Style;
        public Look(string name, Color accent, Color skin, Color hair, Color eyes, System.Func<HairStyle> style)
        { Name = name; Accent = accent; Skin = skin; Hair = hair; Eyes = eyes; Style = style; }
    }

    public static readonly Look[] Looks =
    {
        new("You", Palette.Accent, Palette.Skin, Palette.Hair, Palette.BrownEyes, HairStyle.Swept),
        new("Blue", Palette.Blue, Palette.DeepSkin, Palette.BlackHair, Palette.DarkEyes, HairStyle.Curls),
        new("Gold", Palette.Gold, Palette.PaleSkin, Palette.GingerHair, Palette.GreenEyes, HairStyle.Ponytail),
        new("Plum", Palette.Plum, Palette.TanSkin, Palette.FairHair, Palette.BlueEyes, HairStyle.Bob),
    };

    static Material shirt, trousers, skin, accent, shoes, soles, laces, buttons, socks, hair, white, iris, pupil, mouth, tongue, mud;

    public static string PathOf(string name) => $"{Folder}/{name}.prefab";

    [MenuItem("Clean White Shirt/Build Guests")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory(Folder + "/Materials");
        LoadSharedMaterials();
        Mesh body = null, head = null, eyes = null, lids = null;
        foreach (Look look in Looks)
        {
            LoadLookMaterials(look);
            body = body != null ? body : Sculpt("Body", SculptBody, float3(0f), Skeleton().Select(bone => bone.inverse).ToArray());
            head = head != null ? head : Sculpt("Head", SculptHead, float3(0f, HeadY, 0f));
            eyes = eyes != null ? eyes : Sculpt("Eyes", SculptEyes, float3(0f, HeadY, 0f));
            lids = lids != null ? lids : Sculpt("Eyelids", SculptLids, float3(0f, HeadY, 0f));
            HairStyle style = look.Style();
            Mesh hairMesh = Sculpt(look.Name + " Hair", sculptor => SculptHair(sculptor, style), float3(0f, HeadY, 0f));
            Mesh handful = Sculpt("Handful", sculptor => SculptMud(sculptor, mud), float3(0f));

            var root = new GameObject(look.Name) { tag = "Player" };
            try
            {
                Assemble(root, look, body, head, eyes, lids, hairMesh, handful, style.Tie);
                PrefabUtility.SaveAsPrefabAsset(root, PathOf(look.Name));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- Skeleton

    static Matrix4x4[] Skeleton()
    {
        var bones = new Matrix4x4[13];
        bones[(int)Bone.Hips] = Matrix4x4.Translate(new Vector3(0f, HipY, 0f));
        bones[(int)Bone.Spine] = Matrix4x4.Translate(new Vector3(0f, SpineY, 0f));
        bones[(int)Bone.Head] = Matrix4x4.Translate(new Vector3(0f, HeadY, 0f));
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? -1f : 1f;
            int first = side == 0 ? (int)Bone.LeftArm : (int)Bone.RightArm;
            bones[first] = Matrix4x4.TRS(new Vector3(sign * Shoulder.x, Shoulder.y, Shoulder.z), Quaternion.Euler(0f, 0f, sign * ArmsOut), Vector3.one);
            bones[first + 1] = bones[first] * Matrix4x4.Translate(new Vector3(0f, -UpperArm, 0f));
            bones[first + 2] = Matrix4x4.Translate(new Vector3(sign * LegX, HipY, 0f));
            bones[first + 3] = Matrix4x4.Translate(new Vector3(sign * LegX, KneeY, 0f));
            bones[first + 4] = Matrix4x4.Translate(new Vector3(sign * LegX, AnkleY, 0f));
        }
        return bones;
    }

    /// <summary>Bends cloth and skin smoothly where two bones meet.</summary>
    static BoneWeight BodyBones(float3 p)
    {
        float3 m = Mirror(p), q = InArm(m);
        int side = p.x < 0f ? (int)Bone.LeftArm : (int)Bone.RightArm;

        float arm = smoothstep(-0.035f, 0.035f, TorsoShape(m) - Limb(m, Shoulder, FromArm(float3(0f, -0.4f, 0f)), 0.066f, 0.05f));
        if (arm > 0f)
        {
            float forearm = arm * smoothstep(-0.04f, 0.04f, -q.y - UpperArm);
            return Weights(((int)Bone.Spine, 1f - arm), (side, arm - forearm), (side + 1, forearm));
        }

        float spine = smoothstep(0.57f, 0.67f, p.y);
        if (spine > 0f) return Weights(((int)Bone.Hips, 1f - spine), ((int)Bone.Spine, spine));

        float leg = smoothstep(0.05f, -0.06f, p.y - HipY);
        float shin = leg * smoothstep(0.045f, -0.045f, p.y - KneeY);
        float right = smoothstep(-0.02f, 0.02f, p.x), thigh = leg - shin;
        if (shin > 0f) return Weights((side + 2, thigh), (side + 3, shin));
        return Weights(((int)Bone.Hips, 1f - leg), ((int)Bone.LeftThigh, thigh * (1f - right)), ((int)Bone.RightThigh, thigh * right));
    }

    static BoneWeight FootBones(float3 p) => Weights((p.x < 0f ? (int)Bone.LeftFoot : (int)Bone.RightFoot, 1f));

    static BoneWeight Weights(params (int bone, float weight)[] parts)
    {
        var w = new BoneWeight();
        var sorted = parts.OrderByDescending(part => part.weight).ToArray();
        w.boneIndex0 = sorted[0].bone; w.weight0 = sorted[0].weight;
        if (sorted.Length > 1) { w.boneIndex1 = sorted[1].bone; w.weight1 = sorted[1].weight; }
        if (sorted.Length > 2) { w.boneIndex2 = sorted[2].bone; w.weight2 = sorted[2].weight; }
        return w;
    }

    /// <summary>Sees a right arm as if it hung straight down from its shoulder.</summary>
    static float3 InArm(float3 p) => Turn(p, Shoulder, float3(0f, 0f, ArmsOut));
    static float3 FromArm(float3 q) => Shoulder + mul(Unity.Mathematics.quaternion.Euler(radians(float3(0f, 0f, ArmsOut))), q);

    // ---------------------------------------------------------------- Clothes

    static float TorsoShape(float3 p)
    {
        float chest = Ellipsoid(p, float3(0f, 0.845f, -0.004f), float3(0.178f, 0.14f, 0.128f));
        float belly = Ellipsoid(p, float3(0f, 0.715f, 0.01f), float3(0.187f, 0.15f, 0.15f));
        return Blend(chest, belly, 0.09f);
    }

    static float Shirt(float3 p)
    {
        float3 m = Mirror(p), q = InArm(m);
        float body = Blend(TorsoShape(p), Ellipsoid(m, float3(0.07f, 0.945f, -0.01f), float3(0.095f, 0.05f, 0.07f)), 0.07f);

        // Loose sleeves that stop below the elbow.
        float sleeve = Limb(q, float3(0f, 0.01f, 0f), float3(0f, -UpperArm - 0.02f, 0f), 0.07f, 0.074f);
        sleeve = Overlap(sleeve, -q.y - UpperArm - 0.035f, 0.02f);
        float d = Blend(body, sleeve, 0.055f);

        // Cloth: soft bumps, folds that fan out from the armpit, and slack that gathers at the waist and elbow.
        float slack = smoothstep(0.76f, 0.65f, p.y);
        float elbow = smoothstep(0.09f, 0.02f, abs(-q.y - UpperArm + 0.03f)) * step(0.02f, m.x - 0.17f);
        d += 0.0035f * Bumps(p, float3(8f, 8f, 8f));
        d += 0.0045f * slack * Bumps(p, float3(17f, 6f, 17f));
        d += 0.0045f * elbow * sin(q.y * 150f + Bumps(p, 12f) * 1.5f);
        float3 fromArmpit = m - float3(0.17f, 0.82f, 0f);
        float fan = atan2(fromArmpit.y, -fromArmpit.x);
        d += 0.0035f * sin(fan * 9f) * smoothstep(0.17f, 0.05f, length(fromArmpit)) * smoothstep(0.02f, 0.06f, length(fromArmpit.xy));

        // Tuck in at the waistband, and open the neck.
        d = Overlap(d, 0.628f - p.y, 0.015f);
        return Cut(d, Drum(p, float3(0f, 1.05f, 0.005f), 0.07f, 0.075f, 0.01f), 0.01f);
    }

    /// <summary>The strip the buttons sit on, and a chest pocket.</summary>
    static float ShirtFront(float3 p)
    {
        float layer = Layer(Shirt(p), 0.0025f, 0.0045f);
        float strip = max(abs(p.x) - 0.019f, 0.62f - p.y);
        float pocket = Box(float3(p.xy, 0f), float3(-0.079f, 0.83f, 0f), float3(0.03f, 0.033f, 1f), 0.009f);
        return max(Overlap(layer, min(strip, pocket), 0.005f), 0.03f - p.z);
    }

    static float Cuffs(float3 p)
    {
        float3 q = InArm(Mirror(p));
        q.x += 0.002f * sin(q.y * 90f);
        float lower = Ring(q, float3(0f, -UpperArm - 0.047f, 0f), 0.062f, 0.0165f);
        float upper = Ring(q, float3(0f, -UpperArm - 0.022f, 0f), 0.066f, 0.0165f);
        return Blend(lower, upper, 0.006f) + 0.0015f * Bumps(p, 26f);
    }

    static float Collar(float3 p)
    {
        // A cone of cloth folded down round the neck, longer towards two points at the front.
        float3 c = p - float3(0f, 1.0f, 0.002f);
        float angle = abs(atan2(c.x, c.z));
        float around = length(c.xz / float2(1f, 0.96f));
        float point = smoothstep(1.25f, 0.42f, angle);
        float2 top = float2(0.078f, 0.032f + 0.012f * smoothstep(0.6f, 2.5f, angle)), bottom = float2(0.127f + 0.016f * point, -0.022f - 0.028f * point);
        float2 along = bottom - top, at = float2(around, c.y) - top;
        float fold = length(at - along * saturate(dot(at, along) / dot(along, along))) - 0.0085f;
        float stand = length(float2(around - 0.074f, max(abs(c.y - 0.005f) - 0.026f, 0f))) - 0.0075f;
        float opening = 0.15f + 0.24f * saturate((0.028f - c.y) / 0.09f);
        return Overlap(Blend(fold, stand, 0.008f), (opening - angle) * around, 0.009f);
    }

    static float Braces(float3 p)
    {
        float3 m = Mirror(p);
        float frontCentre = lerp(0.078f, 0.092f, smoothstep(0.62f, 0.92f, p.y));
        float backCentre = lerp(0f, 0.094f, smoothstep(0.735f, 0.95f, p.y));
        float centre = lerp(backCentre, frontCentre, smoothstep(-0.03f, 0.03f, p.z));
        float strap = Overlap(Layer(SmoothShirt(p), 0.008f, 0.0065f), abs(m.x - centre) - 0.0155f, 0.006f);
        // Tuck the ends into the waistband, and under the slope of the collar.
        float around = length(p.xz), underCollar = 1.028f - (around - 0.078f) * 1.25f - 0.012f;
        float collar = around < 0.122f ? p.y - underCollar : -1f;
        return max(max(strap, max(0.635f - p.y, collar)), max(m.x - 0.125f, 0.088f - around - max(0f, 0.95f - p.y) * 10f));
    }

    /// <summary>The shirt without its folds, for things that lie flat on top of it.</summary>
    static float SmoothShirt(float3 p)
    {
        float3 m = Mirror(p);
        return Blend(TorsoShape(p), Ellipsoid(m, float3(0.07f, 0.945f, -0.01f), float3(0.095f, 0.05f, 0.07f)), 0.07f);
    }

    static float BowTie(float3 p)
    {
        float3 m = Mirror(p) - float3(0f, 0.976f, 0.139f);
        m = Turn(m, 0f, float3(-14f, 12f, 0f));
        float width = 0.013f + saturate(m.x / 0.075f) * 0.03f;
        float wing = Box(m, float3(0.041f, 0f, 0f), float3(0.037f, width, 0.0125f), 0.0115f);
        wing += 0.0022f * sin(atan2(m.y, m.x + 0.012f) * 13f) * smoothstep(0.075f, 0.02f, m.x);
        return Blend(wing, Box(m, 0f, float3(0.0145f, 0.0175f, 0.0185f), 0.011f), 0.004f);
    }

    static float Buttons(float3 p)
    {
        float d = 1f;
        for (int i = 0; i < 4; i++)
        {
            float y = 0.7f + i * 0.066f;
            float z = SurfaceZ(ShirtFront, 0f, y, 0.3f);
            float3 q = (p - float3(0f, y, z + 0.0015f)).xzy;
            d = min(d, Drum(q, 0f, 0.0088f, 0.0032f, 0.002f));
        }
        return d;
    }

    static float Trousers(float3 p)
    {
        float3 m = Mirror(p);
        float pelvis = Ellipsoid(p, float3(0f, 0.575f, 0.002f), float3(0.176f, 0.105f, 0.146f));
        float leg = Limb(m, float3(0.094f, 0.5f, 0.002f), float3(LegX + 0.004f, 0.12f, 0f), 0.094f, 0.081f);
        float d = Blend(pelvis, leg, 0.06f);

        // A pressed crease, folds behind the knee and gathers above the turn-up.
        float2 round = m.xz - float2(LegX, 0f);
        float crease = smoothstep(0.022f, 0f, abs(round.x)) * step(0f, round.y) * smoothstep(0.6f, 0.5f, p.y);
        d -= 0.0045f * crease;
        d += 0.004f * Bumps(p, float3(11f, 7f, 11f));
        float knee = smoothstep(0.09f, 0.02f, abs(p.y - KneeY));
        d += 0.004f * knee * sin(p.y * 120f + Bumps(p, 14f) * 2f) * smoothstep(0.03f, -0.05f, p.z);
        d += 0.004f * smoothstep(0.24f, 0.17f, p.y) * sin(p.y * 135f + round.x * 26f);
        d = Overlap(d, 0.13f - p.y, 0.008f);

        return max(d, p.y - 0.635f);
    }

    static float Waistband(float3 p)
    {
        float2 round = p.xz / float2(0.183f, 0.158f);
        float2 edge = float2(abs((length(round) - 1f) * 0.168f) - 0.007f, abs(p.y - 0.634f) - 0.021f) + 0.005f;
        return length(max(edge, 0f)) + min(cmax(edge), 0f) - 0.005f;
    }

    static float TurnUps(float3 p)
    {
        float3 q = Mirror(p) - float3(LegX + 0.004f, 0.137f, 0f);
        float wall = abs(length(q.xz) - 0.085f) - 0.006f;
        float2 edge = float2(wall, abs(q.y) - 0.022f);
        return length(max(edge, 0f)) + min(cmax(edge), 0f) - 0.0055f + 0.0015f * Bumps(p, 22f);
    }

    static float Socks(float3 p)
    {
        float d = Limb(Mirror(p), float3(LegX, 0.07f, -0.012f), float3(LegX, 0.17f, -0.006f), 0.05f, 0.052f);
        return d + 0.0012f * sin(atan2(Mirror(p).x - LegX, p.z) * 26f);
    }

    // ---------------------------------------------------------------- Shoes

    static float3 InShoe(float3 p) => Turn(Mirror(p), float3(LegX + 0.004f, 0f, 0f), float3(0f, 7f, 0f));

    /// <summary>The outline of a foot from above.</summary>
    static float Footprint(float2 p)
    {
        float heel = length((p - float2(0f, -0.055f)) / float2(1f, 1.05f)) - 0.052f;
        float toe = length((p - float2(0.004f, 0.085f)) / float2(1f, 0.95f)) - 0.066f;
        return Blend(heel, toe, 0.11f) - 0.004f;
    }

    static float Sole(float3 p)
    {
        float3 q = InShoe(p);
        float lift = 0.012f * smoothstep(0.08f, 0.16f, q.z);
        float outline = Footprint(q.xz);
        float2 edge = float2(outline, abs(q.y - 0.0165f - lift) - 0.0165f) + 0.007f;
        float d = length(max(edge, 0f)) + min(cmax(edge), 0f) - 0.007f;
        return d - 0.0022f * smoothstep(0.0035f, 0f, abs(q.y - 0.024f - lift));
    }

    static float Shoe(float3 p)
    {
        float3 q = InShoe(p);
        float height = lerp(0.112f, 0.062f, smoothstep(-0.02f, 0.115f, q.z));
        float upper = length(float2(max(Footprint(q.xz) + 0.045f, 0f), max(q.y - height + 0.04f, 0f) * 1.05f)) - 0.041f;
        upper = Cut(upper, Limb(q, float3(0f, 0.115f, -0.02f), float3(0f, 0.2f, -0.03f), 0.051f, 0.06f), 0.012f);
        return Overlap(upper, 0.022f - q.y, 0.004f);
    }

    static float ToeCap(float3 p)
    {
        float3 q = InShoe(p);
        return Overlap(Shoe(p) - 0.0055f, 0.1f - q.z - q.y * 0.35f, 0.007f);
    }

    static float Laces(float3 p)
    {
        float3 q = InShoe(p);
        float d = 1f;
        for (int i = 0; i < 3; i++)
        {
            // Threads lie where the shoe's surface crosses an upright slice.
            float slice = q.z - 0.03f - i * 0.022f - 0.25f * abs(q.x) * (i % 2 == 0 ? 1f : 0.4f);
            d = min(d, max(length(float2(Shoe(p) - 0.003f, slice)) - 0.0058f, abs(q.x) - 0.03f));
        }
        return max(d, 0.05f - q.y);
    }

    // ---------------------------------------------------------------- Hands and head

    static float Arms(float3 p)
    {
        float3 q = InArm(Mirror(p));
        float wrist = -UpperArm - Forearm;
        float d = Limb(q, float3(0f, -UpperArm, 0f), float3(0f, wrist, 0f), 0.05f, 0.037f);

        // Hands a size up, so gestures read from across the garden.
        const float handSize = 1.2f;
        q = (q - float3(0f, wrist, 0f)) / handSize + float3(0f, wrist, 0f);
        float palm = handSize * Ellipsoid(q, float3(0f, wrist - 0.045f, 0.004f), float3(0.031f, 0.05f, 0.046f));
        d = Blend(d, palm, 0.03f);

        // Relaxed fingers that curl a little inwards.
        for (int i = 0; i < 4; i++)
        {
            float across = -0.031f + i * 0.0215f, length = i == 0 ? 0.036f : i == 2 ? 0.05f : 0.046f;
            float3 knuckle = float3(0f, wrist - 0.078f, across), middle = knuckle + float3(-0.004f, -length * 0.55f, across * 0.1f);
            float finger = Limb(q, knuckle, middle, 0.0142f, 0.0135f);
            finger = Blend(finger, Limb(q, middle, middle + float3(-0.014f, -length * 0.5f, 0f), 0.0135f, 0.0118f), 0.006f);
            d = Blend(d, finger * handSize, 0.01f);
        }
        float3 thumb = float3(-0.004f, wrist - 0.03f, 0.036f), bend = thumb + float3(-0.008f, -0.024f, 0.026f);
        float thumbShape = Blend(Limb(q, thumb, bend, 0.018f, 0.0155f), Limb(q, bend, bend + float3(-0.006f, -0.03f, 0.004f), 0.0155f, 0.0128f), 0.006f);
        return Blend(d, thumbShape * handSize, 0.016f);
    }

    static readonly float3 HeadCentre = new(0f, 1.32f, -0.008f);
    const float EyeX = 0.086f, EyeY = 1.272f;

    static float Head(float3 p)
    {
        float3 m = Mirror(p);
        float d = Ellipsoid(p, HeadCentre, float3(0.236f, 0.232f, 0.228f));
        d = Blend(d, Ellipsoid(p, float3(0f, 1.205f, 0.03f), float3(0.185f, 0.142f, 0.18f)), 0.12f);
        d = Blend(d, Ellipsoid(m, float3(0.118f, 1.2f, 0.108f), float3(0.082f, 0.068f, 0.082f)), 0.07f);
        d = Blend(d, Sphere(p, float3(0f, 1.105f, 0.128f), 0.04f), 0.07f);
        // Shallow sockets make the brow and cheeks read.
        d = Cut(d, Ellipsoid(m, float3(EyeX, EyeY + 0.004f, 0.262f), float3(0.062f, 0.066f, 0.05f)), 0.045f);
        return d;
    }

    static float Mouth(float2 p)
    {
        // A wide open grin: a curved top lip and a deep round lower one.
        float x = p.x, y = p.y - 1.158f;
        float top = y - (x * x * 3.4f);
        float bottom = length(new float2(x, y - 0.012f) / new float2(1f, 0.9f)) - 0.062f;
        return Overlap(top, bottom, 0.012f);
    }

    static float Face(float3 p)
    {
        float3 m = Mirror(p);
        float d = Head(p);
        d = Blend(d, Ellipsoid(p, float3(0f, 1.222f, 0.236f), float3(0.0285f, 0.024f, 0.028f)), 0.02f);

        float3 ear = Turn(m, float3(0.232f, 1.25f, -0.012f), float3(0f, -22f, -8f));
        float ears = Ellipsoid(ear, 0f, float3(0.024f, 0.056f, 0.044f));
        ears = Cut(ears, Ellipsoid(ear, float3(0.022f, 0.006f, 0.006f), float3(0.016f, 0.036f, 0.026f)), 0.012f);
        d = Blend(d, ears, 0.016f);

        float mouthCut = max(Mouth(p.xy), 0.1f - p.z);
        d = Cut(d, max(mouthCut, -(Head(p) + 0.05f)), 0.012f);
        float neck = Limb(p, float3(0f, 0.97f, -0.008f), float3(0f, 1.12f, 0f), 0.066f, 0.062f);
        return Blend(d, neck, 0.03f);
    }

    static Color Complexion(float3 p, float3 normal)
    {
        float3 m = Mirror(p);
        float cheeks = smoothstep(0.062f, 0.012f, length((m - float3(0.142f, 1.185f, 0.17f)) / float3(1f, 0.8f, 1.2f)));
        float nose = smoothstep(0.04f, 0.012f, distance(p, float3(0f, 1.22f, 0.262f)));
        float ears = smoothstep(0.236f, 0.262f, m.x);
        float lips = smoothstep(0.012f, 0.001f, abs(Mouth(p.xy))) * step(0.1f, p.z);
        float knuckles = smoothstep(0.07f, 0.09f, -InArm(m).y - UpperArm - Forearm) * step(0.3f, m.x) * step(p.y, 0.9f);
        float warm = saturate(cheeks * 0.75f + nose * 0.4f + ears * 0.4f + lips * 0.55f + knuckles * 0.25f);
        return Color.Lerp(Color.white, new Color(1f, 0.56f, 0.5f), warm);
    }

    static float SurfaceZ(Field field, float x, float y, float from)
    {
        float z = from;
        for (int i = 0; i < 24; i++) z -= field(float3(x, y, z)) * 0.8f;
        return z;
    }

    // ---------------------------------------------------------------- Eyes

    static float Eye(float3 p)
    {
        float3 q = Turn(Mirror(p), float3(EyeX, EyeY, 0.182f), float3(3f, 17f, 0f));
        return Ellipsoid(q, 0f, float3(0.046f, 0.056f, 0.041f));
    }

    /// <summary>A round patch lying on the eyeball, looking slightly inwards.</summary>
    static float EyePatch(float3 p, float height, float2 centre, float2 radius)
    {
        float3 m = Mirror(p);
        float2 q = (m.xy - float2(EyeX - 0.001f, EyeY) - centre) / radius;
        return max(max(Eye(p) - height, (length(q) - 1f) * cmin(radius)), 0.17f - p.z);
    }

    static void SculptEyes(Sculptor sculptor)
    {
        float3 from = float3(-0.145f, 1.2f, 0.12f), to = float3(0.145f, 1.35f, 0.25f);
        sculptor.Add(white, Eye, from, to, 0.0055f, (p, n) =>
            Color.Lerp(Color.white, new Color(0.62f, 0.62f, 0.7f), smoothstep(EyeY + 0.026f, EyeY + 0.05f, p.y)));
        sculptor.Add(iris, p => EyePatch(p, 0.0012f, float2(0f, -0.002f), float2(0.0315f, 0.037f)), from, to, 0.003f, (p, n) =>
        {
            float2 q = Mirror(p).xy - float2(EyeX - 0.001f, EyeY);
            float rim = smoothstep(0.75f, 1f, length(q / float2(0.0315f, 0.037f)));
            return Color.Lerp(Color.Lerp(Color.white, new Color(0.42f, 0.42f, 0.46f), smoothstep(-0.02f, 0.03f, q.y)), new Color(0.22f, 0.22f, 0.25f), rim);
        });
        sculptor.Add(pupil, p => EyePatch(p, 0.0022f, float2(0f, 0.001f), float2(0.0185f, 0.0225f)), from, to, 0.0028f);
        // The same highlight on both eyes, as if from one sun.
        sculptor.Add(white, p =>
        {
            float2 big = (float2(abs(p.x) - EyeX, p.y - EyeY) - float2(sign(p.x) * 0.0105f, 0.0165f)) / float2(0.0088f, 0.0105f);
            float2 small = (float2(abs(p.x) - EyeX, p.y - EyeY) - float2(sign(p.x) * -0.011f, -0.016f)) / 0.0045f;
            return max(max(Eye(p) - 0.0036f, min((length(big) - 1f) * 0.0088f, (length(small) - 1f) * 0.0045f)), 0.17f - p.z);
        }, from, to, 0.0022f);

        // Upper lash line, thicker towards the outside.
        sculptor.Add(pupil, p =>
        {
            // Drawn where the eyeball meets the skin.
            float2 q = Mirror(p).xy - float2(EyeX, EyeY);
            float thick = lerp(0.0028f, 0.0068f, smoothstep(-0.035f, 0.035f, q.x)) * smoothstep(0.002f, 0.022f, q.y);
            return max(length(float2(Head(p) - 0.001f, Eye(p))) - thick, max(0.004f - q.y, 0.14f - p.z));
        }, float3(-0.15f, 1.26f, 0.1f), float3(0.15f, 1.36f, 0.26f), 0.0032f);
    }

    static float LashLine(float3 p, float curve)
    {
        float3 m = Mirror(p);
        float2 q = m.xy - float2(EyeX, EyeY);
        float line = abs(q.y - curve * (1f - q.x * q.x / 0.0022f)) - 0.0045f;
        return max(max(Layer(Eye(p), 0.004f, 0.004f), line), 0.17f - p.z);
    }

    /// <summary>Closed eyes, shown for a blink or a big happy cheer.</summary>
    static void SculptLids(Sculptor sculptor)
    {
        float3 from = float3(-0.15f, 1.19f, 0.12f), to = float3(0.15f, 1.35f, 0.25f);
        sculptor.Add(skin, p => Eye(p) - 0.0042f, from, to, 0.005f);
        sculptor.Add(pupil, p => max(LashLine(p, 0.012f) - 0.0035f, abs(Mirror(p).x - EyeX) - 0.043f), from, to, 0.003f);
    }

    static void SculptHead(Sculptor sculptor)
    {
        sculptor.Surroundings = p => min(Face(p), min(Shirt(p), Eye(p)));
        float3 from = float3(-0.29f, 0.94f, -0.26f), to = float3(0.29f, 1.58f, 0.29f);
        sculptor.Add(skin, Face, from, to, 0.0085f, Complexion);

        // Eyebrows that follow the forehead.
        sculptor.Add(hair, p =>
        {
            float2 q = Mirror(p).xy - float2(EyeX + 0.002f, EyeY + 0.092f);
            float along = saturate((q.x + 0.045f) / 0.09f);
            float middle = 0.011f * (1f - pow(along * 2f - 0.9f, 2f));
            float brow = length(float2(max(abs(q.x) - 0.04f, 0f), q.y - middle)) - lerp(0.0118f, 0.005f, along);
            return Overlap(Layer(Head(p), 0.002f, 0.008f), max(brow, 0.1f - p.z), 0.005f);
        }, float3(-0.16f, 1.32f, 0.1f), float3(0.16f, 1.42f, 0.27f), 0.004f);

        // Inside the grin.
        float3 mouthFrom = float3(-0.09f, 1.07f, 0.1f), mouthTo = float3(0.09f, 1.21f, 0.26f);
        sculptor.Add(mouth, p => max(Head(p) + 0.024f, Mouth(p.xy) - 0.012f), mouthFrom, mouthTo, 0.006f);
        sculptor.Add(white, p => Overlap(max(Head(p) + 0.013f, Mouth(p.xy) - 0.005f), 1.143f + p.x * p.x * 2.2f - p.y, 0.006f), mouthFrom, mouthTo, 0.004f);
        sculptor.Add(tongue, p => max(Ellipsoid(p, float3(0f, 1.103f, 0.19f), float3(0.036f, 0.022f, 0.035f)), Mouth(p.xy) - 0.002f), mouthFrom, mouthTo, 0.005f);
    }

    static void SculptHair(Sculptor sculptor, HairStyle style)
    {
        Field shape = p => style.Shape(p, Head(p));
        sculptor.Surroundings = p => min(shape(p), Face(p));
        float3 from = float3(-0.4f, 0.98f, -0.52f), to = float3(0.4f, 1.76f, 0.36f);
        sculptor.Add(hair, shape, from, to, 0.0088f, (p, n) =>
            // Lighter tips and a little sun on the crown.
            Color.Lerp(new Color(0.8f, 0.78f, 0.78f), new Color(1.12f, 1.08f, 1f), smoothstep(1.15f, 1.6f, p.y)));
        if (style.Tie != null)
            sculptor.Add(accent, p => style.Tie(p), from, to, 0.007f);
    }

    static void SculptBody(Sculptor sculptor)
    {
        sculptor.Surroundings = p => min(min(min(Shirt(p), min(Trousers(p), Waistband(p))), min(Collar(p), Cuffs(p))), min(min(TurnUps(p), Shoe(p)), min(Arms(p), min(BowTie(p), Face(p)))));
        sculptor.Bones = BodyBones;
        sculptor.Add(shirt, Shirt, float3(-0.36f, 0.6f, -0.19f), float3(0.36f, 1.03f, 0.2f), 0.0088f);
        sculptor.Add(shirt, ShirtFront, float3(-0.13f, 0.62f, 0.03f), float3(0.04f, 0.99f, 0.19f), 0.0052f);
        sculptor.Add(shirt, Cuffs, float3(-0.42f, 0.68f, -0.1f), float3(0.42f, 0.88f, 0.1f), 0.0075f);
        sculptor.Add(shirt, Collar, float3(-0.17f, 0.92f, -0.17f), float3(0.17f, 1.06f, 0.18f), 0.0048f);
        sculptor.Add(accent, Braces, float3(-0.15f, 0.62f, -0.2f), float3(0.15f, 1.04f, 0.2f), 0.0048f);
        sculptor.Add(accent, BowTie, float3(-0.1f, 0.91f, 0.08f), float3(0.1f, 1.03f, 0.19f), 0.0052f);
        sculptor.Add(buttons, Buttons, float3(-0.02f, 0.68f, 0.1f), float3(0.02f, 0.92f, 0.2f), 0.0032f);
        sculptor.Add(trousers, Trousers, float3(-0.23f, 0.11f, -0.19f), float3(0.23f, 0.67f, 0.2f), 0.0095f);
        sculptor.Add(trousers, Waistband, float3(-0.21f, 0.6f, -0.19f), float3(0.21f, 0.67f, 0.19f), 0.0065f);
        sculptor.Add(trousers, TurnUps, float3(-0.21f, 0.1f, -0.11f), float3(0.21f, 0.18f, 0.11f), 0.007f);
        sculptor.Add(skin, Arms, float3(-0.6f, 0.49f, -0.09f), float3(0.6f, 0.86f, 0.13f), 0.0074f, Complexion);

        sculptor.Bones = FootBones;
        float3 from = float3(-0.21f, -0.01f, -0.13f), to = float3(0.21f, 0.18f, 0.19f);
        sculptor.Add(socks, Socks, from, to, 0.007f);
        sculptor.Add(shoes, Shoe, from, to, 0.0068f);
        sculptor.Add(soles, Sole, from, to, 0.0058f);
        sculptor.Add(soles, ToeCap, from, to, 0.0052f);
        sculptor.Add(laces, Laces, from, to, 0.0042f);
    }

    /// <summary>A lumpy handful with a radius of about 1, scaled to fit wherever it is used.</summary>
    public static void SculptMud(Sculptor sculptor, Material material) => sculptor.Add(material, p =>
    {
        float d = Blend(Sphere(p, float3(-0.12f, 0f, 0f), 0.74f), Sphere(p, float3(0.38f, 0.18f, 0.2f), 0.5f), 0.3f);
        d = Blend(d, Sphere(p, float3(0f, 0.34f, -0.42f), 0.42f), 0.25f);
        return d + 0.06f * Bumps(p, 2.6f) + 0.03f * Bumps(p + 4f, 5.5f);
    }, -1.25f, 1.25f, 0.13f);

    // ---------------------------------------------------------------- Putting it together

    static void Assemble(GameObject root, Look look, Mesh body, Mesh head, Mesh eyes, Mesh lids, Mesh hairMesh, Mesh handful, Field tie)
    {
        var controller = root.AddComponent<CharacterController>();
        controller.height = 1.6f;
        controller.radius = 0.3f;
        controller.center = new Vector3(0f, 0.82f, 0f);
        controller.stepOffset = 0.3f;
        controller.skinWidth = 0.02f;
        controller.minMoveDistance = 0f;

        root.AddComponent<CharacterMotor>();
        var dirt = root.AddComponent<ClothingDirt>();
        var hands = root.AddComponent<MudHands>();
        var guest = root.AddComponent<Guest>();
        var animator = root.AddComponent<GuestAnimator>();
        Connect(guest, ("displayName", look.Name), ("color", look.Accent));

        Transform model = Child("Model", root.transform, Vector3.zero);
        var bones = new Transform[13];
        Matrix4x4[] skeleton = Skeleton();
        Transform AddBone(Bone bone, string name, Transform parent)
        {
            Transform t = bones[(int)bone] = Child(name, parent, Vector3.zero);
            t.SetPositionAndRotation(skeleton[(int)bone].GetPosition(), skeleton[(int)bone].rotation);
            return t;
        }
        Transform hips = AddBone(Bone.Hips, "Hips", model);
        Transform spine = AddBone(Bone.Spine, "Spine", hips);
        Transform skull = AddBone(Bone.Head, "Head", spine);
        foreach (string side in new[] { "Left", "Right" })
        {
            int first = side == "Left" ? (int)Bone.LeftArm : (int)Bone.RightArm;
            Transform arm = AddBone((Bone)first, side + " Arm", spine);
            Transform forearm = AddBone((Bone)first + 1, side + " Forearm", arm);
            Transform thigh = AddBone((Bone)first + 2, side + " Thigh", hips);
            Transform shin = AddBone((Bone)first + 3, side + " Shin", thigh);
            Transform foot = AddBone((Bone)first + 4, side + " Foot", shin);
            string key = side.ToLower();
            Connect(animator, (key + ".arm", arm), (key + ".forearm", forearm), (key + ".thigh", thigh), (key + ".shin", shin), (key + ".foot", foot));
        }

        var clothes = Child("Body", model, Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
        clothes.sharedMesh = body;
        clothes.sharedMaterials = materialsOf["Body"].Select(Recolour).ToArray();
        clothes.bones = bones;
        clothes.rootBone = hips;
        clothes.localBounds = new Bounds(new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 2.2f, 2.2f));

        MeshRenderer face = Solid("Face", skull, head, "Head");
        MeshRenderer open = Solid("Eyes", skull, eyes, "Eyes");
        MeshRenderer closed = Solid("Eyelids", skull, lids, "Eyelids");
        closed.gameObject.SetActive(false);
        MeshRenderer top = Solid("Hair", skull, hairMesh, look.Name + " Hair");
        Connect(animator, ("model", model), ("hips", hips), ("spine", spine), ("head", skull), ("eyes", open.gameObject), ("eyelids", closed.gameObject));

        Transform hand = Child("Right Hand", bones[(int)Bone.RightForearm], new Vector3(-0.045f, -Forearm - 0.06f, 0.01f));
        MeshRenderer held = Solid("Held Mud", hand, handful, "Handful");
        Connect(hands, ("hand", hand), ("heldMud", held.transform));
        Connect(dirt, ("body", clothes), ("headBone", skull));
        SetList(dirt, "headParts", face, top, closed);
        SetList(dirt, "clothing", shirt, trousers);

        // Leave the prefab standing with its arms down.
        bones[(int)Bone.LeftArm].localRotation = Quaternion.Euler(0f, 0f, -12f);
        bones[(int)Bone.RightArm].localRotation = Quaternion.Euler(0f, 0f, 12f);
    }

    static readonly Dictionary<string, string[]> materialsOf = new();

    static MeshRenderer Solid(string name, Transform parent, Mesh mesh, string materialKey)
    {
        GameObject part = Child(name, parent, Vector3.zero).gameObject;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materialsOf[materialKey].Select(Recolour).ToArray();
        return renderer;
    }

    static Transform Child(string name, Transform parent, Vector3 position)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        child.localPosition = position;
        return child;
    }

    static Mesh Sculpt(string name, System.Action<Sculptor> sculpt, float3 pivot, Matrix4x4[] bindposes = null)
    {
        var sculptor = new Sculptor();
        sculpt(sculptor);
        string path = $"{Folder}/Meshes/{name}.asset";
        System.IO.Directory.CreateDirectory(Folder + "/Meshes");
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        sculptor.WriteTo(mesh, pivot, bindposes);
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
        EditorUtility.SetDirty(mesh);
        materialsOf[name] = sculptor.Materials.Select(material => material.name).ToArray();
        return mesh;
    }

    // ---------------------------------------------------------------- Materials

    static readonly Dictionary<string, Material> palette = new();

    /// <summary>Shared shapes remember materials by role, such as "Skin", and each guest fills in their own.</summary>
    static Material Recolour(string name)
    {
        foreach (Look look in Looks)
            if (name.StartsWith(look.Name + " ")) name = name[(look.Name.Length + 1)..];
        return palette[name];
    }

    static void LoadSharedMaterials()
    {
        shirt = Paint("Shirt", Palette.Shirt, 0.12f, fuzz: 0.5f, weave: 1f, glow: new Color(0.30f, 0.24f, 0.18f));
        trousers = Paint("Trousers", Palette.Trousers, 0.12f, fuzz: 0.4f, weave: 1f, glow: new Color(0.26f, 0.2f, 0.14f));
        soles = Paint("Soles", Palette.Shirt, 0.35f);
        laces = Paint("Laces", Palette.Shirt, 0.1f);
        socks = Paint("Socks", Palette.Trousers, 0.05f, fuzz: 0.5f);
        buttons = Paint("Buttons", Palette.Button, 0.7f, reflection: 0.8f);
        white = Paint("Bright White", Color.white, 0.86f, reflection: 0.6f);
        pupil = Paint("Ink", Palette.Ink, 0.75f);
        mouth = Paint("Mouth", Palette.Mouth, 0.3f);
        tongue = Paint("Tongue", Palette.Tongue, 0.5f);
        mud = Paint("Handful", Palette.Mud, 0.7f, reflection: 0.35f);
    }

    static void LoadLookMaterials(Look look)
    {
        accent = Paint(look.Name + " Accent", look.Accent, 0.3f, fuzz: 0.3f, weave: 0.6f, glow: look.Accent * 0.3f);
        shoes = Paint(look.Name + " Shoes", look.Accent, 0.32f, weave: 0.8f);
        skin = Paint(look.Name + " Skin", look.Skin, 0.38f, fuzz: 0.25f, glow: Color.Lerp(look.Skin, new Color(1f, 0.25f, 0.15f), 0.5f) * 0.55f);
        hair = Paint(look.Name + " Hair", look.Hair, 0.42f, reflection: 0.22f, strands: 1f, glow: look.Hair * 0.35f);
        iris = Paint(look.Name + " Eyes", look.Eyes, 0.85f);
    }

    static Material Paint(string name, Color color, float smoothness, float reflection = 0.5f, float fuzz = 0f, float weave = 0f, float strands = 0f, Color glow = default)
    {
        string path = $"{Folder}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Clean White Shirt/Guest"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetColor("_MudColor", Palette.Mud);
        material.SetColor("_Glow", glow);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Reflection", reflection);
        material.SetFloat("_Fuzz", fuzz);
        material.SetFloat("_Weave", weave);
        material.SetFloat("_Strands", strands);
        EditorUtility.SetDirty(material);
        string role = name;
        foreach (Look look in Looks)
            if (role.StartsWith(look.Name + " ")) role = role[(look.Name.Length + 1)..];
        palette[role] = material;
        return material;
    }

    static void Connect(Component component, params (string property, object value)[] links)
    {
        var serialized = new SerializedObject(component);
        foreach (var (property, value) in links)
        {
            SerializedProperty target = serialized.FindProperty(property);
            if (value is string text) target.stringValue = text;
            else if (value is Color color) target.colorValue = color;
            else target.objectReferenceValue = (Object)value;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetList(Component component, string property, params Object[] values)
    {
        var serialized = new SerializedObject(component);
        SerializedProperty list = serialized.FindProperty(property);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}

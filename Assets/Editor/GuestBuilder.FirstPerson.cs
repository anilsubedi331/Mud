using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using static Unity.Mathematics.math;
using static Sdf;

/// <summary>
/// Sculpts the arms the player sees in first person. They sit exactly where the real arms do on the
/// resting body, so mud on the shirt shows up on these sleeves too, but the hands have far more detail
/// and fingers that bend.
/// </summary>
public static partial class GuestBuilder
{
    enum ArmBone { Upper, Forearm, Hand, Fingers, Tips, Thumb }

    const float HandSize = 1.2f;
    const float Wrist = -UpperArm - Forearm;
    // Within the hand, before it is scaled up: where the fingers begin and bend.
    const float KnuckleY = -0.082f, JointY = -0.112f;
    static readonly float3 ThumbRoot = new(-0.003f, -0.026f, 0.03f);
    static readonly float[] FingerLengths = { 0.047f, 0.06f, 0.065f, 0.057f };

    /// <summary>Makes a pair of arms in the open scene, held by the player's view.</summary>
    public static FirstPersonHands BuildHands(string lookName, Guest player, PlayerView view)
    {
        LoadSharedMaterials();
        LoadLookMaterials(Looks.First(look => look.Name == lookName));
        const int perArm = 6;
        Matrix4x4[] left = ArmSkeleton(-1f), right = ArmSkeleton(1f);
        Mesh shape = Sculpt("First Person Arms", SculptViewArms, 0f, left.Concat(right).Select(bone => bone.inverse).ToArray());

        Transform root = Child("Arms", view.transform, Vector3.zero);
        var arms = root.gameObject.AddComponent<FirstPersonHands>();
        var bones = new Transform[perArm * 2];
        for (int side = 0; side < 2; side++)
        {
            Matrix4x4[] rest = side == 0 ? left : right;
            string name = side == 0 ? "Left " : "Right ";
            for (int i = 0; i < perArm; i++)
            {
                var bone = (ArmBone)i;
                Transform parent = bone == ArmBone.Upper ? root : bones[side * perArm + (int)(bone == ArmBone.Thumb ? ArmBone.Hand : bone - 1)];
                Transform t = bones[side * perArm + i] = Child(name + bone, parent, Vector3.zero);
                Matrix4x4 local = bone == ArmBone.Upper ? rest[i] : rest[bone == ArmBone.Thumb ? (int)ArmBone.Hand : i - 1].inverse * rest[i];
                t.SetLocalPositionAndRotation(local.GetPosition(), local.rotation);
                Connect(arms, ($"{name.Trim().ToLower()}.{bone.ToString().ToLower()}", t));
            }
        }

        var skinned = Child("Skin", root, Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
        skinned.sharedMesh = shape;
        skinned.sharedMaterials = materialsOf["First Person Arms"].Select(Recolour).ToArray();
        skinned.bones = bones;
        skinned.rootBone = root;
        skinned.localBounds = new Bounds(new Vector3(0f, 0f, 0.4f), Vector3.one * 4f);
        skinned.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // The handful rests in the palm, just clear of the curled fingers.
        Transform hand = bones[perArm + (int)ArmBone.Hand];
        MeshRenderer handful = Solid("Handful", hand, AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Meshes/Handful.asset"), "Handful");
        handful.transform.localPosition = new Vector3(-0.058f, -0.075f, 0.008f);
        handful.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Connect(arms, ("player", player), ("view", view), ("skin", skinned), ("mud", handful));
        return arms;
    }

    static Matrix4x4[] ArmSkeleton(float sign)
    {
        Matrix4x4 upper = Matrix4x4.TRS(new Vector3(sign * Shoulder.x, Shoulder.y, Shoulder.z), Quaternion.Euler(0f, 0f, sign * ArmsOut), Vector3.one);
        Matrix4x4 At(float3 p) => upper * Matrix4x4.Translate(new Vector3(sign * p.x, p.y, p.z));
        return new[]
        {
            upper, At(float3(0f, -UpperArm, 0f)), At(float3(0f, Wrist, 0f)),
            At(FromHand(float3(0f, KnuckleY, 0f))), At(FromHand(float3(0f, JointY, 0f))), At(FromHand(ThumbRoot)),
        };
    }

    static float3 InHand(float3 p) => (InArm(Mirror(p)) - float3(0f, Wrist, 0f)) / HandSize;
    static float3 FromHand(float3 h) => h * HandSize + float3(0f, Wrist, 0f);

    static BoneWeight ViewArmBones(float3 p)
    {
        int first = p.x < 0f ? 0 : 6;
        float3 q = InArm(Mirror(p)), h = InHand(p);
        float forearm = smoothstep(-0.035f, 0.035f, -q.y - UpperArm);
        if (forearm < 1f) return Weights((first, 1f - forearm), (first + 1, forearm));

        float hand = smoothstep(-0.022f, 0.018f, -h.y);
        if (hand < 1f) return Weights((first + 1, 1f - hand), (first + 2, hand));

        float thumb = smoothstep(0.006f, -0.006f, Thumb(h) - min(Palm(h), Fingers(h))) * smoothstep(-0.018f, -0.034f, h.y);
        if (thumb > 0f) return Weights((first + 2, 1f - thumb), (first + 5, thumb));

        float fingers = smoothstep(KnuckleY + 0.009f, KnuckleY - 0.007f, h.y);
        float tips = smoothstep(JointY + 0.007f, JointY - 0.007f, h.y);
        return Weights((first + 2, 1f - fingers), (first + 3, fingers - tips), (first + 4, tips));
    }

    static float Palm(float3 h)
    {
        float d = Box(h, float3(0.001f, -0.047f, 0.001f), float3(0.0165f, 0.041f, 0.0395f), 0.016f);
        d = Blend(d, Ellipsoid(h, float3(-0.008f, -0.038f, 0.024f), float3(0.016f, 0.028f, 0.017f)), 0.014f);
        d = Blend(d, Ellipsoid(h, float3(-0.007f, -0.036f, -0.024f), float3(0.013f, 0.027f, 0.013f)), 0.014f);
        return Cut(d, Ellipsoid(h, float3(-0.027f, -0.056f, 0.001f), float3(0.014f, 0.024f, 0.022f)), 0.014f);
    }

    static float Finger(float3 h, int i)
    {
        float across = -0.0315f + i * 0.0212f, length = FingerLengths[i], spread = (i - 1.5f) * 0.0022f;
        float3 knuckle = float3(0.001f, KnuckleY + 0.008f, across);
        float3 joint = float3(0f, JointY, across + spread), tip = float3(-0.002f, KnuckleY - length, across + spread * 2f);
        float d = Blend(Limb(h, knuckle, joint, 0.0118f, 0.0108f), Limb(h, joint, tip, 0.0108f, 0.0097f), 0.004f);
        // A knuckle that stands up a little, and a crease on the inside of the joint.
        d = Blend(d, Sphere(h, float3(0.0055f, KnuckleY + 0.004f, across), 0.0092f), 0.008f);
        return d + 0.0012f * smoothstep(0.0035f, 0f, abs(h.y - JointY)) * step(h.x, 0f);
    }

    static float Fingers(float3 h)
    {
        float d = 1f;
        for (int i = 0; i < 4; i++) d = min(d, Finger(h, i));
        return d;
    }

    static float Thumb(float3 h)
    {
        float3 middle = float3(-0.01f, -0.056f, 0.053f), tip = float3(-0.013f, -0.083f, 0.061f);
        return Blend(Limb(h, ThumbRoot, middle, 0.0165f, 0.0132f), Limb(h, middle, tip, 0.0132f, 0.0112f), 0.005f);
    }

    static float ViewSkin(float3 p)
    {
        float3 q = InArm(Mirror(p)), h = InHand(p);
        float forearm = Limb(q, float3(0f, -UpperArm, 0f), float3(0f, Wrist, 0f), 0.05f, 0.0345f);
        forearm = Blend(forearm, Ellipsoid(q, float3(0.004f, -UpperArm - 0.055f, 0.006f), float3(0.049f, 0.075f, 0.051f)), 0.03f);
        float hand = Blend(Palm(h), Fingers(h), 0.007f);
        hand = Blend(hand, Thumb(h), 0.012f) * HandSize;
        return Blend(forearm, hand, 0.028f);
    }

    static float Nails(float3 h)
    {
        float d = 1f;
        for (int i = 0; i < 4; i++)
        {
            float across = -0.0315f + i * 0.0212f + (i - 1.5f) * 0.0044f;
            d = min(d, length((h.yz - float2(KnuckleY - FingerLengths[i] - 0.001f, across)) / float2(1.15f, 1f)) - 0.0062f);
        }
        return h.x > 0f ? d : 1f;
    }

    static Color HandColour(float3 p, float3 normal)
    {
        float3 h = InHand(p);
        float knuckles = smoothstep(0.013f, 0.004f, abs(h.y - KnuckleY)) + smoothstep(0.008f, 0.002f, abs(h.y - JointY));
        float ends = smoothstep(JointY - 0.012f, JointY - 0.034f, h.y);
        float palm = smoothstep(0f, -0.012f, h.x) * smoothstep(0.01f, -0.02f, h.y);
        Color colour = Color.Lerp(Color.white, new Color(1f, 0.6f, 0.53f), saturate(knuckles * 0.3f + ends * 0.35f + palm * 0.3f));
        return Color.Lerp(colour, new Color(1.12f, 0.92f, 0.88f), smoothstep(0.0012f, -0.0006f, Nails(h)));
    }

    /// <summary>The sleeve again, a little longer so its white cuff is always in view, and with sharper folds.</summary>
    static float ViewSleeve(float3 p)
    {
        float3 q = InArm(Mirror(p));
        float d = Limb(q, float3(0f, 0.01f, 0f), float3(0f, -UpperArm - 0.05f, 0f), 0.07f, 0.072f);
        float around = atan2(q.x, q.z);
        float elbow = smoothstep(0.11f, 0.02f, abs(-q.y - UpperArm + 0.03f));
        d += 0.0035f * Bumps(p, 9f) + 0.0022f * Bumps(p, float3(24f, 9f, 24f));
        d += 0.0045f * elbow * sin(q.y * 130f + around * 1.6f + Bumps(p, 12f) * 1.8f);
        return Overlap(d, -q.y - UpperArm - 0.068f, 0.02f);
    }

    /// <summary>Two turns of a rolled-up sleeve, with a stitched edge.</summary>
    static float ViewCuffs(float3 p)
    {
        float3 q = InArm(Mirror(p));
        float around = atan2(q.x, q.z);
        q.y += 0.0025f * sin(around * 2f + 0.6f);
        float lower = Ring(q, float3(0f, -UpperArm - 0.08f, 0f), 0.0595f, 0.0165f);
        float upper = Ring(q, float3(0f, -UpperArm - 0.053f, 0f), 0.0645f, 0.0165f);
        float d = Blend(lower, upper, 0.004f) + 0.0014f * Bumps(p, 22f);
        return d + 0.0011f * smoothstep(0.0028f, 0f, abs(q.y + UpperArm + 0.072f));
    }

    static void SculptViewArms(Sculptor sculptor)
    {
        sculptor.Surroundings = p => min(ViewSkin(p), min(ViewSleeve(p), ViewCuffs(p)));
        sculptor.Bones = ViewArmBones;
        foreach (float side in new[] { -1f, 1f })
        {
            float3 Low(float3 a, float3 b) => float3(side < 0f ? -b.x : a.x, a.y, a.z);
            float3 High(float3 a, float3 b) => float3(side < 0f ? -a.x : b.x, b.y, b.z);
            float3 from = float3(0.04f, 0.64f, -0.12f), to = float3(0.45f, 1.02f, 0.12f);
            sculptor.Add(shirt, ViewSleeve, Low(from, to), High(from, to), 0.0062f);
            sculptor.Add(shirt, ViewCuffs, Low(from, to), High(from, to), 0.0044f);
            from = float3(0.24f, 0.5f, -0.09f);
            to = float3(0.62f, 0.86f, 0.13f);
            sculptor.Add(skin, ViewSkin, Low(from, to), High(from, to), 0.0034f, HandColour);
        }
    }
}

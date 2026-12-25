using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Ring = MeshSketch.Ring;

/// <summary>
/// Sculpts the party guest and saves it as a prefab. Change a number here and run
/// Clean White Shirt > Build Guest again; anything using the prefab updates with it.
/// </summary>
public static class GuestBuilder
{
    public const string PrefabPath = Folder + "/Guest.prefab";
    const string Folder = "Assets/Characters/Guest";
    const string MeshPath = Folder + "/GuestMeshes.asset";

    // Joint positions, in metres.
    const float HipHeight = 0.6f;
    const float ThighLength = 0.27f;
    const float ShinLength = 0.27f;
    const float UpperArmLength = 0.2f;
    const float ForearmLength = 0.19f;
    static readonly Vector3 HeadRadii = new(0.245f, 0.25f, 0.235f);
    static readonly Vector3 HeadCentre = new(0f, 0.25f, 0.01f);

    /// <summary>Colours that tell one guest from another.</summary>
    public readonly struct Look
    {
        public readonly string Name;
        public readonly Color Accent, Skin, Hair;
        public Look(string name, Color accent, Color skin, Color hair) { Name = name; Accent = accent; Skin = skin; Hair = hair; }
    }

    static Material shirt, trousers, skin, blush, hair, ink, shoes, accent, sparkle, mud;
    static readonly List<MeshRenderer> renderers = new();

    [MenuItem("Clean White Shirt/Build Guest")]
    public static void Build()
    {
        SoundBuilder.Build();
        System.IO.Directory.CreateDirectory(Folder);
        LoadMaterials();
        renderers.Clear();

        var root = new GameObject("Guest") { tag = "Player" };
        try
        {
            Assemble(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void Assemble(GameObject root)
    {
        var body = root.AddComponent<CharacterController>();
        body.height = 1.7f;
        body.radius = 0.3f;
        body.center = new Vector3(0f, 0.87f, 0f);
        body.stepOffset = 0.3f;
        body.skinWidth = 0.02f;
        body.minMoveDistance = 0f;

        root.AddComponent<CharacterMotor>();
        var dirt = root.AddComponent<ClothingDirt>();
        var hands = root.AddComponent<MudHands>();
        root.AddComponent<Guest>();
        var animator = root.AddComponent<GuestAnimator>();
        BuildSounds(root);

        Transform model = Joint("Model", root.transform, Vector3.zero);
        Transform hips = Part("Hips", model, new Vector3(0f, HipHeight, 0f), SculptHips);
        Transform spine = Part("Spine", hips, new Vector3(0f, 0.05f, 0f), SculptTorso);
        Transform head = Part("Head", spine, new Vector3(0f, 0.5f, 0f), SculptHead);
        Transform eyes = Part("Eyes", head, HeadCentre + new Vector3(0f, 0.015f, 0f), SculptEyes);

        var serialized = new SerializedObject(animator);
        Set(serialized, "model", model);
        Set(serialized, "hips", hips);
        Set(serialized, "spine", spine);
        Set(serialized, "head", head);
        Set(serialized, "eyes", eyes);
        BuildSide(serialized, "left", -1f, hips, spine);
        Transform forearm = BuildSide(serialized, "right", 1f, hips, spine);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Transform hand = Joint("Right Hand", forearm, new Vector3(0f, -ForearmLength - 0.1f, 0.05f));
        Transform heldMud = Part("Held Mud", hand, new Vector3(0f, -0.02f, 0.03f), sketch => SculptMudBall(sketch, mud));
        renderers.Remove(heldMud.GetComponent<MeshRenderer>());
        serialized = new SerializedObject(hands);
        Set(serialized, "hand", hand);
        Set(serialized, "heldMud", heldMud);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        serialized = new SerializedObject(dirt);
        // Mud never sticks to the eyes, so even a filthy guest keeps an expression.
        SetArray(serialized, "parts", renderers.Where(part => part.transform != eyes).ToList());
        SetArray(serialized, "clothing", new[] { shirt, trousers });
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static Transform BuildSide(SerializedObject animator, string side, float sign, Transform hips, Transform spine)
    {
        string label = sign < 0f ? "Left " : "Right ";
        Transform thigh = Part(label + "Thigh", hips, new Vector3(sign * 0.115f, 0f, 0f), SculptThigh);
        Transform shin = Part(label + "Shin", thigh, new Vector3(0f, -ThighLength, 0f), SculptShin);
        Transform foot = Part(label + "Foot", shin, new Vector3(0f, -ShinLength, 0f), sketch => SculptFoot(sketch, sign));
        Transform arm = Part(label + "Arm", spine, new Vector3(sign * 0.212f, 0.378f, 0f), SculptArm);
        Transform forearm = Part(label + "Forearm", arm, new Vector3(0f, -UpperArmLength, 0f), sketch => SculptForearm(sketch, sign));

        Set(animator, side + ".thigh", thigh);
        Set(animator, side + ".shin", shin);
        Set(animator, side + ".foot", foot);
        Set(animator, side + ".arm", arm);
        Set(animator, side + ".forearm", forearm);
        return forearm;
    }

    // ---------------------------------------------------------------- Body parts

    static void SculptHips(MeshSketch sketch)
    {
        sketch.Loft(trousers, Matrix4x4.identity,
            new Ring(-0.085f, 0.1f, 0.08f), new Ring(-0.065f, 0.165f, 0.13f), new Ring(-0.01f, 0.212f, 0.172f),
            new Ring(0.05f, 0.222f, 0.188f), new Ring(0.1f, 0.21f, 0.178f));
    }

    static readonly Ring[] Torso =
    {
        new(-0.02f, 0.215f, 0.18f), new(0.07f, 0.236f, 0.203f, 0.008f), new(0.17f, 0.24f, 0.205f, 0.012f),
        new(0.28f, 0.236f, 0.187f, 0.006f), new(0.38f, 0.215f, 0.158f), new(0.45f, 0.14f, 0.118f), new(0.49f, 0.085f, 0.088f),
    };

    static void SculptTorso(MeshSketch sketch)
    {
        sketch.Loft(shirt, Matrix4x4.identity, Torso);

        // Sash round the waist, in the player's colour.
        sketch.Loft(accent, Matrix4x4.identity,
            new Ring(-0.035f, 0.21f, 0.176f), new Ring(-0.03f, 0.234f, 0.2f), new Ring(0.02f, 0.243f, 0.21f, 0.004f),
            new Ring(0.065f, 0.246f, 0.214f, 0.008f), new Ring(0.072f, 0.22f, 0.19f, 0.008f));

        // Buttons and collar.
        for (float y = 0.13f; y < 0.38f; y += 0.08f)
            sketch.Blob(ink, Place(0f, y, ChestDepth(y)), new Vector3(0.0125f, 0.0125f, 0.009f));
        sketch.Loft(shirt, Place(0f, 0.47f, 0f, 9f),
            new Ring(-0.035f, 0.1f, 0.1f), new Ring(-0.02f, 0.116f, 0.114f), new Ring(0.02f, 0.105f, 0.104f),
            new Ring(0.035f, 0.096f, 0.096f), new Ring(0.025f, 0.086f, 0.086f));

        // Bow tie: two wings pinched into a knot.
        foreach (float side in new[] { -1f, 1f })
            sketch.Loft(accent, Place(0f, 0.437f, 0.13f, -14f, 0f, -90f * side),
                new Ring(0f, 0.012f, 0.012f), new Ring(0.03f, 0.026f, 0.017f), new Ring(0.075f, 0.047f, 0.022f),
                new Ring(0.09f, 0.045f, 0.018f), new Ring(0.094f, 0.03f, 0.008f));
        sketch.Blob(accent, Place(0f, 0.437f, 0.134f), new Vector3(0.022f, 0.025f, 0.02f));
    }

    static void SculptHead(MeshSketch sketch)
    {
        sketch.Loft(skin, Matrix4x4.identity,
            new Ring(-0.07f, 0.082f, 0.082f), new Ring(0f, 0.072f, 0.072f), new Ring(0.08f, 0.078f, 0.078f));
        sketch.Blob(skin, Matrix4x4.Translate(HeadCentre), HeadRadii, Chubby);

        foreach (float side in new[] { -1f, 1f })
        {
            sketch.Blob(skin, Place(side * 0.243f, 0.235f, -0.005f, 0f, side * 20f, 0f), new Vector3(0.026f, 0.052f, 0.04f));
            sketch.Blob(blush, OnFace(side * 0.13f, -0.075f, -0.006f), new Vector3(0.04f, 0.027f, 0.012f));
            sketch.Tube(hair, 0.0115f, Arc(9, side * 0.052f, side * 0.122f, x =>
            {
                float across = Mathf.InverseLerp(0.052f, 0.122f, Mathf.Abs(x)) * 2f - 1f;
                return 0.112f - across * across * 0.012f;
            }));
        }

        sketch.Blob(skin, OnFace(0f, -0.035f, 0.012f), new Vector3(0.034f, 0.03f, 0.032f));

        sketch.Tube(ink, 0.0065f, Arc(17, -0.055f, 0.055f, x => -0.118f + x * x * 7f));

        // Hair: a cap that tucks inside the head below the hairline, then a swept quiff on top.
        sketch.Blob(hair, Matrix4x4.Translate(HeadCentre), HeadRadii, direction =>
        {
            float hairline = direction.z > 0f
                ? Mathf.Lerp(0.12f, 0.6f, Mathf.SmoothStep(0f, 1f, direction.z * 1.5f))
                : Mathf.Lerp(0.12f, -0.5f, Mathf.SmoothStep(0f, 1f, -direction.z * 1.6f));
            float cover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hairline - 0.05f, hairline + 0.07f, direction.y));
            return Chubby(direction) * Mathf.Lerp(0.9f, 1.09f, cover);
        });
        sketch.Blob(hair, Place(0.05f, 0.475f, 0.12f, 18f, 12f, -16f), new Vector3(0.14f, 0.066f, 0.105f));
        sketch.Blob(hair, Place(-0.09f, 0.465f, 0.1f, 14f, -14f, 20f), new Vector3(0.095f, 0.055f, 0.1f));
    }

    static void SculptEyes(MeshSketch sketch)
    {
        foreach (float side in new[] { -1f, 1f })
        {
            Matrix4x4 up = Matrix4x4.Translate(-HeadCentre - new Vector3(0f, 0.015f, 0f));
            sketch.Blob(ink, up * OnFace(side * 0.085f, 0.015f, -0.004f), new Vector3(0.027f, 0.041f, 0.014f));
            sketch.Blob(sparkle, up * OnFace(side * 0.085f + 0.009f, 0.031f, 0.008f), new Vector3(0.0085f, 0.011f, 0.005f));
        }
    }

    static void SculptThigh(MeshSketch sketch) => sketch.Loft(trousers, Matrix4x4.identity,
        new Ring(-ThighLength - 0.07f, 0.03f, 0.03f), new Ring(-ThighLength - 0.05f, 0.068f, 0.07f), new Ring(-ThighLength, 0.087f, 0.09f),
        new Ring(-0.12f, 0.1f, 0.108f), new Ring(0f, 0.108f, 0.122f), new Ring(0.07f, 0.085f, 0.095f), new Ring(0.1f, 0.03f, 0.04f));

    static void SculptShin(MeshSketch sketch) => sketch.Loft(trousers, Matrix4x4.identity,
        new Ring(-ShinLength + 0.03f, 0.07f, 0.074f), new Ring(-ShinLength + 0.012f, 0.088f, 0.094f), new Ring(-ShinLength + 0.03f, 0.093f, 0.1f),
        new Ring(-ShinLength + 0.075f, 0.089f, 0.095f), new Ring(-0.1f, 0.083f, 0.087f), new Ring(0f, 0.085f, 0.088f), new Ring(0.06f, 0.05f, 0.05f));

    static void SculptFoot(MeshSketch sketch, float sign)
    {
        const float sole = -0.06f;
        Matrix4x4 turn = Matrix4x4.Rotate(Quaternion.Euler(0f, sign * 6f, 0f));
        sketch.Blob(shoes, turn * Place(0f, 0f, 0.045f), new Vector3(0.082f, 0.075f, 0.148f), direction =>
        {
            // Straight sides and a flat bottom below the widest point.
            const float bottom = (sole + 0.012f) / 0.075f;
            if (direction.y >= 0f) return direction;
            float widen = 1f / Mathf.Sqrt(1f - Mathf.Min(direction.y * direction.y, bottom * bottom));
            return new Vector3(direction.x * widen, Mathf.Max(direction.y, bottom), direction.z * widen);
        });
        sketch.Loft(ink, turn * Place(0f, 0f, 0.045f),
            new Ring(sole, 0.075f, 0.14f), new Ring(sole + 0.003f, 0.085f, 0.151f), new Ring(sole + 0.015f, 0.086f, 0.152f), new Ring(sole + 0.017f, 0.078f, 0.143f));
        sketch.Loft(shoes, Matrix4x4.identity,
            new Ring(-0.02f, 0.06f, 0.07f), new Ring(0.03f, 0.064f, 0.068f), new Ring(0.06f, 0.055f, 0.058f));
    }

    static void SculptArm(MeshSketch sketch) => sketch.Loft(shirt, Matrix4x4.identity,
        new Ring(-UpperArmLength - 0.05f, 0.03f, 0.03f), new Ring(-UpperArmLength - 0.03f, 0.056f, 0.056f), new Ring(-UpperArmLength, 0.067f, 0.068f),
        new Ring(-0.09f, 0.075f, 0.079f), new Ring(0f, 0.084f, 0.09f), new Ring(0.05f, 0.066f, 0.072f), new Ring(0.075f, 0.02f, 0.025f));

    static void SculptForearm(MeshSketch sketch, float sign)
    {
        sketch.Loft(shirt, Matrix4x4.identity,
            new Ring(-ForearmLength + 0.03f, 0.055f, 0.055f), new Ring(-0.1f, 0.065f, 0.066f), new Ring(0f, 0.066f, 0.067f), new Ring(0.045f, 0.04f, 0.04f));
        // Cuff.
        sketch.Loft(shirt, Matrix4x4.identity,
            new Ring(-ForearmLength + 0.01f, 0.05f, 0.05f), new Ring(-ForearmLength, 0.067f, 0.067f), new Ring(-ForearmLength + 0.012f, 0.073f, 0.073f),
            new Ring(-ForearmLength + 0.05f, 0.072f, 0.072f), new Ring(-ForearmLength + 0.056f, 0.055f, 0.055f));
        // A mitten hand, with the thumb pointing forwards.
        sketch.Blob(skin, Place(0f, -ForearmLength - 0.055f, 0.004f), new Vector3(0.05f, 0.072f, 0.064f));
        sketch.Blob(skin, Place(-sign * 0.012f, -ForearmLength - 0.04f, 0.062f, -32f), new Vector3(0.022f, 0.042f, 0.022f));
    }

    static void BuildSounds(GameObject root)
    {
        AudioSource feet = SoundBuilder.Speaker("Feet Sounds", root.transform, Vector3.zero);
        AudioSource arms = SoundBuilder.Speaker("Arm Sounds", root.transform, new Vector3(0f, 1.2f, 0f));
        SoundBuilder.Connect(root.AddComponent<GuestSounds>(),
            new[] { ("grassSteps", "Grass Step"), ("mudSteps", "Mud Step"), ("throws", "Throw"), ("scoops", "Mud Step") },
            ("feet", feet), ("arms", arms));
    }

    /// <summary>A lumpy ball with a radius of 1, scaled to fit wherever it is used.</summary>
    public static void SculptMudBall(MeshSketch sketch, Material material) =>
        sketch.Blob(material, Matrix4x4.identity, Vector3.one, direction =>
        {
            float lumps = Mathf.Sin(direction.x * 5f + 1f) * Mathf.Sin(direction.y * 6f) * Mathf.Sin(direction.z * 5f + 2f);
            return direction * (1f + lumps * 0.16f);
        });

    // ---------------------------------------------------------------- Shape helpers

    /// <summary>Widens the lower half of the head into cheeks.</summary>
    static Vector3 Chubby(Vector3 direction)
    {
        float cheeks = 1f + 0.07f * Mathf.Clamp01(0.35f - Mathf.Abs(direction.y + 0.3f)) / 0.35f;
        return new Vector3(direction.x * cheeks, direction.y, direction.z * Mathf.Lerp(1f, cheeks, 0.4f));
    }

    /// <summary>A point on the front of the face, measured from the middle of the head.</summary>
    static Vector3 FacePoint(float x, float y, float lift)
    {
        float up = y / HeadRadii.y;
        Vector3 widest = Vector3.Scale(Chubby(new Vector3(1f, up, 1f)), HeadRadii);
        float across = x / widest.x;
        float z = widest.z * Mathf.Sqrt(Mathf.Max(0f, 1f - up * up - across * across));
        return HeadCentre + new Vector3(x, y, z + lift);
    }

    /// <summary>Points along a curve drawn on the face, where the height depends on x.</summary>
    static Vector3[] Arc(int count, float from, float to, System.Func<float, float> height)
    {
        var points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(from, to, i / (count - 1f));
            points[i] = FacePoint(x, height(x), 0.001f);
        }
        return points;
    }

    static Matrix4x4 OnFace(float x, float y, float lift)
    {
        Vector3 point = FacePoint(x, y, 0f);
        Vector3 local = point - HeadCentre;
        Vector3 outwards = new Vector3(
            local.x / (HeadRadii.x * HeadRadii.x), local.y / (HeadRadii.y * HeadRadii.y), local.z / (HeadRadii.z * HeadRadii.z)).normalized;
        return Matrix4x4.TRS(point + outwards * lift, Quaternion.LookRotation(outwards), Vector3.one);
    }

    static float ChestDepth(float y)
    {
        for (int i = 0; i < Torso.Length - 1; i++)
            if (y <= Torso[i + 1].Y)
            {
                float t = Mathf.InverseLerp(Torso[i].Y, Torso[i + 1].Y, y);
                return Mathf.Lerp(Torso[i].Z + Torso[i].Forward, Torso[i + 1].Z + Torso[i + 1].Forward, t);
            }
        return 0f;
    }

    static Matrix4x4 Place(float x, float y, float z, float pitch = 0f, float yaw = 0f, float roll = 0f) =>
        Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, roll), Vector3.one);

    // ---------------------------------------------------------------- Objects and assets

    static Transform Joint(string name, Transform parent, Vector3 position)
    {
        Transform joint = new GameObject(name).transform;
        joint.SetParent(parent, false);
        joint.localPosition = position;
        return joint;
    }

    static Transform Part(string name, Transform parent, Vector3 position, System.Action<MeshSketch> sculpt)
    {
        Transform joint = Joint(name, parent, position);
        var sketch = new MeshSketch();
        sculpt(sketch);
        Mesh mesh = LoadMesh(name);
        sketch.WriteTo(mesh);
        EditorUtility.SetDirty(mesh);

        joint.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = joint.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = sketch.Materials;
        renderers.Add(renderer);
        return joint;
    }

    static Mesh LoadMesh(string name)
    {
        Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().FirstOrDefault(m => m.name == name);
        if (mesh != null) return mesh;

        mesh = new Mesh { name = name };
        if (AssetDatabase.LoadMainAssetAtPath(MeshPath) == null)
            AssetDatabase.CreateAsset(mesh, MeshPath);
        else
            AssetDatabase.AddObjectToAsset(mesh, MeshPath);
        return mesh;
    }

    static void LoadMaterials()
    {
        shirt = LoadMaterial("Shirt", Palette.Shirt, 0.15f);
        trousers = LoadMaterial("Trousers", Palette.Trousers, 0.12f);
        skin = LoadMaterial("Skin", Palette.Skin, 0.3f);
        blush = LoadMaterial("Blush", Palette.Blush, 0.25f);
        hair = LoadMaterial("Hair", Palette.Hair, 0.38f);
        ink = LoadMaterial("Ink", Palette.Ink, 0.7f);
        shoes = LoadMaterial("Shoes", Palette.Shoes, 0.6f);
        accent = LoadMaterial("Accent", Palette.Accent, 0.45f);
        sparkle = LoadMaterial("Sparkle", Palette.Shirt, 0.8f);
        mud = LoadMaterial("Held Mud", Palette.Mud, 0.72f);
    }

    /// <summary>Recolours one guest in a scene and names them.</summary>
    public static void Dress(GameObject guest, Look look)
    {
        LoadMaterials();
        var swaps = new Dictionary<Material, Material>
        {
            [accent] = LoadMaterial(look.Name + " Accent", look.Accent, 0.45f),
            [skin] = LoadMaterial(look.Name + " Skin", look.Skin, 0.3f),
            [hair] = LoadMaterial(look.Name + " Hair", look.Hair, 0.38f),
            [blush] = LoadMaterial(look.Name + " Blush", Color.Lerp(look.Skin, Palette.Blush, 0.55f), 0.25f),
        };
        foreach (MeshRenderer renderer in guest.GetComponentsInChildren<MeshRenderer>(true))
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => swaps.GetValueOrDefault(m, m)).ToArray();

        NameGuest(guest, look.Name, look.Accent);
    }

    public static void NameGuest(GameObject guest, string name, Color color)
    {
        guest.name = name;
        var serialized = new SerializedObject(guest.GetComponent<Guest>());
        serialized.FindProperty("displayName").stringValue = name;
        serialized.FindProperty("color").colorValue = color;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static Material LoadMaterial(string name, Color color, float smoothness)
    {
        string path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Clean White Shirt/Muddy Surface"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", color);
        material.SetColor("_MudColor", Palette.Mud);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void Set(SerializedObject target, string property, Object value) =>
        target.FindProperty(property).objectReferenceValue = value;

    static void SetArray(SerializedObject target, string property, IReadOnlyList<Object> values)
    {
        SerializedProperty array = target.FindProperty(property);
        array.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}

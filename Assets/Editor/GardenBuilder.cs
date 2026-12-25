using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Ring = MeshSketch.Ring;

/// <summary>
/// Builds the garden scenes: one to try the character alone, and a mud fight against bots.
/// </summary>
public static class GardenBuilder
{
    const string Folder = "Assets/World/Garden";
    const float HalfSize = 14f;

    static readonly GuestBuilder.Look[] Rivals =
    {
        new("Blue", Palette.Blue, Palette.DeepSkin, Palette.BlackHair),
        new("Gold", Palette.Gold, Palette.PaleSkin, Palette.GingerHair),
        new("Plum", Palette.Plum, Palette.TanSkin, Palette.FairHair),
    };
    static readonly float[] RivalSkill = { 0.35f, 0.5f, 0.65f };
    static readonly Vector3[] RivalSpots = { new(-9f, 0f, 6f), new(9.5f, 0f, 5f), new(0.5f, 0f, 11.5f) };

    [MenuItem("Clean White Shirt/Build Character Garden")]
    public static void BuildPractice() => Build("Assets/Scenes/CharacterGarden.unity", false);

    [MenuItem("Clean White Shirt/Build Mud Fight")]
    public static void BuildMudFight() => Build("Assets/Scenes/MudFight.unity", true);

    static void Build(string scenePath, bool withRivals)
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        GuestBuilder.Build();
        System.IO.Directory.CreateDirectory(Folder);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        BuildLight();
        Transform garden = BuildGarden();
        BuildMudWorld();
        GameObject player = BuildPlayer(new Vector3(0f, 0f, -9f));
        if (withRivals) BuildRivals(garden);
        UIDocument hud = BuildHud(player);
        if (withRivals) BuildRound(player, hud);
        else Connect(hud.gameObject.AddComponent<PracticeMatch>(), ("actions", LoadActions()));

        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
    }

    static void BuildLight()
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Palette.Sun;
        sun.intensity = 1.9f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
        RenderSettings.sun = sun;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Color.Lerp(Palette.Sky, Palette.Sun, 0.5f) * 1.25f;
        RenderSettings.ambientEquatorColor = Palette.Horizon;
        RenderSettings.ambientGroundColor = Palette.Bounce;

        Material sky = LoadMaterial("Sky", Shader.Find("Skybox/Procedural"));
        sky.SetColor("_SkyTint", Palette.Sky);
        sky.SetColor("_GroundColor", Palette.Horizon);
        sky.SetFloat("_Exposure", 1.15f);
        sky.SetFloat("_AtmosphereThickness", 0.7f);
        RenderSettings.skybox = sky;

        var volume = new GameObject("Post Processing").AddComponent<Volume>();
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
    }

    static Transform BuildGarden()
    {
        Transform garden = new GameObject("Garden").transform;
        Material light = Paint("Lawn Light", Palette.LawnLight), dark = Paint("Lawn Dark", Palette.LawnDark);
        Material hedge = Paint("Hedge", Palette.Hedge), stone = Paint("Stone", Palette.Stone), white = Paint("White Paint", Palette.Trousers);

        // Mown stripes.
        const int stripes = 14;
        float width = HalfSize * 2f / stripes;
        for (int i = 0; i < stripes; i++)
            Box("Lawn", garden, i % 2 == 0 ? light : dark,
                new Vector3(-HalfSize + width * (i + 0.5f), -0.25f, 0f), new Vector3(width, 0.5f, HalfSize * 2f));

        // Hedges with square corner posts.
        for (int i = 0; i < 4; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, i * 90f, 0f);
            Box("Hedge", garden, hedge, turn * new Vector3(0f, 0.9f, HalfSize), new Vector3(HalfSize * 2f, 1.8f, 1.1f), turn);
            Box("Hedge Corner", garden, hedge, turn * new Vector3(HalfSize, 1.2f, HalfSize), new Vector3(1.6f, 2.4f, 1.6f), turn);
        }

        // Unseen walls above the hedges keep the camera inside the garden. On this layer they
        // never stop mud or block aiming.
        for (int i = 0; i < 4; i++)
        {
            var wall = new GameObject("Camera Wall") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            wall.transform.SetParent(garden, false);
            wall.transform.rotation = Quaternion.Euler(0f, i * 90f, 0f);
            wall.transform.position = wall.transform.rotation * new Vector3(0f, 5f, HalfSize);
            wall.AddComponent<BoxCollider>().size = new Vector3(HalfSize * 2f, 10f, 1.1f);
        }

        // A small stage, with steps on one side and a ramp on the other.
        var stage = new Vector3(0f, 0f, 8f);
        Box("Stage", garden, white, stage + new Vector3(0f, 0.45f, 0f), new Vector3(5f, 0.9f, 3.4f));
        for (int i = 0; i < 3; i++)
            Box("Step", garden, stone, stage + new Vector3(-2.5f - 0.2f - i * 0.4f, 0.3375f - i * 0.1125f, 0f), new Vector3(0.4f, 0.675f - i * 0.225f, 2f));
        const float rampRun = 2.8f, rampRise = 0.9f;
        float rampAngle = Mathf.Atan2(rampRise, rampRun) * Mathf.Rad2Deg;
        Quaternion slope = Quaternion.Euler(0f, 0f, -rampAngle);
        Box("Ramp", garden, stone, stage + new Vector3(2.5f + rampRun / 2f, rampRise / 2f, 0f) - slope * new Vector3(0f, 0.1f, 0f),
            new Vector3(new Vector2(rampRun, rampRise).magnitude, 0.2f, 2f), slope);

        // Garden walls to jump over and onto.
        Box("Low Wall", garden, stone, new Vector3(-7.5f, 0.25f, 0f), new Vector3(0.6f, 0.5f, 4f));
        Box("High Wall", garden, stone, new Vector3(-9.5f, 0.5f, 0f), new Vector3(0.9f, 1f, 4f));

        // Cover to hide behind.
        Box("Topiary", garden, hedge, new Vector3(3.2f, 0.75f, -4.6f), new Vector3(2.6f, 1.5f, 0.9f));
        Box("Topiary", garden, hedge, new Vector3(-3.6f, 0.75f, 3f), new Vector3(0.9f, 1.5f, 2.6f));
        Box("Topiary", garden, hedge, new Vector3(9.8f, 0.75f, -1.8f), new Vector3(0.9f, 1.5f, 2.6f));
        Box("Table", garden, white, new Vector3(-4.5f, 0.45f, -8f), new Vector3(2.6f, 0.9f, 1.1f));

        BuildPuddle(garden, new Vector3(5.5f, 0f, 0.5f));
        BuildPuddle(garden, new Vector3(-9f, 0f, -7.5f));
        BuildPuddle(garden, new Vector3(-8.5f, 0f, 9.5f));
        return garden;
    }

    static void BuildMudWorld()
    {
        Material mud = PaintMud("Thrown Mud", 0.72f);
        mud.enableInstancing = true;
        Mesh ball = SaveMesh("Mud Ball", sketch => GuestBuilder.SculptMudBall(sketch, mud));
        Mesh splat = SaveMesh("Mud Splat", sketch =>
        {
            // A flat puddle with uneven fingers, plus a few drops flung clear of it.
            sketch.Blob(mud, Matrix4x4.identity, new Vector3(1f, 0.014f, 1f), direction =>
            {
                float angle = Mathf.Atan2(direction.x, direction.z);
                float fingers = 0.78f + 0.09f * Mathf.Sin(angle * 3f + 0.6f) + 0.08f * Mathf.Sin(angle * 5f + 2f) + 0.045f * Mathf.Sin(angle * 9f);
                return new Vector3(direction.x * fingers, direction.y, direction.z * fingers);
            });
            foreach (var (x, z, size) in new[] { (0.85f, 0.35f, 0.08f), (-0.75f, 0.6f, 0.1f), (-0.3f, -0.93f, 0.07f), (0.55f, -0.75f, 0.05f), (0.1f, 0.96f, 0.05f) })
                sketch.Blob(mud, Matrix4x4.Translate(new Vector3(x, 0f, z)), new Vector3(size, 0.01f, size));
        });

        var world = new GameObject("Mud World").AddComponent<MudWorld>();
        Connect(world, ("ballMesh", ball), ("splatMesh", splat), ("mud", mud), ("droplets", BuildDroplets(world.transform, ball, mud)));

        var sounds = new SerializedObject(SoundBuilder.Connect(world.gameObject.AddComponent<MudSounds>(), new[] { ("splats", "Splat"), ("smacks", "Smack") }));
        SerializedProperty speakers = sounds.FindProperty("sources");
        speakers.arraySize = 6;
        for (int i = 0; i < speakers.arraySize; i++)
            speakers.GetArrayElementAtIndex(i).objectReferenceValue = SoundBuilder.Speaker("Splat Sounds " + (i + 1), world.transform, Vector3.zero);
        sounds.ApplyModifiedPropertiesWithoutUndo();
    }

    static ParticleSystem BuildDroplets(Transform parent, Mesh ball, Material mud)
    {
        var droplets = new GameObject("Droplets").AddComponent<ParticleSystem>();
        droplets.transform.SetParent(parent, false);
        ParticleSystem.MainModule main = droplets.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1.1f;
        main.maxParticles = 400;
        ParticleSystem.EmissionModule emission = droplets.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = droplets.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = droplets.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.85f), new Keyframe(1f, 0f)));

        var renderer = droplets.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = ball;
        renderer.sharedMaterial = mud;
        renderer.alignment = ParticleSystemRenderSpace.World;
        return droplets;
    }

    static void BuildRivals(Transform garden)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuestBuilder.PrefabPath);
        for (int i = 0; i < Rivals.Length; i++)
        {
            var rival = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rival.transform.SetPositionAndRotation(RivalSpots[i], Quaternion.LookRotation(Vector3.ProjectOnPlane(-RivalSpots[i], Vector3.up)));
            GuestBuilder.Dress(rival, Rivals[i]);
            var bot = new SerializedObject(rival.AddComponent<GuestBot>());
            bot.FindProperty("skill").floatValue = RivalSkill[i];
            bot.ApplyModifiedPropertiesWithoutUndo();
        }

        Connect(new GameObject("Bot Navigation").AddComponent<ArenaNavigation>(), ("arena", garden));
    }

    static UIDocument BuildHud(GameObject player)
    {
        const string settingsPath = "Assets/UI/MudFightPanel.asset";
        var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(settingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(settings, settingsPath);
        }
        settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/MudFight.tss");
        settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        settings.referenceResolution = new Vector2Int(1920, 1080);
        settings.match = 0.5f;
        EditorUtility.SetDirty(settings);

        var hud = new GameObject("HUD");
        var document = hud.AddComponent<UIDocument>();
        document.panelSettings = settings;
        document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/MudFight.uxml");
        Connect(hud.AddComponent<MudFightHud>(), ("player", player.GetComponent<Guest>()));
        return document;
    }

    static void BuildRound(GameObject player, UIDocument hud)
    {
        var guest = player.GetComponent<Guest>();
        var round = new GameObject("Round").AddComponent<MudFightRound>();
        Connect(round, ("actions", LoadActions()));
        round.gameObject.AddComponent<AudioSource>().playOnAwake = false;
        SoundBuilder.Connect(round.gameObject.AddComponent<RoundSounds>(),
            new[] { ("count", "Count"), ("go", "Go"), ("tick", "Tick"), ("whistle", "Whistle"), ("cheer", "Cheer") });
        Connect(hud.gameObject.AddComponent<RoundHud>(), ("round", round), ("player", guest));

        var playerCamera = Object.FindAnyObjectByType<CinemachineCamera>();
        var brain = Object.FindAnyObjectByType<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.7f);

        var view = new GameObject("Winner Camera").AddComponent<CinemachineCamera>();
        view.Priority = 10; // Takes over from the player's camera whenever it is switched on.
        view.Lens.FieldOfView = 38f;
        view.Lens.NearClipPlane = 0.1f;
        Connect(view.gameObject.AddComponent<WinnerCamera>(), ("round", round), ("player", guest),
            ("orbit", Object.FindAnyObjectByType<CameraOrbit>()), ("playerCamera", playerCamera), ("brain", brain));
    }

    static InputActionAsset LoadActions() =>
        AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");

    static void BuildPuddle(Transform garden, Vector3 position)
    {
        Material mud = PaintMud("Mud", 0.8f);
        Mesh mesh = SaveMesh("Puddle", sketch =>
        {
            sketch.Loft(mud, Matrix4x4.identity, new Ring(-0.02f, 2f, 1.5f), new Ring(0.012f, 1.95f, 1.45f), new Ring(0.02f, 1.7f, 1.25f), new Ring(0.014f, 1.2f, 0.9f));
            foreach (var (x, z, size) in new[] { (1.5f, 0.9f, 0.8f), (-1.6f, -0.7f, 0.9f), (-1.1f, 1.1f, 0.7f), (2.5f, -0.2f, 0.35f), (0.4f, -1.75f, 0.4f) })
                sketch.Loft(mud, Matrix4x4.Translate(new Vector3(x, 0f, z)),
                    new Ring(-0.02f, size, size), new Ring(0.01f, size * 0.95f, size * 0.93f), new Ring(0.017f, size * 0.8f, size * 0.78f));
        });

        var puddle = new GameObject("Mud Puddle");
        puddle.transform.SetParent(garden, false);
        puddle.transform.position = position;
        puddle.AddComponent<MeshFilter>().sharedMesh = mesh;
        puddle.AddComponent<MeshRenderer>().sharedMaterial = mud;
        var area = puddle.AddComponent<BoxCollider>();
        area.isTrigger = true;
        area.center = new Vector3(0f, 0.4f, 0f);
        area.size = new Vector3(3.6f, 0.8f, 2.6f);
        puddle.AddComponent<MudPuddle>();
    }

    static GameObject BuildPlayer(Vector3 position)
    {
        InputActionAsset actions = LoadActions();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuestBuilder.PrefabPath);
        var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        player.transform.position = position;
        GuestBuilder.NameGuest(player, "You", Palette.Accent);
        Connect(player.AddComponent<PlayerInputReader>(), ("actions", actions));

        Material chalk = LoadMaterial("Aim", Shader.Find("Universal Render Pipeline/Unlit"));
        chalk.SetColor("_BaseColor", Palette.Shirt);
        chalk.enableInstancing = true;
        Connect(player.AddComponent<AimPreview>(), ("material", chalk),
            ("dotMesh", AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Mud Ball.asset")),
            ("landingMesh", AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Mud Splat.asset")));

        var orbit = new GameObject("Camera Orbit").AddComponent<CameraOrbit>();
        Connect(orbit, ("actions", actions), ("player", player.transform));

        var view = new GameObject("Main Camera") { tag = "MainCamera" };
        view.AddComponent<Camera>().nearClipPlane = 0.1f;
        view.AddComponent<AudioListener>();
        view.AddComponent<CinemachineBrain>();
        view.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        view.transform.position = new Vector3(0f, 2f, -4f);

        var follow = new GameObject("Follow Camera").AddComponent<CinemachineCamera>();
        follow.Follow = orbit.transform;
        follow.Lens.FieldOfView = 55f;
        follow.Lens.NearClipPlane = 0.1f;
        var rig = follow.gameObject.AddComponent<CinemachineThirdPersonFollow>();
        rig.CameraDistance = 4f;
        rig.ShoulderOffset = new Vector3(0.45f, 0f, 0f);
        rig.VerticalArmLength = 0.25f;
        rig.CameraSide = 1f;
        rig.Damping = new Vector3(0.12f, 0.35f, 0.18f);
        rig.AvoidObstacles.Enabled = true;
        rig.AvoidObstacles.CollisionFilter = LayerMask.GetMask("Default", "Ignore Raycast");
        rig.AvoidObstacles.IgnoreTag = "Player";
        return player;
    }

    static Mesh SaveMesh(string name, System.Action<MeshSketch> sculpt)
    {
        string path = $"{Folder}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }

        var sketch = new MeshSketch();
        sculpt(sketch);
        sketch.WriteTo(mesh);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void Box(string name, Transform parent, Material material, Vector3 position, Vector3 size, Quaternion rotation = default)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.SetPositionAndRotation(position, rotation == default ? Quaternion.identity : rotation);
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static Material Paint(string name, Color color, float smoothness = 0.1f)
    {
        Material material = LoadMaterial(name, Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    /// <summary>Wet mud that glints in the sun but does not mirror the sky, which would turn it purple.</summary>
    static Material PaintMud(string name, float smoothness)
    {
        Material material = Paint(name, Palette.Mud, smoothness);
        material.SetFloat("_EnvironmentReflections", 0f);
        material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        return material;
    }

    static Material LoadMaterial(string name, Shader shader)
    {
        string path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static void Connect(Component component, params (string property, Object value)[] links)
    {
        var serialized = new SerializedObject(component);
        foreach (var (property, value) in links)
            serialized.FindProperty(property).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}

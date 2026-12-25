using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// <summary>
/// Lays out the garden party and builds its scenes: one to try the character alone, and a mud
/// fight against bots. Move things around here and run Clean White Shirt > Build Mud Fight again.
/// </summary>
public static class GardenBuilder
{
    const float HalfSize = 14f;
    const float HedgeHeight = 1.9f;

    static readonly Vector3 PlayerSpot = new(0f, 0f, -10.5f);
    static readonly (string name, Vector3 spot, float skill)[] Rivals =
    {
        ("Blue", new Vector3(-10.5f, 0f, 4f), 0.35f),
        ("Gold", new Vector3(10.8f, 0f, 2.6f), 0.5f),
        ("Plum", new Vector3(0f, GardenProps.DeckHeight, 9.6f), 0.65f),
    };

    [MenuItem("Clean White Shirt/Build Character Garden")]
    public static void BuildPractice() => Build("Assets/Scenes/CharacterGarden.unity", false);

    [MenuItem("Clean White Shirt/Build Mud Fight")]
    public static void BuildMudFight() => Build("Assets/Scenes/MudFight.unity", true);

    static void Build(string scenePath, bool withRivals)
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        GuestBuilder.Build();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildLight();
        Transform garden = BuildGarden(out GardenProps props, out MuddyGround lawn);
        BuildMudWorld(props, lawn);
        GameObject player = BuildPlayer(PlayerSpot, props);
        if (withRivals) BuildRivals(garden);
        UIDocument hud = BuildHud(player);
        if (withRivals) BuildRound(player, hud);
        else Connect(hud.gameObject.AddComponent<PracticeMatch>(), ("actions", LoadActions()));

        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
    }

    static void BuildLight()
    {
        // Late afternoon, so shadows are long and everything is edged with gold.
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Palette.Sun;
        sun.intensity = 2.1f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(37f, 142f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.skybox = GardenProps.LoadMaterial("Sky", "Clean White Shirt/Sky");
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;

        const string profilePath = "Assets/World/Party Look.asset";
        AssetDatabase.DeleteAsset(profilePath);
        var look = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(look, profilePath);
        var tones = look.Add<Tonemapping>();
        tones.mode.Override(TonemappingMode.Neutral);
        var colors = look.Add<ColorAdjustments>();
        colors.postExposure.Override(0.12f);
        colors.contrast.Override(10f);
        colors.saturation.Override(6f);
        var glow = look.Add<Bloom>();
        glow.threshold.Override(1.05f);
        glow.intensity.Override(0.45f);
        glow.scatter.Override(0.62f);
        var edges = look.Add<Vignette>();
        edges.intensity.Override(0.2f);
        edges.smoothness.Override(0.5f);
        foreach (VolumeComponent part in look.components) AssetDatabase.AddObjectToAsset(part, look);
        new GameObject("Party Look").AddComponent<Volume>().sharedProfile = look;
    }

    static Transform BuildGarden(out GardenProps props, out MuddyGround lawn)
    {
        Transform garden = new GameObject("Garden").transform;
        var land = new GroundSketch();
        props = new GardenProps(garden, land);

        AddPit(garden, land, new Vector2(1f, -0.6f), new Vector2(3.1f, 2.3f), 12f);
        AddPit(garden, land, new Vector2(-9f, -8.6f), new Vector2(2.4f, 1.8f), -20f);
        AddPit(garden, land, new Vector2(-9.4f, 9.6f), new Vector2(2.2f, 1.7f), 25f);
        AddPit(garden, land, new Vector2(9.6f, -8f), new Vector2(2.1f, 1.7f), 8f);
        Vector2[] path = { new(0f, -14f), new(-0.4f, -9.5f), new(-2.6f, -5f), new(-3.4f, -0.5f), new(-2f, 4f), new(0f, 7f) };
        land.Paths.Add(path);

        props.Hedges(HalfSize, HedgeHeight);
        props.Gate(-HalfSize);
        props.Pavilion(new Vector3(0f, 0f, 9.8f));
        props.Oak(new Vector2(-5.8f, 3.4f));
        props.PartyTable("Cake Table", new Vector2(6.6f, 4.6f), 76f, true);
        props.PartyTable("Drinks Table", new Vector2(-4.6f, -8.8f), 9f, false);
        props.StoneWall("Tall Stone Wall", new Vector2(-10.6f, -1.2f), 4.2f, 1f, 90f);
        props.StoneWall("Low Stone Wall", new Vector2(10.4f, -2.8f), 3.4f, 0.55f, 84f);
        props.Screen("Long Clipped Hedge", new Vector2(4.6f, -6.4f), new Vector3(2.8f, 1.45f, 0.9f), -6f);
        props.Screen("Short Clipped Hedge", new Vector2(-6.4f, -3.6f), new Vector3(2.4f, 1.45f, 0.9f), 80f);
        props.HayBales(new Vector2(10.6f, 9.6f), 32f);
        props.BarrelAndCrates(new Vector2(5.2f, 11.6f), 12f);
        foreach (float side in new[] { -1f, 1f })
        {
            props.PottedBall(props.OnGround(new Vector2(side * 1.95f, 6.75f)), 0.42f, side < 0f ? 1 : 2);
            props.PottedBall(props.OnGround(new Vector2(side * 2.7f, -12.7f)), 0.46f, side < 0f ? 3 : 4);
        }
        props.SteppingStones(path);

        // Flags and lights criss-cross overhead, high enough to throw under.
        Vector3 Tie(float x, float z) => new(x, land.Height(x, z), z);
        Vector3 west = Tie(-12.9f, -4.4f), east = Tie(12.9f, 0.4f), south = Tie(3.6f, -12.9f), southWest = Tie(-7f, -12.9f);
        const float poleHeight = 3.9f;
        foreach (Vector3 pole in new[] { west, east, south, southWest }) props.Pole(pole, poleHeight);
        Vector3 top = Vector3.up * (poleHeight - 0.1f), oak = new(-5.6f, 3.9f, 2.9f), roof = new(0f, 4.3f, 9.7f);
        props.Bunting("Bunting A", west + top, oak, 0.55f);
        props.Bunting("Bunting B", oak + new Vector3(0.3f, 0f, 0.7f), roof, 0.5f);
        props.Bunting("Bunting C", roof, east + top, 1f);
        props.Bunting("Bunting D", southWest + top, south + top, 0.8f);
        props.Lights("Lights A", oak + new Vector3(0.4f, 0.1f, 0f), east + top, 1.1f);
        props.Lights("Lights B", oak + new Vector3(0f, 0.1f, -0.4f), south + top, 1.1f);
        props.Lights("Lights C", west + top, southWest + top, 0.7f);

        Color white = new(1f, 0.98f, 0.95f), pink = new(0.97f, 0.42f, 0.5f), yellow = new(1f, 0.8f, 0.25f), violet = new(0.62f, 0.42f, 0.9f), red = new(0.9f, 0.2f, 0.2f);
        const float bed = HalfSize - 0.85f;
        props.Flowers("North West Flowers", new Vector2(-12f, bed), new Vector2(-4.6f, bed), 40, white, pink, violet);
        props.Flowers("North East Flowers", new Vector2(6.8f, bed), new Vector2(12f, bed), 42, yellow, white, red);
        props.Flowers("West Flowers", new Vector2(-bed, 1f), new Vector2(-bed, 11f), 44, violet, white, yellow);
        props.Flowers("East Flowers", new Vector2(bed, 2f), new Vector2(bed, 8f), 46, red, pink, white);
        props.Flowers("South East Flowers", new Vector2(4.4f, -bed), new Vector2(12f, -bed), 48, pink, yellow, white);
        props.Flowers("South West Flowers", new Vector2(-12f, -bed), new Vector2(-7.8f, -bed), 50, white, red, yellow);

        props.Cottage();
        props.FarTrees(95);
        BuildCameraWalls(garden);
        garden.gameObject.AddComponent<WarmUp>();

        var ground = new GameObject("Ground");
        ground.transform.SetParent(garden, false);
        Mesh shape = GardenProps.SaveMesh("Ground", land.WriteTo);
        var filter = ground.AddComponent<MeshFilter>();
        filter.sharedMesh = shape;
        var renderer = ground.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = GardenProps.LoadMaterial("Ground", "Clean White Shirt/Ground");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        ground.AddComponent<MeshCollider>().sharedMesh = shape;
        lawn = ground.AddComponent<MuddyGround>();
        var grass = ground.AddComponent<GrassField>();
        grass.enabled = false;
        Connect(grass, ("ground", filter), ("tuft", props.GrassTuft()), ("material", GardenProps.LoadMaterial("Grass", "Clean White Shirt/Grass")));
        grass.enabled = true;
        return garden;
    }

    /// <summary>A hollow full of mud, with the area where people can scoop from it.</summary>
    static void AddPit(Transform garden, GroundSketch land, Vector2 centre, Vector2 radii, float turn)
    {
        land.Pits.Add(new GroundSketch.Pit { Centre = centre, Radii = radii, Turn = turn });
        var pit = new GameObject("Mud Pit");
        pit.transform.SetParent(garden, false);
        pit.transform.SetPositionAndRotation(new Vector3(centre.x, 0f, centre.y), Quaternion.Euler(0f, turn, 0f));
        var area = pit.AddComponent<BoxCollider>();
        area.isTrigger = true;
        area.center = new Vector3(0f, 0.3f, 0f);
        area.size = new Vector3(radii.x * 1.55f, 1f, radii.y * 1.55f);
        pit.AddComponent<MudPuddle>();
    }

    /// <summary>
    /// Unseen walls above the hedges keep the camera inside the garden. On this layer they never
    /// stop mud or block aiming.
    /// </summary>
    static void BuildCameraWalls(Transform garden)
    {
        for (int i = 0; i < 4; i++)
        {
            var wall = new GameObject("Camera Wall") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            wall.transform.SetParent(garden, false);
            wall.transform.rotation = Quaternion.Euler(0f, i * 90f, 0f);
            wall.transform.position = wall.transform.rotation * new Vector3(0f, 5f, HalfSize);
            wall.AddComponent<BoxCollider>().size = new Vector3(HalfSize * 2f, 10f, 1.1f);
        }
    }

    static void BuildMudWorld(GardenProps props, MuddyGround lawn)
    {
        var world = new GameObject("Mud World").AddComponent<MudWorld>();
        Mesh ball = props.MudBall();
        Connect(world, ("ballMesh", ball), ("splatMesh", props.MudSplat()), ("mud", props.Mud), ("droplets", BuildDroplets(world.transform, ball, props.Mud)), ("ground", lawn));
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
        foreach (var (name, spot, skill) in Rivals)
        {
            var rival = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GuestBuilder.PathOf(name)));
            rival.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(Vector3.ProjectOnPlane(-spot, Vector3.up)));
            var bot = new SerializedObject(rival.AddComponent<GuestBot>());
            bot.FindProperty("skill").floatValue = skill;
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

    static GameObject BuildPlayer(Vector3 position, GardenProps props)
    {
        InputActionAsset actions = LoadActions();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuestBuilder.PathOf("You"));
        var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        player.transform.position = position;
        Connect(player.AddComponent<PlayerInputReader>(), ("actions", actions));

        Material chalk = GardenProps.LoadMaterial("Aim", "Universal Render Pipeline/Unlit");
        chalk.SetColor("_BaseColor", Color.white);
        Connect(player.AddComponent<AimPreview>(), ("material", chalk), ("dotMesh", props.MudBall()), ("landingMesh", props.LandingRing()));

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

    static void Connect(Component component, params (string property, Object value)[] links)
    {
        var serialized = new SerializedObject(component);
        foreach (var (property, value) in links)
            serialized.FindProperty(property).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}

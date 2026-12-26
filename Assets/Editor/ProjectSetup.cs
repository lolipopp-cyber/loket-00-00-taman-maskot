using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Creates the URP settings, materials and Main scene. Menu: Midnight Booth > Rebuild the Scenes.</summary>
public static class ProjectSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string UrpData = "Packages/com.unity.render-pipelines.universal/Runtime/Data/";

    [MenuItem("Midnight Booth/Rebuild the Scenes")]
    public static void Run()
    {
        foreach (var folder in new[] { "Assets/Settings", "Assets/Resources/Materials", "Assets/Scenes" }) Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        SetupPlayer();
        SetupUrp();
        SetupMaterials();
        SetupPrefabs();
        SetupScene();
        MapSetup.Build();
        AssetDatabase.SaveAssets();
        Debug.Log("ProjectSetup done");
    }

    /// <summary>A colon is not allowed in a Windows path, and this name is also the folder of the save file and the name of the program.</summary>
    public const string ProductName = "MIDNIGHT BOOTH - THE MASCOT ARCHIVE";

    public static void SetupPlayer()
    {
        PlayerSettings.companyName = "Midnight Booth";
        PlayerSettings.productName = ProductName;
        PlayerSettings.bundleVersion = "3.0.0";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/icon.png");
        if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
    }

    public static T Replace<T>(T asset, string path) where T : Object
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static ScriptableRendererFeature ambientOcclusion, captureBlur;

    /// <summary>The URP class for ambient occlusion is internal, so it is created by name.</summary>
    static ScriptableRendererFeature AddAmbientOcclusion(UniversalRendererData renderer)
    {
        var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion", true);
        var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
        feature.name = "Ambient Occlusion";
        var settings = new SerializedObject(feature);
        settings.FindProperty("m_Settings.Intensity").floatValue = 1.7f;
        settings.FindProperty("m_Settings.Radius").floatValue = 0.35f;
        settings.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.45f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return Register(feature, renderer);
    }

    /// <summary>The radial blur of the capture runs before the other effects, so grain and grading stay sharp.</summary>
    static ScriptableRendererFeature AddCaptureBlur(UniversalRendererData renderer)
    {
        var material = Replace(new Material(Load<Shader>("Assets/Shaders/RadialBlur.shader")), "Assets/Settings/RadialBlur.mat");
        var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
        feature.name = "Capture Blur";
        feature.passMaterial = material;
        feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
        feature.fetchColorBuffer = true;
        feature.requirements = ScriptableRenderPassInput.None;
        feature.SetActive(false);
        return Register(feature, renderer);
    }

    static ScriptableRendererFeature Register(ScriptableRendererFeature feature, UniversalRendererData renderer)
    {
        AssetDatabase.AddObjectToAsset(feature, renderer);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
        var list = new SerializedObject(renderer);
        var features = list.FindProperty("m_RendererFeatures");
        var map = list.FindProperty("m_RendererFeatureMap");
        int at = features.arraySize;
        features.arraySize = map.arraySize = at + 1;
        features.GetArrayElementAtIndex(at).objectReferenceValue = feature;
        map.GetArrayElementAtIndex(at).longValue = id;
        list.ApplyModifiedPropertiesWithoutUndo();
        return feature;
    }

    static void SetupUrp()
    {
        var renderer = Replace(ScriptableObject.CreateInstance<UniversalRendererData>(), "Assets/Settings/Renderer.asset");
        renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(UrpData + "PostProcessData.asset");
        // Large halls hold more than eight lamps.
        renderer.renderingMode = RenderingMode.ForwardPlus;
        ambientOcclusion = AddAmbientOcclusion(renderer);
        captureBlur = AddCaptureBlur(renderer);
        EditorUtility.SetDirty(renderer);

        var urp = Replace(UniversalRenderPipelineAsset.Create(renderer), "Assets/Settings/URP.asset");
        urp.supportsHDR = true;
        urp.msaaSampleCount = 2;
        urp.maxAdditionalLightsCount = 8;
        var so = new SerializedObject(urp);
        so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        so.FindProperty("m_SoftShadowsSupported").boolValue = true;
        so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 4096;
        so.FindProperty("m_ReflectionProbeBlending").boolValue = true;
        so.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        GraphicsSettings.defaultRenderPipeline = urp;
        int level = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urp;
            QualitySettings.vSyncCount = 1;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.realtimeReflectionProbes = true;
        }
        QualitySettings.SetQualityLevel(level, false);
        // ForceEnable raises every texture to this level.
        Texture.SetGlobalAnisotropicFilteringLimits(16, 16);
    }

    const string World = "Assets/Textures/World/";
    static readonly string[] Mascots = { "Bubu", "Mimic", "Crawler", "Warden", "Prototype", "Kucing", "Ulat", "UlatSegment", "Dino" };

    static void SetupMaterials()
    {
        SaveMaterial("Lit");
        foreach (var label in new[] { "Wall", "Floor", "Ceiling", "Rust", "Paint", "Wood" })
            Pbr(SaveMaterial(label), World + label.ToLowerInvariant(), 1f);
        var red = SaveMaterial("PaintRed");
        Pbr(red, World + "paint", 1f);
        red.SetColor("_BaseColor", new Color(0.42f, 0.09f, 0.07f));
        Saved("Paint").SetColor("_BaseColor", new Color(0.36f, 0.45f, 0.41f));
        Flat(SaveMaterial("Dark"), new Color(0.022f, 0.021f, 0.02f), 0.45f);
        Flat(SaveMaterial("Paper"), new Color(0.40f, 0.36f, 0.27f), 0.08f);

        var glass = SaveMaterial("Glass");
        glass.SetTexture("_BaseMap", Load<Texture2D>(World + "glass.png"));
        glass.SetFloat("_Smoothness", 0.9f);
        glass.SetFloat("_Surface", 1f);
        glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_ZWrite", 0f);
        glass.SetFloat("_Cull", 0f);
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.renderQueue = (int)RenderQueue.Transparent;

        var poster = SaveMaterial("Poster");
        poster.SetTexture("_BaseMap", Load<Texture2D>(World + "posters.png"));
        poster.SetFloat("_AlphaClip", 1f);
        poster.SetFloat("_Cutoff", 0.5f);
        poster.EnableKeyword("_ALPHATEST_ON");
        poster.renderQueue = (int)RenderQueue.AlphaTest;

        Glow(SaveMaterial("Emissive"), null);
        foreach (var kind in Mascots)
        {
            string path = "Assets/Models/Textures/" + ModelName(kind);
            var skin = SaveMaterial("Mascot" + kind);
            Pbr(skin, path, 1f);
            Glow(skin, Load<Texture2D>(path + "_glow.png"));
            skin.SetColor("_EmissionColor", Color.white * 3f);
        }
        AssetDatabase.SaveAssets();
    }

    static string ModelName(string kind) => MascotAnimationSetup.Models.TryGetValue(kind, out string file) ? file : "Mascot" + kind;

    public static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new FileNotFoundException(path);
        return asset;
    }

    static Material Saved(string label) => Load<Material>("Assets/Resources/Materials/" + label + ".mat");

    static Material SaveMaterial(string label) =>
        Replace(new Material(Shader.Find("Universal Render Pipeline/Lit")), "Assets/Resources/Materials/" + label + ".mat");

    static void Flat(Material mat, Color color, float smoothness)
    {
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
    }

    static void Pbr(Material mat, string path, float bump)
    {
        mat.SetTexture("_BaseMap", Load<Texture2D>(path + "_albedo.png"));
        mat.SetTexture("_BumpMap", Load<Texture2D>(path + "_normal.png"));
        mat.SetFloat("_BumpScale", bump);
        mat.SetTexture("_MetallicGlossMap", Load<Texture2D>(path + "_mask.png"));
        mat.SetFloat("_Smoothness", 1f); // scales the smoothness in the mask
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
    }

    static void Glow(Material mat, Texture2D map)
    {
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.SetTexture("_EmissionMap", map);
        mat.SetColor("_EmissionColor", Color.white);
        EditorUtility.SetDirty(mat);
    }

    /// <summary>Turns the models into prefabs with the final materials, so that the game can load them by name.</summary>
    static void SetupPrefabs()
    {
        foreach (var folder in new[] { "Assets/Resources/Props", "Assets/Resources/Mascots" }) Directory.CreateDirectory(folder);
        foreach (Transform source in Load<GameObject>("Assets/Models/Props.fbx").transform)
        {
            var root = new GameObject(source.name);
            var model = Object.Instantiate(source.gameObject, root.transform, false);
            model.transform.localPosition = Vector3.zero;
            var renderer = model.GetComponent<Renderer>();
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => Saved(m.name)).ToArray();
            SavePrefab(root, "Props/" + source.name);
        }
        for (int i = 0; i < 4; i++)
        {
            var root = new GameObject("Poster" + i);
            var sheet = new GameObject("Sheet");
            sheet.transform.SetParent(root.transform, false);
            sheet.AddComponent<MeshFilter>().sharedMesh = Replace(PosterMesh(i % 2 * 0.5f, 0.5f - i / 2 * 0.5f), "Assets/Models/Poster" + i + ".asset");
            sheet.AddComponent<MeshRenderer>().sharedMaterial = Saved("Poster");
            SavePrefab(root, "Props/Poster" + i);
        }
        foreach (var kind in Mascots)
        {
            var model = Object.Instantiate(Load<GameObject>("Assets/Models/" + ModelName(kind) + ".fbx"));
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.sharedMaterials = new[] { Saved("Mascot" + kind) };
            foreach (var old in model.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(old);
            if (MascotAnimationSetup.Models.ContainsKey(kind))
            {
                var animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = MascotAnimationSetup.Build(kind);
                animator.applyRootMotion = false; // the AI moves the mascot
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if (model.GetComponentInChildren<SkinnedMeshRenderer>() == null) throw new System.InvalidOperationException(kind + " has no rig");
            SavePrefab(model, "Mascots/" + kind);
        }
    }

    static void SavePrefab(GameObject root, string label)
    {
        PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/" + label + ".prefab");
        Object.DestroyImmediate(root);
    }

    static Mesh PosterMesh(float u, float v)
    {
        const float w = 0.31f, h = 0.44f;
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(w, -h), new Vector3(-w, -h), new Vector3(w, h), new Vector3(-w, h) },
            uv = new[] { new Vector2(u, v), new Vector2(u + 0.5f, v), new Vector2(u, v + 0.5f), new Vector2(u + 0.5f, v + 0.5f) },
            triangles = new[] { 0, 2, 1, 1, 2, 3 }
        };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }

    static VolumeProfile profile;

    static VolumeProfile CreateProfile()
    {
        var profile = Replace(ScriptableObject.CreateInstance<VolumeProfile>(), "Assets/Settings/Horror.asset");
        var bloom = Add<Bloom>(profile);
        bloom.intensity.Override(0.28f);
        bloom.threshold.Override(1.25f);
        bloom.scatter.Override(0.6f);
        var vignette = Add<Vignette>(profile);
        vignette.intensity.Override(0.36f);
        vignette.smoothness.Override(0.55f);
        var grade = Add<ColorAdjustments>(profile);
        grade.postExposure.Override(0.75f);
        grade.contrast.Override(14f);
        grade.saturation.Override(-20f);
        grade.colorFilter.Override(new Color(0.90f, 0.97f, 1f));
        Add<WhiteBalance>(profile).temperature.Override(-10f);
        Add<ChromaticAberration>(profile).intensity.Override(0.10f);
        Add<FilmGrain>(profile).intensity.Override(0.35f);
        Add<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var c = profile.Add<T>();
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    static void SetupScene()
    {
        var scene = CreateGame(out _);
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    /// <summary>The objects that every scene needs: director, player, camera, UI and post-processing.</summary>
    public static UnityEngine.SceneManagement.Scene CreateGame(out GameDirector game)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;

        var root = new GameObject("Game");
        var bootstrap = root.AddComponent<SceneBootstrap>();
        bootstrap.ApplyAtmosphere(MenuStage.LampColor);
        var sound = root.AddComponent<AudioBank>();
        sound.clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" })
            .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

        var playerObject = new GameObject("Player");
        var body = playerObject.AddComponent<CharacterController>();
        body.height = 1.8f;
        body.radius = 0.35f;
        body.center = Vector3.up * 0.9f;
        var player = playerObject.AddComponent<PlayerController>();

        var camObject = new GameObject("Camera") { tag = "MainCamera" };
        camObject.transform.SetParent(playerObject.transform, false);
        camObject.transform.localPosition = Vector3.up * 1.65f;
        player.cam = camObject.AddComponent<Camera>();
        player.cam.nearClipPlane = 0.05f;
        player.cam.farClipPlane = 45f;
        player.cam.fieldOfView = 70f;
        player.cam.clearFlags = CameraClearFlags.SolidColor;
        player.cam.backgroundColor = RenderSettings.fogColor;
        player.cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        camObject.AddComponent<AudioListener>();

        var torch = new GameObject("Flashlight");
        torch.transform.SetParent(camObject.transform, false);
        torch.transform.localPosition = new Vector3(0.2f, -0.2f, 0f);
        player.flashlight = torch.AddComponent<Light>();
        player.flashlight.type = LightType.Spot;
        player.flashlight.spotAngle = 64f;
        player.flashlight.innerSpotAngle = 14f;
        player.flashlight.range = 18f;
        player.flashlight.intensity = 34f;
        player.flashlight.color = new Color(1f, 0.95f, 0.84f);
        player.flashlight.shadows = LightShadows.Soft;

        game = root.AddComponent<GameDirector>();
        game.layersJson = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/layers.json");
        game.archivesJson = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/archives.json");
        game.sound = sound;
        game.voice = root.AddComponent<VoiceDirector>();
        game.voice.game = game;
        game.voice.script = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/voice.json");
        game.player = player;
        game.ambientOcclusion = ambientOcclusion;
        game.captureBlur = captureBlur;
        player.game = game;
        root.AddComponent<JumpscareController>().game = game;
        root.AddComponent<HideSpotController>().game = game;
        var noise = root.AddComponent<NoiseSystem>();
        noise.game = game;
        noise.shift = bootstrap;
        root.AddComponent<HudUI>().game = game;
        root.AddComponent<AutoTest>().game = game;

        var volume = new GameObject("Post Processing").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile != null ? profile : profile = CreateProfile();
        return scene;
    }
}

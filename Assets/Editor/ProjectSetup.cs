using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Creates the URP settings, materials and Main scene. Menu: Loket > Buat Ulang Scene.</summary>
public static class ProjectSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string UrpData = "Packages/com.unity.render-pipelines.universal/Runtime/Data/";

    [MenuItem("Loket/Buat Ulang Scene")]
    public static void Run()
    {
        foreach (var folder in new[] { "Assets/Settings", "Assets/Resources/Materials", "Assets/Scenes" }) Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        SetupPlayer();
        SetupUrp();
        SetupMaterials();
        SetupScene();
        AssetDatabase.SaveAssets();
        Debug.Log("ProjectSetup selesai");
    }

    public static void SetupPlayer()
    {
        PlayerSettings.companyName = "Taman Maskot";
        PlayerSettings.productName = "LOKET 00-00 Taman Maskot";
        PlayerSettings.bundleVersion = "1.1.0";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/icon.png");
        if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
    }

    static T Replace<T>(T asset, string path) where T : Object
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static void SetupUrp()
    {
        var renderer = Replace(ScriptableObject.CreateInstance<UniversalRendererData>(), "Assets/Settings/Renderer.asset");
        renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(UrpData + "PostProcessData.asset");
        EditorUtility.SetDirty(renderer);

        var urp = Replace(UniversalRenderPipelineAsset.Create(renderer), "Assets/Settings/URP.asset");
        urp.supportsHDR = true;
        urp.msaaSampleCount = 2;
        urp.maxAdditionalLightsCount = 8;
        var so = new SerializedObject(urp);
        so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        so.FindProperty("m_SoftShadowsSupported").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        GraphicsSettings.defaultRenderPipeline = urp;
        int level = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urp;
            QualitySettings.vSyncCount = 1;
        }
        QualitySettings.SetQualityLevel(level, false);
    }

    static void SetupMaterials()
    {
        SaveMaterial("Lit", null);
        SaveMaterial("Wall", "Assets/Textures/wall.png");
        SaveMaterial("Rubber", "Assets/Textures/rubber.png");
        SaveMaterial("Floor", "Assets/Textures/floor.png");
        var glow = SaveMaterial("Emissive", null);
        glow.EnableKeyword("_EMISSION");
        glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        glow.SetColor("_EmissionColor", Color.white);
        EditorUtility.SetDirty(glow);
    }

    static Material SaveMaterial(string label, string texture)
    {
        var mat = Replace(new Material(Shader.Find("Universal Render Pipeline/Lit")), "Assets/Resources/Materials/" + label + ".mat");
        if (texture != null) mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texture));
        return mat;
    }

    static VolumeProfile CreateProfile()
    {
        var profile = Replace(ScriptableObject.CreateInstance<VolumeProfile>(), "Assets/Settings/Horror.asset");
        var bloom = Add<Bloom>(profile);
        bloom.intensity.Override(0.6f);
        bloom.threshold.Override(1f);
        Add<Vignette>(profile).intensity.Override(0.38f);
        Add<FilmGrain>(profile).intensity.Override(0.45f);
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
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.11f, 0.115f, 0.135f);
        RenderSettings.skybox = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.045f;
        RenderSettings.fogColor = new Color(0.015f, 0.018f, 0.022f);

        var root = new GameObject("Game");
        var bootstrap = root.AddComponent<SceneBootstrap>();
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
        player.cam.farClipPlane = 80f;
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
        player.flashlight.spotAngle = 58f;
        player.flashlight.innerSpotAngle = 22f;
        player.flashlight.range = 20f;
        player.flashlight.intensity = 45f;
        player.flashlight.color = new Color(1f, 0.95f, 0.84f);
        player.flashlight.shadows = LightShadows.Soft;

        var game = root.AddComponent<GameDirector>();
        game.layersJson = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/layers.json");
        game.sound = sound;
        game.player = player;
        player.game = game;
        var noise = root.AddComponent<NoiseSystem>();
        noise.game = game;
        noise.shift = bootstrap;
        root.AddComponent<HudUI>().game = game;
        root.AddComponent<AutoTest>().game = game;

        var volume = new GameObject("Post Processing").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = CreateProfile();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }
}

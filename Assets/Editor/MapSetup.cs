using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>Builds the TamanMaskot scene: the five sectors, 4K materials, colliders, NavMesh and occlusion culling.</summary>
public static class MapSetup
{
    public const string ScenePath = "Assets/Scenes/TamanMaskot.unity";
    const string Model = "Assets/Models/TamanMaskot_FullMap.fbx", Folder = "Assets/Materials/Map/", NavPath = "Assets/Scenes/TamanMaskot-NavMesh.asset";
    // The moving parts are on their own layer, so that doors leave no hole in the NavMesh.
    const int MovingLayer = 8;

    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    [MenuItem("Midnight Booth/Rebuild the Map")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder);
        CreateMaterials();
        var scene = ProjectSetup.CreateGame(out var game);
        var data = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/map.json");
        var map = MapData.Parse(data.text);

        var shift = game.GetComponent<SceneBootstrap>();
        shift.fogDensity = 0.013f;
        shift.ambient = new Color(0.34f, 0.37f, 0.41f);
        shift.ApplyAtmosphere(new Color(1f, 0.75f, 0.5f));
        game.player.cam.farClipPlane = 90f;
        game.player.cam.backgroundColor = RenderSettings.fogColor;
        game.player.flashlight.range = 28f;
        game.player.flashlight.intensity = 70f;

        var world = Object.Instantiate(ProjectSetup.Load<GameObject>(Model));
        world.name = "Taman Maskot";
        var moving = new Dictionary<string, Transform>();
        foreach (var renderer in world.GetComponentsInChildren<MeshRenderer>())
        {
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => materials[m.name]).ToArray();
            var go = renderer.gameObject;
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (go.name.StartsWith("D_"))
            {
                moving[go.name] = go.transform;
                go.layer = MovingLayer;
                continue;
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }

        var root = new GameObject("Mission");
        var mission = root.AddComponent<TamanMission>();
        mission.game = game;
        mission.mapJson = data;
        game.mission = mission;
        mission.shutter = moving["D_Shutter"];
        mission.tunnelDoor = moving["D_TunnelDoor"];
        mission.crouchGate = moving["D_CrouchGate"];
        mission.controlDoor = moving["D_ControlDoor"];
        mission.exitNorth = moving["D_ExitN"];
        mission.exitSouth = moving["D_ExitS"];
        mission.foundryGate = moving["D_FoundryGate"];
        mission.labDoor = moving["D_LabDoor"];
        mission.bulkhead = moving["D_Bulkhead"];
        mission.labExit = moving["D_LabExit"];
        mission.coreExit = moving["D_CoreExit"];
        mission.barriers = Enumerable.Range(0, 3).Select(i => moving["D_Barrier" + i]).ToArray();
        mission.video = root.AddComponent<TapePlayer>();
        mission.video.television = moving["D_Screen"].GetComponent<Renderer>();
        Object.DestroyImmediate(moving["D_Screen"].GetComponent<Collider>());

        mission.lamps = map.lights.Select((l, i) =>
        {
            var light = new GameObject("Lamp " + i).AddComponent<Light>();
            light.transform.SetParent(root.transform);
            light.transform.position = l.pos;
            light.color = Shapes.Hex(l.color);
            light.intensity = l.power * TamanMission.LampPower;
            light.range = l.reach;
            return light;
        }).ToArray();

        var items = new List<MissionItem>();
        MissionItem Item(string label, MissionItem.Kind kind, string point, int index, Vector3 size)
        {
            var at = map.Point(point);
            var go = new GameObject(label) { layer = MovingLayer };
            go.transform.SetParent(root.transform);
            go.transform.SetPositionAndRotation(at.pos, Quaternion.Euler(0f, at.yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
            var item = go.AddComponent<MissionItem>();
            item.kind = kind;
            item.index = index;
            item.mission = mission;
            items.Add(item);
            return item;
        }
        // Hangs copies of the moving model parts on an item. The last one is the part that turns.
        void Dress(MissionItem item, string handle, params string[] parts)
        {
            foreach (string part in parts)
            {
                var copy = Object.Instantiate(moving[part].gameObject, moving[part].position, moving[part].rotation);
                Object.DestroyImmediate(copy.GetComponent<Collider>());
                // The imported model carries its own turn. A pivot keeps the handle axis simple.
                var pivot = new GameObject(part).transform;
                pivot.position = moving[part].position;
                copy.transform.SetParent(pivot, true);
                pivot.SetParent(item.transform, false);
                pivot.localPosition = moving[part].position;
                pivot.localRotation = Quaternion.identity;
                if (part == handle) item.handle = pivot;
            }
        }
        void Lever(MissionItem item) => Dress(item, "D_LeverHandle", "D_LeverBase", "D_LeverHandle");
        for (int i = 0; i < 6; i++) Lever(Item("Lever " + (i + 1), MissionItem.Kind.Lever, "lever" + (i + 1), i, new Vector3(0.7f, 1f, 0.7f)));
        for (int i = 0; i < 3; i++)
        {
            Lever(Item("Lock " + (i + 1), MissionItem.Kind.Lock, "lock" + (i + 1), i, new Vector3(0.7f, 1f, 0.7f)));
            Dress(Item("Valve " + (i + 1), MissionItem.Kind.Valve, "valve" + (i + 1), i, new Vector3(1.2f, 0.7f, 0.9f)), "D_ValveWheel", "D_ValveBase", "D_ValveWheel");
            var card = Item("Card " + (i + 1), MissionItem.Kind.Card, "card" + (i + 1), i, new Vector3(0.45f, 0.3f, 0.45f));
            Dress(card, "", "D_Card");
            Glint(card.transform, new Color(1f, 0.8f, 0.45f));
        }
        for (int i = 1; i < 3; i++) Dress(Item("Reader " + (i + 1), MissionItem.Kind.Reader, "reader" + (i + 1), i, new Vector3(0.6f, 0.8f, 0.6f)), "", "D_Reader");
        Lever(Item("Lab Switch", MissionItem.Kind.LabSwitch, "labswitch", 0, new Vector3(0.8f, 1.1f, 0.8f)));
        Dress(Item("Core", MissionItem.Kind.Core, "core", 0, new Vector3(2f, 1.4f, 1.2f)), "", "D_Console");
        for (int i = 0; i < 3; i++) Terminal(Item("Terminal " + (i + 1), MissionItem.Kind.Terminal, "pad" + (new[] { 1, 3, 4 })[i], i, new Vector3(0.95f, 1.8f, 0.6f)));
        Lever(Item("Door Switch", MissionItem.Kind.DoorSwitch, "door", 0, new Vector3(0.8f, 1.1f, 0.8f)));
        Lever(Item("Main Switch", MissionItem.Kind.MainSwitch, "main", 0, new Vector3(0.8f, 1.1f, 0.8f)));
        Item("Television", MissionItem.Kind.Television, "tv", 0, new Vector3(1.4f, 1.3f, 1.0f));
        var tape = Item("Tape", MissionItem.Kind.Tape, "tape", 0, new Vector3(0.4f, 0.3f, 0.35f));
        moving["D_Tape"].SetParent(tape.transform, false);
        moving["D_Tape"].localPosition = new Vector3(0f, -0.09f, 0f);
        Object.DestroyImmediate(moving["D_Tape"].GetComponent<Collider>());
        Glint(tape.transform, new Color(0.7f, 0.85f, 1f));
        foreach (string part in new[] { "D_LeverBase", "D_LeverHandle", "D_ValveBase", "D_ValveWheel", "D_Card", "D_Reader", "D_Console" }) Object.DestroyImmediate(moving[part].gameObject);
        mission.items = items.ToArray();

        foreach (var h in map.hides)
        {
            var spot = new GameObject("Locker").AddComponent<HideSpot>();
            spot.transform.SetParent(root.transform);
            spot.transform.SetPositionAndRotation(h.pos + Quaternion.Euler(0f, h.yaw, 0f) * Vector3.forward * 0.18f, Quaternion.Euler(0f, h.yaw, 0f));
            Shapes.Prop("Locker", spot.transform, Vector3.zero, Quaternion.identity);
            var box = spot.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.05f, 0f);
            box.size = new Vector3(0.95f, 2.1f, 0.7f);
        }
        Decorate(root.transform);
        Probes(root.transform);
        mission.steam = map.steam.Select(s => Steam(root.transform, s)).ToArray();

        Bake(world);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true), new EditorBuildSettingsScene(ScenePath, true) };

        StaticOcclusionCulling.smallestOccluder = 1.5f;
        StaticOcclusionCulling.smallestHole = 0.25f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        bool culled = StaticOcclusionCulling.Compute();
        Debug.Log("MapSetup occlusion " + culled + ", " + StaticOcclusionCulling.umbraDataSize + " bytes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("MapSetup done: " + map.lights.Length + " lights, " + items.Count + " items");
    }

    static void Glint(Transform parent, Color color)
    {
        var glint = new GameObject("Glint").AddComponent<Light>();
        glint.transform.SetParent(parent, false);
        glint.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        glint.color = color;
        glint.range = 2.2f;
        glint.intensity = 1.6f;
    }

    /// <summary>The puzzle machine of the campaign, standing on the floor. Its box starts at the ground.</summary>
    static void Terminal(MissionItem item)
    {
        item.GetComponent<BoxCollider>().center = new Vector3(0f, 0.9f, 0f);
        Shapes.Prop("Terminal", item.transform, Vector3.zero, Quaternion.identity);
        var terminal = item.gameObject.AddComponent<PuzzleTerminal>();
        terminal.puzzle = null;
        var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glass.name = "Screen";
        Object.DestroyImmediate(glass.GetComponent<Collider>());
        glass.transform.SetParent(item.transform, false);
        glass.transform.localPosition = new Vector3(0f, 1.43f, 0.178f);
        glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        glass.transform.localScale = new Vector3(0.64f, 0.50f, 1f);
        terminal.screen = glass.GetComponent<Renderer>();
        terminal.screen.sharedMaterial = materials["Screen"];
    }

    /// <summary>One probe for each large room. Each renders once when the scene starts, spread over several frames.</summary>
    static void Probes(Transform root)
    {
        void Probe(string label, Vector3 at, Vector3 size)
        {
            var probe = new GameObject("Probe " + label).AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root);
            probe.transform.position = at;
            probe.size = size;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.hdr = true;
            probe.farClipPlane = 45f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.02f, 0.022f, 0.025f);
            probe.intensity = 0.8f;
            probe.blendDistance = 2f;
        }
        Probe("Atrium", new Vector3(0f, 4f, 20f), new Vector3(37f, 11f, 33f));
        Probe("Foundry", new Vector3(-40f, 3.6f, 16f), new Vector3(42f, 9f, 34f));
        Probe("Generator", new Vector3(-52f, 3f, 39f), new Vector3(18f, 8f, 15f));
        Probe("Specimen Hall", new Vector3(-48f, -5.4f, 88f), new Vector3(20f, 5f, 34f));
        Probe("Pump Hall", new Vector3(-32f, -5.2f, 92f), new Vector3(17f, 5f, 34f));
        Probe("Surgery", new Vector3(-16f, -5.4f, 90f), new Vector3(17f, 5f, 34f));
        Probe("Control Room", new Vector3(3f, 7.6f, 41f), new Vector3(20f, 6f, 11f));
        Probe("Overseer Wing", new Vector3(10.3f, 7.8f, 58f), new Vector3(24f, 5.5f, 25f));
        Probe("Core", new Vector3(44f, 10f, 50f), new Vector3(42f, 24f, 42f));
    }

    static void Bake(GameObject world)
    {
        var surface = world.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~((1 << MovingLayer) | (1 << 5));
        surface.overrideVoxelSize = true;
        surface.voxelSize = 0.12f;
        surface.minRegionArea = 6f;
        surface.BuildNavMesh();
        AssetDatabase.DeleteAsset(NavPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavPath);
        var mesh = NavMesh.CalculateTriangulation();
        Debug.Log("MapSetup NavMesh " + mesh.indices.Length / 3 + " triangles");
        if (mesh.indices.Length == 0) throw new System.InvalidOperationException("The NavMesh is empty");
    }

    static void CreateMaterials()
    {
        materials.Clear();
        // The textures are bright daylight scans. The tint makes them match a dead building.
        Pbr("Concrete", new Color(0.50f, 0.49f, 0.46f), 1.2f);
        Pbr("Plaster", new Color(0.50f, 0.47f, 0.40f), 1.2f);
        Pbr("Floor", new Color(0.95f, 0.92f, 0.86f), 1f);
        Pbr("Tiles", new Color(1.7f, 1.5f, 1.3f), 1.3f);
        Pbr("Rust", new Color(0.44f, 0.38f, 0.34f), 1f);
        Pbr("Plate", new Color(0.95f, 0.92f, 0.86f), 1.2f);
        Pbr("PaintedMetal", new Color(0.42f, 0.36f, 0.34f), 1f);
        Pbr("Grate", new Color(0.75f, 0.70f, 0.64f), 1.3f);
        Pbr("Corrugated", new Color(0.42f, 0.42f, 0.42f), 1.2f);
        Pbr("Fabric", new Color(0.75f, 0.70f, 0.66f), 1f);
        Pbr("Wood", new Color(0.80f, 0.68f, 0.55f), 1.2f);

        Pbr("LabTiles", new Color(0.62f, 0.68f, 0.64f), 1.2f);
        Pbr("BluePlate", new Color(0.55f, 0.58f, 0.60f), 1.1f);
        Pbr("Damaged", new Color(0.62f, 0.59f, 0.55f), 1.4f);
        Pbr("Moss", new Color(0.50f, 0.50f, 0.44f), 1.3f);

        var dark = New("Dark");
        dark.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.021f));
        dark.SetFloat("_Smoothness", 0.5f);
        Emit(New("Glow"), new Color(1f, 0.72f, 0.42f) * 2.2f);
        Emit(New("Screen"), new Color(0.10f, 0.14f, 0.16f));
        materials["Glass"] = ProjectSetup.Load<Material>("Assets/Resources/Materials/Glass.mat");

        var steam = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        steam.SetTexture("_BaseMap", ProjectSetup.Load<Texture2D>("Assets/Resources/UI/smoke.png"));
        steam.SetFloat("_Surface", 1f);
        steam.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        steam.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        steam.SetFloat("_ZWrite", 0f);
        steam.SetOverrideTag("RenderType", "Transparent");
        steam.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        steam.renderQueue = (int)RenderQueue.Transparent;
        materials["Steam"] = ProjectSetup.Replace(steam, Folder + "Steam.mat");
        AssetDatabase.SaveAssets();
    }

    static Material New(string label) => materials[label] = ProjectSetup.Replace(new Material(Shader.Find("Universal Render Pipeline/Lit")), Folder + label + ".mat");

    static void Emit(Material mat, Color color)
    {
        mat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.SetColor("_EmissionColor", color);
    }

    static void Pbr(string label, Color tint, float bump)
    {
        var mat = New(label);
        string path = AssetImportRules.PbrFolder + label;
        mat.SetColor("_BaseColor", tint);
        mat.SetTexture("_BaseMap", ProjectSetup.Load<Texture2D>(path + "_Albedo.jpg"));
        mat.SetTexture("_BumpMap", ProjectSetup.Load<Texture2D>(path + "_Normal.jpg"));
        mat.SetFloat("_BumpScale", bump);
        mat.SetTexture("_MetallicGlossMap", ProjectSetup.Load<Texture2D>(path + "_Roughness.jpg"));
        mat.SetFloat("_Smoothness", 0.85f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
    }

    /// <summary>Furniture and posters from the corridor set.</summary>
    static void Decorate(Transform root)
    {
        void Put(string prop, float x, float y, float z, float yaw, float roll = 0f)
        {
            var go = Shapes.Prop(prop, root, new Vector3(x, y, z), Quaternion.Euler(0f, yaw, roll));
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                if (!prop.StartsWith("Poster") && prop != "Cables") filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
        Put("Bench", -17.7f, 0f, 6.5f, 90f);
        Put("Bench", 17.7f, 0f, 20f, 270f);
        Put("Bench", 17.7f, 0f, 24f, 270f);
        Put("Chair", -4.6f, 0f, 9.2f, 130f);
        Put("Chair", 5.2f, 0f, 16.6f, 20f);
        Put("RideHorse", -10.6f, 0f, 22.6f, 60f);
        Put("RideCar", 8.6f, 0f, 21.8f, 215f);
        Put("GuardDesk", 11.2f, 0f, 27.6f, 200f);
        Put("Clock", 0f, 9.6f, 31.9f, 180f);
        Put("Chair", -6f, 5f, 37.2f, 200f);
        Put("Chair", 1.4f, 5f, 36.8f, 160f);
        for (int i = 0; i < 4; i++)
        {
            Put("Poster" + i, -13.8f + i * 1.15f, 2.6f, 0.03f, 0f, i * 5f - 7f);
            Put("Poster" + (3 - i), -17.96f, 2.7f, 1.6f + i * 1.3f, 90f, 6f - i * 4f);
            Put("Poster" + i, 10.2f + i * 1.3f, 2.6f, 0.03f, 0f, 4f - i * 3f);
        }
        for (int i = 0; i < 5; i++) Put("Cables", -54f + i * 7f, 4.5f, 11.5f + i % 2 * 9f, i * 40f);
    }

    static ParticleSystem Steam(Transform root, MapPoint at)
    {
        var go = new GameObject("Steam");
        go.transform.SetParent(root);
        go.transform.SetPositionAndRotation(at.pos, Quaternion.Euler(-35f, at.yaw, 0f));
        var jet = go.AddComponent<ParticleSystem>();
        var main = jet.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new Color(0.8f, 0.8f, 0.82f, 0.10f);
        main.maxParticles = 60;
        main.prewarm = true;
        var emission = jet.emission;
        emission.rateOverTime = 26f;
        var shape = jet.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9f;
        shape.radius = 0.03f;
        var size = jet.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 3f));
        var color = jet.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = materials["Steam"];
        return jet;
    }
}

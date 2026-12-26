using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Renders the app icon and still pictures of each screen. It never enters Play Mode.</summary>
public static partial class ArtStudio
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [MenuItem("Midnight Booth/Render the Icon")]
    public static void RenderIcon()
    {
        Directory.CreateDirectory("Assets/Icon");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.07f, 0.08f);
        RenderSettings.fog = false;

        var bubu = MonsterFactory.Build("Bubu", null);
        bubu.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        bubu.motion.Pose(MascotAnimator.Idle, 0.98f);
        bubu.transform.position = new Vector3(-bubu.head.position.x, 2.02f - bubu.head.position.y, -bubu.head.position.z);
        Lamp(new Vector3(-0.3f, 1.1f, -1.5f), new Color(1f, 0.85f, 0.62f), 4.5f);
        Lamp(new Vector3(1.6f, 2.6f, 0.6f), new Color(1f, 0.12f, 0.06f), 26f);
        Lamp(new Vector3(-1.7f, 2.9f, 0.7f), new Color(0.3f, 0.5f, 1f), 10f);

        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 2.12f, -2.6f);
        cam.fieldOfView = 27f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        cam.allowHDR = false;
        Save(cam, 1024, 1024, "Assets/Icon/foreground.png", true);
        AssetDatabase.Refresh();
        Debug.Log("ArtStudio icon done");
    }

    /// <summary>One editor session for the icon, the scene and the pictures.</summary>
    public static void RunAll()
    {
        ProjectSetup.Run();
        CheckAnimator();
        RenderIcon();
        RenderPreviews();
        RenderMascots();
    }

    /// <summary>Steps through every transition of MascotAnimator.controller. Any wrong state stops the build.</summary>
    public static void CheckAnimator()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var motion = MonsterFactory.Build("Bubu", null).motion;
        motion.Restart();
        void Expect(string state, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.02f) motion.Advance(0.02f);
            if (!motion.Is(state)) throw new Exception("Animator is not in " + state);
            Debug.Log("CheckAnimator " + state + " OK");
        }
        Expect(MascotAnimator.Idle, 0.5f);
        motion.Move(1.4f, false);
        Expect(MascotAnimator.Walk, 0.6f);
        motion.Move(4.2f, true);
        Expect(MascotAnimator.Run, 0.6f);
        motion.Move(1.4f, false);
        Expect(MascotAnimator.Walk, 0.8f);
        motion.Move(0f, false);
        Expect(MascotAnimator.Idle, 0.8f);
        motion.Move(4.2f, true);
        Expect(MascotAnimator.Run, 0.6f);
        // The attack must start at once, also in the middle of another transition.
        motion.Move(1.4f, false);
        motion.Advance(0.1f);
        motion.Attack();
        motion.Advance(0.02f);
        if (!motion.GoingTo(MascotAnimator.Jumpscare)) throw new Exception("The jumpscare waits");
        Expect(MascotAnimator.Jumpscare, 0.1f);
        motion.Restart();
        Expect(MascotAnimator.Idle, 0.1f);
    }

    static void Lamp(Vector3 position, Color color, float power)
    {
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.position = position;
        light.color = color;
        light.range = 8f;
        light.intensity = power;
    }

    static void Save(Camera cam, int width, int height, string path, bool alpha)
    {
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = target;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        cam.Render(); // the first frame may use placeholder shaders
        RenderTexture.active = target;
        var image = new Texture2D(width, height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        target.Release();
    }

    /// <summary>Batch mode: -executeMethod ArtStudio.RenderPreviews -previewDir FOLDER</summary>
    public static void RenderPreviews()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var args = Environment.GetCommandLineArgs();
        string dir = args[Array.IndexOf(args, "-previewDir") + 1];
        Directory.CreateDirectory(dir);
        SaveSystem.FileName = "preview-progress.json";
        SaveSystem.Delete();
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var game = Object.FindFirstObjectByType<GameDirector>();
        var ui = game.GetComponent<HudUI>();
        ui.game = game;
        ui.forceTouch = Array.IndexOf(Environment.GetCommandLineArgs(), "-pc") < 0;
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game.voice, "Awake");
        Call(game, "Awake");
        Call(game, "Start");
        ui.Build();
        ui.Root.renderMode = RenderMode.ScreenSpaceCamera;
        ui.Root.worldCamera = game.player.cam;
        ui.Root.planeDistance = 0.1f;

        Shot(ui, game, "menu");
        SaveSystem.Current.archives.Add(1);
        SaveSystem.Current.archives.Add(104);
        foreach (string popup in new[] { "library", "settings", "help" })
        {
            var panel = (GameObject)typeof(HudUI).GetField(popup, Any).GetValue(ui);
            if (popup == "library") Call(ui, "OpenLibrary");
            panel.SetActive(true);
            Shot(ui, game, "menu_" + popup);
            panel.SetActive(false);
        }
        Object.DestroyImmediate(Object.FindFirstObjectByType<MenuStage>().gameObject);
        game.NewGame(true, 1234);
        game.shift.noiseLevel = 58f;
        game.voice.Interrupt("dir_ch");
        Call(game.voice, "Update");
        Shot(ui, game, "hud");
        game.voice.Silence();
        game.shift.noiseLevel = 90f;
        game.shift.isBeingChased = true;
        var next = game.level.maze.Path(Vector2Int.zero, game.level.Cells[game.level.Cells.Count - 1])[0];
        game.level.monster.transform.position = Level.Center(next) * 0.8f;
        game.level.monster.transform.rotation = Quaternion.LookRotation(-Level.Center(next));
        game.level.monster.motion.Pose(MascotAnimator.Run, 0.2f);
        Shot(ui, game, "chase");
        game.shift.isBeingChased = false;
        foreach (var kind in new[] { "clock", "riddle", "radio" })
        {
            var terminal = game.level.terminals[0];
            terminal.puzzle = Puzzle.Create(kind, 5, game.data);
            Set(game, "Active", null);
            ui.Refresh();
            game.OpenPuzzle(terminal);
            Shot(ui, game, "puzzle_" + kind);
        }
        foreach (var state in new[] { GameState.Paused, GameState.Caught, GameState.Credits })
        {
            Set(game, "State", state);
            if (state == GameState.Caught)
            {
                // Every moment of the attack, then the screen that follows it
                var monster = game.level.monster;
                var jumpscare = game.GetComponent<JumpscareController>();
                monster.motion.Restart();
                monster.transform.position = game.player.transform.position + game.player.transform.forward * 1.2f + Vector3.down * 0.05f;
                Set(game, "State", GameState.Jumpscare);
                jumpscare.Begin(monster);
                float at = 0f;
                for (int i = 1; i <= 36; i++)
                {
                    at = i / 30f;
                    monster.motion.Advance(1f / 30f);
                    jumpscare.Apply(at);
                    if (i == 3 || i == 6 || i == 13 || i == 25) Shot(ui, game, "jumpscare_" + i);
                }
                float distance = Vector3.Distance(game.player.cam.transform.position, monster.head.position) - monster.FaceDepth;
                Debug.Log("ArtStudio face distance " + distance.ToString("0.00") + " m");
                if (Mathf.Abs(distance - JumpscareController.FaceDistance) > 0.1f) throw new Exception("The face is at " + distance + " m");
                Set(game, "State", state);
            }
            else game.GetComponent<JumpscareController>().End();
            Shot(ui, game, state.ToString().ToLowerInvariant());
        }
        SaveSystem.Delete();
        Debug.Log("ArtStudio previews done");
    }

    /// <summary>One picture of every mascot in its own layer. Batch mode needs -previewDir too.</summary>
    public static void RenderMascots()
    {
        ShaderUtil.allowAsyncCompilation = false;
        SaveSystem.FileName = "preview-progress.json";
        SaveSystem.Delete();
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var game = Object.FindFirstObjectByType<GameDirector>();
        var ui = game.GetComponent<HudUI>();
        ui.game = game;
        ui.forceTouch = Array.IndexOf(Environment.GetCommandLineArgs(), "-pc") < 0;
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game.voice, "Awake");
        Call(game, "Awake");
        ui.Build();
        ui.Root.enabled = false;
        game.NewGame(true, 1234);
        foreach (int shift in new[] { 1, 200, 350, 500, 700, 850, 1000 })
        {
            game.GetType().GetMethod("LoadShift", Any).Invoke(game, new object[] { shift });
            var monster = game.level.monster;
            var view = game.player.transform;
            monster.transform.position = view.position + view.forward * (monster.kind == "Ulat" ? 4.6f : 2.9f) + Vector3.down * view.position.y;
            monster.transform.rotation = Quaternion.LookRotation(-view.forward);
            if (monster.motion != null) monster.motion.Pose(MascotAnimator.Walk, 0.4f);
            for (int i = 2; monster.limbs != null && i < 4; i++) monster.limbs[i].localRotation = Quaternion.Euler(-24f - i * 8f, 0f, 0f);
            if (monster.segments != null)
                for (int i = 0; i < monster.segments.Length; i++) monster.segments[i].SetPositionAndRotation(monster.transform.position - monster.transform.forward * 1.3f * (i + 1), monster.transform.rotation);
            Shot(ui, game, "mascot_" + monster.kind);
        }
        SaveSystem.Delete();
    }

    /// <summary>Builds the menu stage and one shift of every layer. Any exception stops the build.</summary>
    public static void CheckLayers()
    {
        SaveSystem.FileName = "preview-progress.json";
        SaveSystem.Delete();
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var game = Object.FindFirstObjectByType<GameDirector>();
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game.voice, "Awake");
        Call(game, "Awake");
        Call(game, "Start");
        game.NewGame(true, 77);
        for (int shift = 1; shift <= ShiftData.LastShift; shift += ShiftData.SpeedrunStep)
        {
            game.GetType().GetMethod("LoadShift", Any).Invoke(game, new object[] { shift });
            if (game.State != GameState.Playing) throw new Exception("Shift " + shift + " did not start");
            if (game.level.maze.Ring == null) CheckWalkways(game, 77);
            Debug.Log("CheckLayers shift " + shift + " " + game.Layer.monster + " cells " + game.level.Cells.Count + " terminals " + game.level.terminals.Count);
        }
        SaveSystem.Delete();
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
    }

    static void Shot(HudUI ui, GameDirector game, string label)
    {
        Physics.SyncTransforms();
        // All pictures are taken in one frame, and Unity would keep the first pose.
        foreach (var skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) skin.forceMatrixRecalculationPerRender = true;
        if (game.State != GameState.Jumpscare && game.State != GameState.Caught) game.player.AdaptTorch(1f);
        ui.Refresh();
        var args = Environment.GetCommandLineArgs();
        string path = Path.Combine(args[Array.IndexOf(args, "-previewDir") + 1], label + ".png");
        // In the game the UI is drawn after post-processing, so it gets its own camera here.
        const int uiLayer = 5;
        foreach (var t in ui.Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = uiLayer;
        // 20:9 with touch controls, or 16:9 for the PC
        int high = Array.IndexOf(args, "-pc") >= 0 ? 900 : 720;
        var cam = game.player.cam;
        cam.cullingMask = ~(1 << uiLayer);
        Save(cam, 1600, high, path, false);
        if (!ui.Root.enabled) return;
        var glass = new GameObject("UI Camera").AddComponent<Camera>();
        glass.cullingMask = 1 << uiLayer;
        glass.clearFlags = CameraClearFlags.SolidColor;
        glass.nearClipPlane = 0.05f;
        glass.allowHDR = false;
        ui.Root.worldCamera = glass;
        // The blur of a capture never touches the words.
        bool blur = game.captureBlur.isActive;
        game.captureBlur.SetActive(false);
        // One picture on black and one on white give the exact transparency.
        glass.backgroundColor = Color.black;
        Save(glass, 1600, high, path + ".b.png", false);
        glass.backgroundColor = Color.white;
        Save(glass, 1600, high, path + ".w.png", false);
        Color32[] scene = Read(path), black = Read(path + ".b.png"), white = Read(path + ".w.png");
        for (int i = 0; i < scene.Length; i++)
        {
            float through = Mathf.Clamp01((white[i].g - black[i].g) / 255f);
            scene[i] = new Color32(Over(black[i].r, scene[i].r, through), Over(black[i].g, scene[i].g, through), Over(black[i].b, scene[i].b, through), 255);
        }
        var image = new Texture2D(1600, high, TextureFormat.RGB24, false);
        image.SetPixels32(scene);
        File.WriteAllBytes(path, image.EncodeToPNG());
        File.Delete(path + ".b.png");
        File.Delete(path + ".w.png");
        Object.DestroyImmediate(glass.gameObject);
        game.captureBlur.SetActive(blur);
    }

    static byte Over(byte top, byte below, float through) => (byte)Mathf.Min(255f, top + below * through);

    static Color32[] Read(string path)
    {
        var image = new Texture2D(2, 2);
        image.LoadImage(File.ReadAllBytes(path));
        return image.GetPixels32();
    }

    static void Call(object target, string method) => target.GetType().GetMethod(method, Any).Invoke(target, null);
    static void Set(object target, string property, object value) => target.GetType().GetProperty(property, Any).SetValue(target, value);
}

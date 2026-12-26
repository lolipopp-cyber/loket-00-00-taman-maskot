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
public static class ArtStudio
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [MenuItem("Loket/Render Ikon")]
    public static void RenderIcon()
    {
        Directory.CreateDirectory("Assets/Icon");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.07f, 0.08f);
        RenderSettings.fog = false;

        var bubu = MonsterFactory.Build("Bubu", null);
        bubu.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        bubu.head.localRotation = Quaternion.Euler(4f, 9f, 11f);
        for (int i = 0; i < bubu.neck.Length; i++) bubu.neck[i].localPosition = Vector3.up * Mathf.Lerp(bubu.neckBase, 1.75f, i / 6f);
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
        RenderIcon();
        RenderPreviews();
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
        SaveShift.FileName = "preview-save.json";
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var game = Object.FindFirstObjectByType<GameDirector>();
        var ui = game.GetComponent<HudUI>();
        ui.game = game;
        ui.forceTouch = true;
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game, "Awake");
        Call(game, "Start");
        ui.Build();
        ui.Root.renderMode = RenderMode.ScreenSpaceCamera;
        ui.Root.worldCamera = game.player.cam;
        ui.Root.planeDistance = 0.1f;

        Shot(ui, game, "menu");
        Object.DestroyImmediate(Object.FindFirstObjectByType<MenuStage>().gameObject);
        game.NewGame(true, 1234);
        game.shift.noiseLevel = 58f;
        Shot(ui, game, "hud");
        game.shift.noiseLevel = 90f;
        game.shift.isBeingChased = true;
        var next = game.level.maze.Path(Vector2Int.zero, game.level.Cells[game.level.Cells.Count - 1])[0];
        game.level.monster.transform.position = Level.Center(next) * 0.8f;
        game.level.monster.transform.rotation = Quaternion.LookRotation(-Level.Center(next));
        Shot(ui, game, "chase");
        game.shift.isBeingChased = false;
        foreach (var kind in new[] { "clock", "mirror", "riddle", "radio" })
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
            Shot(ui, game, state.ToString().ToLowerInvariant());
        }
        File.Delete(Path.Combine(Application.persistentDataPath, SaveShift.FileName));
        Debug.Log("ArtStudio previews done");
    }

    /// <summary>Builds the menu stage and one shift of every layer. Any exception stops the build.</summary>
    public static void CheckLayers()
    {
        SaveShift.FileName = "preview-save.json";
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var game = Object.FindFirstObjectByType<GameDirector>();
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game, "Awake");
        Call(game, "Start");
        game.NewGame(true, 77);
        for (int shift = 1; shift <= ShiftData.LastShift; shift += ShiftData.SpeedrunStep)
        {
            game.GetType().GetMethod("LoadShift", Any).Invoke(game, new object[] { shift });
            if (game.State != GameState.Playing) throw new Exception("Shift " + shift + " did not start");
            Debug.Log("CheckLayers shift " + shift + " " + game.Layer.monster + " cells " + game.level.Cells.Count + " terminals " + game.level.terminals.Count);
        }
        File.Delete(Path.Combine(Application.persistentDataPath, SaveShift.FileName));
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
    }

    static void Shot(HudUI ui, GameDirector game, string label)
    {
        ui.Refresh();
        Save(game.player.cam, 1600, 720, Path.Combine(Environment.GetCommandLineArgs()[Array.IndexOf(Environment.GetCommandLineArgs(), "-previewDir") + 1], label + ".png"), false);
    }

    static void Call(object target, string method) => target.GetType().GetMethod(method, Any).Invoke(target, null);
    static void Set(object target, string property, object value) => target.GetType().GetProperty(property, Any).SetValue(target, value);
}

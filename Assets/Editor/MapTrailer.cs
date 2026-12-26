using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

/// <summary>
/// Films the shots of the trailer on the real map, with the real HUD, monsters and lights, picture by picture.
/// It never enters Play Mode. tools/make_trailer.py cuts the pictures and adds music and sound.
/// </summary>
public static partial class ArtStudio
{
    const int FilmRate = 24;

    /// <summary>Batch mode: -executeMethod ArtStudio.FilmTrailer -previewDir FOLDER [-filmStep 12 for a small, quick draft]</summary>
    public static void FilmTrailer()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var args = Environment.GetCommandLineArgs();
        string dir = args[Array.IndexOf(args, "-previewDir") + 1];
        int draft = Array.IndexOf(args, "-filmStep"), stepBy = draft < 0 ? 1 : int.Parse(args[draft + 1]);
        int width = stepBy > 1 ? 640 : 1280, height = width * 9 / 16;

        var game = OpenMap();
        var mission = game.mission;
        var player = game.player;
        var cam = player.cam;
        var ui = game.GetComponent<HudUI>();
        ui.game = game;
        ui.Build();
        const int uiLayer = 5;
        var glass = new GameObject("UI Camera").AddComponent<Camera>();
        glass.cullingMask = 1 << uiLayer;
        glass.clearFlags = CameraClearFlags.SolidColor;
        glass.nearClipPlane = 0.05f;
        glass.allowHDR = false;
        ui.Root.renderMode = RenderMode.ScreenSpaceCamera;
        ui.Root.worldCamera = glass;
        ui.Root.planeDistance = 0.1f;
        cam.cullingMask = ~(1 << uiLayer);
        cam.targetTexture = new RenderTexture(width, height, 24) { antiAliasing = 2 };
        glass.targetTexture = new RenderTexture(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        Color32[] onBlack = null, onWhite = null;
        int total = 0;

        Color32[] Grab(Camera from)
        {
            from.Render();
            RenderTexture.active = from.targetTexture;
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            return image.GetPixels32();
        }

        void Hud()
        {
            ui.Refresh();
            foreach (var t in ui.Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = uiLayer;
            Canvas.ForceUpdateCanvases();
            glass.backgroundColor = Color.black;
            onBlack = Grab(glass);
            glass.backgroundColor = Color.white;
            onWhite = Grab(glass);
        }

        // view returns the eye and the point it looks at.
        void Film(string label, float seconds, Func<float, (Vector3 eye, Vector3 look)> view, Action<float> act = null, bool torch = true)
        {
            string folder = Path.Combine(dir, label);
            if (Directory.Exists(folder)) foreach (string old in Directory.GetFiles(folder, "*.jpg")) File.Delete(old);
            Directory.CreateDirectory(folder);
            int frames = Mathf.RoundToInt(seconds * FilmRate);
            for (int i = 0; i < frames; i += stepBy)
            {
                float t = i / (float)FilmRate;
                act?.Invoke(t);
                bool scare = game.State == GameState.Jumpscare || game.State == GameState.Caught;
                if (!scare)
                {
                    var (eye, look) = view(t);
                    player.transform.SetPositionAndRotation(eye + Vector3.down * 1.65f, Quaternion.identity);
                    cam.transform.position = eye;
                    cam.transform.LookAt(look);
                    // The breath of the person who carries the camera
                    cam.transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t * 1.3f, 3f) - 0.5f) * 1.6f, (Mathf.PerlinNoise(t * 1.1f, 8f) - 0.5f) * 1.8f, (Mathf.PerlinNoise(t * 0.9f, 5f) - 0.5f) * 1.2f);
                    player.flashlight.enabled = torch;
                    Physics.SyncTransforms();
                    player.AdaptTorch(i == 0 ? 1f : 0.35f);
                    Run(player, "FindTarget");
                }
                mission.LightLamps();
                if (mission.State == TamanMission.Stage.Chase)
                {
                    // Editor time stands still, so the pulse of the alarm is set here.
                    float pulse = 0.35f + 0.65f * Mathf.Pow(Mathf.Sin(t * 3.4f), 2f);
                    for (int k = 0; k < mission.lamps.Length; k++)
                    {
                        var source = mission.Map.lights[k];
                        mission.lamps[k].intensity = source.power * TamanMission.LampPower * pulse * (source.pos.z > 33f ? 1.5f : 1f);
                    }
                }
                foreach (var jet in mission.steam) jet.Simulate(1f / FilmRate * stepBy, true, i == 0);
                if (i % 6 == 0 || stepBy > 1 || scare) Hud();
                if (total == 0) cam.Render(); // the first picture may use placeholder shaders
                var scene = Grab(cam);
                for (int p = 0; p < scene.Length; p++)
                {
                    float through = Mathf.Clamp01((onWhite[p].g - onBlack[p].g) / 255f);
                    if (through > 0.995f) continue;
                    scene[p] = new Color32(Over(onBlack[p].r, scene[p].r, through), Over(onBlack[p].g, scene[p].g, through), Over(onBlack[p].b, scene[p].b, through), 255);
                }
                image.SetPixels32(scene);
                File.WriteAllBytes(Path.Combine(folder, i.ToString("0000") + ".jpg"), image.EncodeToJPG(94));
                total++;
            }
            Debug.Log("ArtStudio trailer " + label + " " + total);
        }

        // Head bob of a walking or running person
        Vector3 Bob(float t, float pace, float size) => Vector3.up * Mathf.Abs(Mathf.Sin(t * pace)) * size;
        float Ease(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        foreach (var skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) skin.forceMatrixRecalculationPerRender = true;
        try
        {
            var stalker = mission.Stalker;
            var bubu = mission.Bubu;
            var hunter = mission.Ambusher;
            var limp = (MascotAnimator)typeof(BubuHunter).GetField("motion", Any).GetValue(bubu);
            stalker.gameObject.SetActive(false);
            game.shift.noiseLevel = 18f;

            Film("lobby", 5f, t =>
            {
                float k = t / 5f;
                return (Vector3.Lerp(new Vector3(-0.6f, 1.6f, 0.9f), new Vector3(-7.4f, 1.6f, 9.6f), k) + Bob(t, 5.4f, 0.045f), Vector3.Lerp(new Vector3(0.5f, 4.2f, 16f), new Vector3(-0.4f, 4.4f, 22.8f), Ease(t, 0.6f, 3.6f)));
            });

            // The dummy that comes closer while nobody looks
            stalker.gameObject.SetActive(true);
            stalker.Place(new Vector3(-10.4f, 0f, 14.6f), 140f);
            stalker.Pose(MimicHunter.Idle, 0f);
            game.Message("Patung petugas itu... jangan membelakanginya terlalu lama.");
            Film("dummy", 5.4f, t =>
            {
                Vector3 eye = new Vector3(-4.6f, 1.6f, 8.6f), dummy = new Vector3(-10.4f, 1.45f, 14.6f), away = new Vector3(6f, 1.6f, 12f), near = new Vector3(-6.7f, 1.6f, 10.7f);
                Vector3 look = t < 2.5f ? Vector3.Slerp(dummy - eye, away - eye, Ease(t, 1.4f, 2.3f)) : Vector3.Slerp(away - eye, near - eye, Ease(t, 2.9f, 3.5f));
                return (eye, eye + look);
            }, t =>
            {
                if (t < 2.5f) return;
                stalker.transform.SetPositionAndRotation(new Vector3(-6.7f, 0f, 10.7f), Quaternion.Euler(0f, 135f, 0f));
                stalker.Pose(MimicHunter.Idle, t < 4.4f ? 0f : 2.4f + Mathf.Min(t - 4.4f, 0.25f));
            });
            stalker.gameObject.SetActive(false);

            // Bubu in the storage hall
            game.Message("");
            game.shift.noiseLevel = 40f;
            Film("factory", 4.4f, t => (Vector3.Lerp(new Vector3(-21.5f, 1.6f, 12.2f), new Vector3(-28.6f, 1.6f, 11.4f), t / 4.4f) + Bob(t, 5.4f, 0.045f), new Vector3(-44f, 1.5f, 11.2f)), t =>
            {
                bubu.transform.SetPositionAndRotation(new Vector3(-40.5f + t * 1.1f, 0f, 11.3f), Quaternion.Euler(0f, 90f, 0f));
                limp.Pose(MascotAnimator.Walk, t);
                game.shift.noiseLevel = 40f + t * 11f;
            });
            game.shift.isBeingChased = true;
            game.shift.noiseLevel = 96f;
            Film("bubu_chase", 2.1f, t => (Vector3.Lerp(new Vector3(-28.6f, 1.6f, 11.4f), new Vector3(-26.4f, 1.6f, 11.7f), t / 2.1f) + Bob(t, 11f, 0.06f), new Vector3(-38f, 1.5f, 11.3f)), t =>
            {
                bubu.transform.position = new Vector3(Mathf.Lerp(-36f, -28.6f, t / 2.1f), 0f, 11.35f);
                limp.Pose(MascotAnimator.Run, t);
            });
            game.shift.isBeingChased = false;

            // The third lever
            foreach (var l in mission.items.Where(i => i.kind == MissionItem.Kind.Lever && i.index < 2)) l.Interact(game);
            mission.FinishMoves();
            game.Message("");
            game.shift.noiseLevel = 22f;
            var third = Item(mission, MissionItem.Kind.Lever, 2);
            hunter.Place(new Vector3(-51.6f, 0f, 37.6f), 0f);
            Film("lever", 3.6f, t =>
            {
                Vector3 eye = Vector3.Lerp(new Vector3(-50.6f, 1.6f, 42.4f), new Vector3(-50.1f, 1.6f, 44.4f), Ease(t, 0f, 1.2f));
                Vector3 back = new Vector3(-50.9f, 1.6f, 41.1f) - eye;
                // The turn goes over the free side of the room.
                Vector3 side = new Vector3(5f, 0f, 0.2f), front = third.transform.position - eye;
                Vector3 look = t < 2.7f ? Vector3.Slerp(front, side, Ease(t, 2.3f, 2.75f)) : Vector3.Slerp(side, back, Ease(t, 2.7f, 3.2f));
                return (eye, eye + look);
            }, t =>
            {
                if (t >= 2.4f) hunter.transform.SetPositionAndRotation(new Vector3(-50.9f, 0f, 41.1f), Quaternion.Euler(0f, 14f, 0f));
                if (t < 1.5f || mission.LeverCount == 3) return;
                third.Interact(game);
                mission.FinishMoves();
                hunter.Pose(MimicHunter.Idle, 0f);
            });
            Film("reveal", 2.7f, t => (Vector3.Lerp(new Vector3(-50.1f, 1.6f, 44.4f), new Vector3(-49.9f, 1.6f, 44.9f), t / 2.7f), new Vector3(-50.9f, 1.6f + 0.25f * Ease(t, 0.5f, 1.3f), 41.1f)), t =>
            {
                hunter.transform.SetPositionAndRotation(new Vector3(-50.9f, 0f, 41.1f), Quaternion.Euler(0f, 14f, 0f));
                hunter.Pose(MimicHunter.Reveal, Mathf.Min(t, 2.38f));
            });
            game.Message("");

            // The run through the tunnel
            hunter.gameObject.SetActive(false);
            Film("run", 2.9f, t =>
            {
                float x = -46.2f + t * 4.6f, near = Mathf.Clamp01(1f - Mathf.Abs(x + 40.5f) / 1.5f);
                return (new Vector3(x, 1.6f + Mathf.Sin(near * Mathf.PI / 2f) * 0.85f, 41.6f) + Bob(t, 11f, 0.07f), new Vector3(x + 5f, 1.35f, 41.6f));
            });
            hunter.gameObject.SetActive(true);
            Film("look_back", 1.7f, t => (new Vector3(-35.6f + t * 1.6f, 1.6f, 41.6f) + Bob(t, 11f, 0.07f), new Vector3(-42f, 1.55f, 41.6f)), t =>
            {
                hunter.transform.SetPositionAndRotation(new Vector3(Mathf.Lerp(-42.6f, -36.2f, t / 1.7f), 0f, 41.6f), Quaternion.Euler(0f, 90f, 0f));
                hunter.Pose(MimicHunter.Terror, t);
            });
            hunter.gameObject.SetActive(false);
            Film("gate", 2.5f, t =>
            {
                float z = 43.9f + t * 2.7f, down = Ease(z, 45.4f, 46.9f) * (1f - Ease(z, 49.2f, 50.2f));
                return (new Vector3(-31.6f, 1.6f - 0.68f * down, z) + Bob(t, 9f, 0.05f), new Vector3(-31.6f, Mathf.Lerp(1.35f, 0.85f, down), z + 4f));
            });
            Film("ramp", 2.1f, t =>
            {
                float Floor(float at) => Mathf.Clamp01((at + 24f) / 16f) * 5f;
                float x = -27.5f + t * 5.2f;
                return (new Vector3(x, 1.6f + Floor(x), 52.4f) + Bob(t, 11f, 0.07f), new Vector3(x + 5f, 1.5f + Floor(x + 5f), 52.4f));
            });

            // The emergency door
            hunter.gameObject.SetActive(true);
            Vector3 open = mission.controlDoor.position, shut = Vector3.zero;
            var button = Item(mission, MissionItem.Kind.DoorSwitch);
            Film("door", 2.7f, t => (new Vector3(-3.0f, 6.6f, 42.6f), new Vector3(-3.5f, 6.4f, 46.2f)), t =>
            {
                if (t < 1.2f)
                {
                    hunter.transform.SetPositionAndRotation(new Vector3(-3.6f, 5f, Mathf.Lerp(52f, 47.6f, t / 1.2f)), Quaternion.Euler(0f, 180f, 0f));
                    hunter.Pose(MimicHunter.Terror, t);
                    return;
                }
                if (mission.State == TamanMission.Stage.Chase)
                {
                    button.Interact(game);
                    mission.FinishMoves();
                    shut = mission.controlDoor.position;
                }
                mission.controlDoor.position = Vector3.Lerp(open, shut, (t - 1.2f) / 0.2f);
            });

            // Caught
            Set(mission, "State", TamanMission.Stage.Chase);
            var scare = game.GetComponent<JumpscareController>();
            player.Place(new Vector3(-35f, 0.05f, 41.7f), 270f);
            cam.transform.localPosition = Vector3.up * 1.65f;
            cam.transform.localRotation = Quaternion.identity;
            hunter.Place(new Vector3(-36.2f, 0f, 41.7f), 90f);
            Set(game, "State", GameState.Jumpscare);
            scare.Begin(hunter);
            float last = 0f;
            Film("caught", 3.8f, null, t =>
            {
                hunter.Advance(t - last);
                last = t;
                scare.Apply(t);
                if (t >= JumpscareController.Length) Set(game, "State", GameState.Caught);
            });
            Debug.Log("ArtStudio trailer done, " + total + " pictures");
        }
        finally
        {
            RenderTexture.active = null;
            TamanMission.ClearSave();
        }
    }
}

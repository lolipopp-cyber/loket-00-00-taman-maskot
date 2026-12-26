using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Films the raw pictures for the VHS tapes on the real map. tools/make_vhs.py turns them into the two videos.</summary>
public static partial class ArtStudio
{
    const int TapeRate = 8, TapeWidth = 640, TapeHeight = 360;

    /// <summary>Batch mode: -executeMethod ArtStudio.FilmTapes -previewDir FOLDER</summary>
    public static void FilmTapes()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var args = Environment.GetCommandLineArgs();
        string dir = args[Array.IndexOf(args, "-previewDir") + 1];
        var game = OpenMap();
        var mission = game.mission;
        var cam = game.player.cam;
        var torch = game.player.flashlight;
        var target = new RenderTexture(TapeWidth, TapeHeight, 24);
        var image = new Texture2D(TapeWidth, TapeHeight, TextureFormat.RGB24, false);
        cam.targetTexture = target;
        int total = 0;

        // One shot: the camera flies from A to B and looks from C to D.
        void Film(string label, float seconds, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float shake, bool light, Action<float> act = null)
        {
            string folder = Path.Combine(dir, label);
            Directory.CreateDirectory(folder);
            int frames = Mathf.RoundToInt(seconds * TapeRate);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)TapeRate, k = Mathf.SmoothStep(0f, 1f, i / (frames - 1f));
                Vector3 Hand(float speed, float seed) => new Vector3(Mathf.PerlinNoise(t * speed, seed) - 0.5f, Mathf.PerlinNoise(t * speed, seed + 5f) - 0.5f, Mathf.PerlinNoise(t * speed, seed + 9f) - 0.5f) * shake;
                Vector3 at = Vector3.Lerp(from, to, k) + Hand(1.4f, 2f) * 0.25f + Vector3.up * Mathf.Abs(Mathf.Sin(t * 5.2f)) * shake * 0.06f;
                cam.transform.position = at;
                cam.transform.LookAt(Vector3.Lerp(lookFrom, lookTo, k) + Hand(2.1f, 20f) * 1.6f);
                torch.enabled = light;
                mission.LightLamps();
                act?.Invoke(t);
                if (total == 0) cam.Render(); // the first frame may use placeholder shaders
                cam.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0f, 0f, TapeWidth, TapeHeight), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, i.ToString("000") + ".jpg"), image.EncodeToJPG(92));
                total++;
            }
        }

        foreach (var skin in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) skin.forceMatrixRecalculationPerRender = true;
        try
        {
            var mimic = mission.Stalker;
            mimic.gameObject.SetActive(false);
            // The guide for the night guard: slow security cameras
            Film("intro1", 5f, new Vector3(-12.9f, 8.2f, 7.4f), new Vector3(-12.9f, 8.2f, 7.4f), new Vector3(-3f, 1f, 18f), new Vector3(8f, 1f, 14f), 0f, false);
            Film("intro2", 5f, new Vector3(-21f, 6.6f, 1.5f), new Vector3(-21f, 6.6f, 1.5f), new Vector3(-34f, 0f, 14f), new Vector3(-30f, 0f, 22f), 0f, false);
            mimic.gameObject.SetActive(true);
            mimic.Place(new Vector3(-9f, 0f, 14.4f), 150f);
            Film("intro3", 5f, new Vector3(-6.2f, 2.5f, 9.6f), new Vector3(-6.6f, 2.4f, 10.4f), new Vector3(-9f, 1.35f, 14.4f), new Vector3(-9f, 1.5f, 14.4f), 0f, true, t => mimic.Pose(MimicHunter.Idle, t < 3.6f ? 0f : 2.65f));
            mimic.gameObject.SetActive(false);
            Film("intro4", 4f, new Vector3(-14.2f, 2.4f, 24.6f), new Vector3(-14.5f, 2.2f, 24.2f), new Vector3(-17.6f, 1.0f, 21.5f), new Vector3(-17.6f, 1.2f, 21.5f), 0f, false);

            // The secret tape: somebody runs through the storage hall with a camera
            Film("tape1", 5f, new Vector3(-22f, 1.6f, 11.6f), new Vector3(-31f, 1.6f, 11.4f), new Vector3(-34f, 1.4f, 11.2f), new Vector3(-44f, 1.3f, 11.2f), 0.7f, true);
            mimic.gameObject.SetActive(true);
            mimic.Place(new Vector3(-41f, 0f, 11.3f), 90f);
            Film("tape2", 4f, new Vector3(-31f, 1.6f, 11.4f), new Vector3(-32.4f, 1.6f, 11.3f), new Vector3(-41f, 1.4f, 11.3f), new Vector3(-41f, 1.5f, 11.3f), 0.5f, true, _ => mimic.Pose(MimicHunter.Idle, 0f));
            mimic.Place(new Vector3(-36.4f, 0f, 11.3f), 90f);
            Film("tape3", 3f, new Vector3(-32.6f, 1.6f, 11.3f), new Vector3(-32.4f, 1.6f, 11.3f), new Vector3(-36.4f, 1.5f, 11.3f), new Vector3(-36.4f, 1.6f, 11.3f), 0.6f, true, _ => mimic.Pose(MimicHunter.Idle, 2.65f));
            Film("tape4", 2.4f, new Vector3(-32.4f, 1.6f, 11.3f), new Vector3(-31.8f, 1.55f, 11.3f), new Vector3(-36.4f, 1.6f, 11.3f), new Vector3(-36.4f, 2.0f, 11.3f), 1.1f, true, t => mimic.Pose(MimicHunter.Reveal, t));
            Film("tape5", 1.4f, new Vector3(-31.8f, 1.6f, 11.3f), new Vector3(-31.2f, 1.4f, 11.4f), new Vector3(-36f, 1.9f, 11.3f), new Vector3(-33f, 1.8f, 11.3f), 1.8f, true, t =>
            {
                mimic.transform.position = new Vector3(Mathf.Lerp(-36.4f, -32.2f, t / 1.3f), 0f, 11.3f);
                mimic.Pose(MimicHunter.Terror, t % 0.6f);
            });
            Debug.Log("ArtStudio filmed " + total + " pictures");
        }
        finally
        {
            RenderTexture.active = null;
            cam.targetTexture = null;
            TamanMission.ClearSave();
        }
    }
}

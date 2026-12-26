using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Films the raw pictures for the six VHS tapes on the real map. Every shot is as long as its spoken line. tools/make_vhs.py turns them into videos.</summary>
public static partial class ArtStudio
{
    const int TapeRate = 8, TapeWidth = 640, TapeHeight = 360; // a VHS tape holds even less

    /// <summary>Batch mode: -executeMethod ArtStudio.FilmTapes -previewDir FOLDER [-only PREFIX]</summary>
    public static void FilmTapes()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var args = Environment.GetCommandLineArgs();
        string dir = args[Array.IndexOf(args, "-previewDir") + 1];
        int only = Array.IndexOf(args, "-only");
        string prefix = only < 0 ? "" : args[only + 1];
        var game = OpenMap();
        var mission = game.mission;
        var cam = game.player.cam;
        var torch = game.player.flashlight;
        var target = new RenderTexture(TapeWidth, TapeHeight, 24);
        var image = new Texture2D(TapeWidth, TapeHeight, TextureFormat.RGB24, false);
        cam.targetTexture = target;
        int total = 0;

        // One shot: the camera flies from A to B and looks from C to D.
        void Film(string label, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float shake, bool light, Action<float> act = null)
        {
            if (!label.StartsWith(prefix)) return;
            float seconds = game.voice.Line(label).seconds + 0.8f;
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
            void Scene(int step)
            {
                mission.JumpTo(step);
                foreach (var h in new MapHunter[] { mission.Bubu, mission.Stalker, mission.Ambusher, mission.Crawler, mission.Warden, mission.Prototype }) h.gameObject.SetActive(false);
            }
            void Star(MapHunter who, Vector3 at, float yaw)
            {
                who.gameObject.SetActive(true);
                who.Place(at, yaw);
            }
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

            // Chapter 1: the guide for the night clerk, slow security cameras
            Scene(1);
            Film("tape1_a", V(-12.9f, 8.2f, 7.4f), V(-12.9f, 8.2f, 7.4f), V(-3f, 1f, 18f), V(8f, 1f, 14f), 0f, false);
            Star(mission.Bubu, V(-2.2f, 0f, 6.4f), 170f);
            Film("tape1_b", V(-0.4f, 2.5f, 2.4f), V(-0.6f, 2.3f, 3.0f), V(-2.2f, 1.2f, 6.4f), V(-2.2f, 1.4f, 6.4f), 0f, true, t => mission.Bubu.Pose(MascotAnimator.Idle, t % 4f));
            mission.Bubu.gameObject.SetActive(false);
            var mimic = mission.Stalker;
            Star(mimic, V(-9f, 0f, 14.4f), 150f);
            Film("tape1_c", V(-6.2f, 2.5f, 9.6f), V(-6.6f, 2.4f, 10.4f), V(-9f, 1.35f, 14.4f), V(-9f, 1.5f, 14.4f), 0f, true, t => mimic.Pose(MascotAnimator.Idle, t < 4f ? 0f : 2.65f));
            mimic.gameObject.SetActive(false);
            Film("tape1_d", V(-13.4f, 2.1f, 19.9f), V(-14.6f, 1.8f, 20.7f), V(-17.75f, 1.0f, 21.5f), V(-17.75f, 1.1f, 21.5f), 0f, true);

            // Chapter 2: a worker with a camera
            Scene(3);
            Film("tape2_a", V(-21f, 6.6f, 1.5f), V(-21f, 6.6f, 1.5f), V(-34f, 0f, 14f), V(-30f, 0f, 22f), 0f, false);
            Film("tape2_b", V(-22.5f, 1.7f, 25.8f), V(-28f, 1.7f, 25.8f), V(-42f, 1.4f, 27.6f), V(-46f, 1.4f, 27.6f), 0.3f, true);
            Star(mimic, V(-36.4f, 0f, 11.3f), 90f);
            Film("tape2_c", V(-30.5f, 1.6f, 11.4f), V(-32.6f, 1.6f, 11.3f), V(-36.4f, 1.4f, 11.3f), V(-36.4f, 1.6f, 11.3f), 0.4f, true, t => mimic.Pose(MascotAnimator.Idle, t < 4f ? 0f : 2.65f));

            // The secret tape: somebody runs through the storage hall
            mimic.gameObject.SetActive(false);
            Film("secret_a", V(-22f, 1.6f, 11.6f), V(-31f, 1.6f, 11.4f), V(-34f, 1.4f, 11.2f), V(-44f, 1.3f, 11.2f), 0.7f, true);
            Star(mimic, V(-41f, 0f, 11.3f), 90f);
            Film("secret_b", V(-31f, 1.6f, 11.4f), V(-32.4f, 1.6f, 11.3f), V(-41f, 1.4f, 11.3f), V(-41f, 1.5f, 11.3f), 0.5f, true, _ => mimic.Pose(MascotAnimator.Idle, 0f));
            mimic.Place(V(-36.4f, 0f, 11.3f), 90f);
            Film("secret_c", V(-32.6f, 1.6f, 11.3f), V(-32.4f, 1.6f, 11.3f), V(-36.4f, 1.5f, 11.3f), V(-36.4f, 1.6f, 11.3f), 0.6f, true, _ => mimic.Pose(MascotAnimator.Idle, 2.65f));
            Film("secret_d", V(-32.4f, 1.6f, 11.3f), V(-31.4f, 1.5f, 11.4f), V(-36.4f, 1.6f, 11.3f), V(-34f, 1.9f, 11.3f), 1.1f, true, t =>
            {
                if (t < 2.2f) { mimic.Pose(MascotAnimator.Reveal, Mathf.Min(t, 1.9f)); return; }
                mimic.transform.position = V(Mathf.Lerp(-36.4f, -33.3f, (t - 2.2f) / 1.6f), 0f, 11.3f);
                mimic.Pose(MascotAnimator.Run, (t - 2.2f) % 0.6f);
            });

            // Chapter 3: the last inspection of the labs
            Scene(8);
            Film("tape3_a", V(-42f, -6.2f, 80.4f), V(-43f, -6.2f, 82f), V(-55f, -6.3f, 92f), V(-50f, -6.3f, 96f), 0.2f, true);
            Film("tape3_b", V(-39f, -6.2f, 80.2f), V(-37.6f, -6.2f, 82f), V(-29f, -6.4f, 92f), V(-32f, -6.4f, 96f), 0.3f, true);
            Star(mission.Crawler, V(-48f, -8f, 91f), 180f);
            Film("tape3_c", V(-48f, -6.4f, 82.4f), V(-48f, -6.4f, 83.4f), V(-48f, -7.2f, 91f), V(-48f, -7.2f, 87f), 0.4f, true, t =>
            {
                mission.Crawler.transform.position = V(-48f, -8f, Mathf.Lerp(91f, 86.2f, Mathf.Clamp01((t - 2f) / 2.5f)));
                mission.Crawler.Pose(t < 2f ? MascotAnimator.Idle : MascotAnimator.Walk, t % 1.2f);
            });

            // Chapter 4: the private camera of the Director
            Scene(13);
            Star(mission.Warden, V(14f, 5f, 58.2f), 270f);
            Film("tape4_a", V(8.4f, 7.4f, 57.6f), V(9.6f, 7f, 57.8f), V(14f, 6.2f, 58.2f), V(14f, 6.5f, 58.2f), 0f, true, t => mission.Warden.Pose(MascotAnimator.Idle, t % 4f));
            mission.Warden.gameObject.SetActive(false);
            Film("tape4_b", V(9.8f, 6.6f, 60.6f), V(9.8f, 6.6f, 62f), V(9.9f, 6.6f, 69.5f), V(9.9f, 6.6f, 69.5f), 0.15f, true);
            Film("tape4_c", V(-3.6f, 6.7f, 44.2f), V(-2.6f, 6.7f, 43.2f), V(4f, 6.6f, 34f), V(8f, 6.6f, 36f), 0.15f, true);

            // Chapter 5: the oldest tape
            Scene(16);
            Film("tape5_a", V(26.4f, 6.7f, 40f), V(28f, 6.7f, 40f), V(44f, 9f, 40f), V(44f, 10f, 44f), 0f, true);
            Star(mission.Prototype, V(33f, 5f, 40f), 270f);
            Film("tape5_b", V(27.4f, 6.7f, 40f), V(28.4f, 6.7f, 40f), V(33f, 7.2f, 40f), V(33f, 7.5f, 40f), 0.2f, true, t => mission.Prototype.Pose(t < 2.5f ? MascotAnimator.Idle : MascotAnimator.Reveal, t < 2.5f ? t : Mathf.Min(t - 2.5f, 1.9f)));
            mission.Prototype.gameObject.SetActive(false);
            Film("tape5_c", V(44f, 6.7f, 54.6f), V(44f, 6.7f, 56f), V(44f, 6.3f, 58.9f), V(44f, 6.5f, 58.9f), 0.2f, true);
            Debug.Log("ArtStudio filmed " + total + " pictures");
        }
        finally
        {
            RenderTexture.active = null;
            cam.targetTexture = null;
            SaveSystem.Delete();
        }
    }
}

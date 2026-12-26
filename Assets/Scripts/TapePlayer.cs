using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

/// <summary>Plays the VHS files from StreamingAssets, over the whole screen or on the television in the lobby.</summary>
public class TapePlayer : MonoBehaviour
{
    // A phone without the right decoder must not hang on a black screen.
    const float PrepareLimit = 6f;

    public Renderer television;
    public RenderTexture Picture { get; private set; }
    /// <summary>The picture covers the screen.</summary>
    public bool Full { get; private set; }
    public bool Running { get; private set; }
    /// <summary>The decoder delivers pictures.</summary>
    public bool Showing => player != null && player.isPlaying && player.frame > 0;

    VideoPlayer player;
    Action done;
    float startedAt;

    void Setup()
    {
        if (player != null) return;
        Picture = new RenderTexture(1920, 1080, 0) { name = "VHS" };
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.Url;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = Picture;
        player.aspectRatio = VideoAspectRatio.Stretch;
        var speaker = gameObject.AddComponent<AudioSource>();
        speaker.volume = 0.9f;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
        player.SetTargetAudioSource(0, speaker);
        player.loopPointReached += _ => Stop();
        player.errorReceived += (_, text) =>
        {
            Debug.LogWarning("Video: " + text);
            Stop();
        };
    }

    public TapePlayer PlayFull(string file, Action finished) => Play(file, true, finished);
    public TapePlayer PlayOnTelevision(string file, Action finished) => Play(file, false, finished);

    TapePlayer Play(string file, bool full, Action finished)
    {
        Setup();
        Full = full;
        done = finished;
        Running = true;
        startedAt = Time.unscaledTime;
        RenderTexture.active = Picture;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = null;
        if (!full) ShowOnTelevision(Picture);
        // On Android this is an address inside the APK, so Path.Combine would break it.
        player.url = Application.streamingAssetsPath + "/" + file;
        player.Play();
        return this;
    }

    /// <summary>The screen glows by its own picture.</summary>
    public void ShowOnTelevision(Texture picture)
    {
        var glass = television.material;
        glass.SetTexture("_BaseMap", picture);
        glass.SetTexture("_EmissionMap", picture);
        glass.SetColor("_EmissionColor", Color.white * 1.6f);
    }

    void Update()
    {
        if (Running && !player.isPrepared && Time.unscaledTime - startedAt > PrepareLimit) Stop();
    }

    /// <summary>Also skips the tape.</summary>
    public void Stop()
    {
        if (!Running) return;
        Running = false;
        player.Stop();
        done?.Invoke();
    }

    void OnDestroy()
    {
        if (Picture != null) Picture.Release();
    }
}

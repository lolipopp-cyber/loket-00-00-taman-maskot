using UnityEngine;

/// <summary>Holds every clip from Assets/Audio, plays effects by name and fades between the music tracks.</summary>
public class AudioBank : MonoBehaviour
{
    static readonly string[] Tracks = { "music_menu", "music_game", "music_chase" };

    public AudioClip[] clips;
    [HideInInspector] public float musicVolume = 0.8f;

    AudioSource oneShot, hum, radio;
    AudioSource[] music;
    string playing = "";

    void Awake()
    {
        musicVolume = PlayerPrefs.GetFloat("music", 0.8f);
        oneShot = gameObject.AddComponent<AudioSource>();
        hum = Loop("hum", 0.15f);
        radio = Loop("static", 0f);
        music = new AudioSource[Tracks.Length];
        for (int i = 0; i < Tracks.Length; i++) music[i] = Loop(Tracks[i], 0f);
    }

    AudioSource Loop(string clip, float volume)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = Find(clip);
        source.loop = true;
        source.playOnAwake = false;
        source.volume = volume;
        if (volume > 0f) source.Play();
        return source;
    }

    public AudioClip Find(string clipName)
    {
        foreach (var c in clips) if (c != null && c.name == clipName) return c;
        Debug.LogError("Audio tidak ditemukan: " + clipName);
        return null;
    }

    public void Play(string clip, float volume = 1f, float pitch = 1f)
    {
        oneShot.pitch = pitch;
        oneShot.PlayOneShot(Find(clip), volume);
    }

    public void PlayAt(string clip, Vector3 position, float volume = 1f) =>
        AudioSource.PlayClipAtPoint(Find(clip), position, volume);

    /// <summary>An empty name fades to silence.</summary>
    public void SetMusic(string track) => playing = track;

    public void SetRadio(float volume)
    {
        radio.volume = volume;
        if (volume > 0f && !radio.isPlaying) radio.Play();
        else if (volume <= 0f && radio.isPlaying) radio.Stop();
    }

    void Update()
    {
        for (int i = 0; i < music.Length; i++)
        {
            bool on = Tracks[i] == playing;
            // The chase track cuts in fast and leaves slowly.
            float speed = on && Tracks[i] == "music_chase" ? 3f : 0.6f;
            var source = music[i];
            source.volume = Mathf.MoveTowards(source.volume, on ? musicVolume : 0f, speed * Time.unscaledDeltaTime);
            if (on && !source.isPlaying) source.Play();
            else if (!on && source.volume <= 0f && source.isPlaying) source.Stop();
        }
        hum.volume = playing == "music_game" ? 0.32f : 0.12f;
    }
}

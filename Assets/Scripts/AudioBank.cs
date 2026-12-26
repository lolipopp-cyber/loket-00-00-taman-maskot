using UnityEngine;

/// <summary>Holds the clips from Assets/Audio/SFX and plays them by file name.</summary>
public class AudioBank : MonoBehaviour
{
    public AudioClip[] clips;
    AudioSource oneShot, ambience, chase, radio;

    void Awake()
    {
        oneShot = gameObject.AddComponent<AudioSource>();
        ambience = Loop("hum", 0.35f);
        chase = Loop("chase", 0f);
        radio = Loop("static", 0f);
    }

    AudioSource Loop(string clip, float volume)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = Find(clip);
        source.loop = true;
        source.volume = volume;
        source.Play();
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

    public void SetChase(bool on) => chase.volume = Mathf.MoveTowards(chase.volume, on ? 0.7f : 0f, Time.deltaTime);
    public void SetRadio(float volume) => radio.volume = volume;
}

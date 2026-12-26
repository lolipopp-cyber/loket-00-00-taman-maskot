using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VoiceLine
{
    public string id, speaker, text;
    public float seconds;
}

[Serializable]
public class VoiceScript
{
    public VoiceLine[] lines;
}

/// <summary>
/// Plays the Director and the monsters, one voice at a time, and gives the subtitle to the HUD.
/// The lines come from Assets/Data/voice.json (tools/make_voice.py).
/// </summary>
public class VoiceDirector : MonoBehaviour
{
    /// <summary>A pause after each line, so that the voices never become noise.</summary>
    const float Gap = 1.2f, CueRest = 14f;

    public GameDirector game;
    public TextAsset script;

    public VoiceLine Current { get; private set; }
    /// <summary>The words that belong to the part of the line that is heard now.</summary>
    public string Subtitle { get; private set; } = "";

    readonly Dictionary<string, VoiceLine> lines = new Dictionary<string, VoiceLine>();
    readonly Dictionary<string, float> rested = new Dictionary<string, float>();
    readonly Dictionary<string, string> lastPick = new Dictionary<string, string>();
    readonly Queue<VoiceLine> waiting = new Queue<VoiceLine>();
    AudioSource source;
    string[] parts;
    float startedAt, quietUntil;

    void Awake() => Load();

    /// <summary>The editor calls this without Play Mode.</summary>
    public void Load()
    {
        if (lines.Count > 0) return;
        foreach (var line in JsonUtility.FromJson<VoiceScript>(script.text).lines) lines[line.id] = line;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.volume = PlayerPrefs.GetFloat("voice", 1f);
    }

    public float Volume
    {
        get => source.volume;
        set { source.volume = value; PlayerPrefs.SetFloat("voice", value); }
    }

    public VoiceLine Line(string id) => lines.TryGetValue(id, out var line) ? line : null;

    /// <summary>A line of the story. It waits for the line before it.</summary>
    public void Say(string id)
    {
        var line = Line(id);
        if (line == null) { Debug.LogError("No voice line " + id); return; }
        waiting.Enqueue(line);
    }

    /// <summary>A reaction, for example Cue("bubu", "hide"). It is dropped when somebody speaks. An urgent one cuts in.</summary>
    public void Cue(string speaker, string cue, bool urgent = false)
    {
        string key = speaker + "_" + cue;
        if (rested.TryGetValue(key, out float until) && Time.time < until) return;
        bool busy = Current != null || waiting.Count > 0 || Time.time < quietUntil;
        if (busy && !urgent) return;
        var line = Pick(key);
        if (line == null) return;
        rested[key] = Time.time + CueRest;
        if (urgent && waiting.Count == 0) Play(line);
        else if (!busy) Play(line);
    }

    /// <summary>A random line, never the same one twice in a row.</summary>
    public VoiceLine Pick(string key)
    {
        var found = new List<VoiceLine>();
        lastPick.TryGetValue(key, out string last);
        for (int i = 1; lines.TryGetValue(key + i, out var line); i++) if (line.id != last) found.Add(line);
        if (found.Count == 0) return last != null ? lines[last] : null;
        var pick = found[UnityEngine.Random.Range(0, found.Count)];
        lastPick[key] = pick.id;
        return pick;
    }

    /// <summary>Stops everything and speaks at once, for the capture.</summary>
    public VoiceLine Interrupt(string key)
    {
        waiting.Clear();
        var line = Pick(key);
        if (line != null) Play(line);
        return line;
    }

    public void Silence()
    {
        waiting.Clear();
        Current = null;
        Subtitle = "";
        if (source != null) source.Stop();
    }

    void Play(VoiceLine line)
    {
        Current = line;
        startedAt = Time.time;
        parts = Split(line.text);
        source.Stop();
        source.clip = game.sound.Find(line.id);
        source.Play();
    }

    /// <summary>Long lines become short subtitles, cut after a sentence.</summary>
    public static string[] Split(string text)
    {
        var result = new List<string>();
        string part = "";
        foreach (string sentence in System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.?!])\s+"))
        {
            if (part != "" && part.Length + sentence.Length > 84) { result.Add(part); part = ""; }
            part = part == "" ? sentence : part + " " + sentence;
        }
        if (part != "") result.Add(part);
        return result.ToArray();
    }

    /// <summary>The part of the text at this moment. Longer parts stay longer.</summary>
    public static string At(string[] parts, float progress)
    {
        float total = 0f, sum = 0f;
        foreach (string p in parts) total += p.Length + 8;
        foreach (string p in parts)
        {
            sum += p.Length + 8;
            if (progress * total < sum) return p;
        }
        return parts[parts.Length - 1];
    }

    void Update()
    {
        // The world stands still, and so does the voice.
        if (game.State == GameState.Paused || game.State == GameState.Video) { source.Pause(); startedAt += Time.deltaTime; return; }
        source.UnPause();
        if (Current != null)
        {
            // The echo at the end of a clip needs no words.
            float speech = Mathf.Max(1f, Current.seconds - 1.4f), age = Time.time - startedAt;
            Subtitle = At(parts, Mathf.Clamp01(age / speech));
            if (age < Current.seconds) return;
            Current = null;
            Subtitle = "";
            quietUntil = Time.time + Gap;
        }
        if (waiting.Count > 0 && Time.time > quietUntil) Play(waiting.Dequeue());
    }
}

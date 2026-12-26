using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>The endless campaign: 1,095 night shifts.</summary>
[Serializable]
public class SaveData
{
    public int shift = 1;
    public int runSeed;
    public bool speedrun;
    public int caps;   // bit per season, 12 total
    public int tapes;  // bit per layer, 7 total
    public bool trueEnding;

    public int CapCount => Count(caps);
    public int TapeCount => Count(tapes);
    public bool HasAll => CapCount == 12 && TapeCount == 7;

    static int Count(int mask)
    {
        int n = 0;
        for (; mask != 0; mask &= mask - 1) n++;
        return n;
    }

    /// <summary>The Prototype eats one random collected item. Returns its name, or null.</summary>
    public string EatRandomItem(System.Random rng)
    {
        int total = CapCount + TapeCount;
        if (total == 0) return null;
        int pick = rng.Next(total);
        for (int i = 0; i < 12; i++)
            if ((caps & (1 << i)) != 0 && pick-- == 0) { caps &= ~(1 << i); return "Season Seal " + (i + 1); }
        for (int i = 0; i < 7; i++)
            if ((tapes & (1 << i)) != 0 && pick-- == 0) { tapes &= ~(1 << i); return "Broken Tape " + (i + 1); }
        return null;
    }
}

/// <summary>The five chapters on the big map.</summary>
[Serializable]
public class StoryData
{
    /// <summary>Index into StoryPlan.Steps. The steps before it are done.</summary>
    public int step;
    /// <summary>Bits of the parts that are done in a step with several parts.</summary>
    public int parts;
    /// <summary>One bit per chapter whose tape was shown.</summary>
    public int tapesSeen;
    public bool secretTape, finished;

    public bool Started => step > 0 || parts != 0 || tapesSeen != 0;
}

[Serializable]
public class ProgressFile
{
    public int version = 3;
    public bool hasCampaign;
    public SaveData campaign = new SaveData();
    public StoryData story = new StoryData();
    /// <summary>Weeks whose secret file was found. They stay after a new game.</summary>
    public List<int> archives = new List<int>();
}

/// <summary>All progress is one JSON file in Application.persistentDataPath.</summary>
public static class SaveSystem
{
    /// <summary>Tests use another name, so they never touch the player's file.</summary>
    public static string FileName = "midnight-booth.json";

    static ProgressFile file;
    static string loadedName;

    public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    public static ProgressFile Current
    {
        get
        {
            if (file != null && loadedName == FileName) return file;
            loadedName = FileName;
            return file = Load();
        }
    }

    public static StoryData Story => Current.story;
    public static bool HasCampaign => Current.hasCampaign;

    /// <summary>Written to a second file first. A crash in the middle never destroys the old progress.</summary>
    public static void Write()
    {
        string path = FilePath, next = path + ".new";
        try
        {
            File.WriteAllText(next, JsonUtility.ToJson(Current, true));
            if (File.Exists(path)) File.Replace(next, path, path + ".bak");
            else File.Move(next, path);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning("The progress was not saved: " + e.Message);
        }
    }

    static ProgressFile Load() => Read(FilePath) ?? Read(FilePath + ".bak") ?? new ProgressFile();

    static ProgressFile Read(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var data = JsonUtility.FromJson<ProgressFile>(File.ReadAllText(path));
            if (data == null) return null;
            data.campaign.shift = Mathf.Clamp(data.campaign.shift, 1, ShiftData.LastShift);
            data.story.step = Mathf.Clamp(data.story.step, 0, StoryPlan.Steps.Length - 1);
            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning("The save file " + path + " is not readable: " + e.Message);
            return null;
        }
    }

    /// <summary>Reads the file again, for tests.</summary>
    public static void Reload() => file = null;

    public static void WriteCampaign(SaveData data)
    {
        Current.campaign = data;
        Current.hasCampaign = true;
        Write();
    }

    public static void ResetStory()
    {
        Current.story = new StoryData();
        Write();
    }

    /// <summary>Returns false when the file was already known.</summary>
    public static bool AddArchive(int week)
    {
        if (Current.archives.Contains(week)) return false;
        Current.archives.Add(week);
        Current.archives.Sort();
        Write();
        return true;
    }

    public static void Delete()
    {
        foreach (string end in new[] { "", ".bak", ".new" }) if (File.Exists(FilePath + end)) File.Delete(FilePath + end);
        file = null;
    }
}

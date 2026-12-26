using System;
using System.IO;
using UnityEngine;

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

    /// <summary>Raja Maskot Kosong eats one random collected item. Returns its name, or null.</summary>
    public string EatRandomItem(System.Random rng)
    {
        int total = CapCount + TapeCount;
        if (total == 0) return null;
        int pick = rng.Next(total);
        for (int i = 0; i < 12; i++)
            if ((caps & (1 << i)) != 0 && pick-- == 0) { caps &= ~(1 << i); return "Cap Musim " + (i + 1); }
        for (int i = 0; i < 7; i++)
            if ((tapes & (1 << i)) != 0 && pick-- == 0) { tapes &= ~(1 << i); return "Pita Rusak " + (i + 1); }
        return null;
    }
}

/// <summary>The progress is one JSON text in PlayerPrefs. Saves from before v1.3.0 were a file and are still read.</summary>
public static class SaveShift
{
    public static string Key = "save";
    static string OldFile => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool Exists => PlayerPrefs.HasKey(Key) || (Key == "save" && File.Exists(OldFile));

    public static void Write(SaveData data)
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
        PlayerPrefs.Save(); // at once, because a phone may stop the game at any moment
    }

    public static void Delete()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }

    public static SaveData Read()
    {
        try
        {
            var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetString(Key) : File.ReadAllText(OldFile));
            if (data == null) return null;
            data.shift = Mathf.Clamp(data.shift, 1, ShiftData.LastShift);
            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Save tidak terbaca: " + e.Message);
            return null;
        }
    }
}

using System;
using UnityEngine;

[Serializable]
public class LayerInfo
{
    public string name, monster, puzzle, wall, light, intro;
    public int size, terminals;
    public float chaseSpeed;
}

[Serializable]
public class Riddle
{
    public string question;
    public string[] options;
    public int correct;
}

/// <summary>Episodic data. A shift is layer data plus a seed, never its own scene.</summary>
[Serializable]
public class ShiftData
{
    public const int LastShift = 365;
    public const int SpeedrunStep = 26;

    public LayerInfo[] layers;
    public Riddle[] riddles;

    public static ShiftData Parse(string json) => JsonUtility.FromJson<ShiftData>(json);

    public static int LayerIndex(int shift) => (shift - 1) * 7 / LastShift;
    public static int SeasonIndex(int shift) => (shift - 1) * 12 / LastShift;
    public static int ShiftSeed(int runSeed, int shift) => unchecked(runSeed * 486187739 + shift * 7919);
    public static int NextShift(int shift, bool speedrun) => Mathf.Min(LastShift, shift + (speedrun ? SpeedrunStep : 1));

    /// <summary>GDD: a wrong answer in the schedule graveyard costs one season.</summary>
    public static int SeasonBack(int shift) => Mathf.Max(1, shift - (LastShift / 12));

    /// <summary>Four digits from 1 to 5, played as beeps during shift 1.</summary>
    public static string VoiceCode(int runSeed)
    {
        var rng = new System.Random(runSeed ^ 0x00FF00);
        string code = "";
        for (int i = 0; i < 4; i++) code += rng.Next(1, 6);
        return code;
    }
}

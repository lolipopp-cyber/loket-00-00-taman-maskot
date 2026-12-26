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
    public const int LastShift = 1095;
    public const int SpeedrunStep = 78;

    public LayerInfo[] layers;
    /// <summary>The second night has its own area with the fuse puzzle.</summary>
    public LayerInfo nightTwo;
    public Riddle[] riddles;

    public static ShiftData Parse(string json) => JsonUtility.FromJson<ShiftData>(json);

    /// <summary>
    /// The difficulty of one shift. Inside a layer the maze grows, terminals are added and the monster becomes faster.
    /// It always stays slower than a sprint.
    /// </summary>
    public LayerInfo Scaled(int shift)
    {
        int index = LayerIndex(shift);
        float first = index * LastShift / 7f, inLayer = Mathf.Clamp01((shift - 1 - first) / (LastShift / 7f)), all = (shift - 1) / (LastShift - 1f);
        var source = layers[index];
        bool ring = source.puzzle == "lever";
        return new LayerInfo
        {
            name = source.name, monster = source.monster, puzzle = source.puzzle, wall = source.wall, light = source.light, intro = source.intro,
            size = source.size + (ring ? 0 : Mathf.FloorToInt(inLayer * 1.99f)),
            terminals = source.terminals + (ring ? 0 : Mathf.FloorToInt(inLayer * 2.99f)),
            chaseSpeed = Mathf.Min(5.1f, source.chaseSpeed + 0.25f * inLayer + 0.2f * all)
        };
    }

    /// <summary>The week whose secret file lies in this shift, or 0. The last week is short.</summary>
    public static int ArchiveWeek(int shift) => shift % 7 == 0 ? shift / 7 : shift == LastShift ? Weeks : 0;
    public const int Weeks = (LastShift + 6) / 7;

    public static int LayerIndex(int shift) => (shift - 1) * 7 / LastShift;
    public static int SeasonIndex(int shift) => (shift - 1) * 12 / LastShift;
    public static int ShiftSeed(int runSeed, int shift) => unchecked(runSeed * 486187739 + shift * 7919);
    public static int NextShift(int shift, bool speedrun) => Mathf.Min(LastShift, shift + (speedrun ? SpeedrunStep : 1));

    /// <summary>1 for the first night that is played. A speedrun skips shifts, so its second night is shift 79.</summary>
    public static int NightNumber(int shift, bool speedrun) => speedrun ? (shift - 1) / SpeedrunStep + 1 : shift;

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

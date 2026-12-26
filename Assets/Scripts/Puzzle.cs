using System;
using System.Globalization;

/// <summary>One generated question and its answer. Has no UI or scene code.</summary>
public class Puzzle
{
    static readonly string[] MixedKinds = { "clock", "tape", "mirror", "radio" };

    public string kind;
    public string text;
    public string answer;
    public string[] options;

    public static Puzzle Create(string kind, int seed, ShiftData data)
    {
        var rng = new Random(seed);
        if (kind == "mixed") kind = MixedKinds[rng.Next(MixedKinds.Length)];
        var p = new Puzzle { kind = kind };
        switch (kind)
        {
            case "clock":
                int step = rng.Next(3, 10), ticket = rng.Next(2, 7);
                int minutes = 24 * 60 - step * ticket;
                p.text = "The booth clock shows 00:00. It runs BACKWARDS, " + step + " minutes for every ticket.\n" +
                         "You hold ticket number " + ticket + ". Type the time on your ticket (HHMM).";
                p.answer = (minutes / 60).ToString("00") + (minutes % 60).ToString("00");
                break;
            case "tape":
                p.text = "The tape plays 5 notes. Remember the order, then type the numbers.";
                for (int i = 0; i < 5; i++) p.answer += rng.Next(1, 5);
                break;
            case "mirror":
                p.text = "This code is seen in a mirror of water. Type the REAL number.";
                p.answer = rng.Next(10000, 100000).ToString();
                break;
            case "lever":
                p.text = "";
                p.answer = "pull";
                break;
            case "radio":
                p.text = "Turn the frequency until the static is gone, then lock it.";
                p.answer = (rng.Next(885, 1076) / 10f).ToString("0.0", CultureInfo.InvariantCulture);
                break;
            case "riddle":
                var r = data.riddles[rng.Next(data.riddles.Length)];
                p.text = r.question;
                p.options = r.options;
                p.answer = r.correct.ToString();
                break;
            default:
                throw new ArgumentException("Unknown puzzle: " + kind);
        }
        return p;
    }

    public bool Check(string input)
    {
        if (kind != "radio") return input == answer;
        return float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && RadioError(f) < 0.15f;
    }

    public float RadioError(float frequency) =>
        Math.Abs(frequency - float.Parse(answer, CultureInfo.InvariantCulture));
}

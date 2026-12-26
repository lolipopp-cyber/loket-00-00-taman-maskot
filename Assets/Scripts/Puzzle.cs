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
                p.text = "Jam loket menunjuk 00:00 dan berjalan MUNDUR " + step + " menit untuk setiap karcis.\n" +
                         "Kamu memegang karcis ke-" + ticket + ". Ketik jam pada karcismu (JJMM).";
                p.answer = (minutes / 60).ToString("00") + (minutes % 60).ToString("00");
                break;
            case "tape":
                p.text = "Kaset memutar 5 nada. Ingat urutannya, lalu ketik angkanya.";
                for (int i = 0; i < 5; i++) p.answer += rng.Next(1, 5);
                break;
            case "mirror":
                p.text = "Struk ini memantul di genangan air. Ketik nomor ASLINYA.";
                p.answer = rng.Next(10000, 100000).ToString();
                break;
            case "lever":
                p.text = "";
                p.answer = "tarik";
                break;
            case "radio":
                p.text = "Putar frekuensi sampai suara statis hilang, lalu kunci.";
                p.answer = (rng.Next(885, 1076) / 10f).ToString("0.0", CultureInfo.InvariantCulture);
                break;
            case "riddle":
                var r = data.riddles[rng.Next(data.riddles.Length)];
                p.text = r.question;
                p.options = r.options;
                p.answer = r.correct.ToString();
                break;
            default:
                throw new ArgumentException("Jenis teka-teki tidak dikenal: " + kind);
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

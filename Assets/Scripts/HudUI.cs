using System.Globalization;
using UnityEngine;

/// <summary>All 2D screens: menu, HUD, puzzle panels, credits and endings.</summary>
public class HudUI : MonoBehaviour
{
    const float H = 720f;

    public GameDirector game;

    float W;
    string input = "";
    float radio = 98f, tapeStart;
    int tapeNote = -1;
    PuzzleTerminal shown;
    GUIStyle title, body, small, button, digits;

    void Styles()
    {
        if (title != null) return;
        title = new GUIStyle(GUI.skin.label) { fontSize = 46, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        body = new GUIStyle(GUI.skin.label) { fontSize = 21, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        small = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
        button = new GUIStyle(GUI.skin.button) { fontSize = 20, wordWrap = true };
        digits = new GUIStyle(title) { fontSize = 64 };
    }

    void Update()
    {
        // A new terminal clears the typed text.
        if (game.Active != shown)
        {
            shown = game.Active;
            input = "";
            radio = 98f;
            tapeStart = Time.time + 0.8f;
            tapeNote = -1;
        }
        if (game.State != GameState.Puzzle || shown == null) return;
        if (shown.puzzle.kind == "radio")
        {
            radio = Mathf.Clamp(radio + Input.GetAxisRaw("Horizontal") * 3f * Time.deltaTime, 88f, 108f);
            game.sound.SetRadio(Mathf.Clamp01(shown.puzzle.RadioError(radio) / 3f) * 0.6f);
        }
        if (shown.puzzle.kind == "tape")
        {
            int note = Mathf.FloorToInt((Time.time - tapeStart) / 0.7f);
            if (note != tapeNote && note >= 0 && note < shown.puzzle.answer.Length)
                game.sound.Play("bip", 0.6f, 0.6f + (shown.puzzle.answer[note] - '0') * 0.25f);
            tapeNote = note;
        }
    }

    void OnGUI()
    {
        Styles();
        float scale = Screen.height / H;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        W = Screen.width / scale;
        switch (game.State)
        {
            case GameState.Menu: Menu(); break;
            case GameState.Playing: Hud(); break;
            case GameState.Puzzle: Hud(); PuzzlePanel(); break;
            case GameState.VoiceCode: VoicePanel(); break;
            case GameState.Paused: Pause(); break;
            case GameState.Caught: Fill(new Color(0.5f, 0f, 0f, 0.25f)); break;
            case GameState.Credits: Credits(); break;
            case GameState.Ending: Ending(); break;
        }
    }

    void Fill(Color color) => Box(new Rect(0f, 0f, W, H), color);

    static void Box(Rect r, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    bool Button(float y, string text, float width = 380f) => GUI.Button(new Rect(W / 2f - width / 2f, y, width, 46f), text, button);
    void Text(float y, float height, string text, GUIStyle style) => GUI.Label(new Rect(W / 2f - 440f, y, 880f, height), text, style);

    void Menu()
    {
        Fill(new Color(0.02f, 0.02f, 0.025f, 1f));
        Text(70f, 60f, "LOKET 00:00", title);
        Text(130f, 40f, "Taman Maskot: Edisi 365 Malam", body);
        float y = 205f;
        if (SaveShift.Exists)
        {
            if (Button(y, "Lanjutkan")) game.Continue();
            y += 56f;
        }
        if (Button(y, "Mode Normal (365 malam)")) game.NewGame(false, System.Environment.TickCount);
        if (Button(y + 56f, "Tester Speedrun (15 malam)")) game.NewGame(true, System.Environment.TickCount);
        if (Button(y + 112f, "Keluar")) Application.Quit();
        Settings(y + 178f);
        Text(540f, 140f, (GameInput.Touch ? "Kiri layar: gerak   |   Kanan layar: lihat\nE: interaksi / sembunyi, tahan untuk tuas   |   LARI: berisik   |   JONGKOK: senyap\n\n" : "WASD gerak   |   Shift lari (berisik)   |   Ctrl/C jongkok (senyap)\nE interaksi / sembunyi   |   F senter   |   Esc jeda\n\n") +
                         "Selesaikan semua terminal, lalu capai pintu keluar. Permainan baru menimpa save lama.", body);
        if (game.Notice != "") Text(500f, 30f, game.Notice, body);
    }

    void Settings(float y)
    {
        GUI.Label(new Rect(W / 2f - 190f, y, 170f, 26f), GameInput.Touch ? "Sensitivitas layar" : "Sensitivitas mouse", small);
        float s = GUI.HorizontalSlider(new Rect(W / 2f, y + 6f, 190f, 20f), game.Sensitivity, 0.3f, 6f);
        GUI.Label(new Rect(W / 2f - 190f, y + 30f, 170f, 26f), "Volume", small);
        float v = GUI.HorizontalSlider(new Rect(W / 2f, y + 36f, 190f, 20f), AudioListener.volume, 0f, 1f);
        if (Mathf.Approximately(s, game.Sensitivity) && Mathf.Approximately(v, AudioListener.volume)) return;
        game.Sensitivity = s;
        AudioListener.volume = v;
        PlayerPrefs.SetFloat("sensitivity", s);
        PlayerPrefs.SetFloat("volume", v);
    }

    void Pause()
    {
        Fill(new Color(0f, 0f, 0f, 0.75f));
        Text(150f, 60f, "JEDA", title);
        if (Button(250f, "Lanjutkan")) game.SetPaused(false);
        if (Button(306f, "Menu utama")) game.ToMenu();
        Settings(380f);
    }

    void Bar(float x, float y, string label, float value, Color color)
    {
        GUI.Label(new Rect(x, y - 24f, 220f, 24f), label, small);
        Box(new Rect(x, y, 220f, 12f), new Color(0f, 0f, 0f, 0.6f));
        Box(new Rect(x, y, 220f * Mathf.Clamp01(value), 12f), color);
    }

    void Hud()
    {
        var p = game.player;
        float noise = game.shift.noiseLevel;
        GUI.Label(new Rect(20f, 14f, 600f, 60f), "Malam " + game.shift.currentShift + " / 365\n" + game.Layer.name, small);
        GUI.Label(new Rect(W - 300f, 14f, 280f, 80f), "Terminal tersisa: " + game.Remaining + "\nCap Musim: " + game.save.CapCount + "/12\nPita Rusak: " + game.save.TapeCount + "/7", small);
        // On touch screens the stick covers the lower left corner.
        Bar(20f, GameInput.Touch ? 124f : H - 76f, "Kebisingan", noise / 100f, noise >= game.shift.bubuToaTriggerThreshold ? Color.red : new Color(1f, 0.75f, 0.2f));
        Bar(20f, GameInput.Touch ? 170f : H - 30f, "Stamina", p.Stamina, new Color(0.4f, 0.8f, 1f));
        if (game.shift.isBeingChased) GUI.Label(new Rect(20f, 60f, 300f, 30f), "<color=red><b>DIKEJAR!</b></color>", small);
        if (game.Notice != "") Text(110f, 70f, game.Notice, body);
        if (game.State != GameState.Playing) return;

        Box(new Rect(W / 2f - 2f, H / 2f - 2f, 4f, 4f), new Color(1f, 1f, 1f, 0.6f));
        if (p.Hidden != null) Text(H - 130f, 40f, "Bersembunyi. [E] Keluar", body);
        else if (p.Target != null) Text(H / 2f + 40f, 40f, p.Target.Prompt, body);
        if (p.HoldProgress > 0f) Box(new Rect(W / 2f - 80f, H / 2f + 84f, 160f * p.HoldProgress, 8f), Color.white);
    }

    void PuzzlePanel()
    {
        var puzzle = game.Active.puzzle;
        Box(new Rect(W / 2f - 460f, 130f, 920f, 470f), new Color(0.03f, 0.05f, 0.04f, 0.95f));
        Text(150f, 90f, puzzle.text, body);
        switch (puzzle.kind)
        {
            case "riddle":
                for (int i = 0; i < puzzle.options.Length; i++)
                    if (Button(270f + i * 62f, puzzle.options[i], 520f)) { game.Submit(i.ToString()); return; }
                break;
            case "radio":
                Text(260f, 80f, radio.ToString("0.0", CultureInfo.InvariantCulture) + " MHz", digits);
                radio = GUI.HorizontalSlider(new Rect(W / 2f - 300f, 370f, 600f, 24f), radio, 88f, 108f);
                float signal = 1f - Mathf.Clamp01(puzzle.RadioError(radio) / 3f);
                Box(new Rect(W / 2f - 300f, 405f, 600f, 14f), Color.black);
                Box(new Rect(W / 2f - 300f, 405f, 600f * signal, 14f), Color.Lerp(Color.red, Color.green, signal));
                if (Button(450f, "Kunci frekuensi")) { game.Submit(radio.ToString("0.0", CultureInfo.InvariantCulture)); return; }
                Text(505f, 30f, "A / D atau geser untuk memutar", body);
                break;
            case "tape":
                bool playing = tapeNote < puzzle.answer.Length;
                bool gap = (Time.time - tapeStart) % 0.7f > 0.5f;
                Text(240f, 80f, playing ? (tapeNote < 0 || gap ? " " : puzzle.answer[tapeNote].ToString()) : Typed(puzzle.answer.Length), digits);
                if (playing) break;
                if (Button(330f, "Putar ulang", 200f)) { tapeStart = Time.time + 0.5f; tapeNote = -1; input = ""; break; }
                if (Keypad(390f, puzzle.answer.Length)) { game.Submit(input); return; }
                break;
            case "mirror":
                var matrix = GUI.matrix;
                GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(0f, 2f * 270f, 0f), Quaternion.identity, new Vector3(1f, -1f, 1f));
                GUI.color = new Color(0.6f, 0.8f, 1f, 0.75f);
                Text(230f, 80f, puzzle.answer, digits);
                GUI.color = Color.white;
                GUI.matrix = matrix;
                Text(315f, 70f, Typed(puzzle.answer.Length), title);
                if (Keypad(390f, puzzle.answer.Length)) { game.Submit(input); return; }
                break;
            default:
                Text(260f, 90f, Typed(puzzle.answer.Length), digits);
                if (Keypad(390f, puzzle.answer.Length)) { game.Submit(input); return; }
                break;
        }
        Text(560f, 30f, "Monster tetap bergerak!", small);
        if (GUI.Button(new Rect(W / 2f + 300f, 540f, 140f, 46f), "Tutup", button)) game.ClosePuzzle();
    }

    string Typed(int length) => input.PadRight(length, '_');

    /// <summary>Number keys and on-screen keys. Returns true when the answer is confirmed.</summary>
    bool Keypad(float y, int length)
    {
        var e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (char.IsDigit(e.character) && input.Length < length) input += e.character;
            else if (e.keyCode == KeyCode.Backspace && input.Length > 0) input = input.Substring(0, input.Length - 1);
            else if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && input.Length == length) return true;
        }
        for (int i = 0; i < 10; i++)
            if (GUI.Button(new Rect(W / 2f - 290f + i * 58f, y, 52f, 52f), i.ToString(), button) && input.Length < length) input += i;
        if (GUI.Button(new Rect(W / 2f - 210f, y + 66f, 200f, 46f), "Hapus", button)) input = "";
        return GUI.Button(new Rect(W / 2f + 10f, y + 66f, 200f, 46f), "Kirim", button) && input.Length == length;
    }

    void VoicePanel()
    {
        Fill(new Color(0f, 0f, 0f, 0.92f));
        Text(130f, 60f, "SIDANG LOKET -00:00", title);
        Text(200f, 80f, "Sebutkan Kode Suara dari malam pertama (4 angka).", body);
        Text(280f, 90f, Typed(4), digits);
        if (Button(560f, "Kembali", 200f)) { game.CloseVoiceCode(); return; }
        if (!Keypad(400f, 4)) return;
        string code = input;
        input = "";
        game.SubmitVoiceCode(code);
    }

    void Credits()
    {
        Fill(Color.black);
        Text(90f, 60f, "TAMAT?", title);
        Text(170f, 260f, "FORMULIR KEBERATAN No. " + game.shift.currentShift + "/365\n\nPemohon: Penjaga Loket\nPerihal: Permintaan pulang\nStatus: DITOLAK\n\n" +
                         "Alasan: berkas shift belum lengkap. Silakan kembali ke antrean.", body);
        if (Button(480f, "Tanda tangan dan kembali bekerja", 460f)) game.AfterCredits();
    }

    void Ending()
    {
        Fill(Color.black);
        if (game.TrueEnding)
        {
            Text(80f, 60f, "TRUE ENDING", title);
            Text(170f, 280f, "Dua belas cap, tujuh pita, satu suara. Jam berhenti di -00:00.\n\nPara maskot tidak pernah mengejarmu untuk memangsa. Mereka penjaga. " +
                             "Mereka menahan sesuatu yang jauh lebih besar di dasar loket.\n\nSekarang kamu yang memegang kuncinya.", body);
        }
        else
        {
            Text(80f, 60f, "KEBERATAN DITOLAK", title);
            Text(170f, 280f, "Berkas belum lengkap: " + game.save.CapCount + "/12 Cap Musim, " + game.save.TapeCount + "/7 Pita Rusak, atau Kode Suara salah.\n\n" +
                             "Jam mundur lagi ke 00:00. Item yang kamu miliki tetap tersimpan. Pilih Lanjutkan untuk mencari sisanya.", body);
        }
        if (Button(500f, "Menu utama")) game.ToMenu();
    }
}

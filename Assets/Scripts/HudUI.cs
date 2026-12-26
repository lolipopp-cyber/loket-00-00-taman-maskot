using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

/// <summary>All 2D screens: menu, HUD, puzzle machine, pause, credits and endings.</summary>
public class HudUI : MonoBehaviour
{
    static readonly Vector2 Center = Vector2.one / 2f, TopLeft = new Vector2(0f, 1f), TopRight = Vector2.one, Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f);

    public GameDirector game;
    public Canvas Root { get; private set; }

    readonly Dictionary<GameState, GameObject> screens = new Dictionary<GameState, GameObject>();
    readonly List<Image> noiseTicks = new List<Image>();
    GameObject hud, playOnly, settings, help, keypad, riddle, radioBox, replay, chaseText;
    TouchControls touch;
    Button resume;
    Text night, layer, stats, notice, menuNotice, prompt, puzzleText, display, mirror, storyTitle, storyBody, storyButton, frequency;
    Text[] options;
    Image stamina, hold, danger, signal;
    Slider radio, sensitivity, volume, music;
    RectTransform crosshair, tickets;

    string input = "", firstError;
    Text errorText;
    float tapeStart;
    int tapeNote = -1;
    PuzzleTerminal shown;
    GameState last = (GameState)(-1);

    void Awake() => Application.logMessageReceived += ShowError;

    void Start()
    {
        Build();
        if (firstError != null) errorText.text = firstError;
    }

    void OnDestroy() => Application.logMessageReceived -= ShowError;

    /// <summary>Shows the first exception on screen, so a player can send a screenshot.</summary>
    void ShowError(string message, string trace, LogType type)
    {
        if (type != LogType.Exception || firstError != null) return;
        string where = trace.Length > 220 ? trace.Substring(0, 220) : trace;
        firstError = "ERROR v" + Application.version + ": " + message + "\n" + where;
        if (errorText != null) errorText.text = firstError;
    }

    void Update() => Refresh();

    // ---------------------------------------------------------------- build

    public void Build()
    {
        Root = UiKit.Canvas("UI");
        BuildHud();
        BuildPuzzle();
        BuildMenu();
        BuildPause();
        BuildCaught();
        BuildStory();
        BuildSettings();
        BuildHelp();
        errorText = Label(Root.transform, Vector2.zero, new Vector2(20f, 12f), new Vector2(900f, 90f), 15, UiKit.Blood, false, TextAnchor.LowerLeft);
    }

    RectTransform AddScreen(GameState state, float darkness)
    {
        var rect = UiKit.Screen(state.ToString(), Root.transform);
        UiKit.Image(rect, new Color(0.02f, 0.015f, 0.015f, darkness), null, darkness > 0f);
        screens[state] = rect.gameObject;
        return rect;
    }

    void BuildHud()
    {
        var root = UiKit.Screen("HUD", Root.transform);
        hud = root.gameObject;
        danger = UiKit.Image(UiKit.Screen("Danger", root), Color.clear, UiKit.Sprite("vignette"));

        if (GameInput.Touch || forceTouch) touch = TouchControls.Create(game, root);

        night = Label(root, TopLeft, new Vector2(28f, -18f), new Vector2(420f, 48f), 44, UiKit.Paper, true, TextAnchor.MiddleLeft);
        layer = Label(root, TopLeft, new Vector2(29f, -64f), new Vector2(480f, 24f), 18, UiKit.Dim, false, TextAnchor.MiddleLeft);
        Label(root, TopLeft, new Vector2(29f, -98f), new Vector2(60f, 20f), 18, UiKit.Dim, true, TextAnchor.MiddleLeft).text = "SUARA";
        for (int i = 0; i < 20; i++)
            noiseTicks.Add(UiKit.Image(UiKit.Rect("Tick", root, TopLeft, new Vector2(92f + i * 9f, -100f), new Vector2(6f, 16f)), Color.white));
        Label(root, TopLeft, new Vector2(29f, -122f), new Vector2(60f, 20f), 18, UiKit.Dim, true, TextAnchor.MiddleLeft).text = "NAPAS";
        var track = UiKit.Rect("Stamina", root, TopLeft, new Vector2(92f, -129f), new Vector2(177f, 6f));
        UiKit.Image(track, new Color(0f, 0f, 0f, 0.7f));
        stamina = UiKit.Image(UiKit.Fill("Value", track, Vector2.zero, Vector2.one), UiKit.Paper);

        stats = Label(root, TopRight, new Vector2(GameInput.Touch || forceTouch ? -112f : -28f, -20f), new Vector2(300f, 90f), 22, UiKit.Paper, true, TextAnchor.UpperRight);
        notice = Label(root, Top, new Vector2(0f, -150f), new Vector2(640f, 80f), 22, UiKit.Paper, false, TextAnchor.UpperCenter);
        chaseText = Label(root, Top, new Vector2(0f, -30f), new Vector2(300f, 56f), 54, UiKit.Blood, true, TextAnchor.MiddleCenter).gameObject;
        chaseText.GetComponent<Text>().text = "LARI!";

        var play = UiKit.Screen("Play Only", root);
        playOnly = play.gameObject;
        crosshair = UiKit.Rect("Crosshair", play, Center, Vector2.zero, Vector2.one * 7f);
        UiKit.Image(crosshair, new Color(1f, 1f, 1f, 0.7f), UiKit.Sprite("dot"));
        prompt = Label(play, Center, new Vector2(0f, -58f), new Vector2(520f, 36f), 24, UiKit.Amber, false, TextAnchor.MiddleCenter);
        var holdTrack = UiKit.Rect("Hold", play, Center, new Vector2(0f, -88f), new Vector2(180f, 8f));
        hold = UiKit.Image(UiKit.Fill("Value", holdTrack, Vector2.zero, Vector2.one), UiKit.Amber);
        if (GameInput.Touch || forceTouch)
        {
            var pause = UiKit.Rect("Pause", play, TopRight, new Vector2(-22f, -18f), Vector2.one * 76f);
            var image = UiKit.Image(pause, Color.white, UiKit.Sprite("round"), true);
            UiKit.Image(UiKit.Fill("Icon", pause, Vector2.one * 0.24f, Vector2.one * 0.76f), UiKit.Paper, UiKit.Sprite("icon_pause"));
            var button = pause.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => game.SetPaused(true));
        }
    }

    static Text Label(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, Color color, bool heading, TextAnchor align)
    {
        var text = UiKit.Text(UiKit.Rect("Text", parent, anchor, position, size), "", fontSize, color, heading, align);
        UiKit.Shadow(text);
        return text;
    }

    void BuildMenu()
    {
        var root = AddScreen(GameState.Menu, 0f);
        // Dark on the left for the text, open on the right for the mascot.
        for (int i = 0; i < 12; i++)
            UiKit.Image(UiKit.Fill("Shade", root, new Vector2(i * 0.05f, 0f), new Vector2((i + 1) * 0.05f, 1f)), new Color(0.01f, 0.01f, 0.01f, 0.86f * (1f - i / 12f)));

        Label(root, TopLeft, new Vector2(62f, -34f), new Vector2(620f, 130f), 128, UiKit.Paper, true, TextAnchor.MiddleLeft).text = "LOKET <color=#D12117>00:00</color>";
        Label(root, TopLeft, new Vector2(66f, -160f), new Vector2(560f, 30f), 23, UiKit.Dim, false, TextAnchor.MiddleLeft).text = "Taman Maskot. Shift malammu dimulai.";

        var size = new Vector2(390f, 66f);
        tickets = UiKit.Screen("Tickets", root);
        float y = -212f;
        resume = UiKit.Ticket(tickets, TopLeft, new Vector2(62f, y), size, "LANJUTKAN SHIFT", () => game.Continue());
        UiKit.Ticket(tickets, TopLeft, new Vector2(62f, y - 76f), size, "SHIFT BARU: 365 MALAM", () => game.NewGame(false, System.Environment.TickCount));
        UiKit.Ticket(tickets, TopLeft, new Vector2(62f, y - 152f), size, "SPEEDRUN: 15 MALAM", () => game.NewGame(true, System.Environment.TickCount));
        UiKit.Ticket(tickets, TopLeft, new Vector2(62f, y - 228f), size, "CARA BERMAIN", () => help.SetActive(true));
        UiKit.Ticket(tickets, TopLeft, new Vector2(62f, y - 304f), size, "PENGATURAN", () => settings.SetActive(true));
        if (!GameInput.Touch) UiKit.Ticket(tickets, TopLeft, new Vector2(62f, y - 380f), size, "PULANG", Application.Quit);
        Label(root, TopRight, new Vector2(-24f, -16f), new Vector2(200f, 24f), 16, UiKit.Dim, false, TextAnchor.UpperRight).text = "v" + Application.version;
        menuNotice = Label(root, new Vector2(1f, 0f), new Vector2(-30f, 20f), new Vector2(560f, 50f), 20, UiKit.Amber, false, TextAnchor.LowerRight);
    }

    void BuildPause()
    {
        var root = AddScreen(GameState.Paused, 0.82f);
        Label(root, Center, new Vector2(0f, 190f), new Vector2(700f, 110f), 104, UiKit.Paper, true, TextAnchor.MiddleCenter).text = "ISTIRAHAT";
        var size = new Vector2(390f, 66f);
        UiKit.Ticket(root, Center, new Vector2(0f, 70f), size, "KEMBALI BEKERJA", () => game.SetPaused(false));
        UiKit.Ticket(root, Center, new Vector2(0f, -10f), size, "PENGATURAN", () => settings.SetActive(true));
        UiKit.Ticket(root, Center, new Vector2(0f, -90f), size, "MENU UTAMA", () => game.ToMenu());
    }

    void BuildCaught()
    {
        var root = AddScreen(GameState.Caught, 0f);
        UiKit.Image(UiKit.Screen("Blood", root), new Color(0.6f, 0f, 0f, 0.95f), UiKit.Sprite("vignette"));
        Label(root, Bottom, new Vector2(0f, 60f), new Vector2(800f, 110f), 104, UiKit.Blood, true, TextAnchor.MiddleCenter).text = "TERTANGKAP";
    }

    void BuildStory()
    {
        var root = AddScreen(GameState.Credits, 1f);
        screens[GameState.Ending] = root.gameObject;
        // A paper form, stamped in red.
        var sheet = UiKit.Rect("Form", root, Center, new Vector2(0f, 46f), new Vector2(780f, 500f));
        UiKit.Image(sheet, UiKit.Paper);
        UiKit.Image(UiKit.Rect("Rule", sheet, Top, new Vector2(0f, -112f), new Vector2(700f, 3f)), UiKit.Ink);
        storyTitle = UiKit.Text(UiKit.Rect("Title", sheet, Top, new Vector2(0f, -22f), new Vector2(720f, 90f)), "", 76, UiKit.Blood, true);
        storyBody = UiKit.Text(UiKit.Rect("Body", sheet, Top, new Vector2(0f, -132f), new Vector2(690f, 350f)), "", 23, UiKit.Ink, false, TextAnchor.UpperLeft);
        var button = UiKit.Ticket(root, Bottom, new Vector2(0f, 38f), new Vector2(520f, 72f), "", LeaveStory);
        storyButton = button.GetComponentInChildren<Text>();
    }

    void LeaveStory()
    {
        if (game.State == GameState.Credits) game.AfterCredits();
        else game.ToMenu();
    }

    RectTransform Popup(string heading, out GameObject screen)
    {
        var root = UiKit.Screen(heading, Root.transform);
        UiKit.Image(root, new Color(0f, 0f, 0f, 0.8f), null, true);
        screen = root.gameObject;
        var panel = UiKit.Panel(root, new Vector2(800f, 520f));
        UiKit.Text(UiKit.Rect("Title", panel, Top, new Vector2(0f, -26f), new Vector2(700f, 70f)), heading, 60, UiKit.Paper, true);
        var target = screen;
        UiKit.Ticket(panel, Bottom, new Vector2(0f, 30f), new Vector2(280f, 62f), "TUTUP", () => target.SetActive(false));
        screen.SetActive(false);
        return panel;
    }

    void BuildSettings()
    {
        var panel = Popup("PENGATURAN", out settings);
        sensitivity = Row(panel, 0, "Sensitivitas", 0.3f, 6f, v => { game.Sensitivity = v; PlayerPrefs.SetFloat("sensitivity", v); });
        volume = Row(panel, 1, "Volume", 0f, 1f, v => { AudioListener.volume = v; PlayerPrefs.SetFloat("volume", v); });
        music = Row(panel, 2, "Musik", 0f, 1f, v => { game.sound.musicVolume = v; PlayerPrefs.SetFloat("music", v); });
        sensitivity.SetValueWithoutNotify(game.Sensitivity);
        volume.SetValueWithoutNotify(AudioListener.volume);
        music.SetValueWithoutNotify(game.sound.musicVolume);
    }

    static Slider Row(Transform panel, int row, string label, float min, float max, System.Action<float> change)
    {
        float y = -135f - row * 82f;
        UiKit.Text(UiKit.Rect("Label", panel, TopLeft, new Vector2(70f, y), new Vector2(230f, 48f)), label, 26, UiKit.Paper, false, TextAnchor.MiddleLeft);
        return UiKit.Slider(panel, TopLeft, new Vector2(300f, y), 420f, min, max, change);
    }

    void BuildHelp()
    {
        var panel = Popup("CARA BERMAIN", out help);
        string controls = GameInput.Touch
            ? "Geser kiri layar: bergerak. Geser kanan: melihat.\nLARI cepat tapi berisik. JONGKOK pelan tapi senyap.\nTangan menyala saat ada yang bisa dipakai."
            : "WASD bergerak, mouse melihat, E memakai benda.\nShift lari (berisik), Ctrl atau C jongkok (senyap).\nF senter, Esc istirahat.";
        UiKit.Text(UiKit.Rect("Body", panel, Top, new Vector2(0f, -118f), new Vector2(680f, 300f)), controls +
            "\n\nSelesaikan semua terminal, lalu cari pintu keluar.\nJika dikejar, putuskan pandangan dan masuk loker.\nDengarkan bip TOA di malam pertama. Catat angkanya.",
            23, UiKit.Paper, false, TextAnchor.UpperLeft);
    }

    void BuildPuzzle()
    {
        var root = AddScreen(GameState.Puzzle, 0.55f);
        screens[GameState.VoiceCode] = root.gameObject;
        var panel = UiKit.Panel(root, new Vector2(1000f, 540f));
        puzzleText = UiKit.Text(UiKit.Rect("Question", panel, TopLeft, new Vector2(52f, -46f), new Vector2(520f, 170f)), "", 24, UiKit.Paper, false, TextAnchor.UpperLeft);

        display = UiKit.Text(UiKit.Rect("Display", panel, TopLeft, new Vector2(52f, -330f), new Vector2(520f, 90f)), "", 84, UiKit.Amber, true);
        mirror = UiKit.Text(UiKit.Rect("Mirror", panel, TopLeft, new Vector2(52f, -215f), new Vector2(520f, 90f)), "", 78, new Color(0.55f, 0.75f, 0.95f, 0.8f), true);
        mirror.rectTransform.pivot = Center;
        mirror.rectTransform.anchoredPosition = new Vector2(312f, -262f);
        mirror.rectTransform.localScale = new Vector3(1f, -1f, 1f);
        replay = UiKit.Ticket(panel, TopLeft, new Vector2(192f, -225f), new Vector2(240f, 60f), "PUTAR ULANG", PlayTape, 26).gameObject;
        UiKit.Ticket(panel, Vector2.zero, new Vector2(52f, 40f), new Vector2(200f, 60f), "TUTUP", Close, 26);

        // Number pad
        var pad = UiKit.Rect("Keypad", panel, TopRight, new Vector2(-48f, -46f), new Vector2(330f, 448f));
        keypad = pad.gameObject;
        for (int i = 0; i < 12; i++)
        {
            string label = i < 9 ? (i + 1).ToString() : i == 9 ? "HAPUS" : i == 10 ? "0" : "KIRIM";
            var color = i == 9 ? UiKit.Dim : i == 11 ? UiKit.Amber : UiKit.Paper;
            UiKit.Key(pad, new Vector2(i % 3 * 112f, -(i / 3) * 113f), new Vector2(104f, 105f), label, color, () => Press(label));
        }

        // Three answers
        var answers = UiKit.Rect("Riddle", panel, Center, new Vector2(0f, -30f), new Vector2(720f, 260f));
        riddle = answers.gameObject;
        options = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            options[i] = UiKit.Ticket(answers, Top, new Vector2(0f, -i * 86f), new Vector2(620f, 74f), "", () => game.Submit(index.ToString())).GetComponentInChildren<Text>();
        }

        // Radio
        var tuner = UiKit.Rect("Radio", panel, Center, new Vector2(0f, -30f), new Vector2(760f, 300f));
        radioBox = tuner.gameObject;
        frequency = UiKit.Text(UiKit.Rect("Frequency", tuner, Top, Vector2.zero, new Vector2(700f, 110f)), "", 104, UiKit.Amber, true);
        radio = UiKit.Slider(tuner, Top, new Vector2(0f, -120f), 660f, 88f, 108f, _ => { });
        var bar = UiKit.Rect("Signal", tuner, Top, new Vector2(0f, -182f), new Vector2(660f, 14f));
        UiKit.Image(bar, Color.black);
        signal = UiKit.Image(UiKit.Fill("Value", bar, Vector2.zero, Vector2.one), Color.green);
        UiKit.Ticket(tuner, Top, new Vector2(0f, -222f), new Vector2(340f, 66f), "KUNCI SINYAL", () => game.Submit(Radio()));
    }

    // -------------------------------------------------------------- refresh

    public bool forceTouch; // the editor preview shows phone controls on a PC

    public void Refresh()
    {
        var state = game.State;
        if (state != last)
        {
            last = state;
            foreach (var pair in screens) pair.Value.SetActive(false);
            if (screens.TryGetValue(state, out var screen)) screen.SetActive(true);
            settings.SetActive(false);
            help.SetActive(false);
            hud.SetActive(state == GameState.Playing || state == GameState.Puzzle);
            playOnly.SetActive(state == GameState.Playing);
            if (touch != null) touch.gameObject.SetActive(state == GameState.Playing);
            resume.gameObject.SetActive(SaveShift.Exists);
            // Without a save the first ticket is hidden, so the list moves up.
            tickets.anchoredPosition = new Vector2(0f, SaveShift.Exists ? 0f : 76f);
            if (state == GameState.VoiceCode) OpenVoiceCode();
            if (state == GameState.Credits || state == GameState.Ending) WriteStory();
        }
        if (game.Active != shown)
        {
            shown = game.Active;
            if (shown != null) OpenPuzzle(shown.puzzle);
        }
        menuNotice.text = game.Notice;
        if (hud.activeSelf) RefreshHud();
        if (state == GameState.Puzzle || state == GameState.VoiceCode) RefreshPuzzle();
    }

    void RefreshHud()
    {
        var p = game.player;
        float noise = game.shift.noiseLevel;
        bool chased = game.shift.isBeingChased;
        night.text = "MALAM " + game.shift.currentShift + " <size=26>/ 365</size>";
        layer.text = game.Layer.name;
        stats.text = "TERMINAL  <color=#FFB033>" + game.Remaining + "</color>\nCAP  " + game.save.CapCount + "/12\nPITA  " + game.save.TapeCount + "/7";
        notice.text = game.Notice;
        for (int i = 0; i < noiseTicks.Count; i++)
        {
            float level = (i + 1) * 5f;
            Color on = level > game.shift.bubuToaTriggerThreshold ? UiKit.Blood : level > 45f ? UiKit.Amber : UiKit.Paper;
            noiseTicks[i].color = noise >= level - 2.5f ? on : new Color(0f, 0f, 0f, 0.55f);
        }
        stamina.rectTransform.anchorMax = new Vector2(p.Stamina, 1f);
        stamina.color = p.Stamina < 0.3f ? UiKit.Blood : UiKit.Paper;
        float pulse = 0.55f + 0.35f * Mathf.Sin(Time.time * 7f);
        danger.color = chased ? new Color(0.6f, 0f, 0f, pulse) : new Color(0f, 0f, 0f, 0.3f);
        chaseText.SetActive(chased);

        string text = p.Hidden != null ? "Bersembunyi. [E] Keluar" : p.Target != null ? p.Target.Prompt : "";
        if (GameInput.Touch) text = text.Replace("[Tahan E]", "Tahan:").Replace("[E] ", "");
        prompt.text = text;
        crosshair.localScale = Vector3.one * (p.Target != null ? 1.8f : 1f);
        hold.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p.HoldProgress), 1f);
        if (touch != null) touch.Refresh();
    }

    void WriteStory()
    {
        var save = game.save;
        if (game.State == GameState.Credits)
        {
            storyTitle.text = "TAMAT?";
            storyBody.text = "FORMULIR KEBERATAN No. " + game.shift.currentShift + "/365\n\nPemohon   : Penjaga Loket\nPerihal   : Permintaan pulang\nStatus    : DITOLAK\n\n" +
                             "Alasan: berkas shift belum lengkap.\nSilakan kembali ke antrean.";
            storyButton.text = "TANDA TANGAN, KEMBALI BEKERJA";
            return;
        }
        storyButton.text = "MENU UTAMA";
        storyTitle.text = game.TrueEnding ? "JAM BERHENTI" : "KEBERATAN DITOLAK";
        storyBody.text = game.TrueEnding
            ? "Dua belas cap, tujuh pita, satu suara.\nJam berhenti di -00:00.\n\nPara maskot tidak pernah mengejarmu untuk memangsa. Mereka penjaga. Mereka menahan sesuatu yang jauh lebih besar di dasar loket.\n\nSekarang kamu yang memegang kuncinya."
            : "Cap Musim    : " + save.CapCount + "/12\nPita Rusak   : " + save.TapeCount + "/7\nKode Suara   : harus cocok dengan malam pertama\n\nBerkas belum lengkap. Jam mundur lagi ke 00:00.\n\nItem yang kamu miliki tetap tersimpan. Pilih Lanjutkan Shift untuk mencari sisanya.";
    }

    // --------------------------------------------------------------- puzzle

    string Kind => game.State == GameState.VoiceCode ? "voice" : shown != null ? shown.puzzle.kind : "";
    int Length => Kind == "voice" ? 4 : shown.puzzle.answer.Length;
    bool TapePlaying => Kind == "tape" && tapeNote < Length;
    string Radio() => radio.value.ToString("0.0", CultureInfo.InvariantCulture);

    void OpenPuzzle(Puzzle puzzle)
    {
        input = "";
        bool typed = puzzle.kind != "riddle" && puzzle.kind != "radio";
        puzzleText.text = puzzle.text;
        puzzleText.rectTransform.sizeDelta = new Vector2(typed ? 520f : 896f, 170f);
        keypad.SetActive(typed);
        display.gameObject.SetActive(typed);
        riddle.SetActive(puzzle.kind == "riddle");
        radioBox.SetActive(puzzle.kind == "radio");
        mirror.gameObject.SetActive(puzzle.kind == "mirror");
        mirror.text = puzzle.answer;
        for (int i = 0; puzzle.options != null && i < options.Length; i++) options[i].text = puzzle.options[i].ToUpperInvariant();
        radio.SetValueWithoutNotify(98f);
        PlayTape();
    }

    void OpenVoiceCode()
    {
        input = "";
        puzzleText.text = "SIDANG LOKET -00:00\n\nSebutkan Kode Suara dari malam pertama. Empat angka.";
        puzzleText.rectTransform.sizeDelta = new Vector2(520f, 170f);
        keypad.SetActive(true);
        display.gameObject.SetActive(true);
        riddle.SetActive(false);
        radioBox.SetActive(false);
        mirror.gameObject.SetActive(false);
    }

    void PlayTape()
    {
        tapeStart = Time.time + 0.7f;
        tapeNote = -1;
        input = "";
    }

    void Close()
    {
        if (game.State == GameState.VoiceCode) game.CloseVoiceCode();
        else game.ClosePuzzle();
    }

    void Press(string key)
    {
        if (TapePlaying) return;
        if (key == "HAPUS") input = input.Length > 0 ? input.Substring(0, input.Length - 1) : "";
        else if (key != "KIRIM") { if (input.Length < Length) input += key; }
        else if (input.Length == Length)
        {
            string answer = input;
            input = "";
            if (game.State == GameState.VoiceCode) game.SubmitVoiceCode(answer);
            else game.Submit(answer);
        }
    }

    void RefreshPuzzle()
    {
        if (Kind == "radio")
        {
            radio.value += Input.GetAxisRaw("Horizontal") * 3f * Time.deltaTime;
            float error = Mathf.Clamp01(shown.puzzle.RadioError(radio.value) / 3f);
            frequency.text = Radio() + " <size=44>MHz</size>";
            signal.rectTransform.anchorMax = new Vector2(1f - error, 1f);
            signal.color = Color.Lerp(new Color(0.3f, 0.9f, 0.4f), UiKit.Blood, error);
            game.sound.SetRadio(error * 0.6f);
            return;
        }
        if (Kind == "riddle" || Kind == "") return;

        if (Kind == "tape")
        {
            int note = Mathf.FloorToInt((Time.time - tapeStart) / 0.7f);
            if (note != tapeNote && note >= 0 && note < Length)
                game.sound.Play("bip", 0.6f, 0.6f + (shown.puzzle.answer[note] - '0') * 0.25f);
            tapeNote = note;
        }
        bool playing = TapePlaying;
        replay.SetActive(Kind == "tape" && !playing);
        bool gap = playing && (tapeNote < 0 || (Time.time - tapeStart) % 0.7f > 0.5f);
        display.text = playing ? (gap ? "" : shown.puzzle.answer[tapeNote].ToString()) : string.Join(" ", input.PadRight(Length, '_').ToCharArray());

        foreach (char c in Input.inputString)
        {
            if (char.IsDigit(c)) Press(c.ToString());
            else if (c == '\b') Press("HAPUS");
            else if (c == '\n' || c == '\r') { Press("KIRIM"); return; }
        }
    }
}

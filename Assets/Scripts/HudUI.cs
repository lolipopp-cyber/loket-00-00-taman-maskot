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
    const int NoiseBars = 31;
    readonly Text[] stats = new Text[3];
    Text night, layer, notice, menuNotice, prompt, puzzleText, display, mirror, storyTitle, storyBody, storyButton, frequency;
    Text[] options;
    Image stamina, hold, danger, signal;
    Slider radio, sensitivity, volume, music, flash;
    RectTransform crosshair, tickets, caught;
    Image caughtTitle;
    RawImage tape;
    GameObject list;
    Text objective, nightCaption;
    CanvasGroup fading, caughtChoices;
    float changedAt;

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
        BuildVideo();
        BuildStory();
        BuildSettings();
        BuildHelp();
        errorText = Label(Root.transform, Vector2.zero, new Vector2(20f, 12f), new Vector2(900f, 90f), 15, UiKit.Blood, false, TextAnchor.LowerLeft);
    }

    RectTransform AddScreen(GameState state, float darkness)
    {
        var rect = UiKit.Screen(state.ToString(), Root.transform);
        UiKit.Image(rect, new Color(0.02f, 0.015f, 0.015f, darkness), null, darkness > 0f);
        rect.gameObject.AddComponent<CanvasGroup>();
        screens[state] = rect.gameObject;
        return rect;
    }

    void BuildHud()
    {
        var root = UiKit.Screen("HUD", Root.transform);
        hud = root.gameObject;
        danger = UiKit.Image(UiKit.Screen("Danger", root), Color.clear, UiKit.Sprite("vignette"));

        if (GameInput.Touch || forceTouch) touch = TouchControls.Create(game, root);

        // Time card: night, layer, noise and breath
        var card = Plate(root, TopLeft, new Vector2(18f, -14f), new Vector2(356f, 164f));
        Label(card, TopLeft, new Vector2(22f, -16f), new Vector2(100f, 20f), 19, UiKit.Dim, true, TextAnchor.MiddleLeft).text = "M A L A M";
        card.name = "Card";
        nightCaption = card.GetComponentInChildren<Text>();
        night = Label(card, TopLeft, new Vector2(20f, -34f), new Vector2(220f, 54f), 58, UiKit.Paper, true, TextAnchor.MiddleLeft);
        layer = Label(card, TopRight, new Vector2(-20f, -18f), new Vector2(170f, 64f), 16, UiKit.Dim, false, TextAnchor.UpperRight);
        Icon(card, "ear", new Vector2(20f, -96f));
        for (int i = 0; i < NoiseBars; i++)
        {
            var bar = UiKit.Rect("Bar", card, TopLeft, new Vector2(54f + i * 9.2f, -107f), new Vector2(4.5f, 4f));
            bar.pivot = new Vector2(0f, 0.5f);
            noiseTicks.Add(UiKit.Image(bar, Color.white));
        }
        Icon(card, "lungs", new Vector2(20f, -126f));
        var track = UiKit.Rect("Breath", card, TopLeft, new Vector2(54f, -130f), new Vector2(280f, 13f));
        UiKit.Image(track, new Color(0f, 0f, 0f, 0.75f), UiKit.Sprite("brush"));
        stamina = UiKit.Image(UiKit.Screen("Value", track), UiKit.Paper, UiKit.Sprite("brush"));
        stamina.type = Image.Type.Filled;
        stamina.fillMethod = Image.FillMethod.Horizontal;

        // What is left to find
        var stock = Plate(root, TopRight, new Vector2(GameInput.Touch || forceTouch ? -108f : -18f, -14f), new Vector2(250f, 62f));
        string[] icons = { "terminal", "cap", "tape" };
        list = stock.gameObject;
        for (int i = 0; i < 3; i++)
        {
            Icon(stock, icons[i], new Vector2(16f + i * 76f, -19f));
            stats[i] = Label(stock, TopLeft, new Vector2(44f + i * 76f, -17f), new Vector2(60f, 28f), 25, i == 0 ? UiKit.Amber : UiKit.Paper, true, TextAnchor.MiddleLeft);
        }

        objective = Label(root, TopRight, new Vector2(GameInput.Touch || forceTouch ? -112f : -26f, -22f), new Vector2(520f, 30f), 22, UiKit.Bone, false, TextAnchor.MiddleRight);
        UiKit.Image(UiKit.Rect("Objective Line", objective.transform, new Vector2(1f, 0f), new Vector2(0f, -8f), new Vector2(300f, 4f)), new Color(0.42f, 0.17f, 0.09f, 0.9f), UiKit.Sprite("rust_line"));
        // Subtitles stay below the middle, so they never cover the mascot's face.
        notice = Label(root, Bottom, new Vector2(0f, 84f), new Vector2(560f, 80f), 22, UiKit.Paper, false, TextAnchor.LowerCenter);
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

        var size = new Vector2(400f, 54f);
        tickets = UiKit.Screen("Choices", root);
        float y = -204f;
        Button Entry(string label, System.Action action)
        {
            var button = UiKit.Choice(tickets, TopLeft, new Vector2(52f, y), size, label, action, 29, true);
            y -= 58f;
            return button;
        }
        resume = Entry("LANJUTKAN", ContinueAny);
        Entry("CERITA: TAMAN MASKOT", () => game.StartStory(true));
        Entry("365 MALAM", () => game.NewGame(false, System.Environment.TickCount));
        Entry("SPEEDRUN: 15 MALAM", () => game.NewGame(true, System.Environment.TickCount));
        Entry("CARA BERMAIN", () => help.SetActive(true));
        Entry("PENGATURAN", () => settings.SetActive(true));
        if (!GameInput.Touch) Entry("PULANG", Application.Quit);
        Label(root, TopRight, new Vector2(-24f, -16f), new Vector2(200f, 24f), 16, UiKit.Dim, false, TextAnchor.UpperRight).text = "v" + Application.version;
        menuNotice = Label(root, new Vector2(1f, 0f), new Vector2(-30f, 20f), new Vector2(560f, 50f), 20, UiKit.Amber, false, TextAnchor.LowerRight);
    }

    static bool CanContinue => TamanMission.HasSave || SaveShift.Exists;

    /// <summary>The story comes first, because it is the shorter game.</summary>
    void ContinueAny()
    {
        if (TamanMission.HasSave) game.StartStory(false);
        else game.Continue();
    }

    void BuildVideo()
    {
        var root = AddScreen(GameState.Video, 0f);
        tape = UiKit.Screen("Tape", root).gameObject.AddComponent<RawImage>();
        tape.raycastTarget = false;
        UiKit.Choice(root, new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(170f, 50f), "LEWATI", () => game.mission.video.Stop(), 22);
    }

    void BuildPause()
    {
        var root = AddScreen(GameState.Paused, 0.82f);
        Label(root, Center, new Vector2(0f, 190f), new Vector2(700f, 110f), 104, UiKit.Paper, true, TextAnchor.MiddleCenter).text = "ISTIRAHAT";
        var size = new Vector2(390f, 66f);
        UiKit.Choice(root, Center, new Vector2(0f, 70f), size, "KEMBALI BEKERJA", () => game.SetPaused(false));
        UiKit.Choice(root, Center, new Vector2(0f, -10f), size, "PENGATURAN", () => settings.SetActive(true));
        UiKit.Choice(root, Center, new Vector2(0f, -90f), size, "MENU UTAMA", () => game.ToMenu());
    }

    static readonly Vector2 CaughtAt = new Vector2(0f, 72f);

    void BuildCaught()
    {
        var root = AddScreen(GameState.Caught, 0f);
        // Black edges first, then dried blood. The middle stays clear for the face.
        UiKit.Image(UiKit.Screen("Dark", root), new Color(0.015f, 0f, 0f, 1f), UiKit.Sprite("vignette"));
        UiKit.Image(UiKit.Screen("Blood", root), new Color(0.20f, 0.005f, 0f, 0.62f), UiKit.Sprite("vignette"));
        UiKit.Image(UiKit.Screen("Scratches", root), Color.white, UiKit.Sprite("scratches"));
        UiKit.Image(UiKit.Fill("Floor", root, new Vector2(-0.1f, -0.32f), new Vector2(1.1f, 0.52f)), new Color(0f, 0f, 0f, 0.97f), UiKit.Sprite("smoke"));
        caught = UiKit.Rect("Title", root, Bottom, CaughtAt, new Vector2(720f, 150f));
        caughtTitle = UiKit.Image(caught, Color.white, UiKit.Sprite("caught_title"));

        var choices = UiKit.Screen("Choices", root);
        caughtChoices = choices.gameObject.AddComponent<CanvasGroup>();
        var size = new Vector2(270f, 66f);
        UiKit.Whisper(choices, Bottom, new Vector2(-155f, 16f), size, "U L A N G I", new Color(0.78f, 0.73f, 0.66f), () => game.Retry());
        UiKit.Whisper(choices, Bottom, new Vector2(155f, 16f), size, "M E N U   U T A M A", new Color(0.60f, 0.20f, 0.16f), () => game.ToMenu());
    }

    /// <summary>The title comes out of the dark, trembles and settles. The choices follow.</summary>
    void AnimateCaught(float age)
    {
        float shown = Mathf.SmoothStep(0f, 1f, (age - 0.25f) / 1.5f);
        float tremble = Mathf.Lerp(3.2f, 0.5f, Mathf.Clamp01((age - 0.4f) / 1.8f));
        // Smooth noise instead of random jumps
        float t = age * 17f;
        caught.anchoredPosition = CaughtAt + new Vector2(Mathf.PerlinNoise(t, 1.5f) - 0.5f, Mathf.PerlinNoise(t, 7.5f) - 0.5f) * 2f * tremble;
        caught.localScale = Vector3.one * Mathf.Lerp(1.07f, 1f, shown);
        caughtTitle.color = new Color(1f, 1f, 1f, shown);
        caughtChoices.alpha = Mathf.Clamp01((age - 1.3f) / 0.8f);
        caughtChoices.blocksRaycasts = age > 1.4f;
    }

    static RectTransform Plate(Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = UiKit.Rect("Plate", parent, anchor, position, size);
        // Only soft darkness behind the words, no frame.
        UiKit.Image(UiKit.Fill("Shade", rect, new Vector2(-0.18f, -0.25f), new Vector2(1.18f, 1.25f)), new Color(0f, 0f, 0f, 0.62f), UiKit.Sprite("smoke"));
        return rect;
    }

    static void Icon(Transform parent, string file, Vector2 position) =>
        UiKit.Image(UiKit.Rect("Icon", parent, TopLeft, position, Vector2.one * 23f), UiKit.Dim, UiKit.Sprite("icon_" + file));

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
        var button = UiKit.Choice(root, Bottom, new Vector2(0f, 38f), new Vector2(520f, 72f), "", LeaveStory);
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
        UiKit.Choice(panel, Bottom, new Vector2(0f, 30f), new Vector2(280f, 62f), "TUTUP", () => target.SetActive(false));
        screen.SetActive(false);
        return panel;
    }

    void BuildSettings()
    {
        var panel = Popup("PENGATURAN", out settings);
        sensitivity = Row(panel, 0, "Sensitivitas", 0.3f, 6f, v => { game.Sensitivity = v; PlayerPrefs.SetFloat("sensitivity", v); });
        volume = Row(panel, 1, "Volume", 0f, 1f, v => { AudioListener.volume = v; PlayerPrefs.SetFloat("volume", v); });
        music = Row(panel, 2, "Musik", 0f, 1f, v => { game.sound.musicVolume = v; PlayerPrefs.SetFloat("music", v); });
        flash = Row(panel, 3, "Kilat cahaya", 0f, 1f, v => JumpscareController.Flash = v);
        sensitivity.SetValueWithoutNotify(game.Sensitivity);
        volume.SetValueWithoutNotify(AudioListener.volume);
        music.SetValueWithoutNotify(game.sound.musicVolume);
        flash.SetValueWithoutNotify(JumpscareController.Flash);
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
            ? "Geser kiri layar: bergerak. Geser kanan: melihat.\nLARI cepat tapi berisik. JONGKOK pelan tapi senyap. LOMPAT melewati palang.\nTangan menyala saat ada yang bisa dipakai."
            : "WASD bergerak, mouse melihat, E memakai benda.\nShift lari (berisik), Ctrl atau C jongkok (senyap).\nSpasi lompat, F senter, Esc istirahat.";
        UiKit.Text(UiKit.Rect("Body", panel, Top, new Vector2(0f, -118f), new Vector2(680f, 300f)), controls +
            "\n\nCERITA: tarik 3 tuas daya. Awasi patung petugas: ia bergerak saat tidak dilihat.\n365 MALAM: selesaikan terminal, lalu cari pintu keluar. Catat bip TOA malam pertama.\nJika dikejar, putuskan pandangan dan masuk loker.",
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
        replay = UiKit.Choice(panel, TopLeft, new Vector2(192f, -225f), new Vector2(240f, 60f), "PUTAR ULANG", PlayTape, 26).gameObject;
        UiKit.Choice(panel, Vector2.zero, new Vector2(52f, 40f), new Vector2(200f, 60f), "TUTUP", Close, 26);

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
            options[i] = UiKit.Choice(answers, Top, new Vector2(0f, -i * 86f), new Vector2(620f, 74f), "", () => game.Submit(index.ToString())).GetComponentInChildren<Text>();
        }

        // Radio
        var tuner = UiKit.Rect("Radio", panel, Center, new Vector2(0f, -30f), new Vector2(760f, 300f));
        radioBox = tuner.gameObject;
        frequency = UiKit.Text(UiKit.Rect("Frequency", tuner, Top, Vector2.zero, new Vector2(700f, 110f)), "", 104, UiKit.Amber, true);
        radio = UiKit.Slider(tuner, Top, new Vector2(0f, -120f), 660f, 88f, 108f, _ => { });
        var bar = UiKit.Rect("Signal", tuner, Top, new Vector2(0f, -182f), new Vector2(660f, 14f));
        UiKit.Image(bar, Color.black);
        signal = UiKit.Image(UiKit.Fill("Value", bar, Vector2.zero, Vector2.one), Color.green);
        UiKit.Choice(tuner, Top, new Vector2(0f, -222f), new Vector2(340f, 66f), "KUNCI SINYAL", () => game.Submit(Radio()));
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
            changedAt = Time.unscaledTime;
            fading = null;
            if (screens.TryGetValue(state, out var screen))
            {
                screen.SetActive(true);
                fading = screen.GetComponent<CanvasGroup>();
            }
            settings.SetActive(false);
            help.SetActive(false);
            hud.SetActive(state == GameState.Playing || state == GameState.Puzzle);
            playOnly.SetActive(state == GameState.Playing);
            if (touch != null) touch.gameObject.SetActive(state == GameState.Playing);
            resume.gameObject.SetActive(CanContinue);
            // Without a save the first entry is hidden, so the list moves up.
            tickets.anchoredPosition = new Vector2(0f, CanContinue ? 0f : 58f);
            if (state == GameState.Video)
            {
                tape.texture = game.mission.video.Picture;
                tape.enabled = game.mission.video.Full;
            }
            if (state == GameState.VoiceCode) OpenVoiceCode();
            if (state == GameState.Credits || state == GameState.Ending) WriteStory();
        }
        float age = Application.isPlaying ? Time.unscaledTime - changedAt : 9f; // editor pictures skip the animation
        if (fading != null) fading.alpha = Mathf.Clamp01(age / (state == GameState.Caught ? 0.5f : 0.3f));
        if (state == GameState.Caught) AnimateCaught(age);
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
        bool story = game.mission != null;
        list.SetActive(!story);
        objective.gameObject.SetActive(story);
        if (story)
        {
            nightCaption.text = "D A Y A";
            night.text = game.mission.LeverCount + "<size=24> / 3 TUAS</size>";
            layer.text = game.mission.HasTape ? "Pita VHS" : "";
            objective.text = game.mission.Objective;
        }
        else ShowNight();
        void ShowNight()
        {
            night.text = game.shift.currentShift + "<size=24> / 365</size>";
            layer.text = game.Layer.name.Replace(" (", "\n(").Replace(" & ", "\n& ") + (game.level.fuseBox != null ? "\n" + game.level.fuseBox.Progress : "");
        stats[0].text = game.Remaining.ToString();
        stats[1].text = game.save.CapCount + "<size=17>/12</size>";
        stats[2].text = game.save.TapeCount + "<size=17>/7</size>";
        }
        notice.text = game.Notice;
        for (int i = 0; i < noiseTicks.Count; i++)
        {
            // A sound wave that grows with the noise. Bars past the current level stay as dots.
            float level = (i + 0.5f) * 100f / noiseTicks.Count;
            bool lit = noise >= level;
            Color on = level > game.shift.bubuToaTriggerThreshold ? UiKit.Blood : level > 45f ? UiKit.Amber : UiKit.Paper;
            float wave = 0.35f + 0.65f * Mathf.PerlinNoise(i * 0.7f, Time.time * 9f);
            noiseTicks[i].rectTransform.sizeDelta = new Vector2(4.5f, lit ? 5f + wave * (8f + noise * 0.13f) : 3f);
            noiseTicks[i].color = lit ? on : new Color(0.93f, 0.87f, 0.72f, 0.22f);
        }
        stamina.fillAmount = p.Stamina;
        stamina.color = p.Stamina < 0.3f ? Color.Lerp(UiKit.Blood, UiKit.Paper, Mathf.PingPong(Time.time * 3f, 0.4f)) : UiKit.Paper;
        float pulse = 0.45f + 0.25f * Mathf.Sin(Time.time * 7f);
        danger.color = chased ? new Color(0.45f, 0f, 0f, game.mission != null ? pulse * 0.45f : pulse) : new Color(0.28f * game.hiding.Fear, 0f, 0f, 0.35f + pulse * game.hiding.Fear);
        chaseText.SetActive(chased);
        if (chased) chaseText.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 31f) * 2.5f);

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
        if (game.mission != null)
        {
            storyTitle.text = "SHIFT BERAKHIR";
            storyBody.text = "LAPORAN SHIFT, TAMAN MASKOT\n\nPetugas   : selamat\nListrik   : menyala\nManekin   : kurang satu\n\n" +
                             "Di luar sudah pagi. Seragammu masih bersih.\nDi kaca gerbang, topi pantulanmu miring ke arah yang salah.";
            return;
        }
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

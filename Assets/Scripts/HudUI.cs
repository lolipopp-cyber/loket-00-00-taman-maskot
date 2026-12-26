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
    Text subtitle, speaker, lastWords, fileText, fileCount;
    CanvasGroup subtitleGroup;
    GameObject library;
    int fileAt;
    Slider voice;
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
        BuildReading();
        BuildLibrary();
        BuildSubtitle();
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
        Label(card, TopLeft, new Vector2(22f, -16f), new Vector2(100f, 20f), 19, UiKit.Dim, true, TextAnchor.MiddleLeft).text = "S H I F T";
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

        objective = Label(root, TopRight, new Vector2(GameInput.Touch || forceTouch ? -112f : -26f, -22f), new Vector2(620f, 30f), 22, UiKit.Bone, false, TextAnchor.MiddleRight);
        UiKit.Image(UiKit.Rect("Objective Line", objective.transform, new Vector2(1f, 0f), new Vector2(0f, -8f), new Vector2(300f, 4f)), new Color(0.42f, 0.17f, 0.09f, 0.9f), UiKit.Sprite("rust_line"));
        // Subtitles stay below the middle, so they never cover the mascot's face.
        notice = Label(root, Bottom, new Vector2(0f, 142f), new Vector2(640f, 80f), 21, UiKit.Bone, false, TextAnchor.LowerCenter);
        chaseText = Label(root, Top, new Vector2(0f, -30f), new Vector2(300f, 56f), 54, UiKit.Blood, true, TextAnchor.MiddleCenter).gameObject;
        chaseText.GetComponent<Text>().text = "RUN!";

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

    const float MenuStep = 51f;

    void BuildMenu()
    {
        var root = AddScreen(GameState.Menu, 0f);
        // Dark on the left for the text, open on the right for the mascot.
        for (int i = 0; i < 12; i++)
            UiKit.Image(UiKit.Fill("Shade", root, new Vector2(i * 0.05f, 0f), new Vector2((i + 1) * 0.05f, 1f)), new Color(0.01f, 0.01f, 0.01f, 0.86f * (1f - i / 12f)));

        Label(root, TopLeft, new Vector2(62f, -26f), new Vector2(900f, 112f), 108, UiKit.Paper, true, TextAnchor.MiddleLeft).text = "MIDNIGHT <color=#D12117>BOOTH</color>";
        Label(root, TopLeft, new Vector2(66f, -132f), new Vector2(700f, 40f), 34, UiKit.Bone, true, TextAnchor.MiddleLeft).text = "T H E   M A S C O T   A R C H I V E";
        Label(root, TopLeft, new Vector2(66f, -172f), new Vector2(560f, 26f), 19, UiKit.Dim, false, TextAnchor.MiddleLeft).text = "The park is closed. Your shift is not.";

        var size = new Vector2(440f, MenuStep - 3f);
        tickets = UiKit.Screen("Choices", root);
        float y = -214f;
        Button Entry(string label, System.Action action)
        {
            var button = UiKit.Choice(tickets, TopLeft, new Vector2(52f, y), size, label, action, 27, true);
            y -= MenuStep;
            return button;
        }
        resume = Entry("CONTINUE", ContinueAny);
        Entry("STORY: FIVE CHAPTERS", () => game.StartStory(true));
        Entry("CAMPAIGN: 1,095 SHIFTS", () => game.NewGame(false, System.Environment.TickCount));
        Entry("SPEEDRUN: 16 SHIFTS", () => game.NewGame(true, System.Environment.TickCount));
        Entry("THE ARCHIVE", OpenLibrary);
        Entry("HOW TO PLAY", () => help.SetActive(true));
        Entry("SETTINGS", () => settings.SetActive(true));
        if (!GameInput.Touch) Entry("QUIT", Application.Quit);
        Label(root, TopRight, new Vector2(-24f, -16f), new Vector2(200f, 24f), 16, UiKit.Dim, false, TextAnchor.UpperRight).text = "v" + Application.version;
        menuNotice = Label(root, new Vector2(1f, 0f), new Vector2(-30f, 20f), new Vector2(560f, 50f), 20, UiKit.Amber, false, TextAnchor.LowerRight);
    }

    static bool CanContinue => SaveSystem.Story.Started || SaveSystem.HasCampaign;

    /// <summary>The story comes first, because it is the shorter game.</summary>
    void ContinueAny()
    {
        if (SaveSystem.Story.Started) game.StartStory(false);
        else game.Continue();
    }

    void BuildVideo()
    {
        var root = AddScreen(GameState.Video, 0f);
        tape = UiKit.Screen("Tape", root).gameObject.AddComponent<RawImage>();
        tape.raycastTarget = false;
        UiKit.Choice(root, new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(170f, 50f), "SKIP", () => game.mission.video.Stop(), 22);
    }

    void BuildPause()
    {
        var root = AddScreen(GameState.Paused, 0.82f);
        Label(root, Center, new Vector2(0f, 190f), new Vector2(700f, 110f), 104, UiKit.Paper, true, TextAnchor.MiddleCenter).text = "PAUSED";
        var size = new Vector2(390f, 66f);
        UiKit.Choice(root, Center, new Vector2(0f, 70f), size, "BACK TO WORK", () => game.SetPaused(false));
        UiKit.Choice(root, Center, new Vector2(0f, -10f), size, "SETTINGS", () => settings.SetActive(true));
        UiKit.Choice(root, Center, new Vector2(0f, -90f), size, "MAIN MENU", () => game.ToMenu());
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

        lastWords = Label(root, Bottom, new Vector2(0f, 216f), new Vector2(980f, 64f), 25, UiKit.Bone, false, TextAnchor.LowerCenter);

        var choices = UiKit.Screen("Choices", root);
        caughtChoices = choices.gameObject.AddComponent<CanvasGroup>();
        var size = new Vector2(270f, 66f);
        UiKit.Whisper(choices, Bottom, new Vector2(-155f, 16f), size, "T R Y   A G A I N", new Color(0.78f, 0.73f, 0.66f), () => game.Retry());
        UiKit.Whisper(choices, Bottom, new Vector2(155f, 16f), size, "M A I N   M E N U", new Color(0.60f, 0.20f, 0.16f), () => game.ToMenu());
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
        lastWords.color = new Color(UiKit.Bone.r, UiKit.Bone.g, UiKit.Bone.b, Mathf.Clamp01((age - 0.9f) / 1.1f));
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
        // A report on dark, burnt paper.
        var sheet = UiKit.Rect("Form", root, Center, new Vector2(0f, 46f), new Vector2(780f, 500f));
        UiKit.Image(UiKit.Fill("Smoke", sheet, new Vector2(-0.2f, -0.2f), new Vector2(1.2f, 1.2f)), new Color(0.16f, 0.07f, 0.05f, 0.55f), UiKit.Sprite("smoke"));
        UiKit.Image(UiKit.Rect("Rule", sheet, Top, new Vector2(0f, -112f), new Vector2(700f, 5f)), new Color(0.42f, 0.17f, 0.09f, 0.9f), UiKit.Sprite("rust_line"));
        storyTitle = UiKit.Text(UiKit.Rect("Title", sheet, Top, new Vector2(0f, -22f), new Vector2(720f, 90f)), "", 76, UiKit.Blood, true);
        storyBody = UiKit.Text(UiKit.Rect("Body", sheet, Top, new Vector2(0f, -132f), new Vector2(690f, 350f)), "", 23, UiKit.Bone, false, TextAnchor.UpperLeft);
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
        UiKit.Choice(panel, Bottom, new Vector2(0f, 30f), new Vector2(280f, 62f), "CLOSE", () => target.SetActive(false));
        screen.SetActive(false);
        return panel;
    }

    void BuildSettings()
    {
        var panel = Popup("SETTINGS", out settings);
        sensitivity = Row(panel, 0, "Sensitivity", 0.3f, 6f, v => { game.Sensitivity = v; PlayerPrefs.SetFloat("sensitivity", v); });
        volume = Row(panel, 1, "Volume", 0f, 1f, v => { AudioListener.volume = v; PlayerPrefs.SetFloat("volume", v); });
        music = Row(panel, 2, "Music", 0f, 1f, v => { game.sound.musicVolume = v; PlayerPrefs.SetFloat("music", v); });
        flash = Row(panel, 3, "Light flashes", 0f, 1f, v => JumpscareController.Flash = v);
        voice = Row(panel, 4, "Voices", 0f, 1f, v => game.voice.Volume = v);
        voice.SetValueWithoutNotify(game.voice.Volume);
        sensitivity.SetValueWithoutNotify(game.Sensitivity);
        volume.SetValueWithoutNotify(AudioListener.volume);
        music.SetValueWithoutNotify(game.sound.musicVolume);
        flash.SetValueWithoutNotify(JumpscareController.Flash);
    }

    static Slider Row(Transform panel, int row, string label, float min, float max, System.Action<float> change)
    {
        float y = -112f - row * 62f;
        UiKit.Text(UiKit.Rect("Label", panel, TopLeft, new Vector2(70f, y), new Vector2(230f, 48f)), label, 26, UiKit.Paper, false, TextAnchor.MiddleLeft);
        return UiKit.Slider(panel, TopLeft, new Vector2(300f, y), 420f, min, max, change);
    }

    void BuildHelp()
    {
        var panel = Popup("HOW TO PLAY", out help);
        string controls = GameInput.Touch
            ? "Slide on the left: move. Slide on the right: look.\nRUN is fast but loud. CROUCH is slow but silent. JUMP over the barriers.\nThe hand lights up when something can be used."
            : "WASD to move, mouse to look, E to use.\nShift to run (loud), Ctrl or C to crouch (silent).\nSpace to jump, F for the torch, Esc to pause.";
        UiKit.Text(UiKit.Rect("Body", panel, Top, new Vector2(0f, -106f), new Vector2(690f, 320f)), controls +
            "\n\nSTORY: work through five sectors. The staff statues move when nobody looks at them.\nCAMPAIGN: close all terminals, then find the exit. Write down the beeps of the first shift. A secret file lies in every seventh shift.\nIf something hunts you, break its line of sight and hide in a locker. When the alarm sounds, only running helps.",
            23, UiKit.Paper, false, TextAnchor.UpperLeft);
    }

    /// <summary>One secret file, found in the campaign.</summary>
    void BuildReading()
    {
        var root = AddScreen(GameState.Reading, 0.72f);
        var sheet = UiKit.Rect("File", root, Center, new Vector2(0f, 30f), new Vector2(720f, 380f));
        UiKit.Image(UiKit.Fill("Smoke", sheet, new Vector2(-0.2f, -0.25f), new Vector2(1.2f, 1.25f)), new Color(0.14f, 0.08f, 0.05f, 0.8f), UiKit.Sprite("smoke"));
        fileText = Label(sheet, Center, Vector2.zero, new Vector2(640f, 320f), 27, UiKit.Paper, false, TextAnchor.MiddleCenter);
        UiKit.Choice(root, Bottom, new Vector2(0f, 60f), new Vector2(300f, 62f), "PUT IT AWAY", () => game.CloseFile());
    }

    /// <summary>All files that were found, from the main menu.</summary>
    void BuildLibrary()
    {
        var panel = Popup("THE ARCHIVE", out library);
        fileCount = UiKit.Text(UiKit.Rect("Count", panel, Top, new Vector2(0f, -94f), new Vector2(700f, 30f)), "", 20, UiKit.Dim);
        libraryText = UiKit.Text(UiKit.Rect("Body", panel, Top, new Vector2(0f, -140f), new Vector2(640f, 250f)), "", 25, UiKit.Paper);
        UiKit.Choice(panel, Vector2.zero, new Vector2(40f, 30f), new Vector2(180f, 62f), "BACK", () => Turn(-1), 26);
        UiKit.Choice(panel, new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(180f, 62f), "NEXT", () => Turn(1), 26);
    }

    Text libraryText;

    void OpenLibrary()
    {
        library.SetActive(true);
        fileAt = Mathf.Max(0, SaveSystem.Current.archives.Count - 1);
        Turn(0);
    }

    void Turn(int by)
    {
        var found = SaveSystem.Current.archives;
        fileCount.text = found.Count + " of " + game.archives.Length + " secret files found";
        if (found.Count == 0) { libraryText.text = "The shelves are empty.\n\nEvery seventh shift of the campaign hides one file."; return; }
        fileAt = (fileAt + by + found.Count) % found.Count;
        libraryText.text = "FILE " + found[fileAt] + "\n\n" + game.archives[found[fileAt] - 1];
    }

    /// <summary>Who speaks, and what. A soft dark band keeps the words readable on every picture.</summary>
    void BuildSubtitle()
    {
        var box = UiKit.Rect("Subtitle", Root.transform, Bottom, new Vector2(0f, 34f), new Vector2(860f, 92f));
        subtitleGroup = box.gameObject.AddComponent<CanvasGroup>();
        subtitleGroup.blocksRaycasts = false;
        UiKit.Image(UiKit.Fill("Shade", box, new Vector2(-0.12f, -0.35f), new Vector2(1.12f, 1.3f)), new Color(0f, 0f, 0f, 0.72f), UiKit.Sprite("smoke"));
        speaker = Label(box, Top, new Vector2(0f, 0f), new Vector2(860f, 24f), 17, UiKit.Blood, true, TextAnchor.MiddleCenter);
        subtitle = Label(box, Top, new Vector2(0f, -24f), new Vector2(860f, 66f), 25, UiKit.Paper, false, TextAnchor.UpperCenter);
    }

    void RefreshSubtitle(GameState state)
    {
        bool shown = game.voice.Subtitle != "" && state != GameState.Caught && state != GameState.Video && state != GameState.Paused && state != GameState.Menu;
        if (shown)
        {
            // Below the panel of a puzzle, not on its keys
            ((RectTransform)subtitleGroup.transform).anchoredPosition = new Vector2(0f, state == GameState.Puzzle ? 2f : 34f);
            subtitle.text = game.voice.Subtitle;
            speaker.text = game.voice.Current.speaker;
            speaker.color = game.voice.Current.speaker == "THE DIRECTOR" ? UiKit.Amber : UiKit.Blood;
        }
        float fade = Application.isPlaying ? Time.unscaledDeltaTime * 5f : 1f;
        subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, shown ? 1f : 0f, fade);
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
        replay = UiKit.Choice(panel, TopLeft, new Vector2(192f, -225f), new Vector2(240f, 60f), "PLAY AGAIN", PlayTape, 26).gameObject;
        UiKit.Choice(panel, Vector2.zero, new Vector2(52f, 40f), new Vector2(200f, 60f), "CLOSE", Close, 26);

        // Number pad
        var pad = UiKit.Rect("Keypad", panel, TopRight, new Vector2(-48f, -46f), new Vector2(330f, 448f));
        keypad = pad.gameObject;
        for (int i = 0; i < 12; i++)
        {
            string label = i < 9 ? (i + 1).ToString() : i == 9 ? "DEL" : i == 10 ? "0" : "ENTER";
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
        UiKit.Choice(tuner, Top, new Vector2(0f, -222f), new Vector2(340f, 66f), "LOCK THE SIGNAL", () => game.Submit(Radio()));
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
            library.SetActive(false);
            hud.SetActive(state == GameState.Playing || state == GameState.Puzzle || state == GameState.Reading);
            playOnly.SetActive(state == GameState.Playing);
            if (touch != null) touch.gameObject.SetActive(state == GameState.Playing);
            resume.gameObject.SetActive(CanContinue);
            // Without a save the first entry is hidden, so the list moves up.
            tickets.anchoredPosition = new Vector2(0f, CanContinue ? 0f : MenuStep);
            if (state == GameState.Video)
            {
                tape.texture = game.mission.video.Picture;
                tape.enabled = game.mission.video.Full;
            }
            if (state == GameState.VoiceCode) OpenVoiceCode();
            if (state == GameState.Credits || state == GameState.Ending) WriteStory();
            if (state == GameState.Reading) fileText.text = game.OpenFile;
            if (state == GameState.Caught) lastWords.text = game.LastWords == null ? "" : "\u201C" + game.LastWords.text + "\u201D\n<size=17><color=#D12117>" + game.LastWords.speaker + "</color></size>";
        }
        float age = Application.isPlaying ? Time.unscaledTime - changedAt : 9f; // editor pictures skip the animation
        if (fading != null) fading.alpha = Mathf.Clamp01(age / (state == GameState.Caught ? 0.5f : 0.3f));
        if (state == GameState.Caught) AnimateCaught(age);
        if (game.Active != shown)
        {
            shown = game.Active;
            if (shown != null) OpenPuzzle(shown.puzzle);
        }
        RefreshSubtitle(state);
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
            nightCaption.text = "C H A P T E R";
            night.text = game.mission.Chapter + "<size=24> / 5</size>";
            layer.text = StoryPlan.Chapters[game.mission.Chapter - 1].Replace(" & ", "\n& ") + (game.mission.HasTape ? "\n+ Tape" : "");
            objective.text = game.mission.Objective;
        }
        else ShowNight();
        void ShowNight()
        {
            night.text = game.shift.currentShift.ToString("N0", CultureInfo.InvariantCulture) + "<size=24> / 1,095</size>";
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

        string text = p.Hidden != null ? "Hidden. [E] Leave" : p.Target != null ? p.Target.Prompt : "";
        if (GameInput.Touch) text = text.Replace("[Hold E]", "Hold:").Replace("[E] ", "");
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
            storyTitle.text = "THE END?";
            storyBody.text = "FORM OF OBJECTION No. " + game.shift.currentShift + " / 1095\n\nApplicant   : Night Clerk\nSubject       : Permission to go home\nStatus         : DENIED\n\n" +
                             "Reason: the shift files are not complete.\nPlease return to the queue.";
            storyButton.text = "SIGN AND GO BACK TO WORK";
            return;
        }
        storyButton.text = "MAIN MENU";
        if (game.mission != null)
        {
            storyTitle.text = "SHIFT OVER";
            storyBody.text = "FINAL REPORT, THE MASCOT ARCHIVE\n\nClerk              : alive\nThe core         : silent\nThe Prototype : not found\n\n" +
                             "It is morning outside. Your uniform is still clean.\nIn the glass of the gate, your reflection smiles a moment before you do.\n\nThe campaign of 1,095 shifts is waiting for you.";
            return;
        }
        storyTitle.text = game.TrueEnding ? "THE CLOCK STOPS" : "OBJECTION DENIED";
        storyBody.text = game.TrueEnding
            ? "Twelve seals, seven tapes, one voice.\nThe clock stops at -00:00.\n\nThe mascots never hunted you for food. They were guards. They held back something far larger, at the bottom of the booth.\n\nNow you hold the key."
            : "Season Seals  : " + save.CapCount + "/12\nBroken Tapes  : " + save.TapeCount + "/7\nVoice Code      : must match the first shift\n\nThe files are not complete. The clock runs back to 00:00.\n\nWhat you have found stays with you. Choose Continue to search for the rest.";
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
        puzzleText.text = "THE HEARING AT -00:00\n\nSay the voice code of the first shift. Four numbers.";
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
        if (key == "DEL") input = input.Length > 0 ? input.Substring(0, input.Length - 1) : "";
        else if (key != "ENTER") { if (input.Length < Length) input += key; }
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
            else if (c == '\b') Press("DEL");
            else if (c == '\n' || c == '\r') { Press("ENTER"); return; }
        }
    }
}

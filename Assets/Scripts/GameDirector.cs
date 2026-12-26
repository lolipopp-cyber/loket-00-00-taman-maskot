using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public enum GameState { Menu, Playing, Puzzle, VoiceCode, Paused, Jumpscare, Caught, Credits, Ending, Video, Reading }

[System.Serializable]
public class ArchiveFile
{
    public string[] files;
}

/// <summary>Runs the shift loop: load, solve, escape, advance, endings.</summary>
[RequireComponent(typeof(SceneBootstrap))]
public class GameDirector : MonoBehaviour
{
    const float IdleLimit = 25f;
    public const string StoryScene = "TamanMaskot", MenuScene = "Main";

    public TextAsset layersJson;
    public AudioBank sound;
    public VoiceDirector voice;
    /// <summary>The secret files, one for every week.</summary>
    public TextAsset archivesJson;
    public PlayerController player;
    /// <summary>Set in the TamanMaskot scene, which holds the story on the big map. Null in the 1,095 shifts.</summary>
    public TamanMission mission;

    [HideInInspector] public SceneBootstrap shift;
    [HideInInspector] public HideSpotController hiding;
    public ShiftData data;
    public string[] archives;
    public SaveData save;
    public GameState State { get; private set; }
    public Level level { get; private set; }
    public PuzzleTerminal Active { get; private set; }
    public string Notice { get; private set; } = "";
    public bool TrueEnding { get; private set; }
    public float Sensitivity = 2f;
    public int Night => ShiftData.NightNumber(shift.currentShift, shift.testerSpeedrunMode);
    /// <summary>The night with the dead exit and the fuse panel.</summary>
    public bool FuseNight => Night == 2;
    /// <summary>The layer of this shift. It becomes harder until the last night.</summary>
    public LayerInfo Layer => FuseNight ? data.nightTwo : scaled != null && scaledFor == shift.currentShift ? scaled : (scaled = data.Scaled(scaledFor = shift.currentShift));
    /// <summary>From night 2 on, Bubu reacts to running and to the torch.</summary>
    public bool KeenBubu => Night >= 2 && Layer.monster == "Bubu";
    public bool ExitReady => Remaining == 0 && (level.fuseBox == null || level.fuseBox.Powered);
    public string ExitNeeds => Remaining > 0 ? Remaining + (Remaining == 1 ? " terminal left" : " terminals left") : "the power panel is dead";
    /// <summary>The monster that matters most at the moment.</summary>
    public IHunter Threat => mission != null ? mission.Nearest : level != null ? level.monster : null;
    /// <summary>The words on the caught screen, and who says them.</summary>
    public VoiceLine LastWords { get; private set; }
    /// <summary>The secret file on the screen, or null.</summary>
    public string OpenFile { get; private set; }
    /// <summary>The automated test ignores catches.</summary>
    public bool invincible;
    /// <summary>Contact shadows. Too expensive for phones.</summary>
    public ScriptableRendererFeature ambientOcclusion;
    /// <summary>The radial blur of the capture. It is off the rest of the time.</summary>
    public ScriptableRendererFeature captureBlur;

    int solved, scaledFor;
    LayerInfo scaled;
    float noticeUntil, idleTimer, nextBeep;
    Vector3 idleOrigin;
    PuzzleTerminal checkpoint;
    Coroutine beeps;
    MenuStage stage;
    JumpscareController jumpscare;

    public int Remaining => Mathf.Max(0, Layer.terminals - solved);

    void Awake()
    {
        shift = GetComponent<SceneBootstrap>();
        jumpscare = GetComponent<JumpscareController>();
        hiding = GetComponent<HideSpotController>();
        data = ShiftData.Parse(layersJson.text);
        archives = JsonUtility.FromJson<ArchiveFile>(archivesJson.text).files;
        // Sharp floors at flat angles, for every texture
        Texture.SetGlobalAnisotropicFilteringLimits(16, 16);
        Sensitivity = PlayerPrefs.GetFloat("sensitivity", 2f);
        AudioListener.volume = PlayerPrefs.GetFloat("volume", 0.8f);
        if (captureBlur != null) captureBlur.SetActive(false);
        if (GameInput.Touch) SetupMobile();
        SetState(GameState.Menu);
    }

    void Start()
    {
        if (mission == null) { OpenStage(); return; }
        save = new SaveData();
        SetState(GameState.Playing);
        mission.Begin();
    }

    /// <summary>The story on the big map has its own scene.</summary>
    public void StartStory(bool fresh)
    {
        if (fresh) SaveSystem.ResetStory();
        Time.timeScale = 1f;
        SceneManager.LoadScene(StoryScene);
    }

    /// <summary>Shows a VHS tape. The world waits until it ends.</summary>
    public void WatchTape(TapePlayer tape)
    {
        // A broken file may already have ended.
        if (tape.Running) SetState(GameState.Video);
    }

    public void FinishStory()
    {
        voice.Silence();
        voice.Say("dir_end");
        SetState(GameState.Ending);
    }

    void OpenStage()
    {
        stage = MenuStage.Build(player);
        shift.ApplyAtmosphere(MenuStage.LampColor);
    }

    /// <summary>Lighter rendering for phones.</summary>
    void SetupMobile()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        player.flashlight.shadows = LightShadows.Hard;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = 0.7f;
            urp.msaaSampleCount = 1;
            urp.maxAdditionalLightsCount = 4;
        }
        if (ambientOcclusion != null) ambientOcclusion.SetActive(false);
    }

    void SetState(GameState state)
    {
        State = state;
        // A locked cursor blocks every touch on Android (Unity bug UUM-90583).
        if (!GameInput.Touch)
        {
            bool locked = state == GameState.Playing || state == GameState.Jumpscare;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }

    public void Message(string text, float seconds = 4f)
    {
        Notice = text;
        noticeUntil = Time.time + seconds;
    }

    public void NewGame(bool speedrun, int seed)
    {
        save = new SaveData { runSeed = seed, speedrun = speedrun };
        LoadShift(1);
    }

    public void Continue()
    {
        if (!SaveSystem.HasCampaign) { Message("There is no saved campaign. Start a new one."); return; }
        save = SaveSystem.Current.campaign;
        LoadShift(save.shift);
    }

    void LoadShift(int number)
    {
        if (stage != null) Shapes.Kill(stage.gameObject);
        if (level != null) Shapes.Kill(level.gameObject);
        if (beeps != null) StopCoroutine(beeps);
        beeps = null;
        shift.currentShift = number;
        shift.testerSpeedrunMode = save.speedrun;
        shift.noiseLevel = 0f;
        shift.isBeingChased = false;
        save.shift = number;
        player.flashlight.enabled = true;
        SaveSystem.WriteCampaign(save);

        solved = 0;
        checkpoint = null;
        Active = null;
        level = Level.Build(this, number);
        shift.ApplyAtmosphere(Shapes.Hex(Layer.light));
        var next = level.maze.Path(Vector2Int.zero, level.Cells[level.Cells.Count - 1])[0];
        if (level.maze.Ring != null) next = level.maze.Ring[1];
        player.Place(Vector3.up * 0.05f, Quaternion.LookRotation(Level.Center(next)).eulerAngles.y);
        idleTimer = 0f;
        idleOrigin = player.transform.position;
        nextBeep = Time.time + 6f;
        SetState(GameState.Playing);
        Message(Layer.intro, 9f);
        sound.Play("ding", 0.5f);
    }

    void Update()
    {
        if (Notice != "" && Time.time > noticeUntil) Notice = "";
        bool active = State == GameState.Playing || State == GameState.Puzzle || State == GameState.Reading;
        bool hunted = active && (shift.isBeingChased || Layer.monster == "Ulat");
        if (State == GameState.Video)
        {
            sound.SetMusic("");
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space)) mission.video.Stop();
            if (!mission.video.Running) SetState(GameState.Playing);
            return;
        }
        bool ended = State == GameState.Ending && mission != null;
        sound.SetMusic(ended || State == GameState.Caught || State == GameState.Jumpscare ? "" : hunted ? "music_chase" : active || State == GameState.Paused || State == GameState.VoiceCode ? "music_game" : "music_menu");

        if (State == GameState.Jumpscare && jumpscare.Finished) SetState(GameState.Caught);
        if (State == GameState.Caught && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) Retry();

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (State == GameState.Puzzle) ClosePuzzle();
            else if (State == GameState.Reading) CloseFile();
            else if (State == GameState.VoiceCode) CloseVoiceCode();
            else if (State == GameState.Playing) SetPaused(true);
            else if (State == GameState.Paused) SetPaused(false);
        }
        if (State != GameState.Playing || mission != null) return;

        if (shift.currentShift == 1 && Time.time > nextBeep)
        {
            nextBeep = Time.time + 25f;
            beeps = StartCoroutine(PlayVoiceCode());
        }
        if (Layer.monster == "Prototype") CheckIdle();
    }

    public void CloseVoiceCode() => SetState(GameState.Playing);

    public void SetPaused(bool paused)
    {
        Time.timeScale = paused ? 0f : 1f;
        SetState(paused ? GameState.Paused : GameState.Playing);
    }

    public void ToMenu()
    {
        Time.timeScale = 1f;
        if (mission != null) { SceneManager.LoadScene(MenuScene); return; }
        jumpscare.End();
        voice.Silence();
        if (level != null) Destroy(level.gameObject);
        StopAllCoroutines();
        OpenStage();
        SetState(GameState.Menu);
    }

    /// <summary>The voice code is only ever given as beeps during the first shift.</summary>
    IEnumerator PlayVoiceCode()
    {
        Message("LOUDSPEAKER: ...beep... count the beeps between the pauses...", 5f);
        yield return new WaitForSeconds(1.5f);
        foreach (char digit in ShiftData.VoiceCode(save.runSeed))
        {
            for (int i = 0; i < digit - '0'; i++)
            {
                sound.Play("bip", 0.7f);
                Message("LOUDSPEAKER: beep", 0.25f);
                yield return new WaitForSeconds(0.4f);
            }
            yield return new WaitForSeconds(1.3f);
        }
    }

    void CheckIdle()
    {
        if ((player.transform.position - idleOrigin).magnitude > Level.CellSize)
        {
            idleOrigin = player.transform.position;
            idleTimer = 0f;
            return;
        }
        idleTimer += Time.deltaTime;
        if (idleTimer < IdleLimit) return;
        idleTimer = 0f;
        string eaten = save.EatRandomItem(new System.Random());
        if (eaten == null) return;
        SaveSystem.WriteCampaign(save);
        sound.Play("stamp");
        Message("The Prototype has eaten " + eaten + " from your save file!", 6f);
    }

    public void Collect(Pickup item)
    {
        if (item.isArchive)
        {
            level.pickups.Remove(item);
            SaveSystem.AddArchive(item.index);
            sound.Play("ding");
            ReadFile(item.index);
            return;
        }
        if (item.isTape) save.tapes |= 1 << item.index;
        else save.caps |= 1 << item.index;
        level.pickups.Remove(item);
        SaveSystem.WriteCampaign(save);
        sound.Play("ding");
        Message("Found: " + item.Label);
    }

    /// <summary>Shows a secret file. The world waits.</summary>
    public void ReadFile(int week)
    {
        OpenFile = "SECRET FILE " + week + " / " + archives.Length + "\n\n" + archives[week - 1];
        if (State == GameState.Playing) SetState(GameState.Reading);
    }

    public void CloseFile()
    {
        OpenFile = null;
        if (State == GameState.Reading) SetState(GameState.Playing);
    }

    public void OpenPuzzle(PuzzleTerminal terminal)
    {
        Active = terminal;
        if (terminal.puzzle.kind == "lever") { Submit(terminal.puzzle.answer); return; }
        SetState(GameState.Puzzle);
    }

    public void ClosePuzzle()
    {
        Active = null;
        sound.SetRadio(0f);
        SetState(GameState.Playing);
    }

    public bool Submit(string input)
    {
        var terminal = Active;
        if (!terminal.puzzle.Check(input))
        {
            sound.Play("stamp");
            ClosePuzzle();
            if (terminal.puzzle.kind == "riddle")
            {
                int back = ShiftData.SeasonBack(shift.currentShift);
                LoadShift(back);
                Message("WRONG. One season is erased. Back to shift " + back + ".", 7f);
                return false;
            }
            shift.AddNoise(35f);
            Message("Wrong. The terminal screams!");
            return false;
        }
        if (mission != null)
        {
            ClosePuzzle();
            mission.Solved(terminal);
            return true;
        }
        terminal.solved = true;
        terminal.SetScreen(Color.green);
        solved++;
        if (terminal.puzzle.kind == "lever") checkpoint = terminal;
        ClosePuzzle();
        sound.Play("ding");
        if (!TryOpenExit()) Message(Remaining > 0 ? "Terminal closed. " + Remaining + " left." : "Terminal closed. The exit still has no power.");
        return true;
    }

    /// <summary>Opens the exit when nothing is left to do.</summary>
    public bool TryOpenExit()
    {
        if (!ExitReady) return false;
        level.exit.SetOpen();
        Message(level.fuseBox == null ? "All terminals are closed. The exit is open!" : "The power is on. The exit is open!", 6f);
        return true;
    }

    public void UseExit()
    {
        if (!ExitReady) { sound.Play("door", 0.5f); return; }
        if (shift.currentShift == ShiftData.LastShift) SetState(GameState.VoiceCode);
        else FinishShift();
    }

    void FinishShift()
    {
        int from = shift.currentShift;
        int to = ShiftData.NextShift(from, save.speedrun);
        while (shift.currentShift < to) shift.AdvanceShift();
        save.shift = to;
        SaveSystem.WriteCampaign(save);
        // GDD: nights 365 and 730 look like the end of the game.
        bool fakeEnd = (from <= 365 && to > 365) || (from <= 730 && to > 730);
        if (fakeEnd) SetState(GameState.Credits);
        else LoadShift(to);
    }

    public void AfterCredits() => LoadShift(save.shift);

    public void SubmitVoiceCode(string code)
    {
        shift.AdvanceShift(); // logs the checklist at the last night
        TrueEnding = save.HasAll && code == ShiftData.VoiceCode(save.runSeed);
        if (TrueEnding) save.trueEnding = true;
        // The cycle repeats and keeps the items, so missing ones can still be found.
        save.shift = 1;
        SaveSystem.WriteCampaign(save);
        Destroy(level.gameObject);
        SetState(GameState.Ending);
    }

    public void Caught(IHunter attacker = null)
    {
        if (invincible || State == GameState.Jumpscare || State == GameState.Caught) return;
        if (State == GameState.Puzzle) ClosePuzzle();
        if (beeps != null) StopCoroutine(beeps);
        beeps = null;
        Notice = "";
        OpenFile = null;
        player.LeaveHiding();
        SetState(GameState.Jumpscare);
        sound.Play(attacker is MimicHunter ? "mimic_bite" : "scream");
        attacker = attacker ?? level.monster;
        // One time in three the Director has the last word.
        LastWords = voice.Interrupt(Random.value < 0.34f ? "director_caught" : attacker.VoiceName + "_caught") ?? voice.Interrupt("director_caught");
        jumpscare.Begin(attacker);
    }

    /// <summary>The button on the caught screen: back to the checkpoint, or to the start of the night.</summary>
    public void Retry()
    {
        if (State != GameState.Caught) return;
        jumpscare.End();
        voice.Silence();
        if (mission != null)
        {
            mission.Retry();
            SetState(GameState.Playing);
            return;
        }
        if (checkpoint == null) { LoadShift(shift.currentShift); return; }

        var ring = level.maze.Ring;
        int at = ring.IndexOf(checkpoint.cell);
        Vector3 ahead = Level.Center(ring[(at + 1) % ring.Count]) - Level.Center(checkpoint.cell);
        player.Place(Level.Center(checkpoint.cell) + Vector3.up * 0.05f, Quaternion.LookRotation(ahead).eulerAngles.y);
        level.monster.ResetTo(ring[(at - 6 + ring.Count) % ring.Count], 3f);
        shift.noiseLevel = 0f;
        player.flashlight.enabled = true;
        SetState(GameState.Playing);
        Message("Checkpoint loaded. RUN!");
    }
}

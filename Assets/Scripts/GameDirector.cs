using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public enum GameState { Menu, Playing, Puzzle, VoiceCode, Paused, Jumpscare, Caught, Credits, Ending, Video }

/// <summary>Runs the shift loop: load, solve, escape, advance, endings.</summary>
[RequireComponent(typeof(SceneBootstrap))]
public class GameDirector : MonoBehaviour
{
    const float IdleLimit = 25f;
    public const string StoryScene = "TamanMaskot", MenuScene = "Main";

    public TextAsset layersJson;
    public AudioBank sound;
    public PlayerController player;
    /// <summary>Set in the TamanMaskot scene, which holds the story on the big map. Null in the 365 nights.</summary>
    public TamanMission mission;

    [HideInInspector] public SceneBootstrap shift;
    [HideInInspector] public HideSpotController hiding;
    public ShiftData data;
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
    public LayerInfo Layer => FuseNight ? data.nightTwo : data.layers[ShiftData.LayerIndex(shift.currentShift)];
    /// <summary>From night 2 on, Bubu reacts to running and to the torch.</summary>
    public bool KeenBubu => Night >= 2 && Layer.monster == "Bubu";
    public bool ExitReady => Remaining == 0 && (level.fuseBox == null || level.fuseBox.Powered);
    public string ExitNeeds => Remaining > 0 ? Remaining + " terminal lagi" : "panel listrik mati";
    /// <summary>The monster that matters most at the moment.</summary>
    public IHunter Threat => mission != null ? mission.Nearest : level != null ? level.monster : null;
    /// <summary>The automated test ignores catches.</summary>
    public bool invincible;
    /// <summary>Contact shadows. Too expensive for phones.</summary>
    public ScriptableRendererFeature ambientOcclusion;

    int solved;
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
        Sensitivity = PlayerPrefs.GetFloat("sensitivity", 2f);
        AudioListener.volume = PlayerPrefs.GetFloat("volume", 0.8f);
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
        if (fresh) TamanMission.ClearSave();
        Time.timeScale = 1f;
        SceneManager.LoadScene(StoryScene);
    }

    /// <summary>Shows a VHS tape. The world waits until it ends.</summary>
    public void WatchTape(TapePlayer tape)
    {
        // A broken file may already have ended.
        if (tape.Running) SetState(GameState.Video);
    }

    public void FinishStory() => SetState(GameState.Ending);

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
        var loaded = SaveShift.Read();
        if (loaded == null) { Message("Save rusak. Mulai permainan baru."); return; }
        save = loaded;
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
        SaveShift.Write(save);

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
        bool active = State == GameState.Playing || State == GameState.Puzzle;
        bool hunted = active && (shift.isBeingChased || Layer.monster == "Ulat");
        if (State == GameState.Video)
        {
            sound.SetMusic("");
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space)) mission.video.Stop();
            if (!mission.video.Running) SetState(GameState.Playing);
            return;
        }
        sound.SetMusic(State == GameState.Caught || State == GameState.Jumpscare ? "" : hunted ? "music_chase" : active || State == GameState.Paused || State == GameState.VoiceCode ? "music_game" : "music_menu");

        if (State == GameState.Jumpscare && jumpscare.Finished) SetState(GameState.Caught);
        if (State == GameState.Caught && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) Retry();

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (State == GameState.Puzzle) ClosePuzzle();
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
        if (Layer.monster == "Raja") CheckIdle();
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
        if (level != null) Destroy(level.gameObject);
        StopAllCoroutines();
        OpenStage();
        SetState(GameState.Menu);
    }

    /// <summary>The voice code is only ever given as beeps during the first shift.</summary>
    IEnumerator PlayVoiceCode()
    {
        Message("TOA: ...bip... hitung bip di antara jeda...", 5f);
        yield return new WaitForSeconds(1.5f);
        foreach (char digit in ShiftData.VoiceCode(save.runSeed))
        {
            for (int i = 0; i < digit - '0'; i++)
            {
                sound.Play("bip", 0.7f);
                Message("TOA: bip", 0.25f);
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
        SaveShift.Write(save);
        sound.Play("stamp");
        Message("Raja Maskot Kosong memakan " + eaten + " dari save file-mu!", 6f);
    }

    public void Collect(Pickup item)
    {
        if (item.isTape) save.tapes |= 1 << item.index;
        else save.caps |= 1 << item.index;
        level.pickups.Remove(item);
        SaveShift.Write(save);
        sound.Play("ding");
        Message("Didapat: " + item.Label);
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
                Message("SALAH. Satu musim dihapus. Kembali ke malam " + back + ".", 7f);
                return false;
            }
            shift.AddNoise(35f);
            Message("Salah. Terminal menjerit!");
            return false;
        }
        terminal.solved = true;
        terminal.SetScreen(Color.green);
        solved++;
        if (terminal.puzzle.kind == "lever") checkpoint = terminal;
        ClosePuzzle();
        sound.Play("ding");
        if (!TryOpenExit()) Message(Remaining > 0 ? "Terminal selesai. Sisa " + Remaining + "." : "Terminal selesai. Pintu keluar masih tanpa listrik.");
        return true;
    }

    /// <summary>Opens the exit when nothing is left to do.</summary>
    public bool TryOpenExit()
    {
        if (!ExitReady) return false;
        level.exit.SetOpen();
        Message(level.fuseBox == null ? "Semua terminal selesai. Pintu keluar terbuka!" : "Listrik menyala. Pintu keluar terbuka!", 6f);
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
        SaveShift.Write(save);
        // GDD: nights 100 and 250 look like the end of the game.
        bool fakeEnd = (from <= 100 && to > 100) || (from <= 250 && to > 250);
        if (fakeEnd) SetState(GameState.Credits);
        else LoadShift(to);
    }

    public void AfterCredits() => LoadShift(save.shift);

    public void SubmitVoiceCode(string code)
    {
        shift.AdvanceShift(); // logs the checklist at night 365
        TrueEnding = save.HasAll && code == ShiftData.VoiceCode(save.runSeed);
        if (TrueEnding) save.trueEnding = true;
        // The cycle repeats and keeps the items, so missing ones can still be found.
        save.shift = 1;
        SaveShift.Write(save);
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
        player.LeaveHiding();
        SetState(GameState.Jumpscare);
        sound.Play(attacker is MimicHunter ? "mimic_bite" : "scream");
        jumpscare.Begin(attacker ?? level.monster);
    }

    /// <summary>The button on the caught screen: back to the checkpoint, or to the start of the night.</summary>
    public void Retry()
    {
        if (State != GameState.Caught) return;
        jumpscare.End();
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
        Message("Checkpoint dimuat. LARI!");
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[Serializable]
public class MapPoint
{
    public string name;
    public Vector3 pos;
    public float yaw;
}

[Serializable]
public class MapLight
{
    public Vector3 pos;
    public float power, reach, flicker;
    public string color;
}

/// <summary>Positions from tools/blender/build_map.py, so that the game always fits the model.</summary>
[Serializable]
public class MapData
{
    public MapPoint[] points, mannequins, hides, steam;
    public MapLight[] lights;

    /// <summary>The file stores a vector as a list, which JsonUtility cannot read.</summary>
    public static MapData Parse(string json) =>
        JsonUtility.FromJson<MapData>(System.Text.RegularExpressions.Regex.Replace(json, @"\[\s*(-?[\d.]+(?:e-?\d+)?),\s*(-?[\d.]+(?:e-?\d+)?),\s*(-?[\d.]+(?:e-?\d+)?)\s*\]", "{\"x\":$1,\"y\":$2,\"z\":$3}"));

    public MapPoint Point(string label) => Array.Find(points, p => p.name == label) ?? throw new ArgumentException("map.json has no point " + label);
}

/// <summary>
/// Runs the five chapters of StoryPlan on the big map: which thing can be used now, which doors are open,
/// which monster is awake, and the traps of the Director.
/// </summary>
public class TamanMission : MonoBehaviour
{
    const float LightRange = 34f;
    /// <summary>The halls are large, so every lamp of map.json shines brighter than in the corridors.</summary>
    public const float LampPower = 3.2f;
    const int ShadowLamps = 2;
    static readonly Color AlarmRed = new Color(1f, 0.09f, 0.05f);

    public GameDirector game;
    public TextAsset mapJson;
    public Light[] lamps;
    public Transform shutter, tunnelDoor, crouchGate, controlDoor, exitNorth, exitSouth, foundryGate, labDoor, bulkhead, labExit, coreExit;
    public Transform[] barriers;
    public MissionItem[] items;
    public TapePlayer video;
    public ParticleSystem[] steam;

    public MapData Map { get; private set; }
    /// <summary>Index into StoryPlan.Steps.</summary>
    public int StepIndex { get; private set; }
    public StoryStep Step => StoryPlan.Steps[StepIndex];
    public int Chapter => Step.chapter;
    public bool Escaped { get; private set; }
    public bool HasTape => SaveSystem.Story.secretTape;
    public bool Chase => Step.chase && !Escaped;

    /// <summary>The Mimic of the generator room, and the one that hides between the dummies.</summary>
    public MimicHunter Ambusher { get; private set; }
    public MimicHunter Stalker { get; private set; }
    public PatrolHunter Bubu { get; private set; }
    public PatrolHunter Crawler { get; private set; }
    public PatrolHunter Warden { get; private set; }
    public PatrolHunter Prototype { get; private set; }

    struct Move
    {
        public Transform what;
        public Vector3 from, to;
        public Quaternion turnFrom, turnTo;
        public float start, seconds;
    }

    readonly List<Move> moves = new List<Move>();
    readonly Dictionary<Transform, (Vector3 pos, Quaternion rot)> home = new Dictionary<Transform, (Vector3, Quaternion)>();
    readonly HashSet<Transform> smashed = new HashSet<Transform>();
    readonly List<Vector3> dummySpots = new List<Vector3>();
    AudioSource alarm;
    Transform bangDoor;
    float bangAt, bangUntil, trapAt, darkUntil, tapeAt;
    int stalkerSpot;

    VoiceDirector Voice => game.voice;
    int Parts { get => SaveSystem.Story.parts; set => SaveSystem.Story.parts = value; }
    int PartsDone => (Parts & 1) + (Parts >> 1 & 1) + (Parts >> 2 & 1);

    public string Objective => Escaped ? "" : Step.count > 1 ? Step.objective + "  " + PartsDone + "/" + Step.count : Step.objective;

    IEnumerable<MapHunter> Hunters()
    {
        yield return Bubu;
        yield return Stalker;
        yield return Ambusher;
        yield return Crawler;
        yield return Warden;
        yield return Prototype;
    }

    /// <summary>The monster that patrols this sector. Null while it sleeps.</summary>
    public PatrolHunter Hunter
    {
        get
        {
            foreach (var h in new[] { Bubu, Crawler, Warden, Prototype }) if (h.gameObject.activeSelf) return h;
            return null;
        }
    }

    /// <summary>The closest monster, for the hiding places and the torch. Null while none is awake.</summary>
    public IHunter Nearest
    {
        get
        {
            MapHunter best = null;
            foreach (var h in Hunters())
                if (h != null && h.gameObject.activeSelf && (best == null || Score(h) < Score(best))) best = h;
            return best;
        }
    }

    float Score(MapHunter h) => h.DistanceTo(game.player) - (h.Hunting ? 100f : 0f);

    // ------------------------------------------------------------- start

    public void Prepare()
    {
        Map = MapData.Parse(mapJson.text);
        foreach (var t in Movers()) home[t] = (t.position, t.rotation);

        var hall = Map.mannequins;
        stalkerSpot = UnityEngine.Random.Range(1, hall.Length - 1);
        for (int i = 1; i < hall.Length; i++)
        {
            dummySpots.Add(hall[i].pos);
            if (i != stalkerSpot) AddDummy(hall[i]);
        }
        Ambusher = MimicHunter.Create(this, hall[0].pos, hall[0].yaw);
        Ambusher.ambush = true;
        Stalker = MimicHunter.Create(this, hall[stalkerSpot].pos, hall[stalkerSpot].yaw);
        Bubu = PatrolHunter.Create(this, "Bubu", Map.Point("bubu").pos, 0f);
        Crawler = PatrolHunter.Create(this, "Crawler", Map.Point("crawler").pos, 180f);
        Warden = PatrolHunter.Create(this, "Warden", Map.Point("warden").pos, 0f);
        Prototype = PatrolHunter.Create(this, "Prototype", Map.Point("prototype").pos, 270f);

        alarm = gameObject.AddComponent<AudioSource>();
        alarm.clip = game.sound.Find("alarm");
        alarm.loop = true;
        alarm.volume = 0.5f;
        StepIndex = StoryPlan.Checkpoint(SaveSystem.Story.step);
        if (StepIndex != SaveSystem.Story.step) Parts = 0;
        ResetRound();
    }

    IEnumerable<Transform> Movers()
    {
        yield return shutter;
        yield return tunnelDoor;
        yield return crouchGate;
        yield return controlDoor;
        yield return exitNorth;
        yield return exitSouth;
        yield return foundryGate;
        yield return labDoor;
        yield return bulkhead;
        yield return labExit;
        yield return coreExit;
        foreach (var b in barriers) yield return b;
    }

    void AddDummy(MapPoint spot)
    {
        var dummy = Instantiate(Resources.Load<GameObject>("Mascots/Mimic"), transform, false);
        dummy.name = "Dummy";
        dummy.transform.SetPositionAndRotation(spot.pos, Quaternion.Euler(0f, spot.yaw, 0f));
        MimicHunter.Dress(dummy);
        var body = dummy.AddComponent<CapsuleCollider>();
        body.center = Vector3.up;
        body.height = 2f;
        body.radius = 0.3f;
    }

    public void Begin()
    {
        Prepare();
        ShowChapter();
    }

    /// <summary>Every chapter opens with its own tape, once.</summary>
    void ShowChapter()
    {
        int bit = 1 << (Chapter - 1);
        if ((SaveSystem.Story.tapesSeen & bit) == 0)
        {
            SaveSystem.Story.tapesSeen |= bit;
            SaveSystem.Write();
            game.WatchTape(video.PlayFull("VHS_Chapter" + Chapter + ".mp4", Welcome));
        }
        else Welcome();
    }

    void Welcome()
    {
        game.Message("CHAPTER " + Chapter + ": " + StoryPlan.Chapters[Chapter - 1].ToUpperInvariant(), 6f);
        game.sound.Play("ding", 0.5f);
        Voice.Say("dir_ch" + Chapter);
        trapAt = Time.time + UnityEngine.Random.Range(70f, 100f);
    }

    bool Reached(StoryEvent happened)
    {
        for (int i = 0; i < StepIndex; i++) if (StoryPlan.Steps[i].then == happened) return true;
        return false;
    }

    /// <summary>Puts every door, monster and the player to the state of the current step.</summary>
    public void ResetRound()
    {
        moves.Clear();
        smashed.Clear();
        Escaped = false;
        bangDoor = null;
        darkUntil = tapeAt = 0f;
        foreach (var t in Movers())
        {
            t.SetPositionAndRotation(home[t].pos, home[t].rot);
            foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = true;
        }
        if (!Reached(StoryEvent.SealControl)) controlDoor.position += Vector3.up * 2.88f;
        if (!Reached(StoryEvent.SealLab)) labDoor.position += Vector3.up * 2.95f;
        if (Reached(StoryEvent.OpenFoundry)) foundryGate.position += Vector3.up * 3.9f;
        if (Reached(StoryEvent.OpenShutter)) shutter.position += Vector3.up * 3.45f;
        if (Reached(StoryEvent.OpenCoreGate))
        {
            exitNorth.position += Vector3.forward * 2.85f;
            exitSouth.position += Vector3.back * 2.85f;
        }
        foreach (var item in items) ShowDone(item, Done(item));
        alarm.Stop();
        game.player.adrenaline = false;

        // Every monster keeps to its own sector.
        Wake(Bubu, Chapter == 2 || (Chapter == 1 && StepIndex > 0), Chapter == 1 ? new Vector3(9f, 0f, 27f) : Map.Point("bubu").pos, 180f);
        Wake(Stalker, Chapter <= 2, Map.mannequins[stalkerSpot].pos, Map.mannequins[stalkerSpot].yaw);
        Wake(Ambusher, Chapter == 2, Map.mannequins[0].pos, Map.mannequins[0].yaw);
        Wake(Crawler, Chapter == 3, Map.Point("crawler").pos, 180f);
        Wake(Warden, Chapter == 4, Map.Point("warden").pos, 0f);
        Wake(Prototype, Chapter == 5, Map.Point("prototype").pos, 270f);

        var from = SpawnPoint();
        game.player.Place(from.pos, from.yaw);
        game.shift.noiseLevel = 0f;
        game.shift.isBeingChased = false;
        game.player.flashlight.enabled = true;
    }

    static void Wake(MapHunter hunter, bool awake, Vector3 position, float yaw)
    {
        hunter.gameObject.SetActive(awake);
        if (awake) hunter.Place(position, yaw);
    }

    /// <summary>In front of the last thing that was used, or at the start of the chapter.</summary>
    (Vector3 pos, float yaw) SpawnPoint()
    {
        if (StepIndex == 0) return (Map.Point("start").pos, Map.Point("start").yaw);
        // The chase began at this lever, far from the last step.
        if (Step.then == StoryEvent.StartMimicChase) return Floor(Map.Point("chase").pos, -60f);
        var last = StoryPlan.Steps[StepIndex - 1];
        if (last.chapter != Chapter)
        {
            if (Chapter == 3) return Floor(Map.Point("labs").pos, 0f);
            if (Chapter == 4) return Floor(Map.Point("control").pos, 180f);
            if (Chapter == 5) return Floor(Map.Point("core_in").pos, 90f);
        }
        var item = Array.Find(items, i => i.kind == last.kind && i.index == last.first);
        return Floor(item.transform.position + item.transform.forward * 1.1f, item.transform.eulerAngles.y + 180f);
    }

    static (Vector3, float) Floor(Vector3 near, float yaw) =>
        (NavMesh.SamplePosition(near, out var hit, 3f, NavMesh.AllAreas) ? hit.position + Vector3.up * 0.05f : near, yaw);

    public void Retry()
    {
        bool chase = Step.chase;
        if (chase)
        {
            StepIndex = StoryPlan.Checkpoint(StepIndex);
            Parts = 0;
            Save();
        }
        ResetRound();
        trapAt = Time.time + 60f;
        game.Message(chase ? "Once more. This time, do not look back." : "What you have done stays done.");
        Voice.Cue("director", "retry");
    }

    void Save()
    {
        SaveSystem.Story.step = StepIndex;
        SaveSystem.Write();
    }

    // -------------------------------------------------------------- things

    static bool Belongs(MissionItem item, StoryStep step) => item.kind == step.kind && item.index >= step.first && item.index < step.first + step.count;

    bool Done(MissionItem item)
    {
        if (item.kind == MissionItem.Kind.Tape) return HasTape;
        for (int i = 0; i < StepIndex; i++) if (Belongs(item, StoryPlan.Steps[i])) return true;
        return Belongs(item, Step) && (Parts >> (item.index - Step.first) & 1) != 0;
    }

    /// <summary>It is this thing's turn.</summary>
    bool Ready(MissionItem item) => !Escaped && Belongs(item, Step) && !Done(item);

    void ShowDone(MissionItem item, bool done)
    {
        if (item.kind == MissionItem.Kind.Card || item.kind == MissionItem.Kind.Tape) item.gameObject.SetActive(!done);
        else if (item.handle != null) item.handle.localRotation = item.kind == MissionItem.Kind.Valve ? Quaternion.Euler(0f, 0f, done ? 200f : 0f) : Quaternion.Euler(done ? 55f : -55f, 0f, 0f);
        var terminal = item.GetComponent<PuzzleTerminal>();
        if (terminal == null) return;
        terminal.solved = done;
        terminal.SetScreen(done ? Color.green : new Color(1f, 0.65f, 0.1f));
    }

    public string VerbOf(MissionItem item)
    {
        if (item.kind == MissionItem.Kind.Tape) return "TAKE";
        if (item.kind == MissionItem.Kind.Television) return HasTape ? "PLAY" : "";
        if (!Ready(item)) return "";
        switch (item.kind)
        {
            case MissionItem.Kind.Card: return "TAKE";
            case MissionItem.Kind.Reader: return "SWIPE";
            case MissionItem.Kind.Terminal: return "OPEN";
            case MissionItem.Kind.LabSwitch:
            case MissionItem.Kind.DoorSwitch: return "SEAL";
            default: return "HOLD";
        }
    }

    public string PromptOf(MissionItem item)
    {
        switch (item.kind)
        {
            case MissionItem.Kind.Tape: return "[E] Take the unlabelled tape";
            case MissionItem.Kind.Television: return HasTape ? "[E] Play the unlabelled tape" : "The player is empty";
        }
        if (Done(item)) return item.kind == MissionItem.Kind.Lever ? "The power is on" : "Done";
        if (!Ready(item)) return Locked(item.kind);
        switch (item.kind)
        {
            case MissionItem.Kind.Lever: return "[Hold E] Pull the lever";
            case MissionItem.Kind.Card: return "[E] Take the access card";
            case MissionItem.Kind.Reader: return "[E] Swipe the card";
            case MissionItem.Kind.Terminal: return "[E] Open the terminal";
            case MissionItem.Kind.LabSwitch: return "[E] SEAL THE LAB DOOR";
            case MissionItem.Kind.DoorSwitch: return "[E] SHUT THE DOOR";
            case MissionItem.Kind.Valve: return "[Hold E] Turn the coolant valve";
            case MissionItem.Kind.Lock: return "[Hold E] Release the lock";
            case MissionItem.Kind.Core: return "[Hold E] SHUT DOWN THE PROTOTYPE CORE";
            default: return "[Hold E] Throw the main switch";
        }
    }

    static string Locked(MissionItem.Kind kind)
    {
        switch (kind)
        {
            case MissionItem.Kind.Reader: return "You have no card for this reader";
            case MissionItem.Kind.Core: return "Three locks still hold the core";
            case MissionItem.Kind.LabSwitch:
            case MissionItem.Kind.DoorSwitch: return "The emergency door is locked";
            case MissionItem.Kind.Card: return "Not yet";
            default: return "No power. Something else comes first.";
        }
    }

    public void Use(MissionItem item)
    {
        if (item.kind == MissionItem.Kind.Tape)
        {
            SaveSystem.Story.secretTape = true;
            item.gameObject.SetActive(false);
            SaveSystem.Write();
            game.sound.Play("ding", 0.6f);
            game.Message("A tape without a label. The television in the lobby still works.");
            return;
        }
        if (item.kind == MissionItem.Kind.Television)
        {
            if (HasTape) WatchTelevision();
            return;
        }
        if (!Ready(item)) { game.sound.Play("door", 0.4f); return; }
        if (item.kind == MissionItem.Kind.Terminal)
        {
            var terminal = item.GetComponent<PuzzleTerminal>();
            terminal.puzzle = Puzzle.Create(Step.puzzle, UnityEngine.Random.Range(1, 100000), game.data);
            game.OpenPuzzle(terminal);
            return;
        }
        Finish(item);
    }

    /// <summary>The terminal accepted the answer.</summary>
    public void Solved(PuzzleTerminal terminal) => Finish(terminal.GetComponent<MissionItem>());

    void Finish(MissionItem item)
    {
        var step = Step;
        Parts |= 1 << (item.index - step.first);
        Sound(item);
        if (item.kind == MissionItem.Kind.Valve && item.handle != null) Turn(item.handle, Quaternion.AngleAxis(200f, item.handle.forward), 0.7f);
        else ShowDone(item, true);
        // Steel and current can be heard far away.
        if (item.kind == MissionItem.Kind.Lever || item.kind == MissionItem.Kind.Valve || item.kind == MissionItem.Kind.Lock) Alert(item.transform.position);
        if (Parts != step.All)
        {
            Save();
            game.Message(PartsDone + " of " + step.count + ". Something heard it.", 4f);
            Voice.Cue("director", "progress");
            return;
        }
        Advance(step);
    }

    void Sound(MissionItem item)
    {
        Vector3 at = item.transform.position;
        switch (item.kind)
        {
            case MissionItem.Kind.Card: game.sound.Play("ding", 0.6f); break;
            case MissionItem.Kind.Reader: game.sound.PlayAt("bip", at); break;
            case MissionItem.Kind.Terminal: game.sound.Play("ding", 0.6f); break;
            case MissionItem.Kind.Valve: game.sound.PlayAt("gate", at, 0.6f); break;
            default:
                game.sound.PlayAt("lever", at);
                game.sound.PlayAt("spark", at, 0.7f);
                break;
        }
    }

    /// <summary>The monster of this sector walks to the sound.</summary>
    void Alert(Vector3 place)
    {
        foreach (var h in Hunters()) if (h is PatrolHunter patrol && h.gameObject.activeSelf) patrol.Investigate(place);
    }

    void Advance(StoryStep done)
    {
        Parts = 0;
        if (StepIndex < StoryPlan.Steps.Length - 1) StepIndex++;
        Save();
        Happen(done.then);
        if (done.then != StoryEvent.None || Chase) return;
        game.Message(Step.objective, 5f);
        Voice.Cue("director", "progress");
    }

    void Happen(StoryEvent happened)
    {
        switch (happened)
        {
            case StoryEvent.WakeBubu:
                Wake(Bubu, true, new Vector3(9f, 0f, 27f), 180f);
                game.sound.PlayAt("toa", new Vector3(9f, 2f, 27f));
                game.Message("Someone else is on duty tonight.", 5f);
                Voice.Say("dir_wake");
                break;
            case StoryEvent.OpenFoundry:
                Slide(foundryGate, Vector3.up * 3.9f, 3.4f);
                game.sound.PlayAt("gate", foundryGate.position);
                Bubu.Place(Map.Point("bubu").pos, 0f);
                Wake(Ambusher, true, Map.mannequins[0].pos, Map.mannequins[0].yaw);
                tapeAt = Time.time + 2.2f;
                break;
            case StoryEvent.OpenShutter:
                Slide(shutter, Vector3.up * 3.45f, 3.2f);
                game.sound.PlayAt("gate", shutter.position);
                game.Message("The shutter is open. The generator is behind it.", 6f);
                Voice.Say("dir_shutter");
                break;
            case StoryEvent.StartMimicChase:
                Bubu.gameObject.SetActive(false);
                Stalker.gameObject.SetActive(false);
                Slide(shutter, home[shutter].pos - shutter.position, 0.5f);
                Slide(tunnelDoor, Vector3.up * 2.8f, 0.9f);
                game.sound.PlayAt("slam", shutter.position);
                game.sound.PlayAt("gate", tunnelDoor.position, 0.8f);
                StartChase();
                Ambusher.Wake();
                game.Message("EMERGENCY ALARM. The statue is moving. RUN!", 4f);
                Voice.Say("dir_alarm");
                break;
            case StoryEvent.SealLab:
                Slide(labDoor, home[labDoor].pos - labDoor.position, 0.28f);
                Ambusher.gameObject.SetActive(false);
                EndChase(labDoor);
                Wake(Crawler, true, Map.Point("crawler").pos, 180f);
                tapeAt = Time.time + 4.5f;
                break;
            case StoryEvent.OpenLabExit:
                Slide(labExit, Vector3.up * 2.95f, 1.1f);
                game.sound.PlayAt("gate", labExit.position);
                StartChase();
                // It comes from the far side of the labs, so there is always a head start.
                Crawler.Place(NavMesh.SamplePosition(new Vector3(-44f, -8f, 79f), out var hit, 3f, NavMesh.AllAreas) ? hit.position : Map.Point("crawler").pos, 90f);
                Crawler.Unleash();
                game.Message("It heard the door. RUN!", 4f);
                Voice.Say("dir_crawler");
                break;
            case StoryEvent.SealControl:
                Slide(controlDoor, home[controlDoor].pos - controlDoor.position, 0.28f);
                Crawler.gameObject.SetActive(false);
                EndChase(controlDoor);
                Wake(Warden, true, Map.Point("warden").pos, 0f);
                tapeAt = Time.time + 4.5f;
                break;
            case StoryEvent.OpenCoreGate:
                Slide(exitNorth, Vector3.forward * 2.85f, 4.5f);
                Slide(exitSouth, Vector3.back * 2.85f, 4.5f);
                game.sound.PlayAt("gate", (exitNorth.position + exitSouth.position) / 2f);
                Warden.gameObject.SetActive(false);
                Wake(Prototype, true, Map.Point("prototype").pos, 270f);
                tapeAt = Time.time + 3f;
                break;
            case StoryEvent.StartFinale:
                Slide(coreExit, Vector3.up * 4.2f, 2.6f);
                game.sound.PlayAt("gate", coreExit.position);
                game.sound.Play("slam", 0.8f);
                StartChase();
                Prototype.Place(NavMesh.SamplePosition(new Vector3(28f, 5f, 46f), out var spot, 4f, NavMesh.AllAreas) ? spot.position : Map.Point("prototype").pos, 90f);
                Prototype.Unleash();
                game.Message("THE CORE IS DYING. GET OUT!", 5f);
                Voice.Say("dir_finale");
                break;
        }
    }

    void StartChase()
    {
        alarm.Play();
        game.player.adrenaline = true;
        game.shift.isBeingChased = true;
    }

    void EndChase(Transform door)
    {
        game.sound.PlayAt("slam", door.position);
        bangDoor = door;
        bangAt = Time.time + 1.4f;
        bangUntil = Time.time + 16f;
        alarm.Stop();
        game.player.adrenaline = false;
        game.shift.isBeingChased = false;
        game.shift.noiseLevel = 0f;
        game.Message("The door holds. For now.", 4f);
        Voice.Say("dir_sealed");
    }

    /// <summary>The hunter breaks what stands in its way. Returns true at the moment of the impact.</summary>
    public bool Smash(Vector3 from)
    {
        foreach (var t in Movers())
        {
            bool barrier = Array.IndexOf(barriers, t) >= 0;
            if (!barrier && t != crouchGate || smashed.Contains(t)) continue;
            Vector3 to = t.position - from;
            if (Mathf.Abs(to.y) > 3f) continue;
            to.y = 0f;
            if (to.magnitude > 1.9f) continue;
            smashed.Add(t);
            foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = false;
            game.sound.PlayAt("slam", t.position, 0.8f);
            if (barrier) Slide(t, to.normalized * 1.3f + Vector3.up * 0.05f, 0.35f, Quaternion.Euler(70f * to.z, 25f, -70f * to.x));
            else Slide(t, Vector3.up * 1.45f, 0.18f, Quaternion.Euler(0f, 0f, 7f));
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------- television

    void WatchTelevision()
    {
        var view = Map.Point("tvview");
        var player = game.player;
        player.Place(view.pos, view.yaw);
        player.cam.transform.LookAt(Map.Point("tv").pos);
        game.WatchTape(video.PlayOnTelevision("VHS_Tape.mp4", () =>
        {
            player.cam.transform.localRotation = Quaternion.identity;
            game.Message("\"...the one with the clean uniform is NOT staff.\"", 6f);
        }));
    }

    // --------------------------------------------------- the Director's traps

    /// <summary>He cuts the light and calls the monster. It never happens during a chase or in a hiding place.</summary>
    public void SpringTrap()
    {
        trapAt = Time.time + UnityEngine.Random.Range(80f, 130f);
        darkUntil = Time.time + 7f;
        game.sound.Play("spark", 0.8f);
        game.sound.Play("toa", 0.4f);
        Alert(game.player.transform.position);
        Voice.Cue("director", "trap", true);
        game.Message("The lights are out. It knows where you are. Move!", 4f);
    }

    // -------------------------------------------------------------- world

    /// <summary>A random place in the sector of the current chapter.</summary>
    public Vector3 PatrolPoint()
    {
        for (int i = 0; i < 14; i++)
        {
            Vector3 wish = Wish();
            if (NavMesh.SamplePosition(wish, out var hit, 1.5f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - wish.y) < 1.2f) return hit.position;
        }
        return Map.Point(Chapter <= 2 ? "bubu" : Chapter == 3 ? "crawler" : Chapter == 4 ? "warden" : "prototype").pos;
    }

    Vector3 Wish()
    {
        float X(float a, float b) => UnityEngine.Random.Range(a, b);
        switch (Chapter)
        {
            case 1: return new Vector3(X(-15f, 15f), 0f, X(3f, 29f));
            // One time in six it looks into the lobby.
            case 2: return UnityEngine.Random.value < 0.17f ? new Vector3(X(-12f, 9f), 0f, X(3f, 26f)) : new Vector3(X(-58f, -22f), 0f, X(2f, 30f));
            case 3: return new Vector3(X(-57f, -9f), -8f, X(73f, 103f));
            case 4: return new Vector3(X(0f, 21f), 5f, X(48f, 69f));
            default:
                float a = X(0f, 6.283f), r = X(9.5f, 18f);
                return new Vector3(44f + Mathf.Cos(a) * r, 5f, 40f + Mathf.Sin(a) * r);
        }
    }

    /// <summary>The place of a dummy that is far away from the player. Next to another dummy it does not stand out.</summary>
    public (Vector3 pos, float yaw) FarDummySpot()
    {
        Vector3 best = dummySpots[0];
        float far = -1f;
        foreach (var spot in dummySpots)
        {
            float d = Vector3.Distance(spot, game.player.transform.position) * UnityEngine.Random.Range(0.7f, 1f);
            if (d <= far) continue;
            far = d;
            best = spot;
        }
        if (NavMesh.SamplePosition(best + new Vector3(1.1f, 0f, 0.5f), out var hit, 1.5f, NavMesh.AllAreas)) best = hit.position;
        return (best, UnityEngine.Random.Range(0f, 360f));
    }

    void Slide(Transform what, Vector3 by, float seconds, Quaternion? turn = null)
    {
        moves.RemoveAll(m => m.what == what);
        moves.Add(new Move { what = what, from = what.position, to = what.position + by, turnFrom = what.rotation, turnTo = (turn ?? Quaternion.identity) * what.rotation, start = Time.time, seconds = seconds });
    }

    void Turn(Transform what, Quaternion by, float seconds) => Slide(what, Vector3.zero, seconds, by);

    /// <summary>The editor finishes every movement at once.</summary>
    public void FinishMoves()
    {
        foreach (var m in moves) m.what.SetPositionAndRotation(m.to, m.turnTo);
        moves.Clear();
    }

    /// <summary>The editor and the automated test start at any step.</summary>
    public void JumpTo(int step)
    {
        StepIndex = step;
        Parts = 0;
        ResetRound();
    }

    void Update()
    {
        if (Map == null) return;
        for (int i = moves.Count - 1; i >= 0; i--)
        {
            var m = moves[i];
            float t = Mathf.Clamp01((Time.time - m.start) / m.seconds);
            float eased = t * t * (3f - 2f * t);
            m.what.SetPositionAndRotation(Vector3.Lerp(m.from, m.to, eased), Quaternion.Slerp(m.turnFrom, m.turnTo, eased));
            if (t >= 1f) moves.RemoveAt(i);
        }
        LightLamps();
        if (game.State != GameState.Playing) return;
        Vector3 at = game.player.transform.position;
        game.player.metalFloor = at.z > 32f;

        if (tapeAt > 0f && Time.time > tapeAt)
        {
            tapeAt = 0f;
            ShowChapter();
            return;
        }
        if (bangDoor != null && Time.time > bangAt)
        {
            bangAt = Time.time + UnityEngine.Random.Range(1.6f, 3.6f);
            game.sound.PlayAt("slam", bangDoor.position, 0.7f);
            if (Time.time > bangUntil) bangDoor = null;
        }
        if (Chase)
        {
            game.shift.isBeingChased = true;
            if (Step.kind == MissionItem.Kind.Exit && at.x > Map.Point("way_out").pos.x) Escape();
            return;
        }
        UpdateNoise();
        if (Time.time > trapAt && tapeAt <= 0f && !game.shift.isBeingChased && game.player.Hidden == null && Nearest != null) SpringTrap();
    }

    /// <summary>Too much noise calls the monster of the sector. The chase starts only when it sees the player.</summary>
    void UpdateNoise()
    {
        bool hunted = false;
        foreach (var h in Hunters()) hunted |= h.gameObject.activeSelf && h.Hunting;
        if (game.shift.isBeingChased && !hunted)
        {
            Alert(game.player.transform.position);
            game.shift.noiseLevel = 45f;
            game.Message("Something heard you.", 3f);
        }
        game.shift.isBeingChased = hunted;
    }

    void Escape()
    {
        Escaped = true;
        alarm.Stop();
        SaveSystem.ResetStory();
        SaveSystem.Story.finished = true;
        SaveSystem.Write();
        game.FinishStory();
    }

    /// <summary>Flicker, the red pulse of the alarm, and only the lamps near the player burn. The closest ones cast shadows.</summary>
    public void LightLamps()
    {
        Vector3 eye = game.player.cam.transform.position;
        float pulse = 0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 3.4f)), 2f);
        bool dark = Time.time < darkUntil;
        int first = -1, second = -1;
        float a = 14f * 14f, b = a;
        for (int i = 0; i < lamps.Length; i++)
        {
            var source = Map.lights[i];
            var lamp = lamps[i];
            float away = (source.pos - eye).sqrMagnitude;
            bool near = away < LightRange * LightRange;
            if (lamp.enabled != near) lamp.enabled = near;
            if (lamp.shadows != LightShadows.None) lamp.shadows = LightShadows.None;
            if (!near) continue;
            if (away < a) { second = first; b = a; first = i; a = away; }
            else if (away < b) { second = i; b = away; }
            float power = source.power * LampPower;
            if (source.flicker > 0f && Mathf.PerlinNoise(Time.time * 7f, i * 3.1f) < source.flicker * 0.75f) power *= 0.12f;
            bool narrow = source.pos.z > 33f;
            lamp.color = Chase || dark ? AlarmRed : Shapes.Hex(source.color);
            lamp.intensity = Chase ? source.power * LampPower * pulse * (narrow ? 1.5f : 1f) : dark ? power * 0.05f : power;
        }
        // Phones have no budget for them.
        if (GameInput.Touch) return;
        if (first >= 0) lamps[first].shadows = LightShadows.Soft;
        if (second >= 0 && ShadowLamps > 1) lamps[second].shadows = LightShadows.Soft;
    }
}

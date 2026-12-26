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
/// The story on the big map. Mission 1: three power levers. Mission 2: the third lever starts the alarm,
/// the gate falls shut and the Mimic chases the player through the tunnel to the control room.
/// </summary>
public class TamanMission : MonoBehaviour
{
    public enum Stage { Explore, Chase, Control, Escaped }

    public const int Levers = 3;
    const string SaveKey = "story-levers", TapeKey = "story-tape", IntroKey = "story-intro";
    const float LightRange = 34f;
    /// <summary>The halls are large, so every lamp of map.json shines brighter than in the corridors.</summary>
    public const float LampPower = 3.2f;

    public GameDirector game;
    public TextAsset mapJson;
    public Light[] lamps;
    public Transform shutter, tunnelDoor, crouchGate, controlDoor, exitNorth, exitSouth;
    public Transform[] barriers;
    public MissionItem[] items;
    public TapePlayer video;
    public ParticleSystem[] steam;

    public MapData Map { get; private set; }
    public Stage State { get; private set; }
    public int Pulled { get; private set; }
    public bool HasTape { get; private set; }
    public MimicHunter Ambusher { get; private set; }
    public MimicHunter Stalker { get; private set; }
    public BubuHunter Bubu { get; private set; }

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
    float bangAt;
    int stalkerSpot;

    public int LeverCount => (Pulled & 1) + (Pulled >> 1 & 1) + (Pulled >> 2 & 1);

    public string Objective => State switch
    {
        Stage.Explore when LeverCount < 2 => "Tarik tuas daya di lobi dan gudang",
        Stage.Explore => "Tarik tuas terakhir di ruang generator",
        Stage.Chase => "LARI KE RUANG KENDALI. Tutup pintu darurat!",
        Stage.Control => "Nyalakan saklar utama, lalu keluar",
        _ => ""
    };

    /// <summary>The closest monster, for the hiding places and the torch.</summary>
    public IHunter Nearest
    {
        get
        {
            MapHunter best = null;
            foreach (var h in new MapHunter[] { Bubu, Stalker, Ambusher })
                if (h != null && h.gameObject.activeSelf && (best == null || Score(h) < Score(best))) best = h;
            return best;
        }
    }

    float Score(MapHunter h) => h.DistanceTo(game.player) - (h.Hunting ? 100f : 0f);

    public static bool HasSave => PlayerPrefs.GetInt(SaveKey, 0) != 0 || PlayerPrefs.GetInt(TapeKey, 0) != 0;

    public static void ClearSave()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.DeleteKey(TapeKey);
        PlayerPrefs.DeleteKey(IntroKey);
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------- start

    public void Prepare()
    {
        Map = MapData.Parse(mapJson.text);
        foreach (var t in Movers()) home[t] = (t.position, t.rotation);
        foreach (var item in items) if (item.handle != null) home[item.handle] = (item.handle.position, item.handle.rotation);
        Pulled = PlayerPrefs.GetInt(SaveKey, 0) & 3; // the chase always starts from its lever
        HasTape = PlayerPrefs.GetInt(TapeKey, 0) != 0;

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
        Bubu = BubuHunter.Create(this, Map.Point("bubu").pos);

        alarm = gameObject.AddComponent<AudioSource>();
        alarm.clip = game.sound.Find("alarm");
        alarm.loop = true;
        alarm.volume = 0.5f;
        ResetRound(false);
    }

    IEnumerable<Transform> Movers()
    {
        yield return shutter;
        yield return tunnelDoor;
        yield return crouchGate;
        yield return controlDoor;
        yield return exitNorth;
        yield return exitSouth;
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
        if (PlayerPrefs.GetInt(IntroKey, 0) == 0)
        {
            PlayerPrefs.SetInt(IntroKey, 1);
            game.WatchTape(video.PlayFull("VHS_Intro.mp4", Welcome));
        }
        else Welcome();
    }

    void Welcome()
    {
        game.Message(LeverCount < 2 ? "Patung petugas itu... jangan membelakanginya terlalu lama." : "Pintu gulung di gudang sudah terbuka.", 7f);
        game.sound.Play("ding", 0.5f);
    }

    /// <summary>Puts every door, monster and the player back to the last checkpoint.</summary>
    public void ResetRound(bool chaseLost)
    {
        moves.Clear();
        smashed.Clear();
        State = Stage.Explore;
        foreach (var t in Movers())
        {
            t.SetPositionAndRotation(home[t].pos, home[t].rot);
            foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = true;
        }
        controlDoor.position += Vector3.up * 2.88f; // stands open until the player shuts it
        if (LeverCount >= 2) shutter.position += Vector3.up * 3.45f;
        foreach (var item in items)
        {
            if (item.kind == MissionItem.Kind.Tape) item.gameObject.SetActive(!HasTape);
            if (item.kind == MissionItem.Kind.Lever) Turn(item, (Pulled >> item.index & 1) != 0);
        }
        alarm.Stop();
        game.player.adrenaline = false;

        Ambusher.gameObject.SetActive(true);
        Ambusher.Place(Map.mannequins[0].pos, Map.mannequins[0].yaw);
        Stalker.gameObject.SetActive(true);
        Stalker.Place(Map.mannequins[stalkerSpot].pos, Map.mannequins[stalkerSpot].yaw);
        Bubu.gameObject.SetActive(true);
        Bubu.Place(Map.Point("bubu").pos, 0f);

        var from = Map.Point(chaseLost ? "chase" : "start");
        game.player.Place(from.pos + Vector3.up * 0.05f, chaseLost ? -60f : from.yaw);
        game.shift.noiseLevel = 0f;
        game.shift.isBeingChased = false;
        game.player.flashlight.enabled = true;
    }

    void Turn(MissionItem item, bool down) => item.handle.localRotation = Quaternion.Euler(down ? 55f : -55f, 0f, 0f);

    public void Retry()
    {
        bool chase = State == Stage.Chase;
        if (chase) Pulled &= 3;
        ResetRound(chase);
        game.Message(chase ? "Tarik tuasnya lagi. Kali ini, jangan menoleh." : "Tuas yang sudah ditarik tetap menyala.");
    }

    // -------------------------------------------------------------- things

    public string VerbOf(MissionItem item)
    {
        switch (item.kind)
        {
            case MissionItem.Kind.Lever: return (Pulled >> item.index & 1) != 0 ? "" : "TAHAN";
            case MissionItem.Kind.Tape: return "AMBIL";
            case MissionItem.Kind.Television: return HasTape ? "PUTAR" : "";
            case MissionItem.Kind.DoorSwitch: return State == Stage.Chase ? "TUTUP" : "";
            default: return State == Stage.Control ? "TAHAN" : "";
        }
    }

    public string PromptOf(MissionItem item)
    {
        switch (item.kind)
        {
            case MissionItem.Kind.Lever: return (Pulled >> item.index & 1) != 0 ? "Daya menyala" : "[Tahan E] Tarik tuas daya";
            case MissionItem.Kind.Tape: return "[E] Ambil pita VHS";
            case MissionItem.Kind.Television: return HasTape ? "[E] Putar pita VHS" : "Pemutar kosong. Ada pita di gudang?";
            case MissionItem.Kind.DoorSwitch: return State == Stage.Chase ? "[E] TUTUP PINTU DARURAT" : "Pintu darurat terkunci";
            default: return State == Stage.Control ? "[Tahan E] Saklar utama" : "Tutup pintu darurat dulu!";
        }
    }

    public void Use(MissionItem item)
    {
        switch (item.kind)
        {
            case MissionItem.Kind.Lever:
                Pull(item);
                break;
            case MissionItem.Kind.Tape:
                HasTape = true;
                item.gameObject.SetActive(false);
                Save();
                game.sound.Play("ding", 0.6f);
                game.Message("Pita VHS tanpa label. TV di lobi masih menyala.");
                break;
            case MissionItem.Kind.Television:
                if (HasTape) WatchTelevision();
                break;
            case MissionItem.Kind.DoorSwitch:
                if (State == Stage.Chase) ShutDoor();
                break;
            case MissionItem.Kind.MainSwitch:
                if (State == Stage.Control) OpenExit();
                break;
        }
    }

    void Save()
    {
        PlayerPrefs.SetInt(SaveKey, Pulled & 3);
        PlayerPrefs.SetInt(TapeKey, HasTape ? 1 : 0);
        PlayerPrefs.Save();
    }

    void Pull(MissionItem lever)
    {
        if ((Pulled >> lever.index & 1) != 0) return;
        Pulled |= 1 << lever.index;
        Turn(lever, true);
        game.sound.PlayAt("lever", lever.transform.position);
        game.sound.PlayAt("spark", lever.transform.position, 0.7f);
        Save();
        if (LeverCount == Levers) { StartChase(); return; }
        // The current can be heard far away.
        Bubu.Investigate(lever.transform.position);
        if (LeverCount == 2)
        {
            Slide(shutter, Vector3.up * 3.45f, 3.2f);
            game.sound.PlayAt("gate", shutter.position);
            game.Message("Dua tuas menyala. Pintu gulung di ujung gudang terbuka.", 6f);
        }
        else game.Message("Satu tuas menyala. Sesuatu mendengarnya.", 5f);
    }

    void StartChase()
    {
        State = Stage.Chase;
        Bubu.gameObject.SetActive(false);
        Stalker.gameObject.SetActive(false);
        Slide(shutter, home[shutter].pos - shutter.position, 0.5f);
        Slide(tunnelDoor, Vector3.up * 2.8f, 0.9f);
        game.sound.PlayAt("slam", shutter.position);
        game.sound.PlayAt("gate", tunnelDoor.position, 0.8f);
        alarm.Play();
        game.player.adrenaline = true;
        game.shift.isBeingChased = true;
        Ambusher.Wake();
        game.Message("ALARM DARURAT. Patung itu bergerak. LARI!", 4f);
    }

    void ShutDoor()
    {
        State = Stage.Control;
        Slide(controlDoor, home[controlDoor].pos - controlDoor.position, 0.28f);
        game.sound.PlayAt("slam", controlDoor.position);
        // It never ends up on the wrong side of the door.
        if (Ambusher.transform.position.z < 47.4f) Ambusher.Place(new Vector3(home[controlDoor].pos.x, 5f, 48f), 180f);
        Ambusher.Wake();
        bangAt = Time.time + 1.4f;
        alarm.volume = 0.18f;
        game.player.adrenaline = false;
        game.shift.isBeingChased = false;
        game.shift.noiseLevel = 0f;
        game.Message("Pintu tertahan. Nyalakan saklar utama!", 5f);
    }

    void OpenExit()
    {
        State = Stage.Escaped;
        alarm.Stop();
        Slide(exitNorth, Vector3.forward * 2.85f, 4.5f);
        Slide(exitSouth, Vector3.back * 2.85f, 4.5f);
        game.sound.PlayAt("gate", (exitNorth.position + exitSouth.position) / 2f);
        game.sound.Play("lever");
        game.Message("Gerbang terbuka. Keluar!", 6f);
    }

    /// <summary>The Mimic breaks what stands in its way. Returns true at the moment of the impact.</summary>
    public bool Smash(Vector3 from)
    {
        foreach (var t in Movers())
        {
            bool barrier = Array.IndexOf(barriers, t) >= 0;
            if (!barrier && t != crouchGate || smashed.Contains(t)) continue;
            Vector3 to = t.position - from;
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
            game.Message("\"...yang seragamnya rapi, bukan petugas.\"", 6f);
        }));
    }

    // -------------------------------------------------------------- world

    public Vector3 PatrolPoint()
    {
        for (int i = 0; i < 12; i++)
        {
            var wish = new Vector3(UnityEngine.Random.Range(-58f, -22f), 0f, UnityEngine.Random.Range(2f, 30f));
            // One time in five it looks into the lobby.
            if (UnityEngine.Random.value < 0.2f) wish = new Vector3(UnityEngine.Random.Range(-12f, 9f), 0f, UnityEngine.Random.Range(3f, 26f));
            if (NavMesh.SamplePosition(wish, out var hit, 1.5f, NavMesh.AllAreas) && hit.position.y < 1f) return hit.position;
        }
        return Map.Point("bubu").pos;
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

    /// <summary>The editor finishes every movement at once.</summary>
    public void FinishMoves()
    {
        foreach (var m in moves) m.what.SetPositionAndRotation(m.to, m.turnTo);
        moves.Clear();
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
        alarm.volume = State == Stage.Chase ? 0.5f : 0.18f;
        game.player.metalFloor = game.player.transform.position.z > 32f;

        if (State == Stage.Explore)
        {
            // Too much noise calls Bubu. The chase starts only when it sees the player.
            if (game.shift.isBeingChased && !Bubu.Hunting && !Stalker.Hunting)
            {
                Bubu.Investigate(game.player.transform.position);
                game.shift.noiseLevel = 45f;
                game.Message("Sesuatu di gudang mendengarmu.", 3f);
            }
            game.shift.isBeingChased = Bubu.Hunting || Stalker.Hunting;
        }
        if (State == Stage.Control && Time.time > bangAt)
        {
            bangAt = Time.time + UnityEngine.Random.Range(1.6f, 3.6f);
            game.sound.PlayAt("slam", controlDoor.position, 0.7f);
        }
        if (State == Stage.Escaped && game.player.transform.position.x > 14.5f && game.player.transform.position.z > 34f)
        {
            ClearSave();
            game.FinishStory();
        }
    }

    /// <summary>Flicker, the red pulse of the alarm, and only the lamps near the player burn.</summary>
    public void LightLamps()
    {
        Vector3 eye = game.player.cam.transform.position;
        bool red = State == Stage.Chase;
        float pulse = 0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 3.4f)), 2f);
        for (int i = 0; i < lamps.Length; i++)
        {
            var source = Map.lights[i];
            var lamp = lamps[i];
            bool near = (source.pos - eye).sqrMagnitude < LightRange * LightRange;
            if (lamp.enabled != near) lamp.enabled = near;
            if (!near) continue;
            float power = source.power * LampPower;
            if (source.flicker > 0f && Mathf.PerlinNoise(Time.time * 7f, i * 3.1f) < source.flicker * 0.75f) power *= 0.12f;
            bool tunnel = source.pos.z > 33f;
            lamp.color = red ? new Color(1f, 0.09f, 0.05f) : Shapes.Hex(source.color);
            lamp.intensity = red ? source.power * LampPower * pulse * (tunnel ? 1.5f : 1f) : power;
        }
    }
}

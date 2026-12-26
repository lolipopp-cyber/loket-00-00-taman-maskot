using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

/// <summary>Checks and pictures of the big map. It calls the game code step by step and never enters Play Mode.</summary>
public static partial class ArtStudio
{
    static GameDirector OpenMap()
    {
        SaveSystem.FileName = "check-progress.json";
        SaveSystem.Delete();
        EditorSceneManager.OpenScene(MapSetup.ScenePath);
        var game = Object.FindFirstObjectByType<GameDirector>();
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game.voice, "Awake");
        Call(game, "Awake");
        game.save = new SaveData();
        Set(game, "State", GameState.Playing);
        game.mission.Prepare();
        Physics.SyncTransforms();
        return game;
    }

    static void Story(bool ok, string what)
    {
        if (!ok) throw new Exception("Map FAILED: " + what);
        Debug.Log("Map OK: " + what);
    }

    static MissionItem Item(TamanMission mission, MissionItem.Kind kind, int index = 0) => mission.items.First(i => i.kind == kind && i.index == index);

    static Vector3 OnMesh(Vector3 p, float reach = 2.5f)
    {
        if (!NavMesh.SamplePosition(p, out var hit, reach, NavMesh.AllAreas)) throw new Exception("No NavMesh near " + p);
        return hit.position;
    }

    /// <summary>Walks the real CharacterController along the NavMesh path. It jumps and crouches only when it is told to.</summary>
    static void Walk(GameDirector game, Vector3 goal, bool jump, bool crouch, string what)
    {
        var body = game.player.GetComponent<CharacterController>();
        var path = new NavMeshPath();
        NavMesh.CalculatePath(OnMesh(body.transform.position), OnMesh(goal), NavMesh.AllAreas, path);
        Story(path.status == NavMeshPathStatus.PathComplete, "path to " + what);
        const float dt = 0.03f;
        float fall = 0f, length = 0f;
        int corner = 1, stuck = 0;
        for (int step = 0; step < 6000 && corner < path.corners.Length; step++)
        {
            Vector3 before = body.transform.position, to = path.corners[corner] - before;
            to.y = 0f;
            if (to.magnitude < 0.25f) { corner++; stuck = 0; continue; }
            bool low = crouch && Mathf.Abs(before.z - 48f) < 1.6f && before.x < -29f;
            game.player.Bend(low);
            bool barrier = jump && game.mission.barriers.Any(b => Mathf.Abs(b.position.x - before.x) < 0.95f && Mathf.Abs(b.position.z - before.z) < 1.7f && Vector3.Dot(b.position - before, to) > 0f);
            if (body.isGrounded) fall = barrier ? 4.6f : -1f;
            else fall -= 9.8f * dt;
            body.Move((to.normalized * (low ? 1.7f : 4f) + Vector3.up * fall) * dt);
            Physics.SyncTransforms();
            Vector3 moved = body.transform.position - before;
            moved.y = 0f;
            length += moved.magnitude;
            stuck = moved.magnitude < 0.02f ? stuck + 1 : 0;
            if (stuck > 60) throw new Exception("Map FAILED: stuck at " + before + " on the way to " + what);
        }
        Story(corner >= path.corners.Length, "walked " + length.ToString("0") + " m to " + what);
    }

    static void Reach(GameDirector game, MissionItem item)
    {
        Vector3 eye = game.player.transform.position + Vector3.up * 1.65f;
        game.player.cam.transform.position = eye;
        game.player.cam.transform.LookAt(item.transform.position);
        Physics.SyncTransforms();
        Run(game.player, "FindTarget");
        Story(game.player.Target == item, "the hand reaches " + item.name + " at " + Vector3.Distance(eye, item.transform.position).ToString("0.0") + " m");
        Story(item.Verb != "", item.name + " says " + item.Verb);
        item.Interact(game);
        game.mission.FinishMoves();
        Physics.SyncTransforms();
    }

    static Vector3 Before(MissionItem item, float distance = 1f) => item.transform.position + item.transform.forward * distance;

    /// <summary>Batch mode: -executeMethod ArtStudio.CheckMap</summary>
    public static void CheckMap()
    {
        var game = OpenMap();
        try
        {
            var mission = game.mission;
            var map = mission.Map;
            Story(map.lights.Length == mission.lamps.Length && map.points.Length > 10, "map.json fits the scene");
            foreach (var m in map.mannequins) OnMesh(m.pos, 1.5f);
            foreach (var h in map.hides) OnMesh(h.pos + Quaternion.Euler(0f, h.yaw, 0f) * Vector3.forward, 1f);
            Story(true, "dummies and lockers stand on the floor");
            var hidden = Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None);
            Story(hidden.Length == map.hides.Length, hidden.Length + " hiding places");
            Story(Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).All(r => r.sharedMaterials.All(m => m != null)), "no missing material");

            Expect(mission, 1, "Card");
            Walk(game, map.Point("tvview").pos, false, false, "the television");
            Story(Item(mission, MissionItem.Kind.Television).Verb == "", "no tape yet");
            Story(!mission.Bubu.gameObject.activeSelf && Item(mission, MissionItem.Kind.Lever, 0).Verb == "", "the first lever waits for the card");

            // Chapter 1
            Do(game, MissionItem.Kind.Card, 0);
            Story(mission.Bubu.gameObject.activeSelf, "the card wakes Bubu");
            Do(game, MissionItem.Kind.Lever, 0);
            Story(mission.Bubu.Checking, "Bubu hears the lever");
            Story(Wall(-22f, 1.5f, 12.5f, -16f, 1.5f, 12.5f), "the foundry gate is shut");
            Do(game, MissionItem.Kind.Terminal, 0);
            Story(!Wall(-22f, 1.5f, 12.5f, -16f, 1.5f, 12.5f) && mission.Chapter == 2, "the terminal opens the foundry");

            // Chapter 2
            Do(game, MissionItem.Kind.Tape, 0);
            Story(mission.HasTape && Item(mission, MissionItem.Kind.Television).Verb != "", "the tape is taken");
            Do(game, MissionItem.Kind.Lever, 1);
            Do(game, MissionItem.Kind.Card, 1);
            Do(game, MissionItem.Kind.Reader, 1);
            Story(!Wall(-54f, 1f, 31f, -54f, 1f, 35f), "the card opens the shutter");
            SaveSystem.Reload();
            Story(SaveSystem.Story.step == mission.StepIndex && SaveSystem.Story.secretTape, "the JSON file holds step " + SaveSystem.Story.step);
            Do(game, MissionItem.Kind.Lever, 2);
            Story(mission.Chase && mission.Ambusher.State == MimicHunter.Mode.Reveal && Wall(-54f, 1f, 31f, -54f, 1f, 35f), "the generator starts the chase and the shutter falls");
            Story(game.player.adrenaline && game.shift.isBeingChased, "adrenaline and alarm");
            Story(Wall(-31.6f, 1.5f, 46f, -31.6f, 1.5f, 50f), "the gate is closed at head height");
            Story(StoryPlan.Checkpoint(mission.StepIndex) == mission.StepIndex - 1, "a chase has no checkpoint");
            Do(game, MissionItem.Kind.LabSwitch, 0, true);
            Story(Wall(-31.6f, 1f, 52.6f, -31.6f, 1f, 55.5f) && !mission.Ambusher.gameObject.activeSelf && mission.Chapter == 3, "the lab door is sealed");

            // Chapter 3
            for (int i = 0; i < 3; i++) Do(game, MissionItem.Kind.Valve, i);
            Do(game, MissionItem.Kind.Terminal, 1);
            Do(game, MissionItem.Kind.Card, 2);
            Story(Wall(-26.6f, -7f, 73.5f, -26.6f, -7f, 70f), "the service ramp is shut");
            Do(game, MissionItem.Kind.Reader, 2);
            Story(!Wall(-26.6f, -7f, 73.5f, -26.6f, -7f, 71f) && mission.Chase && mission.Crawler.Hunting, "the reader opens the ramp and the Crawler comes");
            Do(game, MissionItem.Kind.DoorSwitch, 0, true);
            Story(Wall(-3.6f, 6f, 45f, -3.6f, 6f, 47.5f) && mission.Chapter == 4 && mission.Warden.gameObject.activeSelf, "the control room is sealed");

            // Chapter 4
            for (int i = 3; i < 6; i++) Do(game, MissionItem.Kind.Lever, i);
            Do(game, MissionItem.Kind.Terminal, 2);
            Story(Wall(10f, 6f, 40f, 15f, 6f, 40f), "the core gate is shut");
            Do(game, MissionItem.Kind.MainSwitch, 0);
            Story(!Wall(10f, 6f, 40f, 15f, 6f, 40f) && mission.Chapter == 5 && mission.Prototype.gameObject.activeSelf, "the main switch opens the core");

            // Chapter 5
            for (int i = 0; i < 3; i++) Do(game, MissionItem.Kind.Lock, i);
            Do(game, MissionItem.Kind.Core, 0);
            Story(mission.Chase && mission.Prototype.Hunting && !Wall(61f, 6f, 40f, 67f, 6f, 40f), "the core is down and the way out is open");
            Walk(game, map.Point("way_out").pos + Vector3.right, false, false, "the way out");
            Run(mission, "Escape");
            Story(mission.Escaped && game.State == GameState.Ending && SaveSystem.Story.finished && !SaveSystem.Story.Started, "escaped");

            // Every step can be loaded and retried
            Set(game, "State", GameState.Playing);
            for (int step = 0; step < StoryPlan.Steps.Length; step++)
            {
                mission.JumpTo(step);
                if (StoryPlan.Steps[step].chase) mission.Retry();
                Physics.SyncTransforms();
                Vector3 at = game.player.transform.position;
                Story(!Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.4f, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore) || Alone(game), "step " + step + " starts at a free place " + at);
                var next = mission.items.FirstOrDefault(m => m.Verb != "" && m.kind != MissionItem.Kind.Tape && m.kind != MissionItem.Kind.Television);
                var path = new NavMeshPath();
                NavMesh.CalculatePath(OnMesh(at), OnMesh(Before(next)), NavMesh.AllAreas, path);
                Story(path.status == NavMeshPathStatus.PathComplete, "step " + step + " can go on to " + next.name);
                foreach (var h in new MapHunter[] { mission.Bubu, mission.Crawler, mission.Warden, mission.Prototype })
                    if (h.gameObject.activeSelf) Story(h.DistanceTo(game.player) > 8f, h.name + " is " + h.DistanceTo(game.player).ToString("0") + " m away");
            }

            for (int i = 0; i <= 5; i++)
            {
                string file = i == 0 ? "VHS_Tape.mp4" : "VHS_Chapter" + i + ".mp4", at = Application.streamingAssetsPath + "/" + file;
                if (!File.Exists(at)) { Debug.LogWarning("Map: no " + file + " yet"); continue; }
                var clip = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/StreamingAssets/" + file);
                Debug.Log("Map video " + file + " " + new FileInfo(at).Length / 1024 + " KB" + (clip != null ? ", " + clip.width + "x" + clip.height + " " + clip.length.ToString("0.0") + " s" : ""));
            }
            CheckVoices(game);
            CheckMimic();
            Debug.Log("Map checks done");
        }
        finally { SaveSystem.Delete(); }
    }

    static bool Wall(float x0, float y0, float z0, float x1, float y1, float z1) => Physics.Linecast(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));

    static void Expect(TamanMission mission, int chapter, string what) => Story(mission.Chapter == chapter && mission.Step.kind.ToString() == what, "chapter " + chapter + " waits for " + what);

    /// <summary>Only the player itself is in the way.</summary>
    static bool Alone(GameDirector game)
    {
        Vector3 at = game.player.transform.position;
        return Physics.OverlapCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.4f, 0.3f, ~0, QueryTriggerInteraction.Ignore).All(c => c.transform == game.player.transform);
    }

    /// <summary>Walks to a thing, touches it and answers the terminal.</summary>
    static void Do(GameDirector game, MissionItem.Kind kind, int index, bool chase = false)
    {
        var mission = game.mission;
        var item = Item(mission, kind, index);
        int step = mission.StepIndex;
        Walk(game, Before(item), chase, chase, item.name);
        Reach(game, item);
        if (kind != MissionItem.Kind.Terminal) return;
        Story(game.State == GameState.Puzzle, item.name + " asks a " + game.Active.puzzle.kind + " question");
        Story(!game.Submit("wrong") && mission.StepIndex == step && game.State == GameState.Playing, "a wrong answer is refused");
        item.Interact(game);
        Story(game.Submit(game.Active.puzzle.answer) && mission.StepIndex == step + 1, "the right answer is accepted");
        mission.FinishMoves();
        Physics.SyncTransforms();
    }

    static void CheckVoices(GameDirector game)
    {
        var lines = JsonUtility.FromJson<VoiceScript>(game.voice.script.text).lines;
        foreach (var line in lines)
        {
            var clip = game.sound.Find(line.id);
            if (clip == null || Mathf.Abs(clip.length - line.seconds) > 0.3f) throw new Exception("Map FAILED: voice " + line.id);
        }
        foreach (string who in new[] { "bubu", "mimic", "crawler", "warden", "prototype" })
            foreach (string cue in new[] { "hide", "torch", "chase", "lost", "caught" })
                if (game.voice.Pick(who + "_" + cue) == null) throw new Exception("Map FAILED: no line " + who + " " + cue);
        foreach (string cue in new[] { "progress", "hide", "trap", "caught", "retry" }) if (game.voice.Pick("director_" + cue) == null) throw new Exception("Map FAILED: no line of the Director for " + cue);
        for (int i = 1; i <= 5; i++) if (game.voice.Line("dir_ch" + i) == null) throw new Exception("Map FAILED: chapter " + i + " has no words");
        Story(true, lines.Length + " voice lines, " + lines.Sum(l => l.seconds).ToString("0") + " s");
    }

    static void CheckMimic()
    {
        var mission = Object.FindFirstObjectByType<GameDirector>().mission;
        foreach (var hunter in new MapHunter[] { mission.Bubu, mission.Stalker, mission.Crawler, mission.Warden, mission.Prototype })
        {
            hunter.gameObject.SetActive(true);
            foreach (string state in MascotAnimator.Clips)
            {
                Pose(hunter, state, 0.05f);
                Vector3 a = hunter.Head.position;
                Pose(hunter, state, 0.4f);
                Story(hunter.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName(state), hunter.name + " plays " + state + ", head at " + (a.y - hunter.transform.position.y).ToString("0.00") + " m");
            }
        }
    }

    static void Pose(MapHunter hunter, string state, float seconds)
    {
        if (hunter is MimicHunter mimic) mimic.Pose(state, seconds);
        else ((PatrolHunter)hunter).Pose(state, seconds);
    }

    static HudUI Screens(GameDirector game)
    {
        var ui = game.GetComponent<HudUI>();
        ui.game = game;
        ui.forceTouch = Array.IndexOf(Environment.GetCommandLineArgs(), "-pc") < 0;
        ui.Build();
        ui.Root.renderMode = RenderMode.ScreenSpaceCamera;
        ui.Root.worldCamera = game.player.cam;
        ui.Root.planeDistance = 0.1f;
        return ui;
    }

    static void Look(GameDirector game, Vector3 from, Vector3 at)
    {
        game.player.Place(from, 0f);
        game.player.cam.transform.localPosition = Vector3.up * 1.65f;
        game.player.cam.transform.LookAt(at);
        game.player.flashlight.enabled = true;
        // Every lamp around the camera, at the brightest moment of the pulse
        game.mission.LightLamps();
        Physics.SyncTransforms();
    }

    /// <summary>Batch mode: -executeMethod ArtStudio.RenderMap -previewDir FOLDER</summary>
    public static void RenderMap()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var args = Environment.GetCommandLineArgs();
        Directory.CreateDirectory(args[Array.IndexOf(args, "-previewDir") + 1]);
        var game = OpenMap();
        try
        {
            var mission = game.mission;
            var ui = Screens(game);
            void View(string label, Vector3 from, Vector3 at)
            {
                Look(game, from, at);
                Shot(ui, game, "map_" + label);
            }
            View("lobby", new Vector3(0f, 0.05f, 1.4f), new Vector3(0f, 4.4f, 20f));
            View("lobby_balcony", new Vector3(16f, 5.05f, 26f), new Vector3(-6f, 2f, 10f));
            View("lobby_tv", new Vector3(4.6f, 0.05f, 5.6f), new Vector3(6.6f, 1.1f, 7.2f));
            View("factory", new Vector3(-21f, 0.05f, 12.5f), new Vector3(-40f, 2.2f, 10.8f));
            View("factory_belt", new Vector3(-22.5f, 0.05f, 25.8f), new Vector3(-42f, 1.4f, 27.6f));
            View("factory_lever", new Vector3(-55f, 0.05f, 11.2f), new Vector3(-59.75f, 1.35f, 11.3f));
            View("generator", new Vector3(-47.2f, 0.05f, 37.5f), new Vector3(-57f, 1.2f, 40f));

            var stalker = mission.Stalker;
            stalker.Place(new Vector3(-2.2f, 0f, 6.4f), 170f);
            stalker.Pose(MimicHunter.Idle, 0.1f);
            View("mimic_disguise", new Vector3(-0.6f, 0.05f, 3.2f), new Vector3(-2.0f, 1.5f, 6.4f));
            stalker.Pose(MimicHunter.Reveal, 1.75f);
            View("mimic_reveal", new Vector3(-0.6f, 0.05f, 3.2f), new Vector3(-2.0f, 1.7f, 6.4f));
            stalker.gameObject.SetActive(false);

            // Each monster in its sector, then the capture
            var places = new (MapHunter who, int step, Vector3 at, Vector3 from, string clip, float time)[]
            {
                (mission.Bubu, 3, new Vector3(-30f, 0f, 11.4f), new Vector3(-26.8f, 0.05f, 11.6f), MascotAnimator.Run, 0.2f),
                (mission.Ambusher, 7, new Vector3(-38.6f, 0f, 41.6f), new Vector3(-35f, 0.05f, 41.7f), MascotAnimator.Run, 0.2f),
                (mission.Crawler, 8, new Vector3(-48f, -8f, 89f), new Vector3(-48f, -7.95f, 84.6f), MascotAnimator.Walk, 0.3f),
                (mission.Warden, 13, new Vector3(14f, 5f, 58f), new Vector3(10f, 5.05f, 57.9f), MascotAnimator.Run, 0.2f),
                (mission.Prototype, 16, new Vector3(33f, 5f, 40f), new Vector3(27.6f, 5.05f, 40f), MascotAnimator.Reveal, 1.1f),
            };
            var scare = game.GetComponent<JumpscareController>();
            foreach (var p in places)
            {
                mission.JumpTo(p.step);
                if (p.step == 7) { mission.shutter.position += Vector3.down * 3.45f; mission.tunnelDoor.position += Vector3.up * 2.8f; }
                Vector3 look = p.from - p.at;
                p.who.Place(p.at, Quaternion.LookRotation(new Vector3(look.x, 0f, look.z)).eulerAngles.y);
                Pose(p.who, p.clip, p.time);
                string label = p.who.VoiceName;
                View(label, p.from, p.who.Head.position);
                game.player.Place(p.from, Quaternion.LookRotation(new Vector3(-look.x, 0f, -look.z)).eulerAngles.y);
                game.player.cam.transform.localPosition = Vector3.up * 1.65f;
                game.player.cam.transform.localRotation = Quaternion.identity;
                Set(game, "State", GameState.Playing);
                game.Caught(p.who);
                for (int i = 1; i <= 51; i++)
                {
                    if (p.who is MimicHunter m) m.Advance(1f / 30f);
                    else ((PatrolHunter)p.who).Advance(1f / 30f);
                    scare.Apply(i / 30f);
                    if (i == 5 && label == "crawler" || i == 14) Shot(ui, game, "capture_" + label + "_" + i);
                }
                float distance = Vector3.Distance(game.player.cam.transform.position, p.who.Head.position) - p.who.FaceDepth;
                Debug.Log("ArtStudio " + label + " face distance " + distance.ToString("0.00") + " m, says " + game.LastWords.text);
                Set(game, "State", GameState.Caught);
                Shot(ui, game, "caught_" + label);
                scare.End();
                Set(game, "State", GameState.Playing);
                p.who.gameObject.SetActive(false);
            }

            void Hall(int step, string label, Vector3 from, Vector3 at)
            {
                mission.JumpTo(step);
                foreach (var h in new MapHunter[] { mission.Bubu, mission.Crawler, mission.Warden, mission.Prototype }) h.gameObject.SetActive(false);
                View(label, from, at);
            }
            Hall(8, "labs_corridor", new Vector3(-31.6f, -7.95f, 73.6f), new Vector3(-52f, -6.6f, 74f));
            Hall(8, "labs_specimens", new Vector3(-42f, -7.95f, 80.4f), new Vector3(-55f, -6.3f, 92f));
            Hall(8, "labs_pumps", new Vector3(-39f, -7.95f, 80.2f), new Vector3(-29f, -6.4f, 92f));
            Hall(8, "labs_surgery", new Vector3(-22.6f, -7.95f, 80.2f), new Vector3(-13f, -6.6f, 86f));
            Hall(8, "valve", new Vector3(-56f, -7.95f, 89.4f), new Vector3(-57.75f, -6.65f, 89f));
            Hall(9, "terminal", new Vector3(-16.4f, -7.95f, 101.2f), new Vector3(-16.2f, -6.7f, 103.45f));
            Hall(10, "card", new Vector3(-13.2f, -7.95f, 82.6f), new Vector3(-13f, -6.94f, 84.2f));
            Hall(13, "overseer_servers", new Vector3(0.2f, 5.05f, 48f), new Vector3(16f, 6.2f, 54f));
            Hall(13, "overseer_office", new Vector3(9.8f, 5.05f, 61f), new Vector3(9.9f, 6.6f, 69.5f));
            Hall(16, "core", new Vector3(26.4f, 5.05f, 40f), new Vector3(44f, 9f, 40f));
            Hall(17, "console", new Vector3(44f, 5.05f, 56f), new Vector3(44f, 6.3f, 58.9f));
            Hall(18, "way_out", new Vector3(57f, 5.05f, 40f), new Vector3(70f, 6.8f, 40f));
            Hall(6, "tunnel_barrier", new Vector3(-43.6f, 0.05f, 41.6f), new Vector3(-34f, 1.2f, 41.6f));
            Hall(12, "ramp", new Vector3(-26f, 0.05f, 52.4f), new Vector3(-10f, 4.2f, 52.4f));
            Hall(13, "control", new Vector3(-3.6f, 5.05f, 44.2f), new Vector3(4f, 6.6f, 34f));
            var file = SaveSystem.Current;
            file.archives.Add(1);
            game.ReadFile(1);
            Shot(ui, game, "file");
            game.CloseFile();
            Set(game, "State", GameState.Ending);
            Shot(ui, game, "ending");
            Set(game, "State", GameState.Paused);
            Shot(ui, game, "map_paused");
            Debug.Log("ArtStudio map done");
        }
        finally { SaveSystem.Delete(); }
    }
}

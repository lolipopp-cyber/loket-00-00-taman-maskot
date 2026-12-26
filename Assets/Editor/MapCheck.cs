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
        TamanMission.ClearSave();
        EditorSceneManager.OpenScene(MapSetup.ScenePath);
        var game = Object.FindFirstObjectByType<GameDirector>();
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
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

            // Mission 1
            Walk(game, map.Point("tvview").pos, false, false, "the television");
            Story(Item(mission, MissionItem.Kind.Television).Verb == "", "no tape yet");
            Walk(game, Before(Item(mission, MissionItem.Kind.Lever, 0)), false, false, "lever 1 on the balcony");
            Reach(game, Item(mission, MissionItem.Kind.Lever, 0));
            Story(mission.LeverCount == 1 && mission.Bubu.Checking, "Bubu hears lever 1");
            Walk(game, map.Point("tape").pos + Vector3.forward * 1.1f, false, false, "the tape");
            Reach(game, Item(mission, MissionItem.Kind.Tape));
            Story(mission.HasTape, "tape taken");
            Walk(game, Before(Item(mission, MissionItem.Kind.Lever, 1)), false, false, "lever 2 in the factory");
            bool shut = Physics.Linecast(new Vector3(-54f, 1f, 31f), new Vector3(-54f, 1f, 35f));
            Reach(game, Item(mission, MissionItem.Kind.Lever, 1));
            Story(shut && !Physics.Linecast(new Vector3(-54f, 1f, 31f), new Vector3(-54f, 1f, 35f)), "lever 2 opens the shutter");

            // The checkpoint survives a restart
            Story(PlayerPrefs.GetInt("story-levers") == 3 && TamanMission.HasSave, "progress saved");
            Walk(game, Before(Item(mission, MissionItem.Kind.Lever, 2)), false, false, "lever 3 in the generator room");

            // Mission 2
            Reach(game, Item(mission, MissionItem.Kind.Lever, 2));
            Story(mission.State == TamanMission.Stage.Chase && mission.Ambusher.State == MimicHunter.Mode.Reveal, "lever 3 starts the chase");
            Story(Physics.Linecast(new Vector3(-54f, 1f, 31f), new Vector3(-54f, 1f, 35f)), "the shutter is closed again");
            Story(game.player.adrenaline && game.shift.isBeingChased, "adrenaline and alarm");
            Vector3 gate = new Vector3(-31.6f, 1.5f, 48f);
            Story(Physics.Linecast(gate - Vector3.forward * 2f, gate + Vector3.forward * 2f), "the gate is closed at head height");
            Walk(game, map.Point("control").pos, true, true, "the control room, over 3 barriers and below the gate");
            Reach(game, Item(mission, MissionItem.Kind.DoorSwitch));
            Story(mission.State == TamanMission.Stage.Control && Physics.Linecast(new Vector3(-3.6f, 6f, 45f), new Vector3(-3.6f, 6f, 47.5f)), "the emergency door is shut");
            Story(mission.Ambusher.transform.position.z > 47f, "the Mimic is outside");
            Walk(game, Before(Item(mission, MissionItem.Kind.MainSwitch)), false, false, "the main switch");
            Reach(game, Item(mission, MissionItem.Kind.MainSwitch));
            Walk(game, map.Point("exit").pos, false, false, "the exit");
            Story(mission.State == TamanMission.Stage.Escaped, "escaped");

            // Caught in the chase: back to the third lever
            Set(mission, "State", TamanMission.Stage.Chase);
            mission.Retry();
            Physics.SyncTransforms();
            Story(mission.LeverCount == 2 && mission.State == TamanMission.Stage.Explore && Vector3.Distance(game.player.transform.position, map.Point("chase").pos) < 1f, "retry starts at the third lever");
            Story(!Physics.CheckSphere(game.player.transform.position + Vector3.up, 0.3f, ~(1 << game.player.gameObject.layer), QueryTriggerInteraction.Ignore) || game.player.gameObject.layer == 0, "the retry place is free");

            foreach (var file in new[] { "VHS_Intro.mp4", "VHS_Tape.mp4" })
            {
                string at = Application.streamingAssetsPath + "/" + file;
                if (!File.Exists(at)) { Debug.LogWarning("Map: no " + file + " yet"); continue; }
                var player = new GameObject("Video").AddComponent<VideoPlayer>();
                var clip = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/StreamingAssets/" + file);
                Debug.Log("Map video " + file + " " + new FileInfo(at).Length / 1024 + " KB" + (clip != null ? ", " + clip.width + "x" + clip.height + " " + clip.length.ToString("0.0") + " s" : ""));
                Object.DestroyImmediate(player.gameObject);
            }

            CheckMimic();
            Debug.Log("Map checks done");
        }
        finally { TamanMission.ClearSave(); }
    }

    static void CheckMimic()
    {
        foreach (string state in new[] { MimicHunter.Idle, MimicHunter.Creep, MimicHunter.Reveal, MimicHunter.Terror, MimicHunter.Bite })
        {
            var mimic = Object.FindFirstObjectByType<GameDirector>().mission.Stalker;
            mimic.Pose(state, 0.05f);
            var animator = mimic.GetComponentInChildren<Animator>();
            Vector3 a = mimic.Head.position;
            float height = a.y - mimic.transform.position.y;
            mimic.Pose(state, 0.4f);
            Story(animator.GetCurrentAnimatorStateInfo(0).IsName(state), state + " plays, head at " + height.ToString("0.00") + " m, then " + (mimic.Head.position.y - mimic.transform.position.y).ToString("0.00") + " m");
        }
    }

    static HudUI Screens(GameDirector game)
    {
        var ui = game.GetComponent<HudUI>();
        ui.game = game;
        ui.forceTouch = true;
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

            // The chase
            foreach (var l in mission.items.Where(i => i.kind == MissionItem.Kind.Lever)) l.Interact(game);
            mission.FinishMoves();
            Physics.SyncTransforms();
            View("tunnel_barrier", new Vector3(-43.6f, 0.05f, 41.6f), new Vector3(-34f, 1.2f, 41.6f));
            View("tunnel_gate", new Vector3(-31.6f, 0.05f, 44.6f), new Vector3(-31.6f, 1.2f, 50f));
            mission.Ambusher.Place(new Vector3(-38.6f, 0f, 41.6f), 90f);
            mission.Ambusher.Pose(MimicHunter.Terror, 0.2f);
            View("chase", new Vector3(-35f, 0.05f, 41.7f), new Vector3(-38.6f, 1.6f, 41.6f));
            View("ramp", new Vector3(-26f, 0.05f, 52.4f), new Vector3(-10f, 4.2f, 52.4f));

            var scare = game.GetComponent<JumpscareController>();
            game.player.Place(new Vector3(-35f, 0.05f, 41.7f), 270f);
            game.player.cam.transform.localPosition = Vector3.up * 1.65f;
            game.player.cam.transform.localRotation = Quaternion.identity;
            mission.Ambusher.transform.position = new Vector3(-36.2f, 0f, 41.7f);
            Set(game, "State", GameState.Jumpscare);
            scare.Begin(mission.Ambusher);
            for (int i = 1; i <= 36; i++)
            {
                mission.Ambusher.Advance(1f / 30f);
                scare.Apply(i / 30f);
                if (i == 13) Shot(ui, game, "map_jumpscare");
            }
            float distance = Vector3.Distance(game.player.cam.transform.position, mission.Ambusher.Head.position) - mission.Ambusher.FaceDepth;
            Debug.Log("ArtStudio Mimic face distance " + distance.ToString("0.00") + " m");
            Set(game, "State", GameState.Caught);
            Shot(ui, game, "map_caught");
            scare.End();
            Set(game, "State", GameState.Playing);
            mission.Ambusher.gameObject.SetActive(false);

            Look(game, new Vector3(-3.6f, 5.05f, 44.2f), new Vector3(4f, 6.6f, 34f));
            mission.items.First(i => i.kind == MissionItem.Kind.DoorSwitch).Interact(game);
            mission.FinishMoves();
            View("control", new Vector3(-3.6f, 5.05f, 44.2f), new Vector3(4f, 6.6f, 34f));
            View("exit", new Vector3(3f, 5.05f, 41f), new Vector3(12.2f, 7.2f, 40f));
            Set(game, "State", GameState.Paused);
            Shot(ui, game, "map_paused");
            Debug.Log("ArtStudio map done");
        }
        finally { TamanMission.ClearSave(); }
    }
}

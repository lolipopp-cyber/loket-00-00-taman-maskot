using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Checks and pictures of night 2. It calls the game code step by step and never enters Play Mode.</summary>
public static partial class ArtStudio
{
    static GameDirector OpenGame(string key)
    {
        SaveSystem.FileName = key + ".json";
        SaveSystem.Delete();
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var game = Object.FindFirstObjectByType<GameDirector>();
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game, "Awake");
        return game;
    }

    static void Expect(bool ok, string what)
    {
        if (!ok) throw new Exception("NightTwo FAILED: " + what);
        Debug.Log("NightTwo OK: " + what);
    }

    /// <summary>Calls a private method of the AI with exact arguments.</summary>
    static object Run(object target, string method, params object[] arguments) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(target, arguments);

    /// <summary>Stands in the cell, looks at the object and asks the game what the hand button would use.</summary>
    static bool CanUse(GameDirector game, Interactable item, Vector3 aim)
    {
        Vector3 stand = Level.Center(item.cell) + Vector3.up * 0.05f;
        game.player.Place(stand, Quaternion.LookRotation(Vector3.ProjectOnPlane(aim - stand, Vector3.up)).eulerAngles.y);
        game.player.cam.transform.localPosition = Vector3.up * 1.65f;
        game.player.cam.transform.LookAt(aim);
        Physics.SyncTransforms();
        Run(game.player, "FindTarget");
        return game.player.Target == item;
    }

    static void SolveTerminals(GameDirector game)
    {
        foreach (var terminal in game.level.terminals)
        {
            game.OpenPuzzle(terminal);
            if (game.State == GameState.Puzzle) game.Submit(terminal.puzzle.answer);
        }
    }

    public static void CheckNightTwo()
    {
        var game = OpenGame("check-save");
        try
        {
            // The save from night 1 to night 2, read back as after a restart
            game.NewGame(false, 4321);
            Expect(game.Night == 1 && game.level.fuseBox == null && !game.KeenBubu, "night 1 has no panel and the old hearing");
            SolveTerminals(game);
            game.UseExit();
            Expect(game.shift.currentShift == 2 && game.level.fuseBox != null, "night 1 leads to night 2 with the panel");
            Expect(System.IO.File.Exists(SaveSystem.FilePath) && SaveSystem.Current.campaign.shift == 2, "the JSON file holds night 2");
            game = Reopen();
            game.Continue();
            Expect(game.shift.currentShift == 2 && game.save.runSeed == 4321 && game.level.fuseBox.fuses.Count == 3, "LANJUTKAN loads night 2");

            CheckFuses(game);
            Expect(game.shift.currentShift == 3 && SaveSystem.Current.campaign.shift == 3 && game.level.fuseBox == null, "night 2 leads to night 3");

            game.NewGame(true, 4321);
            SolveTerminals(game);
            game.UseExit();
            Expect(game.shift.currentShift == 1 + ShiftData.SpeedrunStep && game.FuseNight && game.level.fuseBox != null, "the speedrun has the panel on its second night");
            CheckHiding(game);
            CheckSenses(game);
            CheckWalls(game);

            // Many layouts: everything can be reached and used.
            int spots = 0;
            for (int seed = 1; seed <= 25; seed++)
            {
                game.NewGame(false, seed);
                Run(game, "LoadShift", 2);
                var level = game.level;
                var used = new HashSet<Vector2Int>();
                foreach (var fuse in level.fuseBox.fuses)
                    if (!CanUse(game, fuse, fuse.transform.position)) throw new Exception("Seed " + seed + ": fuse out of reach at " + fuse.cell + ", hit " + game.player.Target);
                if (!CanUse(game, level.fuseBox, level.fuseBox.transform.position + Vector3.up * 1.4f)) throw new Exception("Seed " + seed + ": panel out of reach");
                if (!CanUse(game, level.exit, level.exit.transform.position + Vector3.up * 1.3f)) throw new Exception("Seed " + seed + ": exit out of reach");
                foreach (var terminal in level.terminals)
                    if (!CanUse(game, terminal, terminal.transform.position + Vector3.up * 1.4f)) throw new Exception("Seed " + seed + ": terminal out of reach");
                foreach (var spot in level.hideSpots)
                {
                    if (!CanUse(game, spot, spot.transform.position + Vector3.up * 1.3f)) throw new Exception("Seed " + seed + ": hiding place out of reach at " + spot.cell);
                    if (!used.Add(spot.cell)) throw new Exception("Seed " + seed + ": two hiding places in one cell");
                    spots++;
                }
                if (level.hideSpots.FindAll(s => s.cabin).Count != 2) throw new Exception("Seed " + seed + ": no two cabins");
                CheckWalkways(game, seed);
            }
            Expect(spots > 0, "25 layouts, " + spots + " hiding places, every object can be used");
        }
        finally { SaveSystem.Delete(); }
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        Debug.Log("NightTwo ALL OK");
    }

    /// <summary>One editor session for the scene, the checks and the pictures. Needs -previewDir FOLDER.</summary>
    public static void RunNightTwo()
    {
        ProjectSetup.Run();
        CheckNightTwo();
        CheckLayers();
        CheckAnimator();
        RenderPreviews();
        RenderNightTwo();
    }

    static GameDirector Reopen()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var game = Object.FindFirstObjectByType<GameDirector>();
        Call(game.player, "Awake");
        Call(game.sound, "Awake");
        Call(game, "Awake");
        return game;
    }

    /// <summary>A person must fit through every opening from cell to cell.</summary>
    static void CheckWalkways(GameDirector game, int seed)
    {
        game.player.Place(Vector3.up * 50f, 0f);
        Physics.SyncTransforms();
        foreach (var c in game.level.Cells)
            foreach (var d in Maze.Dirs)
            {
                if (!game.level.maze.Inside(c + d) || game.level.maze.HasWall(c, d)) continue;
                Vector3 from = Level.Center(c), step = Level.Center(c + d) - from;
                if (Physics.CapsuleCast(from + Vector3.up * 0.45f, from + Vector3.up * 1.4f, 0.35f, step.normalized, out var hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    throw new Exception("Seed " + seed + ": " + hit.collider.name + " blocks the way at " + c);
            }
    }

    static void CheckFuses(GameDirector game)
    {
        var level = game.level;
        var panel = level.fuseBox;
        SolveTerminals(game);
        game.UseExit();
        Expect(game.shift.currentShift == 2 && !game.ExitReady, "the exit stays locked without power");
        panel.Interact(game);
        Expect(panel.Installed == 0, "an empty hand installs nothing");
        foreach (var fuse in panel.fuses.ToArray()) fuse.Interact(game);
        Expect(panel.Carried == 3 && panel.fuses.Count == 0, "three fuses carried");
        float before = game.shift.noiseLevel;
        panel.Interact(game);
        Expect(panel.Installed == 1 && game.shift.noiseLevel > before, "a fuse makes noise");
        Expect(level.monster.Checking == panel.cell, "Bubu walks to the panel");
        Expect(!game.ExitReady, "one fuse is not enough");
        panel.Interact(game);
        panel.Interact(game);
        Expect(panel.Powered && game.ExitReady, "three fuses open the exit");
        game.UseExit();
    }

    static void CheckHiding(GameDirector game)
    {
        var level = game.level;
        var monster = level.monster;
        var spot = level.hideSpots[0];
        var player = game.player;
        Vector3 room = Level.Center(spot.cell);

        // Far away and out of sight: the chase ends.
        player.Place(room + Vector3.up * 0.05f, spot.transform.eulerAngles.y);
        monster.ResetTo(Far(level, spot.cell), 0f);
        Physics.SyncTransforms();
        game.shift.Detect();
        spot.Interact(game);
        Expect(player.Hidden == spot && game.hiding.Safe && !player.flashlight.enabled, "hidden and not seen");
        for (int i = 0; i < 50 && game.shift.isBeingChased; i++) Run(monster, "UpdateLost", player, monster.DistanceTo(player), false, 0.1f);
        Expect(!game.shift.isBeingChased, "Bubu loses the trace");
        monster.transform.position = room;
        Run(monster, "Update");
        Expect(game.State == GameState.Playing, "Bubu passes the locker without a catch");
        Expect(HideSpotController.FearAt(monster.DistanceTo(player)) > 0.95f && HideSpotController.FearAt(12f) == 0f, "the heart races only when Bubu is near");
        player.LeaveHiding();
        Expect(player.Hidden == null && player.flashlight.enabled, "stepping out turns the torch on again");

        // In plain sight: it pulls the player out.
        player.Place(room + Vector3.up * 0.05f, spot.transform.eulerAngles.y);
        monster.transform.position = room + spot.transform.forward * 1.5f;
        monster.transform.rotation = Quaternion.LookRotation(-spot.transform.forward);
        Physics.SyncTransforms();
        spot.Interact(game);
        Expect(player.Hidden == spot && !game.hiding.Safe, "Bubu saw the player step in");
        monster.transform.position = spot.transform.position + spot.transform.forward * 0.8f;
        Run(monster, "Update");
        Expect(game.State == GameState.Jumpscare && player.Hidden == null, "a seen hiding place ends in a catch");
        game.GetComponent<JumpscareController>().End();
        Run(game, "LoadShift", game.shift.currentShift);
    }

    /// <summary>Mascot and player in neighbouring cells with a wall in between.</summary>
    static void CheckWalls(GameDirector game)
    {
        foreach (var c in game.level.Cells)
            foreach (var d in Maze.Dirs)
            {
                if (!game.level.maze.Inside(c + d) || !game.level.maze.HasWall(c, d)) continue;
                game.player.Place(Level.Center(c + d) + Vector3.up * 0.05f, 0f);
                game.level.monster.transform.position = Level.Center(c);
                game.level.monster.transform.rotation = Quaternion.LookRotation(Level.Center(c + d) - Level.Center(c));
                Physics.SyncTransforms();
                if ((bool)Run(game.level.monster, "CanSee", game.player, Level.CellSize)) throw new Exception("Bubu sees through the wall at " + c);
            }
        Expect(true, "no wall lets Bubu see through");
    }

    static Vector2Int Far(Level level, Vector2Int from)
    {
        var best = from;
        foreach (var c in level.Cells) if ((c - from).sqrMagnitude > (best - from).sqrMagnitude) best = c;
        return best;
    }

    static void CheckSenses(GameDirector game)
    {
        var level = game.level;
        var monster = level.monster;
        var player = game.player;
        var next = level.maze.Path(Vector2Int.zero, level.exit.cell)[0];
        player.Place(Vector3.up * 0.05f, Quaternion.LookRotation(Level.Center(next)).eulerAngles.y);
        player.cam.transform.localRotation = Quaternion.identity;
        monster.ResetTo(next, 0f);
        monster.transform.rotation = Quaternion.LookRotation(Level.Center(next)); // it looks away
        Physics.SyncTransforms();
        float distance = monster.DistanceTo(player);

        player.flashlight.enabled = false;
        for (int i = 0; i < 40; i++) Run(monster, "Sense", player, distance, 0.1f);
        Expect(!game.shift.isBeingChased, "no light, no reaction");
        player.flashlight.enabled = true;
        for (int i = 0; i < 20; i++) Run(monster, "Sense", player, distance, 0.1f);
        Expect(!game.shift.isBeingChased, "two seconds of light are only a warning");
        for (int i = 0; i < 8; i++) Run(monster, "Sense", player, distance, 0.1f);
        Expect(game.shift.isBeingChased, "light for too long starts the chase");

        game.shift.isBeingChased = false;
        game.shift.noiseLevel = 0f;
        player.flashlight.enabled = false;
        Set(player, "CurrentGait", PlayerController.Gait.Walk);
        Run(monster, "Sense", player, distance, 0.1f);
        Expect(monster.Checking == null, "walking is not heard");
        Set(player, "CurrentGait", PlayerController.Gait.Sprint);
        Run(monster, "Sense", player, distance, 0.1f);
        Expect(monster.Checking == Vector2Int.zero, "Bubu walks to running feet");
        Set(player, "CurrentGait", PlayerController.Gait.Still);
    }

    /// <summary>Pictures of night 2. Batch mode needs -previewDir FOLDER.</summary>
    public static void RenderNightTwo()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var game = OpenGame("preview-save");
        var ui = game.GetComponent<HudUI>();
        ui.game = game;
        ui.forceTouch = true;
        ui.Build();
        ui.Root.renderMode = RenderMode.ScreenSpaceCamera;
        ui.Root.worldCamera = game.player.cam;
        ui.Root.planeDistance = 0.1f;
        game.NewGame(false, 6);
        Run(game, "LoadShift", 2);
        var level = game.level;
        var monster = level.monster;
        Run(level, "Update");
        Shot(ui, game, "n2_start");
        game.Message("");

        View(game, level.hideSpots.Find(s => !s.cabin), 1.2f, 0.4f);
        Shot(ui, game, "n2_locker");
        var cabin = level.hideSpots.Find(s => s.cabin);
        View(game, cabin, 1.2f, 0.4f);
        Shot(ui, game, "n2_cabin");
        foreach (var fuse in level.fuseBox.fuses)
        {
            View(game, fuse, fuse.transform.position.y, 0.2f);
            Shot(ui, game, "n2_fuse" + level.fuseBox.fuses.IndexOf(fuse));
        }
        // Two fuses in, sparks on the panel
        foreach (var fuse in level.fuseBox.fuses.ToArray()) fuse.Interact(game);
        level.fuseBox.Interact(game);
        level.fuseBox.Interact(game);
        level.fuseBox.Spark(0.5f);
        View(game, level.fuseBox, 1.4f, 0.4f);
        Shot(ui, game, "n2_panel");

        foreach (var spot in new[] { cabin, level.hideSpots.Find(s => !s.cabin) })
        {
            game.player.Place(Level.Center(spot.cell) + Vector3.up * 0.05f, 0f);
            monster.ResetTo(Far(level, spot.cell), 0f);
            Physics.SyncTransforms();
            spot.Interact(game);
            monster.transform.position = Level.Center(spot.cell) + spot.transform.forward * 0.55f + spot.transform.right * 0.25f;
            monster.transform.rotation = Quaternion.LookRotation(-spot.transform.forward + spot.transform.right * 0.7f);
            monster.motion.Pose(MascotAnimator.Walk, 0.4f);
            Set(game.hiding, "Fear", 0.9f);
            Shot(ui, game, spot.cabin ? "n2_peek_cabin" : "n2_peek_locker");
            Set(game.hiding, "Fear", 0f);
            game.player.LeaveHiding();
        }

        // The rides
        monster.ResetTo(Far(level, Vector2Int.zero), 0f);
        foreach (var label in new[] { "RideCar", "RideHorse" })
        {
            var ride = level.transform.Find(label);
            var cell = Level.CellAt(ride.position);
            Vector3 stand = Level.Center(cell) + (Level.Center(cell) - ride.position).normalized * 1.2f;
            game.player.Place(new Vector3(stand.x, 0.05f, stand.z), 0f);
            game.player.cam.transform.localPosition = Vector3.up * 1.65f;
            game.player.cam.transform.LookAt(ride.position + Vector3.up * (label == "RideCar" ? 0.5f : 1.2f));
            Shot(ui, game, "n2_" + label);
        }
        SaveSystem.Delete();
        Debug.Log("ArtStudio night two done");
    }

    static void View(GameDirector game, Interactable item, float height, float back)
    {
        Vector3 aim = new Vector3(item.transform.position.x, height, item.transform.position.z);
        Vector3 stand = Level.Center(item.cell) + item.transform.forward * back + Vector3.up * 0.05f;
        game.player.Place(stand, Quaternion.LookRotation(Vector3.ProjectOnPlane(aim - stand, Vector3.up)).eulerAngles.y);
        game.player.cam.transform.localPosition = Vector3.up * 1.65f;
        game.player.cam.transform.LookAt(aim);
        Physics.SyncTransforms();
        Run(game.player, "FindTarget");
    }
}

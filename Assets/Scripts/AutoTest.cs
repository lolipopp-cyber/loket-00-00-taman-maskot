using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Plays the whole speedrun when the game starts with -autotest. Exit code 0 = pass.
/// -autotest-story plays the five chapters instead. Add -shots FOLDER to save screenshots.
/// </summary>
public class AutoTest : MonoBehaviour
{
    public GameDirector game;
    string shots;
    float deadline;

    void Start()
    {
        var args = Environment.GetCommandLineArgs();
        bool story = Array.IndexOf(args, "-autotest-story") >= 0;
        if (!story && Array.IndexOf(args, "-autotest") < 0) { enabled = false; return; }
        int s = Array.IndexOf(args, "-shots");
        if (s >= 0 && s + 1 < args.Length) shots = args[s + 1];
        SaveSystem.FileName = "autotest-progress.json";
        if (game.mission == null) SaveSystem.Delete();
        Application.logMessageReceived += (text, trace, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error) Finish(false, text + "\n" + trace);
        };
        if (!story) StartCoroutine(Run());
        else if (game.mission == null) game.StartStory(true);
        else StartCoroutine(RunStory());
    }

    void Finish(bool ok, string reason)
    {
        Debug.Log((ok ? "AUTOTEST PASS: " : "AUTOTEST FAIL: ") + reason);
        Application.Quit(ok ? 0 : 1);
        enabled = false;
        StopAllCoroutines();
    }

    void Update()
    {
        if (deadline > 0f && Time.realtimeSinceStartup > deadline)
            Finish(false, "Out of time in shift " + game.shift.currentShift + ", state " + game.State);
    }

    /// <summary>
    /// Real time in the real scene: the tapes play, every monster moves, a capture leads back to the checkpoint,
    /// and every task is done in order. The way between the tasks is checked by ArtStudio.CheckMap.
    /// </summary>
    IEnumerator RunStory()
    {
        var mission = game.mission;
        deadline = Time.realtimeSinceStartup + 420f;
        int tapes = 0, captures = 0, moved = 0, chapter = 0;
        while (!mission.Escaped)
        {
            yield return new WaitForSeconds(0.3f);
            for (float until = Time.unscaledTime + 6f; game.State != GameState.Video && chapter != mission.Chapter && Time.unscaledTime < until;) yield return null;
            if (game.State == GameState.Video)
            {
                yield return new WaitForSecondsRealtime(5f);
                if (!mission.video.Running || !mission.video.Showing) { Finish(false, "The tape of chapter " + mission.Chapter + " does not play"); yield break; }
                yield return Shot("tape" + mission.Chapter);
                tapes++;
                mission.video.Stop();
                yield return null;
            }
            if (game.State != GameState.Playing) { Finish(false, "The story is in state " + game.State); yield break; }
            int step = mission.StepIndex;
            if (chapter != mission.Chapter && mission.Hunter != null)
            {
                chapter = mission.Chapter;
                yield return new WaitForSeconds(2f);
                yield return Shot("chapter" + chapter);
                // The monster of the sector walks, sees the player and catches.
                var hunter = mission.Hunter;
                Vector3 from = hunter.transform.position;
                game.invincible = true;
                hunter.Investigate(game.player.transform.position);
                yield return new WaitForSeconds(4f);
                if (Vector3.Distance(from, hunter.transform.position) > 1f) moved++;
                game.invincible = false;
                hunter.Place(game.player.transform.position + game.player.transform.forward * 1.5f, game.player.transform.eulerAngles.y + 180f);
                hunter.Unleash();
                while (game.State != GameState.Caught) yield return null;
                yield return new WaitForSeconds(2f);
                yield return Shot("captured" + chapter);
                if (game.LastWords == null) { Finish(false, "Nobody speaks after the capture"); yield break; }
                captures++;
                game.Retry();
                yield return new WaitForSeconds(0.5f);
                if (mission.StepIndex != step) { Finish(false, "The checkpoint is lost"); yield break; }
                game.invincible = true;
            }
            var now = mission.Step;
            if (now.kind == MissionItem.Kind.Exit)
            {
                yield return new WaitForSeconds(4f);
                yield return Shot("finale");
                game.player.Place(mission.Map.Point("way_out").pos + Vector3.right * 0.5f, 90f);
                yield return new WaitForSeconds(0.5f);
                continue;
            }
            for (int i = 0; i < now.count; i++)
            {
                var item = Array.Find(mission.items, m => m.kind == now.kind && m.index == now.first + i);
                game.player.Place(item.transform.position + item.transform.forward * 1.1f + Vector3.up * 0.1f, item.transform.eulerAngles.y + 180f);
                yield return new WaitForSeconds(0.4f);
                if (now.chase && i == 0) { yield return new WaitForSeconds(3f); yield return Shot("chase" + step); }
                item.Interact(game);
                if (game.State == GameState.Puzzle) { yield return Shot("terminal" + step); game.Submit(game.Active.puzzle.answer); }
            }
            if (mission.StepIndex != step + 1) { Finish(false, "Step " + step + " did not end"); yield break; }
        }
        yield return new WaitForSeconds(2f);
        yield return Shot("ending");
        SaveSystem.Reload();
        Finish(tapes == 5 && captures == 5 && moved == 5 && game.State == GameState.Ending && SaveSystem.Story.finished, "story tapes=" + tapes + " captures=" + captures + " hunters moved=" + moved);
    }

    IEnumerator Run()
    {
        yield return null;
        deadline = Time.realtimeSinceStartup + 600f;
        yield return Shot("menu");

        // A catch must restart the shift.
        game.NewGame(true, 1234);
        yield return null;
        yield return Shot("start");
        game.level.monster.ResetTo(Vector2Int.zero, 0f);
        while (game.State != GameState.Caught) yield return null;
        yield return new WaitForSeconds(0.5f);
        yield return Shot("caught");
        game.Retry();
        while (game.State != GameState.Playing) yield return null;
        Debug.Log("AUTOTEST catch and respawn OK");

        // A wrong answer must make noise and leave the terminal open.
        var first = game.level.terminals[0];
        game.OpenPuzzle(first);
        yield return Shot("puzzle");
        if (game.Submit("wrong") || first.solved || game.shift.noiseLevel < 30f) { Finish(false, "A wrong answer was accepted"); yield break; }

        game.invincible = true;
        int nights = 0, credits = 0, lastLayer = -1;
        while (game.State != GameState.Ending)
        {
            nights++;
            int layer = ShiftData.LayerIndex(game.shift.currentShift);
            if (layer != lastLayer)
            {
                lastLayer = layer;
                yield return MonsterShot(layer + 1);
            }
            Time.timeScale = 3f;
            foreach (var item in game.level.pickups.ToArray())
            {
                yield return GoTo(item.cell);
                item.Interact(game);
                if (game.State == GameState.Reading) game.CloseFile();
            }
            foreach (var t in game.level.terminals)
            {
                if (t.corrupt || game.Remaining == 0) continue;
                yield return GoTo(t.cell);
                t.Interact(game);
                if (game.State == GameState.Puzzle) game.Submit(t.puzzle.answer);
                if (!t.solved) { Finish(false, "A right answer was refused: " + t.puzzle.kind); yield break; }
            }
            var panel = game.level.fuseBox;
            if (panel != null)
            {
                foreach (var fuse in panel.fuses.ToArray())
                {
                    yield return GoTo(fuse.cell);
                    fuse.Interact(game);
                }
                yield return GoTo(panel.cell);
                while (!panel.Powered) panel.Interact(game);
            }
            yield return GoTo(game.level.exit.cell);
            game.player.botVelocity = null;
            Time.timeScale = 1f;
            game.level.exit.Interact(game);
            yield return null;
            if (game.State == GameState.Credits) { credits++; game.AfterCredits(); }
            if (game.State == GameState.VoiceCode) game.SubmitVoiceCode(ShiftData.VoiceCode(game.save.runSeed));
            yield return null;
        }
        yield return Shot("ending");
        bool ok = game.TrueEnding && nights == 16 && credits == 2;
        Finish(ok, "nights=" + nights + " credits=" + credits + " seals=" + game.save.CapCount + " tapes=" + game.save.TapeCount + " trueEnding=" + game.TrueEnding);
    }

    /// <summary>Walks through the maze with the real character controller, so walls count.</summary>
    IEnumerator GoTo(Vector2Int cell)
    {
        while (true)
        {
            var here = Level.CellAt(game.player.transform.position);
            var path = game.level.maze.Path(here, cell);
            Vector3 to = Level.Center(path.Count > 0 ? path[0] : cell) - game.player.transform.position;
            to.y = 0f;
            if (here == cell && to.magnitude < 0.6f) break;
            game.player.botVelocity = to.normalized * 7f;
            yield return null;
        }
        game.player.botVelocity = Vector3.zero;
    }

    IEnumerator MonsterShot(int layer)
    {
        if (shots == null) yield break;
        // Stand the mascot two cells ahead for a clear picture.
        var path = game.level.maze.Path(Vector2Int.zero, game.level.Cells[game.level.Cells.Count - 1]);
        game.level.monster.ResetTo(path[0], 5f);
        game.player.botVelocity = null;
        Vector3 to = Level.Center(path[0]);
        game.player.Place(to.normalized * -0.8f + Vector3.up * 0.05f, Quaternion.LookRotation(to).eulerAngles.y);
        game.level.monster.transform.rotation = Quaternion.LookRotation(-to);
        yield return new WaitForSeconds(0.5f);
        yield return Shot("layer" + layer);
    }

    IEnumerator Shot(string label)
    {
        if (shots == null) yield break;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, label + ".png"));
        yield return null;
        yield return null;
    }
}

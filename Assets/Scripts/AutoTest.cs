using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Plays the whole speedrun when the game starts with -autotest. Exit code 0 = pass.
/// Add -shots FOLDER to save one screenshot per layer.
/// </summary>
public class AutoTest : MonoBehaviour
{
    public GameDirector game;
    string shots;
    float deadline;

    void Start()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-autotest") < 0) { enabled = false; return; }
        int s = Array.IndexOf(args, "-shots");
        if (s >= 0 && s + 1 < args.Length) shots = args[s + 1];
        SaveSystem.FileName = "autotest-progress.json";
        SaveSystem.Delete();
        Application.logMessageReceived += (text, trace, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error) Finish(false, text + "\n" + trace);
        };
        StartCoroutine(Run());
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

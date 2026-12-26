using UnityEngine;

/// <summary>Puzzle trigger. The question comes from Puzzle, the screen from HudUI.</summary>
public class PuzzleTerminal : Interactable
{
    public Puzzle puzzle;
    public bool solved, corrupt;
    public Renderer screen;

    public override float HoldTime => puzzle.kind == "lever" ? 0.6f : 0f;

    public override string Verb => solved || corrupt ? "" : puzzle.kind == "lever" ? "HOLD" : "OPEN";

    public override string Prompt
    {
        get
        {
            if (solved) return "Closed";
            if (corrupt) return "CHECKPOINT CORRUPTED";
            return puzzle.kind == "lever" ? "[Hold E] Pull the lever" : "[E] Open the terminal";
        }
    }

    public override void Interact(GameDirector game)
    {
        if (!solved && !corrupt) game.OpenPuzzle(this);
    }

    public void SetScreen(Color color) => screen.sharedMaterial = Shapes.Mat(color, 0.6f, 2.5f);
}

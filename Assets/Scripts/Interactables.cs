using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    public Vector2Int cell;
    public abstract string Prompt { get; }
    /// <summary>Short label for the touch button.</summary>
    public abstract string Verb { get; }
    /// <summary>Seconds the player must hold E. Zero means one press.</summary>
    public virtual float HoldTime => 0f;
    public abstract void Interact(GameDirector game);
}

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

public class Pickup : Interactable
{
    public bool isTape, isArchive;
    public int index;

    public override string Verb => "TAKE";
    public override string Prompt => "[E] Take " + Label;
    public string Label => isArchive ? "Secret File " + index : (isTape ? "Broken Tape " : "Season Seal ") + (index + 1);

    public override void Interact(GameDirector game)
    {
        game.Collect(this);
        Destroy(gameObject);
    }

    void Update()
    {
        transform.Rotate(0f, 60f * Time.deltaTime, 0f);
    }
}

public class ExitDoor : Interactable
{
    public GameDirector director;
    public Renderer lamp;

    public override string Verb => director.ExitReady ? "LEAVE" : "";
    public override string Prompt => director.ExitReady ? "[E] Close the shift" : "Locked: " + director.ExitNeeds;
    public override void Interact(GameDirector game) => game.UseExit();
    public void SetOpen() => lamp.sharedMaterial = Shapes.Mat(Color.green, 0.5f, 4f);
}

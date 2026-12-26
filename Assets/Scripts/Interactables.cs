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

    public override string Verb => solved || corrupt ? "" : puzzle.kind == "lever" ? "TAHAN" : "BUKA";

    public override string Prompt
    {
        get
        {
            if (solved) return "Selesai";
            if (corrupt) return "CHECKPOINT CORRUPT";
            return puzzle.kind == "lever" ? "[Tahan E] Tarik tuas" : "[E] Buka terminal";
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
    public bool isTape;
    public int index;

    public override string Verb => "AMBIL";
    public override string Prompt => "[E] Ambil " + Label;
    public string Label => (isTape ? "Pita Rusak " : "Cap Musim ") + (index + 1);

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

public class HideLocker : Interactable
{
    public override string Verb => "SEMBUNYI";
    public override string Prompt => "[E] Sembunyi";
    public override void Interact(GameDirector game) => game.player.Hide(this);
}

public class ExitDoor : Interactable
{
    public GameDirector director;
    public Renderer lamp;

    public override string Verb => director.Remaining > 0 ? "" : "KELUAR";
    public override string Prompt => director.Remaining > 0 ? "Terkunci: " + director.Remaining + " terminal lagi" : "[E] Tutup shift";
    public override void Interact(GameDirector game) => game.UseExit();
    public void SetOpen() => lamp.sharedMaterial = Shapes.Mat(Color.green, 0.5f, 4f);
}

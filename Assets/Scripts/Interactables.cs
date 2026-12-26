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

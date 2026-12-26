using System.Collections.Generic;
using UnityEngine;

/// <summary>A dimly glowing fuse that the player carries to the panel.</summary>
public class FuseItem : Interactable
{
    public override string Verb => "TAKE";
    public override string Prompt => "[E] Take the fuse";
    public override void Interact(GameDirector game) => game.level.fuseBox.Take(this, game);

    /// <summary>The glass and its glow, also used for the fuses inside the panel.</summary>
    public static GameObject Model(Transform parent, Vector3 position, Quaternion rotation, float glow)
    {
        var fuse = Shapes.Prop("Fuse", parent, position, rotation);
        Shapes.Part(PrimitiveType.Cylinder, fuse.transform, Vector3.zero, new Vector3(0.062f, 0.10f, 0.062f), Shapes.Mat(new Color(1f, 0.42f, 0.07f), 0.5f, glow), false, new Vector3(0f, 0f, 90f));
        return fuse;
    }
}

/// <summary>
/// Night 2: the exit has no power. Three fuses go into this panel, one at a time,
/// and every one makes sparks that the mascot comes to check.
/// </summary>
public class FuseBoxPuzzle : Interactable
{
    public const int Needed = 3;
    const float SparkNoise = 15f;

    public readonly List<FuseItem> fuses = new List<FuseItem>();
    public int Carried { get; private set; }
    public int Installed { get; private set; }
    public bool Powered => Installed >= Needed;

    Light flash;
    Renderer lamp;
    float sparkUntil;

    public override float HoldTime => Carried > 0 ? 0.8f : 0f;
    public override string Verb => Powered ? "" : Carried > 0 ? "INSERT" : "INSPECT";
    public override string Prompt => Powered ? "The power is on" : Carried > 0 ? "[Hold E] Insert the fuse" : "[E] Inspect the panel";
    public string Progress => Powered ? "The power is on" : "Fuses " + Installed + "/" + Needed + (Carried > 0 ? " (carrying " + Carried + ")" : "");

    /// <summary>The panel stands against the wall, 0.42 m behind the origin.</summary>
    public void Build()
    {
        Shapes.Prop("FuseBox", transform, Vector3.back * 0.42f, Quaternion.identity);
        lamp = Shapes.Part(PrimitiveType.Sphere, transform, new Vector3(0.36f, 1.80f, -0.19f), Vector3.one * 0.06f, Shapes.Mat(Color.red, 0.6f, 3f)).GetComponent<Renderer>();
        flash = new GameObject("Spark").AddComponent<Light>();
        flash.transform.SetParent(transform, false);
        flash.transform.localPosition = new Vector3(0f, 1.45f, 0.15f);
        flash.range = 6f;
        // A weak red glow helps to find the panel in the dark.
        SetGlow();
    }

    public void Take(FuseItem fuse, GameDirector game)
    {
        fuses.Remove(fuse);
        Carried++;
        Shapes.Kill(fuse.gameObject);
        game.sound.Play("ding", 0.5f);
        game.Message(fuses.Count == 0 ? "That is the last fuse. Bring it to the main panel." : "Fuse found. " + fuses.Count + " left.");
    }

    public override void Interact(GameDirector game)
    {
        if (Powered) return;
        if (Carried == 0)
        {
            game.Message("The panel is dead. It needs " + (Needed - Installed) + " more fuses. Look in the ticket booth, on the benches and at the guard desk.", 6f);
            return;
        }
        FuseItem.Model(transform, new Vector3(-0.24f + Installed * 0.24f, 1.47f, -0.14f), Quaternion.Euler(0f, 0f, 90f), 1.5f);
        Carried--;
        Installed++;
        sparkUntil = Time.time + 0.9f;
        game.sound.PlayAt("spark", transform.position + Vector3.up * 1.4f);
        game.shift.AddNoise(SparkNoise);
        game.level.monster.Investigate(cell);
        if (Powered) lamp.sharedMaterial = Shapes.Mat(Color.green, 0.6f, 3f);
        if (Powered && game.TryOpenExit()) return;
        game.Message(Powered ? "The power is on! Terminals left: " + game.Remaining + "." : "Sparks! It will come to look. Hide!", 5f);
    }

    void Update()
    {
        if (Time.time < sparkUntil) Spark(Random.value);
        else SetGlow();
    }

    public void Spark(float power)
    {
        flash.color = new Color(0.65f, 0.82f, 1f);
        flash.intensity = Mathf.Lerp(0.6f, 4.5f, power);
    }

    void SetGlow()
    {
        flash.color = Powered ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.15f, 0.1f);
        flash.intensity = 0.8f;
    }
}

using UnityEngine;

/// <summary>A locker or a closed ticket cabin. The player looks out through the open slot.</summary>
public class HideSpot : Interactable
{
    public bool cabin;

    public override string Verb => "SEMBUNYI";
    public override string Prompt => cabin ? "[E] Sembunyi di bilik loket" : "[E] Sembunyi di loker";
    public override void Interact(GameDirector game) => game.hiding.Enter(this);
}

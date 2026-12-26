using UnityEngine;

/// <summary>A locker or a closed ticket cabin. The player looks out through the open slot.</summary>
public class HideSpot : Interactable
{
    public bool cabin;

    public override string Verb => "HIDE";
    public override string Prompt => cabin ? "[E] Hide in the ticket cabin" : "[E] Hide in the locker";
    public override void Interact(GameDirector game) => game.hiding.Enter(this);
}

using UnityEngine;

/// <summary>A thing of the story that reacts to the hand.</summary>
public class MissionItem : Interactable
{
    public enum Kind { Lever, Tape, Television, DoorSwitch, MainSwitch }

    public Kind kind;
    public int index;
    public Transform handle;
    public TamanMission mission;

    public override float HoldTime => kind == Kind.Lever || kind == Kind.MainSwitch ? 0.6f : 0f;
    public override string Verb => mission.VerbOf(this);
    public override string Prompt => mission.PromptOf(this);
    public override void Interact(GameDirector game) => mission.Use(this);
}

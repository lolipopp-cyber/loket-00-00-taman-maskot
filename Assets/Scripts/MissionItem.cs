using UnityEngine;

/// <summary>A thing of the story that reacts to the hand.</summary>
public class MissionItem : Interactable
{
    public enum Kind { Lever, Tape, Television, DoorSwitch, MainSwitch, Card, Reader, Terminal, LabSwitch, Valve, Lock, Core, Exit }

    public Kind kind;
    public int index;
    /// <summary>The part that moves: a lever handle or a valve wheel.</summary>
    public Transform handle;
    public TamanMission mission;

    /// <summary>In a chase one press must be enough.</summary>
    public override float HoldTime => kind == Kind.Valve ? 1.6f : kind == Kind.Core ? 2f : kind == Kind.Lever || kind == Kind.MainSwitch || kind == Kind.Lock ? 0.6f : 0f;
    public override string Verb => mission.VerbOf(this);
    public override string Prompt => mission.PromptOf(this);
    public override void Interact(GameDirector game) => mission.Use(this);
}

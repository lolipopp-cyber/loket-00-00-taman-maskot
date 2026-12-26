/// <summary>One task of the story. The mission works through these in order.</summary>
public class StoryStep
{
    public int chapter;
    public MissionItem.Kind kind;
    /// <summary>The first item index, and how many items of that kind belong to the step.</summary>
    public int first, count = 1;
    public string objective;
    /// <summary>What happens when the step is done.</summary>
    public StoryEvent then;
    /// <summary>A chase cannot be saved. Loading or losing goes back to the step before it.</summary>
    public bool chase;
    /// <summary>For a terminal: the kind of the question.</summary>
    public string puzzle;

    public int All => (1 << count) - 1;
}

public enum StoryEvent { None, WakeBubu, OpenFoundry, OpenShutter, StartMimicChase, SealLab, OpenLabExit, SealControl, OpenCoreGate, StartFinale, Escape }

/// <summary>The five chapters as data. The places come from map.json, the behaviour from TamanMission.</summary>
public static class StoryPlan
{
    public static readonly string[] Chapters =
    {
        "The Ticket Atrium", "The Toy & Mascot Foundry", "The Deep Sub-Levels & Abyssal Labs", "The Overseer's Control Sector", "The Prototype Core"
    };

    public static readonly StoryStep[] Steps =
    {
        // Chapter 1
        new StoryStep { chapter = 1, kind = MissionItem.Kind.Card, first = 0, objective = "Take the clerk's access card from the ticket booth", then = StoryEvent.WakeBubu },
        new StoryStep { chapter = 1, kind = MissionItem.Kind.Lever, first = 0, objective = "Restore the power: pull the lever on the balcony" },
        new StoryStep { chapter = 1, kind = MissionItem.Kind.Terminal, first = 0, puzzle = "clock", objective = "Set the clock terminal beside the foundry gate", then = StoryEvent.OpenFoundry },
        // Chapter 2
        new StoryStep { chapter = 2, kind = MissionItem.Kind.Lever, first = 1, objective = "Pull the power lever at the far end of the foundry" },
        new StoryStep { chapter = 2, kind = MissionItem.Kind.Card, first = 1, objective = "Find the foreman's card on the crates by the gate" },
        new StoryStep { chapter = 2, kind = MissionItem.Kind.Reader, first = 1, objective = "Use the card at the generator shutter", then = StoryEvent.OpenShutter },
        new StoryStep { chapter = 2, kind = MissionItem.Kind.Lever, first = 2, objective = "Start the generator", then = StoryEvent.StartMimicChase },
        new StoryStep { chapter = 2, kind = MissionItem.Kind.LabSwitch, first = 0, chase = true, objective = "RUN! Seal the lab door behind you", then = StoryEvent.SealLab },
        // Chapter 3
        new StoryStep { chapter = 3, kind = MissionItem.Kind.Valve, first = 0, count = 3, objective = "Open the three coolant valves" },
        new StoryStep { chapter = 3, kind = MissionItem.Kind.Terminal, first = 1, puzzle = "radio", objective = "Tune the containment radio" },
        new StoryStep { chapter = 3, kind = MissionItem.Kind.Card, first = 2, objective = "Take the researcher's card from the dissection table" },
        new StoryStep { chapter = 3, kind = MissionItem.Kind.Reader, first = 2, objective = "Open the service ramp with the card", then = StoryEvent.OpenLabExit },
        new StoryStep { chapter = 3, kind = MissionItem.Kind.DoorSwitch, first = 0, chase = true, objective = "RUN! Reach the control room and shut the door", then = StoryEvent.SealControl },
        // Chapter 4
        new StoryStep { chapter = 4, kind = MissionItem.Kind.Lever, first = 3, count = 3, objective = "Close the three breakers in the overseer's wing" },
        new StoryStep { chapter = 4, kind = MissionItem.Kind.Terminal, first = 2, puzzle = "mirror", objective = "Enter the mirrored override code" },
        new StoryStep { chapter = 4, kind = MissionItem.Kind.MainSwitch, first = 0, objective = "Throw the main switch in the control room", then = StoryEvent.OpenCoreGate },
        // Chapter 5
        new StoryStep { chapter = 5, kind = MissionItem.Kind.Lock, first = 0, count = 3, objective = "Release the three locks around the core" },
        new StoryStep { chapter = 5, kind = MissionItem.Kind.Core, first = 0, objective = "Shut the Prototype Core down", then = StoryEvent.StartFinale },
        new StoryStep { chapter = 5, kind = MissionItem.Kind.Exit, first = 0, chase = true, objective = "THE EXIT IS OPEN. RUN!", then = StoryEvent.Escape },
    };

    /// <summary>The step at which the game can start again: never in the middle of a chase.</summary>
    public static int Checkpoint(int step)
    {
        while (step > 0 && Steps[step].chase) step--;
        return step;
    }
}

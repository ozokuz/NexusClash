using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.People;

/// <summary>One thing that moves the mood of a Side, or is about to.</summary>
/// <param name="Steps">How many steps it is worth: more than 0 lifts the mood, less lowers it, and 0 only tells of something.</param>
/// <param name="Good">The Good it is about, where it is about one.</param>
/// <param name="Amount">How many, as the kind says.</param>
/// <param name="OutOf">Of how many.</param>
/// <param name="Need">For <see cref="MoodCauseKind.NeedNotMet"/> which need of the Tier.</param>
public readonly record struct MoodCause(MoodCauseKind Kind, int Steps, DefinitionId? Good = null, int Amount = 0, int OutOf = 0, TierNeedKind Need = TierNeedKind.None)
{
    /// <summary>For <see cref="MoodCauseKind.NeedMissing"/> what they want.</summary>
    public NeedKind Wants { get; init; }

    internal static MoodCause Walk(IStateWalker walker, MoodCause cause)
    {
        (int kind, int steps, DefinitionId? good, int amount) = ((int)cause.Kind, cause.Steps, cause.Good, cause.Amount);
        (int outOf, int need, int wants) = (cause.OutOf, (int)cause.Need, (int)cause.Wants);
        walker.Walk(ref kind);
        walker.Walk(ref steps);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref outOf);
        walker.Walk(ref need);
        walker.Walk(ref wants);
        return new MoodCause((MoodCauseKind)kind, steps, good, amount, outOf, (TierNeedKind)need) { Wants = (NeedKind)wants };
    }
}

/// <summary>What can move a mood. Sent over LAN: append only, and give each its words in the game's MoodText.</summary>
public enum MoodCauseKind : byte
{
    None = 0,

    /// <summary>People have <see cref="MoodCause.Amount"/> comforts, more than the <see cref="MoodCause.OutOf"/> they expect.</summary>
    MoreComforts = 1,

    /// <summary>People expect <see cref="MoodCause.OutOf"/> comforts and have <see cref="MoodCause.Amount"/>.</summary>
    TooFewComforts = 2,

    /// <summary>They are used to the Good, and don't get it.</summary>
    HabitMissing = 3,

    /// <summary>The shelf had the Good and ran out of it: worse than a shelf without such a row.</summary>
    EmptyRow = 4,

    /// <summary><see cref="MoodCause.Amount"/> of <see cref="MoodCause.OutOf"/> are hungry; each whole cycle of that costs one step more.</summary>
    Hungry = 5,

    /// <summary>A need of the Tier isn't met: <see cref="MoodCause.Amount"/> of <see cref="MoodCause.OutOf"/>.</summary>
    NeedNotMet = 6,

    /// <summary><see cref="MoodCause.Amount"/> were killed or left outside within a cycle; each <see cref="MoodCause.OutOf"/> of them cost a step.</summary>
    Losses = 7,

    /// <summary>The last Storm caught <see cref="MoodCause.Amount"/> in the open: nobody can be at the best step after that.</summary>
    LeftOutside = 8,

    /// <summary>So many homes have an upper floor that people expect one comfort more.</summary>
    UpperFloors = 9,

    /// <summary>So many homes have a stove that it counts as a comfort.</summary>
    Stoves = 10,

    /// <summary>The Good is the only luxury for more than a cycle: it counts half.</summary>
    OldLuxury = 11,

    /// <summary>There was nothing to eat but the Good for a whole cycle: that takes a comfort away.</summary>
    DullFood = 12,

    /// <summary>Only <see cref="MoodCause.Amount"/> of the <see cref="MoodCause.OutOf"/> who want it have <see cref="MoodCause.Wants"/>.</summary>
    NeedMissing = 13,

    /// <summary>Everybody has all they want, where nobody asks for comforts.</summary>
    AllCaredFor = 14,

    /// <summary>Somebody from a Glade lives on the steps of the HQ and complains, until there is one more home.</summary>
    Guest = 15,

    /// <summary>The Side gives its people less or more than usual (<see cref="SetRations"/>).</summary>
    Rations = 16,

    /// <summary>People are glad of what was done in a Glade.</summary>
    Thanks = 17,

    /// <summary>There are baths for <see cref="MoodCause.Amount"/> of the <see cref="MoodCause.OutOf"/> people, which is a comfort.</summary>
    Baths = 18,

    /// <summary>Something done in a Glade that nobody at home is proud of.</summary>
    Shame = 19,

    /// <summary>There was a show in town that everybody saw: it counts as a comfort.</summary>
    Show = 20,

    /// <summary>The Side has a new title, of an empire or of a small shop.</summary>
    Title = 21,
}

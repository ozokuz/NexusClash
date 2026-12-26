using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>
/// What a viewer knows of a Side's research. Everybody knows how many technologies it has of each branch and Tier, and hears of some by name; only the Side itself, whoever gives its
/// Orders and a Spectator know the rest. Technologies go by their numbers in the <see cref="ResearchTree"/> of the Side's Faction.
/// </summary>
/// <param name="Totals">How many it knows, Tier by Tier for the first branch, then for the next.</param>
/// <param name="Heard">Those everybody has heard by name that it studies or knows (<see cref="ResearchTree.Announced"/>).</param>
public sealed record ResearchView(ValueList<int> Totals, TechnologySet Heard)
{
    /// <summary>What the viewer has seen it use, and so knows by name. Empty for its own research and for a Spectator, who read all of it.</summary>
    public TechnologySet Seen { get; init; }

    /// <summary>All that a viewer who doesn't read its notes knows by name.</summary>
    public TechnologySet Named => Heard.Or(Seen);

    /// <summary>What only the Side knows; null when hidden.</summary>
    public ResearchNotesView? Notes { get; init; }

    /// <summary>How many technologies of <paramref name="tier"/> it knows in <paramref name="branch"/>.</summary>
    public int TotalOf(ResearchBranch branch, int tier) => Totals[((int)branch * (Totals.Count / Branches)) + tier];

    internal static int Branches { get; } = System.Enum.GetValues<ResearchBranch>().Length;
}

/// <summary>A Side's research as it knows it itself.</summary>
/// <param name="Shown">The technologies it has to do with in this match; one that could do nothing for it here is not among them.</param>
/// <param name="Known">Those it knows.</param>
/// <param name="Queue">What it studies next, first to last.</param>
/// <param name="Studies">What it has begun.</param>
public sealed record ResearchNotesView(TechnologySet Shown, TechnologySet Known, ValueList<int> Queue, ValueList<StudyView> Studies)
{
    /// <summary>Those it has its Breakthrough for.</summary>
    public TechnologySet Broken { get; init; }

    /// <summary>Those it can never learn, as it went the other way at a fork.</summary>
    public TechnologySet OutOfReach { get; init; }

    /// <summary>True when it has used its Rush Order in this Weather cycle.</summary>
    public bool HasRushed { get; init; }

    /// <summary>True when it has called its Workers to arms in this Weather cycle.</summary>
    public bool HasLevied { get; init; }

    /// <summary>The number of the step of its rations (<see cref="SetRations.Steps"/>); null when it has no choice.</summary>
    public int? Rations { get; init; }

    /// <summary>What there is to say of single technologies. One that costs what the tree says, whose first deed counts and that nothing has happened for isn't listed (<see cref="Of"/>).</summary>
    public ValueList<TechnologyNoteView> Notes { get; init; } = [];

    /// <summary>Those it has ever copied a paper on.</summary>
    public TechnologySet Written { get; init; }

    /// <summary>Those a paper would make cheaper for it.</summary>
    public TechnologySet Readable { get; init; }

    /// <summary>Those with a copy of its notes in its Archive Vault.</summary>
    public TechnologySet Kept { get; init; }

    /// <summary>The Knowledge its Archive Vault keeps for whatever comes next, and the most it does; both 0 without one.</summary>
    public int Banked { get; init; }
    public int BankRoom { get; init; }

    /// <summary>What the Side knows of technology <paramref name="number"/> of its <paramref name="tree"/>.</summary>
    public TechnologyNoteView Of(ResearchTree tree, int number)
    {
        foreach (TechnologyNoteView note in Notes)
        {
            if (note.Technology == number)
            {
                return note;
            }
        }

        return TechnologyNoteView.Untouched(tree, number);
    }
}

/// <summary>What a technology costs a Side now, and what makes it cheaper.</summary>
/// <param name="Price">The Knowledge it takes in all.</param>
/// <param name="Deed">The number of the deed that brings the Breakthrough here, of those the technology has (<see cref="TechnologyRecord.Breakthrough"/>); null when none can be done.</param>
/// <param name="Progress">How far the Side is with it, up to <see cref="DeedRecord.Goal"/>.</param>
/// <param name="HeardFrom">From how many Sides it has Hearsay of it.</param>
/// <param name="SecondsWatched">For how long it has something of it in Current sight that it has no Hearsay from yet.</param>
public sealed record TechnologyNoteView(int Technology, int Price, int? Deed, int Progress, int HeardFrom, int SecondsWatched)
{
    /// <summary>One that nothing has happened for.</summary>
    public static TechnologyNoteView Untouched(ResearchTree tree, int number)
    {
        System.ArgumentNullException.ThrowIfNull(tree);
        return new(number, tree[number].Knowledge, tree[number].Breakthrough.Count > 0 ? 0 : null, 0, 0, 0);
    }
}

/// <summary>A technology a Side has begun.</summary>
/// <param name="Knowledge">What it has of it.</param>
/// <param name="Building">Where it was last studied, and what it is lost with; none when it lies nowhere.</param>
/// <param name="IsOpen">True while it is what that building studies.</param>
/// <param name="PerMinute">The Knowledge it gets in a minute at the speed of its crew now; 0 while it stands still.</param>
public sealed record StudyView(int Technology, float Knowledge, EntityId Building, bool IsOpen, float PerMinute);

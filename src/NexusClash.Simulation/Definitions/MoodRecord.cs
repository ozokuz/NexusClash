using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The mood of a Side: the four steps it can be at, what moves it from one to another, and what each does. A Faction may have its own
/// (<see cref="FactionRecord.Mood"/>); living people share the one of the Match mode (<see cref="PeopleRecord.Mood"/>). Rules ask for the step and for
/// what is written here, never for who the Side is. A part that is empty or 0 plays no role in this mood.
/// </summary>
public sealed record MoodRecord
{
    /// <summary>What each step does, in the order of <see cref="MoodStep"/>: the worst first.</summary>
    public ValueList<MoodStepRecord> Steps { get; init; } = [];

    /// <summary>How fast newcomers arrive at a Side with fewer Workers than a match begins with when its step brings nobody.</summary>
    public float FewWorkersArrivalSpeed { get; init; } = 1f;

    /// <summary>Which needs of its Tier a Side has to go on meeting: each it doesn't costs a step.</summary>
    public ValueList<TierNeedKind> Expects { get; init; } = [];

    /// <summary>How many of its Units a Side loses or leaves outside in one cycle for each step that costs; 0 when nobody minds.</summary>
    public int LossesPerStep { get; init; }

    /// <summary>From what share of its Units that are hungry its meals count as missing, in percent.</summary>
    public int HungryPercent { get; init; }

    /// <summary>What makes life nicer, each kind by itself; empty for those who want no such thing.</summary>
    public ValueList<ComfortRecord> Comforts { get; init; } = [];

    /// <summary>After how many whole cycles in a row people who had a comfort expect it for good; 0 for never.</summary>
    public int HabitCycles { get; init; }

    /// <summary>For what share of a cycle something has to be so to count for all of it, in percent.</summary>
    public int WholePercent { get; init; } = 100;

    /// <summary>What share of its Units a comfort has to reach to count for the Side, in percent.</summary>
    public int ReachedPercent { get; init; }

    /// <summary>What share of its homes has to have an upgrade for its comforts to count (<see cref="HomeUpgradeRecord.ComfortsGiven"/>), in percent; 0 when neither matters.</summary>
    public int HomesPercent { get; init; }

    /// <summary>How far from the edge of a Commons homes use what is on its shelf, in metres.</summary>
    public float CommonsReach { get; init; }

    /// <summary>The food that takes a comfort away when people had nothing else for a whole cycle; null for none.</summary>
    public DefinitionId? DullFood { get; init; }

    /// <summary>How many comforts it takes away.</summary>
    public int DullFoodCost { get; init; }

    /// <summary>What the only luxury is worth once people had no other for a whole cycle, in half comforts; a comfort is two.</summary>
    public int OldLuxuryHalves { get; init; }

    /// <summary>How long those who walked out wait for their wish, in seconds.</summary>
    public int WishSeconds { get; init; }

    /// <summary>For how much of that they stand at the HQ before they go to a Commons, in seconds.</summary>
    public int AtHqSeconds { get; init; }

    /// <summary>What <paramref name="step"/> does.</summary>
    public MoodStepRecord this[MoodStep step] => Steps[(int)step];

    /// <summary>The position of <paramref name="good"/> among the <see cref="Comforts"/>; -1 when it is none.</summary>
    public int ComfortOf(DefinitionId good)
    {
        for (int i = 0; i < Comforts.Count; i++)
        {
            if (Comforts[i].Good == good)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>One of the four steps of a mood, whatever its Faction calls it: the comments name those of living people. Sent over LAN: append only.</summary>
public enum MoodStep : byte
{
    /// <summary>Walkout: too much has been missing for too long.</summary>
    Worst = 0,

    /// <summary>Grumbling: something is missing.</summary>
    Low = 1,

    /// <summary>Steady: all is as it should be.</summary>
    Normal = 2,

    /// <summary>Proud: there is more than anybody expected.</summary>
    Best = 3,
}

/// <summary>What one step of a mood does. Another effect is another part here and one rule in the match.</summary>
public sealed record MoodStepRecord
{
    /// <summary>True for one that comes only when it was due for a whole cycle, and with those who leave their work or stop for it. Until then the Side is at the step above.</summary>
    public bool AfterWholeCycle { get; init; }

    /// <summary>True when a cycle that ends at it counts as one in which nobody grumbled.</summary>
    public bool IsContent { get; init; }

    /// <summary>True when those who leave another Side for good come to one at this step.</summary>
    public bool TakesLeavers { get; init; }

    /// <summary>How fast newcomers arrive; 0 when nobody comes.</summary>
    public float ArrivalSpeed { get; init; } = 1f;

    /// <summary>How long crews do nothing after a Storm, in seconds.</summary>
    public int LateStartSeconds { get; init; }

    /// <summary>With how many seconds to spare those with work go inside after the bell, in place of at once; 0 for at once.</summary>
    public int LastCallSeconds { get; init; }

    /// <summary>How many of its Units leave their work after a whole cycle at this step, stand at the HQ and name a wish, in percent; 0 when nobody does.</summary>
    public int WalkoutPercent { get; init; }

    /// <summary>What it multiplies the speed by at which its Units work and walk.</summary>
    public float WorkSpeed { get; init; } = 1f;

    /// <summary>How many of its Units stop where they are after a whole cycle at this step, until the Side is off it, in percent; 0 when none do.</summary>
    public int SeizePercent { get; init; }

    /// <summary>True when some leave their work or stop after a whole cycle at it.</summary>
    public bool StopsPeople => WalkoutPercent > 0 || SeizePercent > 0;
}

/// <summary>A Good that is a comfort where people live near a Commons that has it.</summary>
/// <param name="PeoplePerGood">For how many people one of it does for a cycle.</param>
/// <param name="IsLuxury">True when it counts less (<see cref="MoodRecord.OldLuxuryHalves"/>) once people had no other luxury for a whole cycle.</param>
/// <param name="GoesFlat">True when what is left of it at the end of a cycle is lost.</param>
public sealed record ComfortRecord(DefinitionId Good, int PeoplePerGood, bool IsLuxury = false, bool GoesFlat = false);

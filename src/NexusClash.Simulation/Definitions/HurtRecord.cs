using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How Units get hurt in a Match mode where they do, and how they get well: a hurt one walks slowly to a bed at home or in a building with a
/// <see cref="CareRecord"/> and rests there. What hurts somebody is data (<see cref="Causes"/>), so an event that does needs a <see cref="HurtCause"/> and one call.
/// </summary>
public sealed record HurtRecord
{
    /// <summary>What hurts people in this mode. A cause that isn't named here only takes HP.</summary>
    public ValueList<HurtCause> Causes { get; init; } = [];

    /// <summary>What being hurt multiplies the speed of somebody's walk by.</summary>
    public float WalkSpeed { get; init; } = 1f;

    /// <summary>How long a rest in a bed at home takes, in seconds.</summary>
    public int RestSeconds { get; init; }

    /// <summary>What resting in the open, without any bed, multiplies the speed of that by.</summary>
    public float OpenSpeed { get; init; } = 1f;

    /// <summary>In a fight, a Unit is hurt once it has no more than this share of its HP, in percent.</summary>
    public int FightPercent { get; init; }

    /// <summary>For how long nobody may have hit a fighter before it leaves for a bed, in seconds.</summary>
    public float QuietSeconds { get; init; }

    /// <summary>How often one without a bed looks for one, in seconds.</summary>
    public float LookSeconds { get; init; }

    /// <summary>How many beds it then tries to find a way to, the best first.</summary>
    public int BedsTried { get; init; } = 1;
}

/// <summary>What hurt somebody. Append only.</summary>
public enum HurtCause : byte
{
    None = 0,

    /// <summary>A Storm caught it in the open.</summary>
    Storm = 1,

    /// <summary>A fight took too much of its HP.</summary>
    Fight = 2,

    /// <summary>Something that happened to it by chance.</summary>
    Event = 3,
}

/// <summary>The beds of a building where the hurt get well sooner than at home. It counts only where the Match mode has a <see cref="HurtRecord"/>.</summary>
public sealed record CareRecord
{
    /// <summary>True when it is for those with a battery, who are repaired; false when it is for all the others.</summary>
    public bool ForRobots { get; init; }

    /// <summary>True when its beds are only for those carried in wounded, whoever they are, and only for a Side that carries any (<see cref="RescueWounded"/>). Its people keep <see cref="RemedyKept"/> remedies for each kind the Side has.</summary>
    public bool OnlyWounded { get; init; }

    public int Beds { get; init; }

    /// <summary>How much faster than at home one gets well here, while its crew is in or it needs none.</summary>
    public float Speed { get; init; } = 1f;

    /// <summary>What puts one of them on its feet at once; its haulers keep <see cref="RemedyKept"/> times that in its In-tray. Null when nothing does.</summary>
    public GoodAmount? Remedy { get; init; }
    public int RemedyKept { get; init; }
}

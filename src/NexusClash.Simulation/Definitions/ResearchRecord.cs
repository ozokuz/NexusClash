using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The five branches of research. Resources hold the numbers: append only.</summary>
public enum ResearchBranch
{
    Industry = 0,
    Logistics = 1,
    Survival = 2,
    Exploration = 3,
    Statecraft = 4,
}

/// <summary>The places in the tree that each Faction fills with technologies of its own, one in each. Resources hold the numbers: append only.</summary>
public enum FactionPlace
{
    /// <summary>It is everybody's.</summary>
    None = 0,

    /// <summary>It takes the place of a shared technology (<see cref="TechnologyRecord.Swaps"/>).</summary>
    Swap = 1,
    Habit = 2,
    Chain = 3,
    Road = 4,
    WeakSpot = 5,
    Showpiece = 6,
}

/// <summary>The research of a Match mode: what Sides can learn there. What of it a Side of some Faction sees is its <see cref="ResearchTree"/>.</summary>
public sealed record ResearchRecord
{
    /// <summary>What every Faction can learn, each after all that it needs.</summary>
    public ValueList<TechnologyRecord> Technologies { get; init; } = [];

    /// <summary>The number of the first Tier whose technologies everybody hears of by name, as soon as a Side begins to study one.</summary>
    public int AnnouncedFromTier { get; init; }

    /// <summary>What a Side still pays of what is left of a technology once it has its Breakthrough, in thousandths.</summary>
    public int BreakthroughPerMille { get; init; }

    /// <summary>What a Side learns from others by looking; null where nobody does.</summary>
    public HearsayRecord? Hearsay { get; init; }

    /// <summary>How many Tiers a Side has to be above a technology to study it at <see cref="OldSpeedPerMille"/>, as everybody knows of it by then; 0 for never.</summary>
    public int OldAfterTiers { get; init; }

    /// <summary>How fast a Side studies what is old to it, in thousandths of the usual.</summary>
    public int OldSpeedPerMille { get; init; }

    /// <summary>How long a whole crew takes to copy a paper, in seconds; 0 where nobody does.</summary>
    public int CopySeconds { get; init; }

    /// <summary>What expeditions bring home; null where they find nothing.</summary>
    public SampleRecord? Samples { get; init; }
}

/// <summary>Hearsay: a Side that has had something new of another in Current sight for a while pays less for the technology behind it.</summary>
/// <param name="Seconds">How long, without a break.</param>
/// <param name="PerMille">What each Side that showed it takes off the price, in thousandths of all of it.</param>
/// <param name="Sides">From how many Sides it learns.</param>
public sealed record HearsayRecord(int Seconds, int PerMille, int Sides);

/// <summary>
/// Something a Side can learn once. All it does is in its <see cref="Effects"/>, which are kinds that any technology and any card may use, with their numbers: no rule of the match ever
/// asks for a technology by its id (ADR 0035).
/// </summary>
public sealed record TechnologyRecord
{
    public required DefinitionId Id { get; init; }

    public ResearchBranch Branch { get; init; }

    /// <summary>The number of the Tier a Side needs to begin with it, 0 for the first.</summary>
    public int Tier { get; init; }

    /// <summary>The Knowledge it takes, before anything makes it cheaper for a Side.</summary>
    public int Knowledge { get; init; }

    /// <summary>What has to lie in the In-tray of the building where it is studied, and is used up when it is finished.</summary>
    public GoodAmounts Goods { get; init; } = [];

    /// <summary>The technologies a Side needs to know first. The Swap of one counts as that one.</summary>
    public ValueList<DefinitionId> Needs { get; init; } = [];

    /// <summary>The other way at a fork: a Side can only ever have one of the two. Both name each other; null for one that isn't at a fork.</summary>
    public DefinitionId? ForkPartner { get; init; }

    /// <summary>
    /// The deeds of which one brings a Side its Breakthrough: the first of them that can be done in this world, on this Map and by its Faction. The others are
    /// for where the first can't be. When none can, it has no Breakthrough there.
    /// </summary>
    public ValueList<DeedRecord> Breakthrough { get; init; } = [];

    /// <summary>What it does for a Side that knows it, for good.</summary>
    public ValueList<CardEffect> Effects { get; init; } = [];

    /// <summary>Which place of its Faction it fills; none for one of everybody's.</summary>
    public FactionPlace Place { get; init; }

    /// <summary>The shared technology it takes the place of; null for any but a Swap.</summary>
    public DefinitionId? Swaps { get; init; }
}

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
}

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

    /// <summary>What it does for a Side that knows it, for good.</summary>
    public ValueList<CardEffect> Effects { get; init; } = [];

    /// <summary>Which place of its Faction it fills; none for one of everybody's.</summary>
    public FactionPlace Place { get; init; }

    /// <summary>The shared technology it takes the place of; null for any but a Swap.</summary>
    public DefinitionId? Swaps { get; init; }
}

/// <summary>What a building does that its crew studies in: it turns their time into Knowledge, for one technology at a time.</summary>
/// <param name="KnowledgePerMinute">How much, at full speed.</param>
public sealed record StudyRecord(float KnowledgePerMinute);

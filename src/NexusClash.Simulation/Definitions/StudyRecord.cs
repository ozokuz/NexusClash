using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a building does that its crew studies in: it turns their time into Knowledge, for one technology at a time.</summary>
/// <param name="KnowledgePerMinute">How much, at full speed.</param>
public sealed record StudyRecord(float KnowledgePerMinute)
{
    /// <summary>What it can be made in place; null when it stays as it is.</summary>
    public GreatStudyRecord? Greater { get; init; }

    /// <summary>What its crew can test there, of which its player picks one; empty in a building without tests. Then all Knowledge comes from those.</summary>
    public ValueList<TestRecord> Tests { get; init; } = [];
}

/// <summary>A building to study in that was made greater in place, as another gets Bigger: more people learn more technologies at a time, with power and as long as they have their comforts.</summary>
public sealed record GreatStudyRecord
{
    /// <summary>What it costs, and how long nobody studies there for it, in seconds.</summary>
    public GoodAmounts Cost { get; init; } = [];
    public int Seconds { get; init; }

    /// <summary>What a whole crew learns there in a minute, or in a Faction without crews the machines.</summary>
    public float KnowledgePerMinute { get; init; }

    /// <summary>How many people it has room for then.</summary>
    public int Places { get; init; }

    /// <summary>How many technologies they study at once, which share what they learn.</summary>
    public int Desks { get; init; }

    /// <summary>How long one comfort lasts them while they study, in seconds. Any that their Faction likes will do.</summary>
    public int ComfortSeconds { get; init; }

    /// <summary>How fast they learn without one, in thousandths, and then only one technology.</summary>
    public int DullPerMille { get; init; }
}

/// <summary>A test: Goods that are used up with care.</summary>
/// <param name="Good">What is tested.</param>
/// <param name="Amount">How many at a time.</param>
/// <param name="Seconds">How long that takes a whole crew.</param>
/// <param name="Knowledge">What they learn meanwhile.</param>
public sealed record TestRecord(DefinitionId Good, int Amount, int Seconds, int Knowledge);

/// <summary>What the crew of an Observatory learns from the Weather. Nothing in the Calm.</summary>
/// <param name="OmenKnowledge">From a whole Omen with the dome open.</param>
/// <param name="StormKnowledge">From a whole Storm with the dome open.</param>
/// <param name="HitPerMille">How likely an open dome is hit in a Storm, in thousandths, once in each.</param>
/// <param name="HitHarm">What that takes off the building, in percent of its full HP, and off everyone in it, in percent of theirs, in a full Storm.</param>
public sealed record SkyRecord(int OmenKnowledge, int StormKnowledge, int HitPerMille, int HitHarm);

/// <summary>What an Archive Vault keeps besides a copy of each paper.</summary>
/// <param name="Knowledge">The most Knowledge it keeps of what is learned while nobody has chosen what to study.</param>
public sealed record ArchiveRecord(int Knowledge);

/// <summary>How a Field Laboratory gets to strange places and what it does there.</summary>
/// <param name="Reach">How near it has to stand, in metres.</param>
/// <param name="Seconds">How long a whole crew looks at one.</param>
/// <param name="PackSeconds">How long packing takes.</param>
/// <param name="CarrySpeed">How fast the two go who carry it, as a share of their usual speed.</param>
/// <param name="SetUpCells">How far from where they let go of it it may be set up, in cells of the Build grid.</param>
public sealed record ExpeditionRecord(float Reach, int Seconds, int PackSeconds, float CarrySpeed, int SetUpCells);

/// <summary>Samples: what an expedition finds at a strange place, and what those who study learn from it at home.</summary>
/// <param name="Good">What they are as Goods.</param>
/// <param name="Knowledge">What one is worth. It is used up for that.</param>
/// <param name="Room">How many a building keeps beside those who study.</param>
public sealed record SampleRecord(DefinitionId Good, int Knowledge, int Room);

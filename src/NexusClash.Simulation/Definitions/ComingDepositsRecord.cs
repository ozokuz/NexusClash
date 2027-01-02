using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Deposits that come to an <see cref="EnvironmentRecord"/> while a match runs, such as wrecks out of the sky (ADR 0052). Each is a piece of one of its fills and is used up like any other.
/// Everybody is told beforehand where each comes down and what it is. When they come is up to this record: with every Storm where there are Storms, at
/// fixed times in a Match mode without, and when a shock brings some (<see cref="BringDeposits"/>).
/// </summary>
public sealed record ComingDepositsRecord
{
    public ValueList<ComingKindRecord> Kinds { get; init; } = [];

    /// <summary>About how many a Storm brings to the whole Map. Every Side gets as many of each kind as any other, as far from its HQ, and at least one; 0 for none.</summary>
    public int PerStorm { get; init; }

    /// <summary>In which part of the Storm they come down, in percent of its time: the first and the last.</summary>
    public int FirstPercent { get; init; }
    public int LastPercent { get; init; }

    /// <summary>How long the way from a Side's HQ to those meant for it is, in metres: between these two.</summary>
    public float NearHq { get; init; }
    public float FarFromHq { get; init; }

    /// <summary>At which seconds of the match one comes down where every Side has about as far to it; empty for none.</summary>
    public ValueList<int> AtSeconds { get; init; } = [];

    /// <summary>How long before that everybody is told.</summary>
    public int NoticeSeconds { get; init; }

    /// <summary>The least way from an HQ for any of them, as the crow flies, in metres.</summary>
    public float ClearOfHq { get; init; }

    /// <summary>What it does to whatever is under it; null for one that harms nothing and comes only where there is room.</summary>
    public ImpactRecord? Impact { get; init; }

    /// <summary>The ceiling they come out of. A Storm brings them only where nothing holds that up, whoever's ground it is, and not <see cref="PerStorm"/>; null for what comes out of the sky.</summary>
    public CeilingRecord? Ceiling { get; init; }
}

/// <summary>A kind of Deposit that comes.</summary>
public sealed record ComingKindRecord
{
    /// <summary>What it is a piece of: one of the Environment's fills, but not the first, which covers the Map. This is all that anybody is told before.</summary>
    public required DefinitionId Fill { get; init; }

    /// <summary>What lies there once it was taken apart with care to the last; nothing when somebody tore it.</summary>
    public GoodAmounts Find { get; init; } = [];

    /// <summary>How long that lies there.</summary>
    public float FindSeconds { get; init; }

    /// <summary>How many of it every Storm brings for each Side, whatever else comes.</summary>
    public int ForEachSide { get; init; }

    /// <summary>How often it is drawn for the others, beside the other kinds.</summary>
    public int Weight { get; init; }
}

/// <summary>What something that falls does.</summary>
/// <param name="UnitHarm">What a Unit under it loses, in percent of its full HP.</param>
/// <param name="BuildingHarm">What a building under it loses, in percent of its full HP. Whoever is inside gets out before. What still stands then breaks it up.</param>
/// <param name="StepOffSeconds">How long before that everybody who stands still in the ring steps out of it without being told.</param>
public sealed record ImpactRecord(int UnitHarm, int BuildingHarm, int StepOffSeconds);

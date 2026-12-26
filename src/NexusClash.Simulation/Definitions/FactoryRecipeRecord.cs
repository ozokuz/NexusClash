using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What an automatic factory consumes and produces each cycle while this recipe is its active one.</summary>
public sealed record FactoryRecipeRecord
{
    /// <summary>Names the recipe in orders, Replays and Keyframes. A building's only recipe usually goes by the building's id.</summary>
    public required DefinitionId Id { get; init; }

    /// <summary>The building that can run this recipe. One may have several.</summary>
    public required DefinitionId Factory { get; init; }

    /// <summary>What a cycle makes: what the recipe is for first, then its by-products. Empty only for a Generator, whose fire makes power (<see cref="BuildingPowerRecord.Makes"/>).</summary>
    public GoodAmounts Outputs { get; init; } = [];

    public GoodAmounts Inputs { get; init; } = [];
    public float CycleSeconds { get; init; }

    /// <summary>
    /// The Good of a Deposit the building has to stand on for this recipe; null when it runs anywhere. It is
    /// checked when the recipe is chosen, not again while it runs.
    /// </summary>
    public DefinitionId? OnDeposit { get; init; }

    /// <summary>The input that only burns, of which a Cleaner building saves some; null when nothing does.</summary>
    public DefinitionId? Fuel { get; init; }

    /// <summary>True when it runs only with power, whoever works there.</summary>
    public bool NeedsPower { get; init; }

    /// <summary>True when the smoke of a batch shows over the Fog, like that of a Generator.</summary>
    public bool SmokesFar { get; init; }

    /// <summary>How far from its edge, in metres, a building destroyed with this recipe hurts everything; 0 for one that doesn't blow up.</summary>
    public float BlastRadius { get; init; }

    /// <summary>What that does to each it hits.</summary>
    public int BlastDamage { get; init; }

    /// <summary>The Match modes it is part of; empty when it is part of all. A match holds only those of its own mode (<see cref="MatchDefinitions.ReachableBy"/>).</summary>
    public ValueList<DefinitionId> Modes { get; init; } = [];

    /// <summary>True when a match played in <paramref name="mode"/> has the recipe.</summary>
    public bool IsPartOf(MatchModeRecord mode)
    {
        System.ArgumentNullException.ThrowIfNull(mode);
        return Modes.Count == 0 || Modes.Contains(mode.Id);
    }

    /// <summary>The Good the recipe is for, as against its by-products; for a Generator its fuel.</summary>
    public DefinitionId MainGood => Outputs.IsEmpty ? Inputs[0].Good : Outputs[0].Good;

    /// <summary>The same recipe with <paramref name="times"/> its input and output, as a Bigger building runs it.</summary>
    public FactoryRecipeRecord Times(int times) => times == 1 ? this : this with { Inputs = Inputs.Times(times), Outputs = Outputs.Times(times) };
}

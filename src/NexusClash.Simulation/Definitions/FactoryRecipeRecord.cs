using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What an automatic factory consumes and produces each cycle.</summary>
public sealed record FactoryRecipeRecord
{
    /// <summary>The building that runs this recipe.</summary>
    public required DefinitionId Factory { get; init; }
    public required DefinitionId OutputGood { get; init; }
    public int OutputAmount { get; init; }
    public GoodAmounts Inputs { get; init; } = [];
    public float CycleSeconds { get; init; }
}

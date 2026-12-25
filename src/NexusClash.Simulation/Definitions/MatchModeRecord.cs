using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Match mode: the rules a match is played by, as data. A system that works differently between modes
/// reads a value of this record; nothing compares its <see cref="Id"/>. Recipes that only some modes have
/// name them (<see cref="FactoryRecipeRecord.Modes"/>).
/// </summary>
public sealed record MatchModeRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The rule that decides Defeat and the match's end.</summary>
    public VictoryRuleKind Victory { get; init; }

    /// <summary>Where the Goods of a Side are held and how they get to where they are used.</summary>
    public LogisticsKind Logistics { get; init; }

    /// <summary>How long a factory stands still after an order to switch to another of its recipes.</summary>
    public float RecipeSwitchSeconds { get; init; }

    /// <summary>Buildings every Faction may place in this mode besides its own. A Resource Station among them is only offered where the Map has its Raw resource (<see cref="MatchDefinitions.ReachableBy"/>).</summary>
    public ValueList<DefinitionId> Buildings { get; init; } = [];

    /// <summary>How Deposits grow back or give without end, by the kind each Good names; null when every Deposit is <see cref="DepositKind.Finite"/>.</summary>
    public DepositGrowthRecord? DepositGrowth { get; init; }
}

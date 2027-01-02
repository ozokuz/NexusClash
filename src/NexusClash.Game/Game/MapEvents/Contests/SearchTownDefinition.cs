using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>A town that is free of the sand for a while. <see cref="SearchTown"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SearchTownDefinition : FieldContestDefinition
{
    /// <summary>The Good in the houses of each row, by its id, the nearest row first.</summary>
    [Export] public string[] FoundGoods { get; set; } = [];

    /// <summary>How much of it is in each house of that row.</summary>
    [Export] public int[] FoundAmounts { get; set; } = [];
    [Export] public int PerRow { get; set; }

    /// <summary>How far one house is from the next, in metres.</summary>
    [Export] public float Apart { get; set; }

    /// <summary>How long a Worker searches a house.</summary>
    [Export] public int SearchSeconds { get; set; }

    /// <summary>After how long the sand takes the last row.</summary>
    [Export] public int FirstSeconds { get; set; }

    /// <summary>How long after that it takes each other.</summary>
    [Export] public int RowSeconds { get; set; }

    /// <summary>How long those dig that it catches.</summary>
    [Export] public int CaughtSeconds { get; set; }

    /// <summary>How fast they are then, as a share of their pace.</summary>
    [Export] public float CaughtFactor { get; set; }

    /// <summary>How much of an idea is in one of the houses, in percent.</summary>
    [Export] public int KnowledgePercent { get; set; }

    public override ContestRules ToRecord() =>
        new SearchTown([.. FoundGoods.Zip(FoundAmounts, (good, amount) => new GoodAmount(new DefinitionId(good), amount))], PerRow, Apart, SearchSeconds, FirstSeconds, RowSeconds, CaughtSeconds, CaughtFactor, KnowledgePercent);

    public override bool IsDone(FieldPart part, int number) => part.State != (int)HouseState.Closed;
}

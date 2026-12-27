using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>Wagons to walk with or to rob. <see cref="EscortWagons"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EscortWagonsDefinition : FieldContestDefinition
{
    [Export] public UnitDefinition? Wagon { get; set; }
    [Export] public UnitDefinition? Guard { get; set; }
    [Export] public int Count { get; set; }

    /// <summary>How long after one the next sets out, in seconds.</summary>
    [Export] public int GapSeconds { get; set; }

    /// <summary>How many guards each has.</summary>
    [Export] public int Guards { get; set; }

    /// <summary>How near an escort has to be when it leaves the Map, in metres.</summary>
    [Export] public float Near { get; set; }
    [Export] public int EscortRenown { get; set; }

    /// <summary>What each leaves for its escorts, by the ids of the Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Tip { get; set; } = new();

    /// <summary>What a robber loses, in Renown.</summary>
    [Export] public int RobberRenown { get; set; }

    /// <summary>What lies on the road once one is stopped.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Chests { get; set; } = new();

    /// <summary>How far from its wagon a guard goes for whoever attacked it, in metres.</summary>
    [Export] public float GuardReach { get; set; }

    public override ContestRules ToRecord() => new EscortWagons(
        new DefinitionId(Wagon?.Id ?? string.Empty), new DefinitionId(Guard?.Id ?? string.Empty), Count, GapSeconds, Guards, Near, EscortRenown, AuthoredGoods.ToAmounts(Tip), RobberRenown, AuthoredGoods.ToAmounts(Chests), GuardReach);
}

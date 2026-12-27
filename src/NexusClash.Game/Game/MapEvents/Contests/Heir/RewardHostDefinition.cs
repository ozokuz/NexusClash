using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Heir;

/// <summary>The envoys come to a guest and their host. <see cref="RewardHost"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class RewardHostDefinition : FieldContestDefinition
{
    /// <summary>Who comes.</summary>
    [Export] public UnitDefinition? Envoy { get; set; }

    /// <summary>How many of them.</summary>
    [Export] public int Count { get; set; }

    /// <summary>How near they have to be to say it, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>What the host of a real one has of it.</summary>
    [Export] public int Renown { get; set; }

    /// <summary>What a fraud leaves with, by the id of the Good.</summary>
    [Export] public string Savings { get; set; } = string.Empty;

    [Export] public int SavingsAmount { get; set; }

    public override ContestRules ToRecord() => new RewardHost(new EnvoyParty(new DefinitionId(Envoy?.Id ?? string.Empty), Count, Reach), Renown, new GoodAmount(new DefinitionId(Savings), SavingsAmount));
}

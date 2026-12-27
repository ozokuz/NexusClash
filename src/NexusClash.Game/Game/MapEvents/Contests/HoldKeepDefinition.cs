using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>A roof for a few in a Storm. <see cref="HoldKeep"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HoldKeepDefinition : FieldContestDefinition
{
    /// <summary>How near its middle one has to stand to be inside, in metres.</summary>
    [Export] public float Radius { get; set; }

    /// <summary>For how many it is dry.</summary>
    [Export] public int DryPlaces { get; set; }
    [Export] public int HoldRenown { get; set; }

    /// <summary>What travellers leave for whoever holds it, by the ids of the Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Toll { get; set; } = new();

    /// <summary>How long it takes until they leave that again.</summary>
    [Export] public int TollSeconds { get; set; }

    [Export] public UnitDefinition? Bandit { get; set; }
    [Export] public int Bandits { get; set; }

    /// <summary>How near a Cart has to pass for the bandits, in metres.</summary>
    [Export] public float RobRadius { get; set; }

    /// <summary>How much they take off each.</summary>
    [Export] public int Crate { get; set; }

    /// <summary>How far from the keep bandits go for people, in metres.</summary>
    [Export] public float BanditReach { get; set; }

    /// <summary>How far they follow them, in metres.</summary>
    [Export] public float BanditChase { get; set; }

    public override ContestRules ToRecord() => new HoldKeep(Radius, DryPlaces, HoldRenown, AuthoredGoods.ToAmounts(Toll), TollSeconds, new DefinitionId(Bandit?.Id ?? string.Empty), Bandits, RobRadius, Crate, BanditReach, BanditChase);
}

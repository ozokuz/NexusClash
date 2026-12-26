using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Cards.Effects;

/// <summary>The Side can pay for ears in buildings of rivals.</summary>
[GlobalClass]
public sealed partial class BuyEarsDefinition : CardEffectDefinition
{
    [Export] public int Most { get; set; }

    /// <summary>What one costs for each stretch of time, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Price { get; set; } = new();

    [Export] public int EverySeconds { get; set; }

    /// <summary>What it costs everybody to have one of their buildings looked through, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> SearchCost { get; set; } = new();

    /// <summary>The most of one Good that an ear can be made to tell of.</summary>
    [Export] public int MostTold { get; set; }

    public override CardEffect ToRecord() => new BuyEars(Most, AuthoredGoods.ToAmounts(Price), EverySeconds, AuthoredGoods.ToAmounts(SearchCost), MostTold);
}

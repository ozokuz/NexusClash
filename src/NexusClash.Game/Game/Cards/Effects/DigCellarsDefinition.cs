using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Cards.Effects;

/// <summary>The Side may dig cellars under its buildings.</summary>
[GlobalClass]
public sealed partial class DigCellarsDefinition : CardEffectDefinition
{
    /// <summary>How many people it keeps safe in a Storm besides the crew.</summary>
    [Export] public int Places { get; set; }

    /// <summary>What it uses up, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Cost { get; set; } = new();

    [Export] public int Seconds { get; set; }

    public override CardEffect ToRecord() => new DigCellars(Places, AuthoredGoods.ToAmounts(Cost), Seconds);
}

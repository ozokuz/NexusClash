using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The price of the card's Good goes by a Shelf that seems emptier or fuller than it is. Everybody pays it.</summary>
[GlobalClass]
public sealed partial class MovePriceDefinition : CardEffectDefinition
{
    /// <summary>What the Good costs as it begins, in thousandths of what it did.</summary>
    [Export] public int PerMille { get; set; } = 1000;

    /// <summary>The same for the aftermath.</summary>
    [Export] public int AfterPerMille { get; set; } = 1000;

    public override CardEffect ToRecord() => new MovePrice(PerMille, AfterPerMille);
}

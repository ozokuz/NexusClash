using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Shares of the card's Side cost another price for everybody. Its Worth stays.</summary>
[GlobalClass]
public sealed partial class MoveSharePriceDefinition : CardEffectDefinition
{
    /// <summary>What a Share costs, in thousandths of what its Worth makes it.</summary>
    [Export] public int PerMille { get; set; } = 1000;

    public override CardEffect ToRecord() => new MoveSharePrice(PerMille);
}

using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Brings some of the Deposits that come to this world. Each is sold at the Auction House before it comes down.</summary>
[GlobalClass]
public sealed partial class BringDepositsDefinition : CardEffectDefinition
{
    [Export] public int Count { get; set; } = 1;

    /// <summary>How long after its auction each comes down, in seconds.</summary>
    [Export] public int SoldSeconds { get; set; } = 30;

    public override CardEffect ToRecord() => new BringDeposits(Count, SoldSeconds);
}

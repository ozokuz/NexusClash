using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The next trades of the card's Side are done by a gentleman nobody knows.</summary>
[GlobalClass]
public sealed partial class HideTradesDefinition : CardEffectDefinition
{
    [Export] public int Trades { get; set; }

    /// <summary>How long after each of them the Tell is there, in seconds.</summary>
    [Export] public int TellSeconds { get; set; }

    public override CardEffect ToRecord() => new HideTrades(Trades, TellSeconds);
}

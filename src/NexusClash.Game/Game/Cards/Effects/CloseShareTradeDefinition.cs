using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Nobody trades in the Shares of the Side, and a Final Call on it stands still. <see cref="CloseShareTrade"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CloseShareTradeDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new CloseShareTrade();
}

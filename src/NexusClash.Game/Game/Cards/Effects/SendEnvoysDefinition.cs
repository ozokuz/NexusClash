using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side can send Workers with gifts to settlements. It does nothing before there are settlements.</summary>
[GlobalClass]
public sealed partial class SendEnvoysDefinition : CardEffectDefinition
{
    /// <summary>How many Goods the gift has at least.</summary>
    [Export] public int Gift { get; set; }

    [Export] public int Favours { get; set; }

    public override CardEffect ToRecord() => new SendEnvoys(Gift, Favours);
}

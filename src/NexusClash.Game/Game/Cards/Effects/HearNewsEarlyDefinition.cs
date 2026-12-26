using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side hears of what is announced before the others do.</summary>
[GlobalClass]
public sealed partial class HearNewsEarlyDefinition : CardEffectDefinition
{
    /// <summary>How long before, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    public override CardEffect ToRecord() => new HearNewsEarly(Seconds);
}

using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Once in each Weather cycle the Side may have all its carriers serve one building alone.</summary>
[GlobalClass]
public sealed partial class RushOrdersDefinition : CardEffectDefinition
{
    [Export] public int Seconds { get; set; }

    /// <summary>How long a cycle counts where there is no Weather.</summary>
    [Export] public int CycleSeconds { get; set; }

    public override CardEffect ToRecord() => new RushOrders(Seconds, CycleSeconds);
}

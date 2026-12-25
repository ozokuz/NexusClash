using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Hero learns now and then where each enemy Side was brought the most Goods.</summary>
[GlobalClass]
public sealed partial class DeliveryScentDefinition : AbilityEffectDefinition
{
    [Export] public float EverySeconds { get; set; }
    /// <summary>How far back what was brought counts, in seconds.</summary>
    [Export] public float WindowSeconds { get; set; }

    public override AbilityEffect ToRecord() => new DeliveryScent(EverySeconds, WindowSeconds);
}

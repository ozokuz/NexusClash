using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Side's Units are faster on their way to where the Hero was lately.</summary>
[GlobalClass]
public sealed partial class KnownWaysDefinition : AbilityEffectDefinition
{
    /// <summary>How near to such a place an Order has to lead, in metres.</summary>
    [Export] public float Radius { get; set; }
    /// <summary>How long the Hero's places count.</summary>
    [Export] public float Seconds { get; set; }
    [Export] public float MoveFactor { get; set; } = 1f;

    public override AbilityEffect ToRecord() => new KnownWays(Radius, Seconds, MoveFactor);
}

using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Gives the winner Claims for nothing. <see cref="GiveClaims"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GiveClaimsDefinition : EventEffectDefinition
{
    [Export] public int Claims { get; set; } = 1;

    public override EventEffect ToRecord() => new GiveClaims(Claims);
}

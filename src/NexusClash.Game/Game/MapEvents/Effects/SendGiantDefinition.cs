using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="SendGiant"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class SendGiantDefinition : EventEffectDefinition
{
    [Export] public bool IsTurned { get; set; }
    [Export] public int Damage { get; set; } = 120;
    [Export] public int WarnSeconds { get; set; } = 60;

    public override EventEffect ToRecord() => new SendGiant(IsTurned, Damage, WarnSeconds);
}

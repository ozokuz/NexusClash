using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="SettleCase"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class SettleCaseDefinition : EventEffectDefinition
{
    [Export] public int WithinSeconds { get; set; } = 600;
    [Export] public int PerMille { get; set; } = 1000;

    public override EventEffect ToRecord() => new SettleCase(WithinSeconds, PerMille);
}

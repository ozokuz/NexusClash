using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="FinishTechnology"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class FinishTechnologyDefinition : EventEffectDefinition
{
    /// <summary>The number of its Tier; -1 for that of whoever gets it.</summary>
    [Export] public int Tier { get; set; } = -1;
    [Export] public int Percent { get; set; } = 100;

    public override EventEffect ToRecord() => new FinishTechnology(Tier, Percent);
}

using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="HurryBuildings"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class HurryBuildingsDefinition : EventEffectDefinition
{
    [Export] public int PerMille { get; set; } = 3000;

    public override EventEffect ToRecord() => new HurryBuildings(PerMille);
}

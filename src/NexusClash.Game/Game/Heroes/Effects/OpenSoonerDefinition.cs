using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a building that is closed to be made Bigger or to change its recipe: it opens sooner.</summary>
[GlobalClass]
public sealed partial class OpenSoonerDefinition : AbilityEffectDefinition
{
    [Export] public float Seconds { get; set; }

    public override AbilityEffect ToRecord() => new OpenSooner(Seconds);
}

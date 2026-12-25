using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Editor-authored numbers of what an ability does; one class for each <see cref="AbilityEffect"/> of the simulation.</summary>
public abstract partial class AbilityEffectDefinition : Resource
{
    public abstract AbilityEffect ToRecord();

    /// <summary>The radius it works in, round the Hero or the point it is cast at, in metres; 0 when it has none.</summary>
    public virtual float Reach => 0f;
}

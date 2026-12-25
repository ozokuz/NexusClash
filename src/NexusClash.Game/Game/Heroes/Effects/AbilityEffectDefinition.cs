using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Heroes.Effects;

/// <summary>Editor-authored numbers of what an ability does; one class for each <see cref="AbilityEffect"/> of the simulation.</summary>
public abstract partial class AbilityEffectDefinition : Resource
{
    public abstract AbilityEffect ToRecord();

    /// <summary>The radius it works in, round the Hero or the point it is cast at, in metres; 0 when it has none.</summary>
    public virtual float Reach => 0f;

    /// <summary>How long a Passive effect takes to be ready again after it did something; 0 for one that is always on.</summary>
    public virtual float RechargeSeconds => 0f;

    /// <summary>What a cast with a choice worth <paramref name="choice"/> takes from <paramref name="stockpile"/>; nothing for most.</summary>
    public virtual GoodAmounts CostOf(GoodAmounts stockpile, float choice) => default;
}

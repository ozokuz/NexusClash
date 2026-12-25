using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: the Side's Combat units anywhere drop their Orders and hurry to the Hero.</summary>
[GlobalClass]
public sealed partial class CallCombatUnitsDefinition : AbilityEffectDefinition
{
    /// <summary>How long they walk faster, and the place is marked.</summary>
    [Export] public float Seconds { get; set; }
    [Export] public float MoveFactor { get; set; }

    public override AbilityEffect ToRecord() => new CallCombatUnits(Seconds, MoveFactor);
}

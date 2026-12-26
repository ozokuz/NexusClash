using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast with a choice: the sworn Oath is changed for one of the others offered with it. What the choices are called comes from the match, not from the ability.</summary>
[GlobalClass]
public sealed partial class ChangeOathDefinition : AbilityEffectDefinition
{
    public override AbilityEffect ToRecord() => new ChangeOath();
}

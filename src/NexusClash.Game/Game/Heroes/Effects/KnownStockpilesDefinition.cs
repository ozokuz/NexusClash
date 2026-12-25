using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Hero's player sees the Stockpile of every Side with a building in the Hero's sight.</summary>
[GlobalClass]
public sealed partial class KnownStockpilesDefinition : AbilityEffectDefinition
{
    public override AbilityEffect ToRecord() => new KnownStockpiles();
}

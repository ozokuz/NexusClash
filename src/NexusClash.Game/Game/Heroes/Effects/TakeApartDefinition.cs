using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a building of the Hero's own Side: it is gone at once and all it cost comes back.</summary>
[GlobalClass]
public sealed partial class TakeApartDefinition : AbilityEffectDefinition
{
    public override AbilityEffect ToRecord() => new TakeApart();
}

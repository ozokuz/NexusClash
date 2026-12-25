using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: while the Hero stands Idle, Units of some kinds that a building brings arrive beside it.</summary>
[GlobalClass]
public sealed partial class ArrivalsAtHeroDefinition : AbilityEffectDefinition
{
    /// <summary>The ids of the Units that do.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override AbilityEffect ToRecord() => new ArrivalsAtHero(AuthoredIds.ToIds(Units));
}

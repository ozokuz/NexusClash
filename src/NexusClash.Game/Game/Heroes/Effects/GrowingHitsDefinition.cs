using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: hits in a row on the same target do more damage each time.</summary>
[GlobalClass]
public sealed partial class GrowingHitsDefinition : AbilityEffectDefinition
{
    [Export, Paced(PacedBy.Damage)] public int BonusPerHit { get; set; }
    /// <summary>The most a hit does on top.</summary>
    [Export, Paced(PacedBy.Damage)] public int MaxBonus { get; set; }
    /// <summary>How long without a hit starts it anew.</summary>
    [Export] public float ResetSeconds { get; set; }

    public override AbilityEffect ToRecord() => new GrowingHits(BonusPerHit, MaxBonus, ResetSeconds);
}

using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: while the Hero lives, a broken Oath weakens its Side for only a share of the time.</summary>
[GlobalClass]
public sealed partial class ShorterOathPenaltyDefinition : AbilityEffectDefinition
{
    /// <summary>That share, from 0 to 1.</summary>
    [Export] public float TimeFactor { get; set; }

    public override AbilityEffect ToRecord() => new ShorterOathPenalty(TimeFactor);
}

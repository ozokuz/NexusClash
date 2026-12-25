using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: a cast of another ability than the Hero's last one is stronger than that was, when it comes soon enough.</summary>
[GlobalClass]
public sealed partial class RhythmDefinition : AbilityEffectDefinition
{
    [Export] public float WindowSeconds { get; set; }
    /// <summary>How much stronger each is than the last, 0.2 for 20%.</summary>
    [Export] public float StepBonus { get; set; }
    [Export] public float MaxBonus { get; set; }

    public override AbilityEffect ToRecord() => new Rhythm(WindowSeconds, StepBonus, MaxBonus);
}

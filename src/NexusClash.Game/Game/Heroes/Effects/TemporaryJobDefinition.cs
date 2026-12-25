using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: the Side's Units of one kind nearby are another kind for a while.</summary>
[GlobalClass]
public sealed partial class TemporaryJobDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Seconds { get; set; }
    /// <summary>The id of the Unit that changes.</summary>
    [Export] public string From { get; set; } = string.Empty;
    /// <summary>The id of the Unit it becomes.</summary>
    [Export] public string To { get; set; } = string.Empty;

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new TemporaryJob(Radius, Seconds, new DefinitionId(From), new DefinitionId(To));
}

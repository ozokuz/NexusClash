using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: Piles of a Good near the Hero roll toward it.</summary>
[GlobalClass]
public sealed partial class PileMagnetDefinition : AbilityEffectDefinition
{
    /// <summary>The id of the Good.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public float Radius { get; set; }
    /// <summary>Metres per second.</summary>
    [Export] public float Speed { get; set; }

    public override AbilityEffect ToRecord() => new PileMagnet(new DefinitionId(Good), Radius, Speed);
}

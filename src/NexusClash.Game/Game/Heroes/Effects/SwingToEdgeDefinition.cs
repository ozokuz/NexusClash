using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a building in sight or a Cliff edge: the Hero swings there over everything and kicks the enemies it passes.</summary>
[GlobalClass]
public sealed partial class SwingToEdgeDefinition : AbilityEffectDefinition
{
    [Export] public float Speed { get; set; }
    /// <summary>How near a building or a Cliff edge the point must be.</summary>
    [Export] public float EdgeReach { get; set; }
    /// <summary>How near its way an enemy Unit is hit.</summary>
    [Export] public float PathRadius { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    [Export] public float PushMetres { get; set; }
    [Export] public float PushSpeed { get; set; }

    public override AbilityEffect ToRecord() => new SwingToEdge(Speed, EdgeReach, PathRadius, Damage, PushMetres, PushSpeed);
}

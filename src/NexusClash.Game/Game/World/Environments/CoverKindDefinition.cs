using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored kind of cover that an Environment has. <see cref="CoverKindRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CoverKindDefinition : Resource
{
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public CoverDirection Direction { get; set; }

    /// <summary>Where it falls with a fixed direction, in degrees: 0 along +Z.</summary>
    [Export] public float YawDegrees { get; set; }

    /// <summary>How far from the foot of higher ground it reaches, in metres; 0 when the ground gives none.</summary>
    [Export] public float GroundReach { get; set; }

    public CoverKindRecord ToRecord() => new() { Id = new DefinitionId(Id), Direction = Direction, Yaw = Mathf.DegToRad(YawDegrees), GroundReach = GroundReach };
}

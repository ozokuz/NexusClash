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

    [ExportGroup("Words")]
    /// <summary>Where somebody under it stands, as in "4 in the lee".</summary>
    [Export] public string Place { get; set; } = string.Empty;

    /// <summary>What the sign that shows its direction is, and what gives this cover and does for whom.</summary>
    [Export] public string SignTitle { get; set; } = string.Empty;
    [Export(PropertyHint.MultilineText)] public string SignText { get; set; } = string.Empty;

    /// <summary>What the placing hint says of a building under it, and of one that isn't.</summary>
    [Export] public string CoveredText { get; set; } = string.Empty;
    [Export] public string UncoveredText { get; set; } = string.Empty;

    /// <summary>The way it falls in a Storm whose wind blows towards <paramref name="windYaw"/>, as a yaw in radians; null while nobody knows.</summary>
    public float? YawIn(float? windYaw) => Direction == CoverDirection.Fixed ? Mathf.DegToRad(YawDegrees) : windYaw;

    public CoverKindRecord ToRecord() => new() { Id = new DefinitionId(Id), Direction = Direction, Yaw = Mathf.DegToRad(YawDegrees), GroundReach = GroundReach };
}

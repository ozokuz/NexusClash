using Godot;
using NexusClash.Entities.Robots;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all RobotDefinition resources.</summary>
[GlobalClass]
public sealed partial class RobotCatalogResource : Resource
{
    [Export] public RobotDefinition[] Robots { get; set; } = [];
}

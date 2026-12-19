using Godot;
using NexusClash.Entities.Buildings;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all BuildingDefinition resources in display/buildable order.</summary>
[GlobalClass]
public sealed partial class BuildingCatalogResource : Resource
{
    [Export] public BuildingDefinition[] Buildings { get; set; } = [];
}

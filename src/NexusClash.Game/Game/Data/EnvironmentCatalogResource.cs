using Godot;
using NexusClash.World.Environments;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all EnvironmentDefinition resources in display order; the first is the default Environment.</summary>
[GlobalClass]
public sealed partial class EnvironmentCatalogResource : Resource
{
    [Export] public EnvironmentDefinition[] Environments { get; set; } = [];
}

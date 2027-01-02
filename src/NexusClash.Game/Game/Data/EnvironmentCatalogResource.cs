using Godot;
using NexusClash.World.Environments;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all EnvironmentDefinition resources in display order; the first is the default Environment.</summary>
[GlobalClass]
public sealed partial class EnvironmentCatalogResource : Resource
{
    [Export] public EnvironmentDefinition[] Environments { get; set; } = [];

    /// <summary>The words of the modifiers a Host can put on a world, in the order of their kinds.</summary>
    [Export] public WorldModifierDefinition[] Modifiers { get; set; } = [];
}

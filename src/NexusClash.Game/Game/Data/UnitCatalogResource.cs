using Godot;
using NexusClash.Entities.Units;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all UnitDefinition resources.</summary>
[GlobalClass]
public sealed partial class UnitCatalogResource : Resource
{
    [Export] public UnitDefinition[] Units { get; set; } = [];
}

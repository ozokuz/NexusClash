using Godot;
using NexusClash.Factions;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all FactionDefinition resources in display order; the first is the default Faction.</summary>
[GlobalClass]
public sealed partial class FactionCatalogResource : Resource
{
    [Export] public FactionDefinition[] Factions { get; set; } = [];
}

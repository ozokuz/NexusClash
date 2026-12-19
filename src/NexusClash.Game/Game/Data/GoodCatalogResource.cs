using Godot;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all GoodDefinition resources in display order.</summary>
[GlobalClass]
public sealed partial class GoodCatalogResource : Resource
{
    [Export] public GoodDefinition[] Goods { get; set; } = [];
}

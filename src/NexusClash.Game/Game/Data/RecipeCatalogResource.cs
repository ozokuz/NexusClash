using Godot;
using NexusClash.Match;

namespace NexusClash.Data;

/// <summary>Editor-authored recipes that belong to no Faction. Each building's stand in the order its panel shows them.</summary>
[GlobalClass]
public sealed partial class RecipeCatalogResource : Resource
{
    [Export] public FactoryRecipeDefinition[] Recipes { get; set; } = [];
}

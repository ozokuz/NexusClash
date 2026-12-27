using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Glades;

/// <summary>Editor-authored second sign of Glades: what one hears or sees at the edge after a while, and what that can mean.</summary>
[GlobalClass]
public sealed partial class GladeSignDefinition : Resource
{
    /// <summary>The stable id in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it means, for the player.</summary>
    [Export] public string Meaning { get; set; } = string.Empty;

    /// <summary>What rises over the middle of the Glade for those who know the sign; null for nothing to see.</summary>
    [Export] public PackedScene? Look { get; set; }

    /// <summary>All that the match needs of it: it tells Signs apart, and the texts and the look are the player's.</summary>
    public DefinitionId ToRecord() => new(Id);
}

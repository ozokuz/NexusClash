using Godot;
using NexusClash.Match;

namespace NexusClash.Data;

/// <summary>Editor-authored catalog listing all MatchModeDefinition resources in display order; the first is the default Match mode.</summary>
[GlobalClass]
public sealed partial class MatchModeCatalogResource : Resource
{
    [Export] public MatchModeDefinition[] Modes { get; set; } = [];
}

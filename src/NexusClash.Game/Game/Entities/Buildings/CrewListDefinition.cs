using Godot;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored Workers of every Faction, who crew the buildings the Factions share. A Faction whose Workers crew nothing isn't in it.</summary>
[GlobalClass]
public sealed partial class CrewListDefinition : Resource
{
    [Export] public CrewMemberDefinition[] Members { get; set; } = [];
}

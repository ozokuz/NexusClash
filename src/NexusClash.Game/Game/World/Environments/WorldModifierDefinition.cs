using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>The words of a modifier that a Host can put on the world of a match. What it does is in <see cref="WorldModifiers"/>.</summary>
[GlobalClass]
public sealed partial class WorldModifierDefinition : Resource
{
    [Export] public WorldModifierKind Kind { get; set; }

    /// <summary>Its name; that of a borrowed Storm or One Vein has <c>{0}</c> where the other world or the Good is named.</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it changes and what to watch out for.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;
}

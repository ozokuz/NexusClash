using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored kind of strange place that a world has. <see cref="StrangePlaceRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class StrangePlaceDefinition : Resource
{
    [Export] public StrangePlaceKind Kind { get; set; } = StrangePlaceKind.LightningScar;

    /// <summary>What it is, and why it is strange.</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    [Export] public int Samples { get; set; }
    [Export] public int Most { get; set; }
    [Export] public float Spacing { get; set; }

    public StrangePlaceRecord ToRecord() => new(Kind, Samples, Most, Spacing);
}

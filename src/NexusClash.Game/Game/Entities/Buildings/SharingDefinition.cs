using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of how a Common Store shares what it holds; <see cref="SharingRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SharingDefinition : Resource
{
    /// <summary>How close a building has to stand, in metres.</summary>
    [Export] public float Reach { get; set; } = 12f;

    /// <summary>What part of what it holds is left when it is destroyed.</summary>
    [Export] public float CrateShare { get; set; }

    public SharingRecord ToRecord() => new() { Reach = Reach, CrateShare = CrateShare };
}

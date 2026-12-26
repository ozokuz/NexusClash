using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Editor-authored effect of Cranking a building: how much faster it works, how fast that wears it down and
/// what its explosion does. <see cref="CrankRecord"/> has the rule in full.
/// </summary>
[GlobalClass]
public sealed partial class CrankDefinition : Resource
{
    /// <summary>How fast it works while Cranked, as a share of the rate it would work at.</summary>
    [Export] public float WorkFactor { get; set; } = 1f;

    /// <summary>The share of its full HP it loses each second while Cranked.</summary>
    [Export(PropertyHint.Range, "0,1,0.001")] public float HpShareLostPerSecond { get; set; }

    /// <summary>The damage its explosion does to every Unit and building in reach, its own Side's too.</summary>
    [Export] public int BlastDamage { get; set; }

    /// <summary>How far from the edge of its footprint the explosion reaches, in metres.</summary>
    [Export] public float BlastRadius { get; set; }

    public CrankRecord ToRecord() => new()
    {
        WorkFactor = WorkFactor,
        HpShareLostPerSecond = HpShareLostPerSecond,
        BlastDamage = BlastDamage,
        BlastRadius = BlastRadius,
    };
}

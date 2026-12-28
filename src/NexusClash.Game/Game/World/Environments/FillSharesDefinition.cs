using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: how much of the Map a <see cref="FillDefinition"/> covers in one Match mode, in place of its own numbers, and how dense it usually is there.</summary>
[GlobalClass]
public sealed partial class FillSharesDefinition : Resource
{
    [Export(PropertyHint.Range, "0,100")] public int LightPercent { get; set; }
    [Export(PropertyHint.Range, "0,100")] public int MediumPercent { get; set; }
    [Export(PropertyHint.Range, "0,100")] public int DensePercent { get; set; }

    /// <summary>How dense it is when nobody chose.</summary>
    [Export] public FillDensity UsualDensity { get; set; } = FillDensity.Dense;

    public FillRecord ApplyTo(FillRecord fill) => fill with
    {
        Light = fill.Light with { SharePercent = LightPercent },
        Medium = fill.Medium with { SharePercent = MediumPercent },
        Dense = fill.Dense with { SharePercent = DensePercent },
        UsualDensity = UsualDensity,
    };
}

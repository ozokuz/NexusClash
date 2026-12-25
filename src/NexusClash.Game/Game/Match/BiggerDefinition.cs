using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored price and effect of making a building Bigger in a Match mode. <see cref="BiggerRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class BiggerDefinition : Resource
{
    /// <summary>What input and output are multiplied by.</summary>
    [Export] public int Times { get; set; }

    /// <summary>What it costs in Credits, the same for every building.</summary>
    [Export] public int Credits { get; set; }

    /// <summary>What it costs in Goods, as a share of what the building cost, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int CostPerMille { get; set; }

    /// <summary>How long the building is closed for it, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    public BiggerRecord ToRecord() => new() { Times = Times, Credits = Credits, CostPerMille = CostPerMille, Seconds = Seconds };
}

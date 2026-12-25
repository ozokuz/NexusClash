using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored rules for buildings that touch in a Match mode, whatever their Faction: good neighbours, smoke and trades over the fence. <see cref="NeighbourhoodRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class NeighbourhoodDefinition : Resource
{
    /// <summary>How many good neighbours a factory can have.</summary>
    [Export] public int MostGoodNeighbours { get; set; }

    /// <summary>Every how many batches one needs nothing of what the good neighbours make.</summary>
    [Export] public int FreeBatchEvery { get; set; }

    /// <summary>How much slower a building that minds smoke works beside a chimney, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,999,1")] public int SmokeSlowsPerMille { get; set; }

    /// <summary>True when two Sides whose buildings touch can trade over the fence.</summary>
    [Export] public bool TradesOverTheFence { get; set; }

    public NeighbourhoodRecord ToRecord() => new()
    {
        MostGoodNeighbours = MostGoodNeighbours,
        FreeBatchEvery = FreeBatchEvery,
        SmokeSlowsPerMille = SmokeSlowsPerMille,
        TradesOverTheFence = TradesOverTheFence,
    };
}

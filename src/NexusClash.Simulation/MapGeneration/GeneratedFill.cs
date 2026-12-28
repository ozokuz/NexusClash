using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>A way the generator kept open between the HQs of two Sides, corner of a cell by corner, from the first HQ to the second.</summary>
public sealed record FillWay(SideId From, SideId To, IReadOnlyList<Vector3> Points);

/// <summary>What covers a finished Map (<see cref="FillRecord"/>): the pieces, where they stand so close that nobody gets through, and the ways between them.</summary>
public sealed class GeneratedFill
{
    private readonly bool[] _covered;
    private readonly bool[] _closed;

    internal GeneratedFill(FillRecord fill, FillDensity density, IReadOnlyList<Vector3> pieces, bool[] covered, bool[] closed, IReadOnlyList<FillWay> ways, int coveredPerMille, int wantedPercent)
    {
        Fill = fill.Id;
        FootprintCells = fill.FootprintCells;
        Density = density;
        Pieces = pieces;
        _covered = covered;
        _closed = closed;
        Ways = ways;
        CoveredPerMille = coveredPerMille;
        WantedPercent = wantedPercent;
    }

    public DefinitionId Fill { get; }
    public FillDensity Density { get; }

    /// <summary>The width and depth of a piece, in cells.</summary>
    public int FootprintCells { get; }

    /// <summary>The middle of each piece on the ground, row by row across the Map.</summary>
    public IReadOnlyList<Vector3> Pieces { get; }

    /// <summary>The ways between neighbouring HQs, two for each pair; the first of a pair is the one more people will take.</summary>
    public IReadOnlyList<FillWay> Ways { get; }

    /// <summary>How much of the Map it covers, in thousandths. That is less than <see cref="WantedPercent"/> where the rest has to stay open.</summary>
    public int CoveredPerMille { get; }

    /// <summary>How much of the Map it should cover (<see cref="FillAmountRecord.SharePercent"/>).</summary>
    public int WantedPercent { get; }

    /// <summary>True when cell <paramref name="index"/> of the terrain lies in it, under a piece or between them.</summary>
    public bool Covers(int index) => _covered[index];

    /// <summary>True when cell <paramref name="index"/> lies in a closed part of it, which nobody walks into further than a step or two until somebody removes a piece.</summary>
    public bool IsClosed(int index) => _closed[index];
}

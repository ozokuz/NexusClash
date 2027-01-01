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
    private readonly IReadOnlyList<DefinitionId> _groups = [];
    private readonly byte[]? _groupOf;

    internal GeneratedFill(FillRecord fill, FillDensity density, IReadOnlyList<Vector3> pieces, bool[] covered, bool[] closed, IReadOnlyList<FillWay> ways, int coveredPerMille)
    {
        Fill = fill.Id;
        FootprintCells = fill.FootprintCells;
        Density = density;
        Pieces = pieces;
        _covered = covered;
        _closed = closed;
        Ways = ways;
        CoveredPerMille = coveredPerMille;
    }

    private GeneratedFill(GeneratedFill whole, IReadOnlyList<DefinitionId> groups, byte[] groupOf)
    {
        (Fill, FootprintCells, Density, Pieces, Ways, CoveredPerMille) = (whole.Fill, whole.FootprintCells, whole.Density, whole.Pieces, whole.Ways, whole.CoveredPerMille);
        (_covered, _closed, _groups, _groupOf) = (whole._covered, whole._closed, groups, groupOf);
    }

    /// <summary>The same with some of its pieces given to <paramref name="groups"/>: <paramref name="groupOf"/> has 0 for each piece that stays, or which of them it belongs to, counted from 1.</summary>
    internal GeneratedFill With(IReadOnlyList<DefinitionId> groups, byte[] groupOf) => new(this, groups, groupOf);

    public DefinitionId Fill { get; }
    public FillDensity Density { get; }

    /// <summary>The width and depth of a piece, in cells.</summary>
    public int FootprintCells { get; }

    /// <summary>The middle of each piece on the ground, row by row across the Map.</summary>
    public IReadOnlyList<Vector3> Pieces { get; }

    /// <summary>True when some of its pieces belong to other fills that stand among them (<see cref="FillGroupRecord"/>).</summary>
    public bool HasGroups => _groupOf != null;

    /// <summary>The fill piece <paramref name="piece"/> of <see cref="Pieces"/> belongs to: <see cref="Fill"/>, or one that stands among its pieces.</summary>
    public DefinitionId FillOf(int piece) => GroupOf(piece) is > 0 and int group ? _groups[group - 1] : Fill;

    /// <summary>0 for a piece of <see cref="Fill"/> itself, or the number of the group it belongs to.</summary>
    internal int GroupOf(int piece) => _groupOf?[piece] ?? 0;

    /// <summary>The ways between neighbouring HQs, two for each pair; the first of a pair is the one more people will take.</summary>
    public IReadOnlyList<FillWay> Ways { get; }

    /// <summary>How much of the Map it covers, in thousandths. That is less than asked for (<see cref="FillAmountRecord.SharePercent"/>) where the rest has to stay open.</summary>
    public int CoveredPerMille { get; }

    /// <summary>True when cell <paramref name="index"/> of the terrain lies in it, under a piece or between them.</summary>
    public bool Covers(int index) => _covered[index];

    /// <summary>True when cell <paramref name="index"/> lies in a closed part of it, which nobody walks into further than a step or two until somebody removes a piece.</summary>
    public bool IsClosed(int index) => _closed[index];
}

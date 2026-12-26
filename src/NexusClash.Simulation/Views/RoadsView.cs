using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Views;

/// <summary>A cell that a Side of the viewer's Team means to lay a road on, or to tear one up.</summary>
public readonly record struct RoadPlanView(int Cell, SideId Side, RoadCell Becomes);

/// <summary>
/// The roads a viewer knows, by cell of the Build grid as its Team last saw them, and what its Team has planned. It never changes, and the
/// match hands out the same one until there is news. Compared by what is in it.
/// </summary>
public sealed class RoadsView(int cellsX, int cellsZ, byte[] codes, ValueList<RoadPlanView> plans) : IEquatable<RoadsView>
{
    private readonly byte[] _codes = codes;

    public int CellsX { get; } = cellsX;

    public int CellsZ { get; } = cellsZ;

    /// <summary>Every cell, row by row, as <see cref="RoadCell.Code"/>.</summary>
    public ReadOnlySpan<byte> Codes => _codes;

    public ValueList<RoadPlanView> Plans { get; } = plans;

    public RoadCell At(int x, int z) => x >= 0 && z >= 0 && x < CellsX && z < CellsZ ? new RoadCell(_codes[(z * CellsX) + x]) : default;

    /// <summary>The roads with those that <paramref name="side"/> has planned over them: what a new one has to fit to.</summary>
    public byte[] WithPlansOf(SideId side)
    {
        byte[] codes = _codes.AsSpan().ToArray();
        foreach (RoadPlanView plan in Plans)
        {
            if (plan.Side == side && plan.Becomes.Kind != RoadKind.None)
            {
                codes[plan.Cell] = plan.Becomes.Code;
            }
        }

        return codes;
    }

    public bool Equals(RoadsView? other) => ReferenceEquals(this, other)
        || (other != null && CellsX == other.CellsX && CellsZ == other.CellsZ && _codes.AsSpan().SequenceEqual(other._codes) && Plans.Equals(other.Plans));

    public override bool Equals(object? obj) => Equals(obj as RoadsView);

    public override int GetHashCode() => HashCode.Combine(CellsX, CellsZ, Plans.Count);
}

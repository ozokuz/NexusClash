using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Orders;

/// <summary>Orders to clear woods and rock.</summary>
public sealed partial record MatchOrder
{
    /// <summary>The <see cref="Value"/> bit of a Clear order for painted ground, which comes with a <see cref="Stroke"/>. No Order from before there were any has it.</summary>
    public const int StrokeFlag = 1 << 29;

    /// <summary>The ground a Clear order with <see cref="StrokeFlag"/> is for; null for any other.</summary>
    public ClearStroke? Stroke { get; init; }

    /// <summary>True for a Clear order for painted ground.</summary>
    public bool HasStroke => Kind == MatchOrderKind.Clear && (Value & StrokeFlag) != 0;

    /// <summary>The ground a Clear order without a Target is for: Point is its middle, Spacing and StoppingDistance are half its width and depth, and Value is its turn, or it is its <see cref="Stroke"/>.</summary>
    public ClearArea Area => HasStroke && Stroke != null ? ClearArea.Of(Stroke)
        : new(Point, SimMath.Abs(Spacing), SimMath.Abs(StoppingDistance), (Value & ~(QueuedFlag | StrokeFlag)) % ClearArea.FullTurn);

    /// <summary><paramref name="units"/> clear every piece of a fill that their Side finds in <paramref name="area"/>.</summary>
    public static MatchOrder Clear(SideId side, IReadOnlyList<EntityId> units, ClearArea area) => area.Stroke != null
        ? new(MatchOrderKind.Clear, side, units, Value: StrokeFlag) { Stroke = area.Stroke }
        : new(MatchOrderKind.Clear, side, units, Point: area.Center, Spacing: area.HalfWidth, StoppingDistance: area.HalfDepth, Value: ((area.Turn % ClearArea.FullTurn) + ClearArea.FullTurn) % ClearArea.FullTurn);
}

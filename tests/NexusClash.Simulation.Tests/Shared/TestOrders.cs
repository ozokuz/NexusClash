using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Orders by entity id, each submitted as its Units' or building's owner and applied in the one
/// whole tick that follows; every helper returns the order's outcome.
/// </summary>
internal static class TestOrders
{
    /// <summary>The Move stopping distance the test definitions ship.</summary>
    public const float StoppingDistance = 0.5f;

    public static OrderOutcome Submit(Match match, MatchOrderKind kind, SideId side, EntityId[] units, EntityId target = default, uint tag = 0) =>
        TestMatches.Order(match, side, MatchOrder.ForUnits(kind, side, units, target), new OrderTag(tag));

    /// <summary>An order of <paramref name="kind"/> for <paramref name="units"/>, given by the first Unit's Side.</summary>
    public static OrderOutcome For(Match match, MatchOrderKind kind, EntityId[] units, EntityId target = default) =>
        Submit(match, kind, SideOf(match, units), units, target);

    public static OrderOutcome Move(Match match, SideId side, EntityId[] units, Vector3 point, MatchOrderKind kind = MatchOrderKind.Move) =>
        TestMatches.Order(match, side, MatchOrder.GroupMove(kind, side, units, point, -1f, StoppingDistance));

    /// <summary>A Move (or Attack-move) of <paramref name="units"/>, given by the first Unit's Side, <paramref name="spacing"/> apart (the rules' spacing when not positive).</summary>
    public static OrderOutcome Move(Match match, EntityId[] units, Vector3 point, MatchOrderKind kind = MatchOrderKind.Move, float spacing = -1f)
    {
        SideId side = SideOf(match, units);
        return TestMatches.Order(match, side, MatchOrder.GroupMove(kind, side, units, point, spacing, StoppingDistance));
    }

    public static OrderOutcome Queue(Match match, MatchOrderKind kind, SideId side, EntityId[] units, EntityId target = default, Vector3 point = default) =>
        TestMatches.Order(match, side, MatchOrder.ForUnits(kind, side, units, target) with
        {
            Point = point,
            StoppingDistance = StoppingDistance,
            Value = MatchOrder.QueuedFlag,
        });

    /// <summary>A queued (Shift) order of <paramref name="kind"/> for <paramref name="units"/>, given by the first Unit's Side.</summary>
    public static OrderOutcome Queue(Match match, MatchOrderKind kind, EntityId[] units, EntityId target = default, Vector3 point = default) =>
        Queue(match, kind, SideOf(match, units), units, target, point);

    public static OrderOutcome OnBuilding(Match match, MatchOrderKind kind, SideId side, EntityId building, int value = 0) =>
        TestMatches.Order(match, side, MatchOrder.ForBuilding(kind, side, building, value));

    /// <summary>An order of <paramref name="kind"/> on <paramref name="building"/>, given by its owner.</summary>
    public static OrderOutcome OnBuilding(Match match, MatchOrderKind kind, EntityId building, int value = 0) =>
        OnBuilding(match, kind, match.GetBuilding(building).Side, building, value);

    public static OrderOutcome Enqueue(Match match, SideId side, EntityId factory, DefinitionId unit) =>
        TestMatches.Order(match, side, MatchOrder.EnqueueUnit(side, factory, unit));

    /// <summary>Moves <paramref name="unit"/> to <paramref name="point"/> with a Move order and runs whole ticks until it stands there idle.</summary>
    public static void WalkTo(Match match, EntityId unit, Vector3 point, float maxSeconds = 20f)
    {
        OrderOutcome outcome = Move(match, [unit], point);
        Xunit.Assert.True(outcome.Succeeded, $"The Move to {point} was refused: {outcome.Rejection}.");
        Xunit.Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(unit), maxSeconds), $"{unit} did not reach {point}.");
    }

    private static SideId SideOf(Match match, EntityId[] units) => match.GetUnit(units[0]).Side;
}

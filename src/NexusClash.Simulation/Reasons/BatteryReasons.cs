using System.Collections.Immutable;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Reasons;

/// <summary>Flat Robots in the way of Carts, and Workers that nobody can send as they are flat or charge.</summary>
internal static class BatteryReasons
{
    /// <summary>Before anybody says that all Workers have work: most of them may not be able to.</summary>
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.NobodyComes, FlatOrCharging)];

    private static Answer? FlatOrCharging(ReasonSearch search, Question question)
    {
        (int all, int flat, int charging) = (0, 0, 0);
        foreach (UnitState unit in search.Match.Units)
        {
            if (unit.Side == search.Side && unit is { IsAlive: true, Hero: null, Gathering: not null })
            {
                all++;
                flat += unit.IsFlat ? 1 : 0;
                charging += unit.Battery is { IsCharging: true } ? 1 : 0;
            }
        }

        return (flat + charging) * 2 < all || all == 0 ? null
            : flat >= charging ? new Answer(new ReasonStep(ReasonKind.RobotsFlat, question.At) { Amount = flat, OutOf = all })
            : new Answer(new ReasonStep(ReasonKind.RobotsCharge, question.At) { Amount = charging, OutOf = all }, Weight: StandstillWeight.Passing);
    }

    /// <summary>The flat Robot <paramref name="cart"/> stands behind, when the Side sees it, and who could push it; null when none is in its way.</summary>
    public static Answer? InTheWay(ReasonSearch search, CartState cart)
    {
        if (!search.Match.TryGetUnit(cart.BehindRobot, out UnitState robot) || !(search.Match.AreAllies(search.Side, robot.Side) || search.Match.Fog.IsVisibleTo(search.Side, robot.Id)))
        {
            return null;
        }

        EntityId worker = search.NearestIdle(robot.Position, ReasonSearch.IsWorker);
        return new Answer(new ReasonStep(ReasonKind.RobotInTheWay, EntityId.None) { Place = robot.Position }, Weight: StandstillWeight.Passing)
        {
            Helps = [worker.IsNone ? null : MatchOrder.ForUnits(MatchOrderKind.PushAside, search.Side, [worker], robot.Id)],
        };
    }
}

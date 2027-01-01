using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Has Workers cut a way through a fill, only when something the Bot wants can't be got to otherwise: the enemy it marches on, one of its own buildings, or a Deposit of a Good of which it can walk to
/// none. It goes by what its Side knows, and takes the way with the least walking and clearing together. A wood that is in nobody's way stays as it is.
/// </summary>
internal sealed class WayCutter
{
    /// <summary>How long it leaves a way alone that nobody could start on, in ticks.</summary>
    private const int RestTicks = 10 * TickRate.TicksPerSecond;

    private object? _version;
    private WayToCut? _way;
    private long _restsUntil;

    /// <param name="mayGo">Which of its Workers can be sent.</param>
    /// <param name="deposits">The Goods it wants a Deposit of, by whether it needs one to gather at or to build on.</param>
    /// <param name="furthest">How far from the HQ such a Deposit may lie, in metres on foot.</param>
    /// <param name="enemies">Whom it marches on; none in a mode without fighting.</param>
    public void Tick(Match match, BuildingState hq, BotFillGround ground, IReadOnlyList<UnitState> workers, Predicate<UnitState> mayGo, Predicate<DefinitionId> deposits, float furthest,
        IReadOnlyList<BuildingState> enemies, Func<MatchOrder, bool> does)
    {
        if (match.Tick < _restsUntil)
        {
            return;
        }

        if (_version != ground.Version)
        {
            _version = ground.Version;
            float reach = match.Definitions.Units.Where(unit => unit.CanBuild).Select(unit => unit.InteractionReach).DefaultIfEmpty(1f).Min();
            _way = ClosedWay(match, hq, ground, deposits, furthest, enemies, reach);
        }

        if (_way?.Pieces.Find(piece => match.StandsFor(hq.Side, piece)) is not DepositState next)
        {
            return;
        }

        List<UnitState> free = [];
        int busy = 0;
        foreach (UnitState worker in workers)
        {
            busy += match.ClearErrandOf(worker.Id) is { WithCare: false } ? 1 : 0;
            if (worker.IsAlive && !match.HasClearErrand(worker.Id) && mayGo(worker))
            {
                free.Add(worker);
            }
        }

        // Somebody has to go on with everything else.
        int wanted = SimMath.Min(match.Definitions.BotTuning.WayCutters, SimMath.Max(1, workers.Count / 3)) - busy;
        if (wanted <= 0 || free.Count == 0)
        {
            return;
        }

        EntityId[] sent = [.. free.OrderBy(worker => BotWorld.HorizontalDistance(worker.Position, next.Position) + (worker.Gathering?.Phase == GatheringPhase.Idle ? 0f : BusyMeters)).Take(wanted).Select(worker => worker.Id)];
        if (!does(MatchOrder.ForUnits(MatchOrderKind.Clear, hq.Side, sent, next.Id)))
        {
            _restsUntil = match.Tick + RestTicks;
        }
    }

    /// <summary>How much nearer one that gathers has to be to be sent instead of one with nothing to do. No tuning.</summary>
    private const float BusyMeters = 30f;

    private static WayToCut? ClosedWay(Match match, BuildingState hq, BotFillGround ground, Predicate<DefinitionId> deposits, float furthest, IReadOnlyList<BuildingState> enemies, float reach)
    {
        bool IsClosed(Vector3 position, Vector2 footprint) => float.IsInfinity(ground.Open.ApproachMeters(position, footprint, reach));

        // One of the enemies is enough to march on.
        if (enemies.Count > 0 && enemies.All(enemy => IsClosed(enemy.Position, enemy.Footprint)) && Shortest(enemies.Select(enemy => (enemy.Position, enemy.Footprint)), float.PositiveInfinity) is { } march)
        {
            return march;
        }

        if (Shortest(match.Buildings.Where(own => own.Side == hq.Side && own.IsAlive && !own.WaitsForGround && IsClosed(own.Position, own.Footprint)).Select(own => (own.Position, own.Footprint)), float.PositiveInfinity) is { } home)
        {
            return home;
        }

        foreach (IGrouping<DefinitionId, DepositState> known in match.Deposits
            .Where(deposit => deposit.Fill == null && !deposit.IsDepleted && deposits(deposit.Good) && match.KnowsDeposit(hq.Side, deposit.Id)).GroupBy(deposit => deposit.Good))
        {
            if (known.All(deposit => IsClosed(deposit.Position, deposit.Footprint)) && Shortest(known.Select(deposit => (deposit.Position, deposit.Footprint)), match.Definitions.BotTuning.DepositWayMaxSeconds) is { } way)
            {
                return way;
            }
        }

        return null;

        WayToCut? Shortest(IEnumerable<(Vector3 Position, Vector2 Footprint)> targets, float mostSeconds)
        {
            WayToCut? best = null;
            foreach ((Vector3 position, Vector2 footprint) in targets)
            {
                if (BotWorld.HorizontalDistance(hq.Position, position) <= (float.IsInfinity(mostSeconds) ? mostSeconds : furthest) && ground.WayTo(position, footprint, reach) is { Pieces.Count: > 0 } way
                    && way.SecondsToClear <= mostSeconds && (best == null || way.Meters < best.Meters))
                {
                    best = way;
                }
            }

            return best;
        }
    }
}

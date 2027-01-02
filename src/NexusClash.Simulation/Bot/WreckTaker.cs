using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Has Workers take apart Deposits that came (<see cref="ComingDepositsRecord"/>), where that brings more than their time is worth: with the way to the HQ and back for every load. It always
/// takes them apart with care and never tears one, and calls its Workers back from where enemies fight.
/// </summary>
internal sealed class WreckTaker
{
    /// <param name="mayGo">Which of its Workers can be sent.</param>
    /// <param name="worthOf">What one piece of a Good is worth to it; 0 for one it has no use for.</param>
    /// <param name="leastPerMinute">What a Worker has to bring home in a minute, in the same worth.</param>
    /// <param name="furthest">How far from the HQ it goes, in metres on foot as <paramref name="fromHq"/> measures them.</param>
    public static void Tick(Match match, BuildingState hq, IReadOnlyList<UnitState> workers, Predicate<UnitState> mayGo, Func<DefinitionId, double> worthOf, double leastPerMinute,
        Func<DepositState, float> fromHq, float furthest, Predicate<Vector3> isDangerous, Func<MatchOrder, bool> does)
    {
        List<DepositState> wrecks = [.. match.CameFor(hq.Side)];
        List<UnitState> free = [];
        int busy = 0;
        foreach (UnitState worker in workers)
        {
            if (match.ClearErrandOf(worker.Id) is not ClearErrand errand)
            {
                if (worker.IsAlive && mayGo(worker))
                {
                    free.Add(worker);
                }
            }
            else if (errand.WithCare)
            {
                busy++;
                if (wrecks.Find(wreck => wreck.Id == errand.Target) is DepositState at && isDangerous(at.Position))
                {
                    does(MatchOrder.GroupMove(MatchOrderKind.Move, hq.Side, [worker.Id], hq.Position, -1f, hq.Footprint.X));
                }
            }
        }

        // Somebody has to go on with everything else.
        int wanted = SimMath.Min(match.Definitions.BotTuning.WreckWorkers, workers.Count / 3) - busy;
        if (wrecks.Count == 0 || wanted <= 0 || free.Count == 0)
        {
            return;
        }

        UnitRecord record = match.Definitions.GetUnit(free[0].Definition);
        DepositState? best = null;
        double most = leastPerMinute;
        foreach (DepositState wreck in wrecks)
        {
            double worth = (worthOf(match.OnceHome(hq.Side, wreck.Good)) * wreck.RemainingYield) + FoundIn(match, hq.Side, wreck, worthOf);
            if (worth <= 0d || !match.Buildings.Any(own => own.Side == hq.Side && own.IsOperational && match.TakesDeliveryOf(own, wreck.Good)) || isDangerous(wreck.Position) || BotWorld.HorizontalDistance(hq.Position, wreck.Position) > furthest)
            {
                continue;
            }

            float meters = fromHq(wreck);
            double perMinute = worth * 60d / SecondsFor(wreck, record, meters);
            if (meters <= furthest && perMinute >= most)
            {
                (best, most) = (wreck, perMinute);
            }
        }

        if (best != null)
        {
            EntityId[] sent = [.. free.OrderBy(worker => BotWorld.HorizontalSqrDistance(worker.Position, best.Position)).ThenBy(worker => worker.Id.Value).Take(wanted).Select(worker => worker.Id)];
            does(MatchOrder.ForUnits(MatchOrderKind.TakeApart, hq.Side, sent, best.Id));
        }
    }

    /// <summary>What lies inside of it at a guess: what everybody knows of such wrecks, by how often each comes.</summary>
    private static double FoundIn(Match match, SideId side, DepositState wreck, Func<DefinitionId, double> worthOf)
    {
        double worth = 0d;
        int all = 0;
        foreach (ComingKindRecord kind in match.Environment.ComingDeposits!.Kinds.Where(kind => kind.Fill == wreck.Fill!.Id))
        {
            int often = kind.Weight + kind.ForEachSide;
            all += often;
            worth += often * kind.Find.Sum(found => found.Amount * worthOf(match.OnceHome(side, found.Good)));
        }

        return worth / SimMath.Max(1, all);
    }

    /// <summary>How long one such Worker is busy until all of it is at the HQ.</summary>
    private static double SecondsFor(DepositState wreck, UnitRecord worker, float meters)
    {
        int loads = (wreck.RemainingYield + worker.Gathering!.CarryCapacity - 1) / SimMath.Max(1, worker.Gathering.CarryCapacity);
        return (wreck.Fill!.SecondsToRemove * wreck.RemainingYield / SimMath.Max(1, wreck.MaxYield)) + (loads * 2 * meters / SimMath.Max(0.5f, worker.Speed));
    }
}

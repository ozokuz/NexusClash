using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// How a Bot helps at a Map event that asks for it (ADR 0044): it says yes when it has Workers enough and what is asked for, and then sends <see cref="BotTuningRecord.HelpWorkers"/> of them. Where it goes by itself is up to <see cref="Field.FieldMind"/> (#214).
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>How many times as many Workers as it sends a Bot has to have before it promises any.</summary>
    private const int WorkersPerHelper = 3;

    /// <summary>The loads of a Good a Bot has to have before it promises some of it.</summary>
    private const int LoadsToSpare = 2;

    private static bool CanHelp(BotWorld w, EntityId mapEvent) =>
        w.Match.EventOf(mapEvent)?.Contest is IAsksForHelp { NeedsHelp: true } contest
        && w.Units.Count(unit => unit.IsAlive && unit.Gathering != null) >= w.Tuning.HelpWorkers * WorkersPerHelper
        && (contest is not ITakesDeliveries takes || GoodToBring(w, takes) != null);

    /// <summary>What the Bot has most of that <paramref name="contest"/> takes; null when it can spare none.</summary>
    private static DefinitionId? GoodToBring(BotWorld w, ITakesDeliveries contest)
    {
        DefinitionId? best = null;
        foreach (DefinitionId good in w.Match.Definitions.Goods.Select(good => good.Id))
        {
            if (contest.Wants(w.Match, good) && w.Stockpile[good] >= contest.PerTrip * LoadsToSpare && (best is not DefinitionId other || w.Stockpile[good] > w.Stockpile[other]))
            {
                best = good;
            }
        }

        return best;
    }

    /// <summary>Keeps the Bot's promises: Workers without work go first, then those who gather.</summary>
    private void SendWorkersToHelp(BotWorld w)
    {
        foreach (MapEventRun? run in new[] { w.Match.CurrentEvent, w.Match.LeftOpenEvent })
        {
            if (run?.Contest is not IAsksForHelp { NeedsHelp: true } asker || !asker.HasPromised(w.Side))
            {
                continue;
            }

            UnitState[] able = [.. _idleWorkersBuffer.Concat(_gatheringWorkersBuffer).Where(unit => unit.Gathering != null && !w.Match.HasWalkedOut(unit.Id))];
            foreach (UnitState helper in able.Take(w.Tuning.HelpWorkers - w.Units.Count(unit => unit.IsAlive && w.Match.IsAtMapEvent(unit.Id))))
            {
                if (HelpOrder(w, run, helper.Id) is MatchOrder order && w.Submit(order).Applied)
                {
                    _idleWorkersBuffer.Remove(helper);
                    _gatheringWorkersBuffer.Remove(helper);
                }
            }
        }
    }

    private static MatchOrder? HelpOrder(BotWorld w, MapEventRun run, EntityId helper) => run.Contest switch
    {
        ITakesDeliveries takes when GoodToBring(w, takes) is DefinitionId good => MatchOrder.DeliverToEvent(w.Side, [helper], run.Id, good),
        IHasSpots when w.Match.SpotForHelp(run, w.Side) is int spot => MatchOrder.AttendEvent(w.Side, [helper], run.Id, spot),
        _ => null,
    };
}

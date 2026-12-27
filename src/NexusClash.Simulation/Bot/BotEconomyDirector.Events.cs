using System.Linq;
using NexusClash.Simulation.Bot.Field;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// How a Bot helps at a Map event that asks for it (ADR 0044): it says yes when it has Workers enough and what is asked for, and then sends <see cref="BotTuningRecord.HelpWorkers"/> of them. It goes by what its Side sees of the event
/// (ADR 0047). Where it goes by itself is up to <see cref="FieldMind"/> (#214).
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>An event that needs help now, its rules, and what the Bot's Side sees of it.</summary>
    private readonly record struct Asker(EntityId Id, ContestRules Rules, FieldView View);

    /// <summary>The events that need help as far as the Bot's Side knows: they take it in their first phase only.</summary>
    private static Asker[] AskersOf(BotWorld w)
    {
        MapEventsRecord? rules = w.Match.Mode.Events;
        if (rules == null || !rules.Catalogue.Any(each => each.Contest.AsksForHelp) || FieldSight.EventsOf(w.Match, w.Side) is not MapEventsView events)
        {
            return [];
        }

        return [.. new[] { events.Current, events.LeftOpen }
            .Where(each => each?.Contest is FieldView { Phase: 0 } && rules.Get(each.Event).Contest.AsksForHelp)
            .Select(each => new Asker(each!.Id, rules.Get(each.Event).Contest, (FieldView)each.Contest!))];
    }

    private static bool CanHelp(BotWorld w, EntityId mapEvent) =>
        AskersOf(w).Any(asker => asker.Id == mapEvent && (asker.Rules.Helps.Goods.Count == 0 || GoodToBring(w, asker) != null))
        && w.Units.Count(unit => unit.IsAlive && unit.Gathering != null) >= w.Tuning.HelpWorkers * w.Tuning.WorkersPerHelper;

    /// <summary>What the Bot has most of that <paramref name="asker"/> takes; null when it can spare none.</summary>
    private static DefinitionId? GoodToBring(BotWorld w, Asker asker)
    {
        (ValueList<DefinitionId> goods, int perTrip) = asker.Rules.Helps;
        DefinitionId? best = null;
        foreach (DefinitionId good in w.Match.Definitions.Goods.Select(good => good.Id).Where(goods.Contains))
        {
            if (w.Stockpile[good] >= perTrip * w.Tuning.HelpLoadsToSpare && (best is not DefinitionId other || w.Stockpile[good] > w.Stockpile[other]))
            {
                best = good;
            }
        }

        return best;
    }

    /// <summary>Keeps the Bot's promises: Workers without work go first, then those who gather.</summary>
    private void SendWorkersToHelp(BotWorld w)
    {
        foreach (Asker asker in AskersOf(w))
        {
            if (!asker.View.Sides.Any(side => side.Side == w.Side && side.Said == FieldContest.WillHelp))
            {
                continue;
            }

            UnitState[] able = [.. _idleWorkersBuffer.Concat(_gatheringWorkersBuffer).Where(unit => unit.Gathering != null && !w.Match.HasWalkedOut(unit.Id))];
            foreach (UnitState helper in able.Take(w.Tuning.HelpWorkers - w.Units.Count(unit => unit.IsAlive && w.Match.IsAtMapEvent(unit.Id))))
            {
                if (HelpOrder(w, asker, helper.Id) is MatchOrder order && w.Submit(order).Applied)
                {
                    _idleWorkersBuffer.Remove(helper);
                    _gatheringWorkersBuffer.Remove(helper);
                }
            }
        }
    }

    private static MatchOrder? HelpOrder(BotWorld w, Asker asker, EntityId helper) =>
        asker.Rules.Helps.Goods.Count == 0 ? (SpotFor(w, asker) is int spot ? MatchOrder.AttendEvent(w.Side, [helper], asker.Id, spot) : null)
        : GoodToBring(w, asker) is DefinitionId good ? MatchOrder.DeliverToEvent(w.Side, [helper], asker.Id, good) : null;

    /// <summary>A spot that no other Team has and that isn't full, and best one where its own people are already or go.</summary>
    private static int? SpotFor(BotWorld w, Asker asker)
    {
        int? best = null;
        int most = -1;
        for (int i = 0; i < asker.View.Parts.Count; i++)
        {
            FieldPart part = asker.View.Parts[i];
            int own = w.Units.Count(unit => unit.IsAlive && w.Match.PostOf(unit.Id) is { } post && post.Event == asker.Id && post.Spot == i);
            int there = SimMath.Max(own, part.Count);
            if (part.Most > 0 && there < part.Most && there > most && (part.Side is not SideId side || w.Match.TeamOf(side) == w.Match.TeamOf(w.Side)))
            {
                (best, most) = (i, there);
            }
        }

        return best;
    }
}

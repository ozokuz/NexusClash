using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.World.MapEvents;

namespace NexusClash.Player;

/// <summary>Map events from the local player: a right-click on what stands at one, or a button on its card, sends every selected Worker there.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click at <paramref name="point"/> of <paramref name="place"/> does; empty without a selected Worker or anything to do there.</summary>
    public string EventHintFor(EventPlace place, Vector3 point)
    {
        if (ActiveMatch is not { HasMatchEnded: false } match || place.WorkAt(point) is not EventWork work || SelectedFor(work, match).Count is not (> 0 and int workers))
        {
            return string.Empty;
        }

        return $"Right-click to have {(workers == 1 ? "it" : $"all {workers}")} {NameOf(work, match)}";
    }

    /// <summary>Sends the selected Workers to do <paramref name="work"/> at the open event, or says why not.</summary>
    public void DoAtEvent(EventWork work)
    {
        if (ActiveMatch is not MatchController match || match.LastView is not { Events: MapEventsView events } view || SiteOf(work, view, events) is not (EntityId site, IReadOnlyList<int> grounds))
        {
            return;
        }

        if (RefusalToGiveOrders() is string refusal)
        {
            match.ReportRefusal(refusal);
            return;
        }

        EntityId[] workers = [.. SelectedFor(work, match).Select(unit => unit.Id)];
        if (workers.Length == 0)
        {
            match.ReportRefusal(work is AttendWork { TakesFighters: true } ? "Select the Units to send first" : "Select the Workers to send first");
            return;
        }

        SetRetrainJob(null);
        if (work is FeedWork feed)
        {
            SendToFeed(match, feed, site);
            return;
        }

        MatchOrder order = work switch
        {
            BringWork bring => MatchOrder.DeliverToEvent(LocalSide, workers, site, bring.Good),
            FetchWork fetch => MatchOrder.FetchFromEvent(LocalSide, workers, site, fetch.Spot),
            AttendWork attend => MatchOrder.AttendEvent(LocalSide, workers, site, attend.Spot),
            _ => throw new ArgumentException($"No Order for {work}.", nameof(work)),
        };
        if (grounds.Count > 0)
        {
            int place = work is AttendWork { Spot: int spot } && spot < grounds.Count ? spot : 0;
            PingOrder(order.Kind, null, events.Grounds[grounds[place]].Position.ToGodot());
        }

        SubmitForEvent(match, order);
    }

    /// <summary>Where <paramref name="work"/> is done, and the places it has: at a neutral people, at an event left open for what is brought there, or at the open one. Null when that is over.</summary>
    private static (EntityId Site, IReadOnlyList<int> Grounds)? SiteOf(EventWork work, MatchView view, MapEventsView events)
    {
        if (view.Peoples.FirstOrDefault(each => each.Id == work.At) is PeopleView people)
        {
            return (people.Id, [people.Ground]);
        }

        MapEventView? site = events.LeftOpen?.Id == work.At ? events.LeftOpen : events.Current;
        return site is { IsOpen: true } ? (site.Id, site.Grounds) : null;
    }

    /// <summary>What a right-click on <paramref name="unit"/>, a beast of the open event, does; empty for any other Unit.</summary>
    public string BeastHintFor(Unit unit) => ActiveMatch is { HasMatchEnded: false } match && SelectedWorkers(match).Count > 0 && BeastFeeding.WorkFor(match, unit.Id) != null
        ? "Right-click to feed it, so that it follows you home" : string.Empty;

    /// <summary>Takes a right-click on <paramref name="unit"/> as an Order to feed it, when it is a beast of the open event.</summary>
    private bool TryRightClickBeast(Unit unit)
    {
        if (RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || SelectedWorkers(match).Count == 0 || BeastFeeding.WorkFor(match, unit.Id) is not FeedWork work)
        {
            return false;
        }

        DoAtEvent(work);
        return true;
    }

    private void SendToFeed(MatchController match, FeedWork work, EntityId mapEvent)
    {
        (EntityId Worker, int Spot)[] plan = [.. BeastFeeding.Plan(match, work, [.. SelectedWorkers(match).Select(unit => (unit.Id, unit.GlobalPosition))])];
        if (plan.Length == 0)
        {
            match.ReportRefusal("No beast would follow what you have");
        }

        foreach (IGrouping<int, (EntityId Worker, int Spot)> beast in plan.GroupBy(each => each.Spot))
        {
            SubmitForEvent(match, MatchOrder.AttendEvent(LocalSide, [.. beast.Select(each => each.Worker)], mapEvent, beast.Key));
        }
    }

    /// <summary>Buys one of the Claims a Map event left for sale.</summary>
    public void BuySpareClaim() => OrderForEvent(MatchOrder.BuyClaim(LocalSide));

    /// <summary>Offers <paramref name="price"/> at the open event.</summary>
    public void BidAtEvent(Credits price)
    {
        if (ActiveMatch?.LastView?.Events?.Current is { IsOpen: true } current)
        {
            OrderForEvent(MatchOrder.BidAtEvent(LocalSide, current.Id, price));
        }
    }

    /// <summary>Takes away the player's sell line on <paramref name="good"/>, which nobody may sell now.</summary>
    public void StopSelling(DefinitionId good) => OrderForEvent(MatchOrder.ClearSellLine(LocalSide, good));

    private void OrderForEvent(MatchOrder order)
    {
        if (ActiveMatch is not MatchController match)
        {
            return;
        }

        if (RefusalToGiveOrders() is string refusal)
        {
            match.ReportRefusal(refusal);
            return;
        }

        SubmitForEvent(match, order);
    }

    private static void SubmitForEvent(MatchController match, MatchOrder order) => match.Submit(order, outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));

    private static string NameOf(EventWork work, MatchController match) => work switch
    {
        BringWork bring => $"bring {match.Config.Goods.GetDisplayName(bring.Good)}",
        AttendWork attend => attend.Does,
        FetchWork fetch => $"carry out {match.Config.Goods.GetDisplayName(fetch.Good)}",
        FeedWork => "feed the beasts",
        _ => string.Empty,
    };

    /// <summary>Takes a right-click at <paramref name="point"/> of <paramref name="place"/> as an Order to do what there is to do; false when nothing is or nobody selected can, so the click means the ground.</summary>
    private bool TryRightClickEvent(EventPlace place, Vector3 point)
    {
        if (RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || place.WorkAt(point) is not EventWork work || SelectedFor(work, match).Count == 0)
        {
            return false;
        }

        DoAtEvent(work);
        return true;
    }

    /// <summary>Those of the selected who can do <paramref name="work"/>.</summary>
    private List<Unit> SelectedFor(EventWork work, MatchController match) => work is not AttendWork { TakesFighters: true } ? SelectedWorkers(match) : match.Definitions is not MatchDefinitions definitions ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown && definitions.GetUnit(shown.Definition) is var record && (record.Gathering != null || record.Weapon != null))];

    private List<Unit> SelectedWorkers(MatchController match) => match.Definitions is not MatchDefinitions definitions ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView { Detail.Hero: null } shown && definitions.GetUnit(shown.Definition).Gathering != null)];
}

using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Map events as a viewer knows them.</summary>
public static partial class Observer
{
    /// <summary>
    /// The deck without its order, the grounds, and the event itself for whoever has heard of it: its clock and how it stands, through the Fog of war. Who is around it is left to the Fog. This is the only place where a
    /// coming event could leave the Host before its Rumour, or the Event seed before the end.
    /// </summary>
    private static MapEventsView? MapEventsOf(Match match, SideId? seat)
    {
        if (match.Mode.Events is not MapEventsRecord rules)
        {
            return null;
        }

        MapEventView? current = match.CurrentEvent is MapEventRun run && match.SeatKnowsEvent(seat)
            ? new MapEventView(run.Id, run.Event, [.. run.Grounds], SecondsUntil(match, run.Contest == null ? run.CallAt : run.CloseAt), run.Contest?.View(match, seat))
            : null;
        return new MapEventsView(
            [.. rules.Catalogue.Select(each => each.Id).Where(match.IsExpected)],
            [.. match.GroundsForEvents.Select(ground => new EventGroundView(ground.Position, (int)(ground.Size.X / Buildings.BuildGrid.CellSize), (int)(ground.Size.Y / Buildings.BuildGrid.CellSize)))],
            [.. match.PlayedEvents],
            current,
            match.LastEvent)
        {
            LeftOpen = match.LeftOpenEvent is MapEventRun left ? new MapEventView(left.Id, left.Event, [.. left.Grounds], 0f, left.Contest!.View(match, seat)) : null,
            Ramp = match.ClosedRamp,
            EventSeed = match.Outcome.IsOver ? match.Settings.EventSeed : null,
            SpareClaims = match.SpareClaims.Count,
            SpareClaimPrice = match.SpareClaims.Price,
            Story = StoryOf(match, seat),
            Open = match.LongEvents is not LongEventState open ? null : new OpenCountryView(
                [.. open.Rings.Select(ring => new RingView(ring.Center, ring.Radius, ring.IsArena, ring.Until == 0 ? 0f : SecondsUntil(match, ring.Until)))],
                [.. open.Renown],
                [.. open.Carts.Where(carts => seat is SideId player && match.Control.MayOrder(player, carts.Side)).Select(carts => new EventCartsView(carts.Side, carts.Event, carts.Good, carts.Count))])
            {
                WinsIn = match.RenownRule == null ? [] : [.. MatchFormats.Sides(match.Settings.Format).Select(match.RenownWinsIn)],
                NobodyComesFor = match.NobodyComes ? SecondsUntil(match, open.NobodyComesUntil) : 0f,
            },
        };
    }

    /// <summary>The chain that has begun. What only it knows, such as whether an heir is one, isn't in here.</summary>
    private static StoryView? StoryOf(Match match, SideId? seat)
    {
        if (match.Story is not Story story || match.StoryOfMatch is not StoryRules chain)
        {
            return null;
        }

        StoryView view = new(chain.Id, story.Step, [chain.First, .. chain.Later.Distinct()], [.. story.Notes], story.Owner, story.Seen.Unit, story.Seen.Hungry);
        System.Collections.Generic.IReadOnlyList<SideId> sides = MatchFormats.Sides(match.Settings.Format);
        return story is CompanyStory company ? view with
        {
            Sides = [.. sides.Select(side => new StorySideView(Hired: company.Hands.Count(hand => hand.Side == side), Rent: company.RentOf(side)))],
            Plots = [.. company.Plots.Select(plot => new StoryPlotView(plot.Land, plot.Center, plot.Holder, company.PlotCells))],
        }
        : story is not HeirStory heir ? view : view with
        {
            Sides = [.. sides.Select(side => new StorySideView(heir.TitlesOf(side), heir.TaxPaidBy(side), heir.TaxGotBy(side)))],
            HasCrowns = heir.HasCrowns,
            Foreseen = heir.Owner is SideId host && seat is SideId player && match.Control.MayOrder(player, host) ? heir.Foreseen : null,
        };
    }

    /// <summary>What <paramref name="unit"/> does at a Map event; null for nothing.</summary>
    private static UnitActivity? EventActivityOf(Match match, UnitState unit)
    {
        if (match.DeliveryOf(unit.Id) is DeliveryErrand delivery)
        {
            return new UnitActivity(UnitActivityKind.DeliveringToEvent, null, delivery.Good);
        }

        if (match.EnvoyErrandOf(unit.Id) is Peoples.EnvoyErrand envoy)
        {
            return new UnitActivity(UnitActivityKind.MovingAsEnvoy, null, envoy.Good);
        }

        if (match.HostOf(unit.Id) != null)
        {
            return new UnitActivity(UnitActivityKind.StayingAsEnvoy);
        }

        if (match.FetchOf(unit.Id) is FetchErrand fetch)
        {
            return new UnitActivity(UnitActivityKind.MovingToEvent, null, fetch.Load?.Good);
        }

        return match.PostOf(unit.Id) is EventPost post ? new UnitActivity(post.IsThere ? UnitActivityKind.AttendingEvent : UnitActivityKind.MovingToEvent) : null;
    }
}

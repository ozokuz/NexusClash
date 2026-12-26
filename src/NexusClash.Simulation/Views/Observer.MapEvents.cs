using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;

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
            [.. rules.Catalogue.Select(each => each.Id).Where(id => match.EventDeck.Any(card => card.Id == id))],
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
        };
    }
}

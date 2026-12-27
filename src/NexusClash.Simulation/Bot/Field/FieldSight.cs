using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>What a Side knows of Glades, Map events and neutral peoples now: the same parts a player's screen is drawn from, and nothing else of the match.</summary>
internal sealed record FieldSight(GladesView? Glades, MapEventsView? Events, ValueList<PeopleView> Peoples)
{
    public static FieldSight Of(Match match, SideId side) => Observer.LookAround(match, side);

    /// <summary>The Map events alone; null in a match without any.</summary>
    public static MapEventsView? EventsOf(Match match, SideId side) => Observer.LookAtEvents(match, side);
}

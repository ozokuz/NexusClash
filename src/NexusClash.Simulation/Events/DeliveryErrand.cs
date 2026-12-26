using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>
/// A Worker that brings <paramref name="Good"/> to Map event <paramref name="Event"/>, trip after trip: it fetches a load at <paramref name="Source"/>, a building of its Side, and carries it to the ground. It ends with the Order,
/// and a <paramref name="Load"/> that didn't get there is back in the Stockpile.
/// </summary>
internal readonly record struct DeliveryErrand(EntityId Unit, SideId Side, DefinitionId Good, EntityId Source, int Load, EntityId Event) : IEventErrand
{
    public static DeliveryErrand Walk(IStateWalker walker, DeliveryErrand errand)
    {
        int unit = errand.Unit.Value;
        int side = (int)errand.Side;
        DefinitionId good = errand.Good;
        int source = errand.Source.Value;
        int load = errand.Load;
        EntityId mapEvent = errand.Event;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref good);
        walker.Walk(ref source);
        walker.Walk(ref load);
        walker.Walk(ref mapEvent);
        return new DeliveryErrand(new EntityId(unit), (SideId)side, good, new EntityId(source), load, mapEvent);
    }
}

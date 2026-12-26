using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>
/// A Worker that was sent to spot <paramref name="Spot"/> of the open Map event and stays there, until it gets another Order, the spot is no longer open to it or the event closes.
/// </summary>
/// <param name="Place">Where it walks to: a spot may move.</param>
/// <param name="IsThere">True while it stands at the spot.</param>
/// <param name="Event">Which event: one that is over may go on beside the open one. Only a match with open country walks it.</param>
internal readonly record struct EventPost(EntityId Unit, SideId Side, int Spot, Vector3 Place, bool IsThere, EntityId Event) : IEventErrand
{
    public static EventPost Walk(IStateWalker walker, EventPost post, EntityId? open)
    {
        EntityId unit = post.Unit;
        SideId side = post.Side;
        int spot = post.Spot;
        Vector3 place = post.Place;
        bool isThere = post.IsThere;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref spot);
        walker.Walk(ref place);
        walker.Walk(ref isThere);
        EntityId mapEvent = post.Event;
        if (open is EntityId only)
        {
            mapEvent = only;
        }
        else
        {
            walker.Walk(ref mapEvent);
        }

        return new EventPost(unit, side, spot, place, isThere, mapEvent);
    }
}

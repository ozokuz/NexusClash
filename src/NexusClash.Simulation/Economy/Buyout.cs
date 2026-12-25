using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A Side that was bought out, which everybody knows for the rest of the match.</summary>
/// <param name="Tick">When its Final Call ran out.</param>
/// <param name="Side">The Side that was bought.</param>
/// <param name="Buyer">The Side that bought it. That one may have been bought later itself.</param>
public readonly record struct Buyout(long Tick, SideId Side, SideId Buyer)
{
    internal static Buyout Walk(IStateWalker walker, Buyout buyout)
    {
        long tick = buyout.Tick;
        int side = (int)buyout.Side;
        int buyer = (int)buyout.Buyer;
        walker.Walk(ref tick);
        walker.Walk(ref side);
        walker.Walk(ref buyer);
        return new Buyout(tick, (SideId)side, (SideId)buyer);
    }
}

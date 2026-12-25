using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A Final Call that is running, which everybody knows.</summary>
/// <param name="Side">The Side about to be bought.</param>
/// <param name="Buyer">The Side that gets it.</param>
/// <param name="EndsAt">The first tick in which it is too late to stop.</param>
public readonly record struct FinalCall(SideId Side, SideId Buyer, long EndsAt)
{
    internal static FinalCall Walk(IStateWalker walker, FinalCall call)
    {
        int side = (int)call.Side;
        int buyer = (int)call.Buyer;
        long endsAt = call.EndsAt;
        walker.Walk(ref side);
        walker.Walk(ref buyer);
        walker.Walk(ref endsAt);
        return new FinalCall((SideId)side, (SideId)buyer, endsAt);
    }
}

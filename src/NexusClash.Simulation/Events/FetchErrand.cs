using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Events;

/// <summary>
/// A Worker that carries things home from spot <paramref name="Spot"/> of a Map event, at the ground <paramref name="At"/>, trip after trip. With a <paramref name="Load"/> it is on its way to <paramref name="Home"/>, a building
/// of its Side, and goes on even once the event is over.
/// </summary>
internal readonly record struct FetchErrand(EntityId Unit, SideId Side, int Spot, NavFootprint At, GoodAmount? Load, EntityId Home) : IEventErrand
{
    public static FetchErrand Walk(IStateWalker walker, FetchErrand errand)
    {
        EntityId unit = errand.Unit;
        SideId side = errand.Side;
        int spot = errand.Spot;
        Vector3 center = errand.At.Center;
        Vector2 size = errand.At.Size;
        DefinitionId? good = errand.Load?.Good;
        int amount = errand.Load?.Amount ?? 0;
        EntityId home = errand.Home;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref spot);
        walker.Walk(ref center);
        walker.Walk(ref size.X);
        walker.Walk(ref size.Y);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref home);
        return new FetchErrand(unit, side, spot, new NavFootprint(center, size), good is DefinitionId loaded ? new GoodAmount(loaded, amount) : null, home);
    }
}

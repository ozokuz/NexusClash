using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Statecraft;

/// <summary>A Cart that somebody took and that isn't home yet: who it belonged to knows where it is until then.</summary>
internal readonly record struct TakenCart(EntityId Cart, SideId From)
{
    public static TakenCart Walked(IStateWalker walker, TakenCart taken)
    {
        EntityId cart = CartState.WalkId(walker, taken.Cart);
        int from = (int)taken.From;
        walker.Walk(ref from);
        return new TakenCart(cart, (SideId)from);
    }
}

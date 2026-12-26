using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Carts;

/// <summary>A beast in the shafts of <paramref name="Cart"/> for good, which pulls <paramref name="LoadPerMille"/> thousandths of a load.</summary>
internal readonly record struct CartBeast(EntityId Cart, int LoadPerMille)
{
    public static CartBeast Walk(IStateWalker walker, CartBeast beast)
    {
        int cart = beast.Cart.Value;
        int load = beast.LoadPerMille;
        walker.Walk(ref cart);
        walker.Walk(ref load);
        return new CartBeast(new EntityId(cart), load);
    }
}

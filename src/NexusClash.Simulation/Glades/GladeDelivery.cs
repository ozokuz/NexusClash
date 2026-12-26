using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary><paramref name="Goods"/> that somebody brings to the HQ of <paramref name="Side"/> every <paramref name="EveryTicks"/>, next in tick <paramref name="NextAt"/>, <paramref name="Left"/> times more; <see cref="ForEver"/> without an end.</summary>
internal readonly record struct GladeDelivery(SideId Side, GoodAmount Goods, long EveryTicks, long NextAt, int Left)
{
    public const int ForEver = -1;

    public static GladeDelivery Walk(IStateWalker walker, GladeDelivery delivery)
    {
        int side = (int)delivery.Side;
        DefinitionId good = delivery.Goods.Good;
        int amount = delivery.Goods.Amount;
        long every = delivery.EveryTicks;
        long next = delivery.NextAt;
        int left = delivery.Left;
        walker.Walk(ref side);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref every);
        walker.Walk(ref next);
        walker.Walk(ref left);
        return new GladeDelivery((SideId)side, new GoodAmount(good, amount), every, next, left);
    }
}

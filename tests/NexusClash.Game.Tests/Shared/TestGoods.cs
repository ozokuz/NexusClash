using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;

namespace NexusClash.Tests.Shared;

/// <summary>Stages a Side's Goods for a test through the match's logistics, side-wide.</summary>
internal static class TestGoods
{
    public static void AddGoods(this MatchController match, SideId side, GoodType good, int amount)
    {
        match.Goods.Deposit(side, GoodsContext.SideWide, good, amount);
    }

    public static void SetGoods(this MatchController match, SideId side, GoodAmounts amounts)
    {
        match.OverwriteGoods(side, amounts);
    }

    public static bool TrySpendGoods(this MatchController match, SideId side, GoodAmounts cost)
    {
        return match.Goods.TryCharge(side, GoodsContext.SideWide, cost);
    }
}

using NexusClash.Simulation.Definitions;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Stages a Side's Goods for a test through the match's logistics, side-wide, then takes a fresh
/// view so the HUD (which reads the local viewer's MatchView) shows them at once.
/// </summary>
internal static class TestGoods
{
    public static void AddGoods(this MatchController match, SideId side, DefinitionId good, int amount)
    {
        match.Goods.Deposit(side, GoodsContext.SideWide, good, amount);
        match.RefreshViewBetweenTicks();
    }

    public static void SetGoods(this MatchController match, SideId side, GoodAmounts amounts)
    {
        MatchStaging.SetGoods(match, side, amounts);
        match.RefreshViewBetweenTicks();
    }

    public static bool TrySpendGoods(this MatchController match, SideId side, GoodAmounts cost)
    {
        bool charged = match.Goods.TryCharge(side, GoodsContext.SideWide, cost);
        match.RefreshViewBetweenTicks();
        return charged;
    }
}

using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>Which Goods a Faction uses: what it opens with, pays, makes or fires.</summary>
public sealed class GoodsUsedTests
{
    private static MatchDefinitions Definitions => TestFactions.WithSettlers(ShippedDefinitions.Create());

    [Fact]
    public void TheClankersUseEveryShippedGood()
    {
        Assert.Equal(
            [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Metal, ShippedGoods.Ammo],
            Definitions.GoodsUsedBy(Definitions.GetFaction(TestFactions.Clankers)));
    }

    [Fact]
    public void AFactionThatNeverNeedsCrystalDoesNotUseIt()
    {
        Assert.Equal(
            [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Metal, ShippedGoods.Ammo],
            Definitions.GoodsUsedBy(Definitions.GetFaction(TestFactions.Settlers)));
    }
}

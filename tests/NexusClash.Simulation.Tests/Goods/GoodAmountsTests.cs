using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>Amounts of Goods by definition id compare, sum and answer by what they hold, not by how they were listed.</summary>
public sealed class GoodAmountsTests
{
    private static readonly DefinitionId _alloy = new("alloy");

    [Fact]
    public void TheOrderGoodsAreListedInDoesNotMatter()
    {
        GoodAmounts oneWay = [new GoodAmount(ShippedGoods.Wood, 3), new GoodAmount(_alloy, 4)];
        GoodAmounts theOther = [new GoodAmount(_alloy, 4), new GoodAmount(ShippedGoods.Wood, 3)];

        Assert.Equal(oneWay, theOther);
        Assert.True(oneWay == theOther);
        Assert.Equal(oneWay.GetHashCode(), theOther.GetHashCode());
        Assert.NotEqual(oneWay, [new GoodAmount(_alloy, 4)]);
        Assert.NotEqual(oneWay, [new GoodAmount(_alloy, 3), new GoodAmount(ShippedGoods.Wood, 4)]);
    }

    [Fact]
    public void AGoodListedTwiceIsSummedAndAZeroIsLeftOut()
    {
        GoodAmounts amounts = [new GoodAmount(_alloy, 4), new GoodAmount(ShippedGoods.Wood, 0), new GoodAmount(_alloy, 2)];

        Assert.Equal(6, amounts[_alloy]);
        Assert.Equal(0, amounts[ShippedGoods.Wood]);
        Assert.Equal([new GoodAmount(_alloy, 6)], amounts);
    }

    [Fact]
    public void NoAmountsAreEmptyAndEqualTheDefault()
    {
        GoodAmounts none = [];

        Assert.True(none.IsEmpty);
        Assert.Equal(default, none);
        Assert.Equal(0, none[_alloy]);
    }

    [Fact]
    public void AmountsCoverACostOnlyWithEnoughOfEveryGoodInIt()
    {
        GoodAmounts held = [new GoodAmount(ShippedGoods.Wood, 5), new GoodAmount(_alloy, 5)];

        Assert.True(held.Covers([new GoodAmount(_alloy, 5)]));
        Assert.True(held.Covers(default));
        Assert.False(held.Covers([new GoodAmount(_alloy, 6)]));
        Assert.False(held.Covers([new GoodAmount(_alloy, 1), new GoodAmount(ShippedGoods.Ore, 1)]));
    }
}

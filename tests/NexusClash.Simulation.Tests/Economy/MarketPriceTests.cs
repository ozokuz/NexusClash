using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>A Good's price follows its Shelf, and each piece traded moves it.</summary>
public sealed class MarketPriceTests
{
    private static readonly GoodRecord _wood = new() { Id = ShippedGoods.Wood, Price = 10, NormalShelf = 40 };

    [Theory]
    [InlineData(40, 10)]
    [InlineData(10, 20)]
    [InlineData(160, 5)]
    public void APriceDoublesAtAQuarterOfTheNormalShelfAndHalvesAtFourTimesIt(int shelf, int price) =>
        Assert.Equal(Credits.Of(price), MarketPrices.PriceAt(_wood, shelf));

    [Fact]
    public void ATradeInOneGoCostsWhatItsPiecesDo()
    {
        Credits bought = default;
        Credits sold = default;
        for (int i = 0; i < 10; i++)
        {
            bought += MarketPrices.CostOf(_wood, 40 - i, 1);
            sold += MarketPrices.EarnedBy(_wood, 40 + i, 1, feePerMille: 50);
        }

        Assert.Equal(bought, MarketPrices.CostOf(_wood, 40, 10));
        Assert.Equal(sold, MarketPrices.EarnedBy(_wood, 40, 10, feePerMille: 50));
        Assert.True(bought > Credits.Of(100) && sold < Credits.Of(95), "Buying many raises the price, selling many lowers it.");
    }
}

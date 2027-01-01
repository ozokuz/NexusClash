using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>A Good's price follows its Shelf, and each piece traded moves it.</summary>
public sealed class MarketPriceTests
{
    private static readonly GoodRecord _wood = new() { Id = ShippedGoods.Wood, Price = 10, NormalShelf = 40 };

    /// <summary>The Exchange of a world begins with fewer of what nobody finds there and more of what lies about, and its Shelves drift back to what they are elsewhere.</summary>
    [Fact]
    public void AWorldBeginsWithPricesOfItsOwnWhichDriftBack()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        DefinitionId mode = shipped.Modes.Single(each => each.Economy != null).Id;
        EnvironmentRecord world = shipped.EnvironmentOrDefault(TestColonies.LongFrost).PlayedIn(mode);
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 1) { Mode = mode, Environment = world.Id, FogOfWar = false }, shipped, TestMaps.Pathfinder(MapTerrain.CreateFlat(64, 64)));
        Market market = match.Market!;
        (GoodRecord Good, Credits Price, int Shelf)[] opening = [.. world.OpeningShelves.Select(shelf => (shipped.GetGood(shelf.Good), market.PriceOf(shelf.Good), market.ShelfOf(shelf.Good)))];
        Assert.Contains(opening, begins => begins.Shelf < begins.Good.NormalShelf && begins.Price > Credits.Of(begins.Good.Price));
        Assert.Contains(opening, begins => begins.Shelf > begins.Good.NormalShelf && begins.Price < Credits.Of(begins.Good.Price));

        for (int i = 0; i < 5; i++)
        {
            TestEconomy.RunToSettlement(match);
        }

        Assert.All(opening, begins => Assert.True(System.Math.Abs(market.ShelfOf(begins.Good.Id) - begins.Good.NormalShelf) < System.Math.Abs(begins.Shelf - begins.Good.NormalShelf), $"{begins.Good.Id} stayed."));
    }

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

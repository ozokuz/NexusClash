using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What of the shared catalogue a match with a Market has: Goods and buildings that no Faction brings by itself.</summary>
public sealed class SharedCatalogueTests
{
    private static readonly DefinitionId _coal = new("coal");
    private static readonly DefinitionId _water = new("water");
    private static readonly DefinitionId _glass = new("glass");
    private static readonly DefinitionId _coalStation = new("coal_station");
    private static readonly DefinitionId _waterStation = new("water_station");
    private static readonly DefinitionId[] _raw = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];
    private static readonly DefinitionId[] _clankers = [TestFactions.Clankers];

    /// <summary>The shipped catalogue with a mode that trades Coal and Glass but not Water, and offers the Stations of Coal and Water to all.</summary>
    private static MatchDefinitions Catalogue()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        return shipped.With(
            goods: [.. shipped.Goods.Select(good =>
                good.Id == _coal || good.Id == _glass ? good with { Price = 8, NormalShelf = 40 }
                : good.Id == _water ? good with { Price = 0, NormalShelf = 0 }
                : good)],
            modes: [TestMatches.ShortCombat, TestEconomy.Mode with { SharedBuildings = [_coalStation, _waterStation] }]);
    }

    [Fact]
    public void AGoodThatCanBeTradedIsInTheMatchThoughNobodyMakesIt()
    {
        MatchDefinitions held = Catalogue().ReachableBy(_clankers, _raw, TestEconomy.Mode.Id);
        GatheringRecord gathering = held.GetUnit(TestMatches.Worker).Gathering!;

        Assert.Contains(held.Goods, good => good.Id == _glass);
        Assert.True(gathering.Gathers(_coal));
        Assert.DoesNotContain(held.Goods, good => good.Id == _water);
        Assert.False(gathering.Gathers(_water));
    }

    [Fact]
    public void AModeWithoutAMarketDropsTheGoodsNobodyUses() =>
        Assert.DoesNotContain(Catalogue().ReachableBy(_clankers, _raw).Goods, good => good.Id == _coal || good.Id == _glass);

    [Fact]
    public void EveryFactionMayPlaceTheModesStationsWhoseDepositsTheMapHas()
    {
        DefinitionId[] both = [TestFactions.Clankers, ShippedElarans.Id];

        MatchDefinitions withCoal = Catalogue().ReachableBy(both, [.. _raw, _coal], TestEconomy.Mode.Id);

        Assert.All(withCoal.Factions, faction => Assert.True(faction.CanPlace(_coalStation)));
        Assert.All(withCoal.Factions, faction => Assert.False(faction.CanPlace(_waterStation)));
        Assert.All(Catalogue().ReachableBy(both, _raw, TestEconomy.Mode.Id).Factions, faction => Assert.False(faction.CanPlace(_coalStation)));
        Assert.All(Catalogue().ReachableBy(both, [.. _raw, _coal]).Factions, faction => Assert.False(faction.CanPlace(_coalStation)));
    }

    [Fact]
    public void AModeCannotOfferABuildingThatDoesNotExist() =>
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(modes: [TestEconomy.Mode with { SharedBuildings = [new DefinitionId("nothing")] }]));

    /// <summary>Also for the shared recipes to come: whoever buys the inputs, makes something and sells it, earns by it at normal prices.</summary>
    [Fact]
    public void EveryShippedRecipeOfTradedGoodsEarnsMoreThanItUsesAfterTheFee()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        FactoryRecipeRecord[] traded = [.. shipped.Recipes.Where(recipe => recipe.Outputs.Concat(recipe.Inputs).All(amount => shipped.GetGood(amount.Good).IsOnMarket))];

        Assert.NotEmpty(traded);
        foreach (EconomyRecord economy in shipped.Modes.Select(mode => mode.Economy).OfType<EconomyRecord>())
        {
            Assert.All(traded, recipe => Assert.True(
                Worth(recipe.Outputs) * (1000 - economy.SaleFeePerMille) > Worth(recipe.Inputs) * 1000, $"{recipe.Id} loses Credits."));
        }

        long Worth(GoodAmounts amounts) => amounts.Sum(amount => (long)shipped.GetGood(amount.Good).Price * amount.Amount);
    }
}

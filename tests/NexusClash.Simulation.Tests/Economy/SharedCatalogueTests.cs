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
    private static readonly DefinitionId _shortEconomy = new("short_economy");
    private static readonly DefinitionId _smelter = new("smelter");
    private static readonly DefinitionId _sawmill = new("sawmill");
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
            modes: [TestMatches.ShortCombat, TestEconomy.Mode with { Buildings = [_coalStation, _waterStation] }]);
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

        // As the match itself plays them, which gives every Faction the mode's buildings again.
        MatchDefinitions withCoal = Catalogue().ReachableBy(both, [.. _raw, _coal], TestEconomy.Mode.Id);
        withCoal = withCoal.PlayedIn(withCoal.ModeOrDefault(TestEconomy.Mode.Id));

        Assert.True(withCoal.GetBuilding(_coalStation).NeedsClaim);
        Assert.All(withCoal.Factions, faction => Assert.True(faction.CanPlace(_coalStation)));
        Assert.All(withCoal.Factions, faction => Assert.False(faction.CanPlace(_waterStation)));
        Assert.All(Catalogue().ReachableBy(both, _raw, TestEconomy.Mode.Id).Factions, faction => Assert.False(faction.CanPlace(_coalStation)));
        Assert.All(Catalogue().ReachableBy(both, [.. _raw, _coal]).Factions, faction => Assert.False(faction.CanPlace(_coalStation)));
    }

    /// <summary>
    /// Paste Vats need Salt and Ice, which this Map has none of. They are offered while both can be bought, and not once the Market
    /// doesn't trade Ice: nobody can plan on what a Trader might bring.
    /// </summary>
    [Fact]
    public void AFactoryIsOfferedWhileEachInputCanBeGatheredMadeOrBought()
    {
        DefinitionId vats = new("paste_vats");
        DefinitionId ice = new("ice");
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord forest = shipped.EnvironmentOrDefault(new("forest_world"));
        MatchDefinitions withoutIce = shipped.With(goods: [.. shipped.Goods.Select(good => good.Id == ice ? good with { Price = 0, NormalShelf = 0 } : good)]);

        MatchDefinitions bought = shipped.ReachableBy(_clankers, _raw, _shortEconomy, forest);
        MatchDefinitions unavailable = withoutIce.ReachableBy(_clankers, _raw, _shortEconomy, forest);
        MatchDefinitions gathered = withoutIce.ReachableBy(_clankers, [.. _raw, ice], _shortEconomy, forest);

        Assert.True(bought.Factions[0].CanPlace(vats));
        Assert.False(unavailable.Factions[0].CanPlace(vats));
        Assert.DoesNotContain(unavailable.Goods, good => good.Id == ice);
        Assert.True(gathered.Factions[0].CanPlace(vats));
    }

    /// <summary>Two buildings for one Good would only be a riddle in the build bar.</summary>
    [Fact]
    public void ASharedFactoryIsNotOfferedToAFactionThatHasItsOwnForTheSameGood()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = TestEconomy.Mode with { Id = _shortEconomy, Buildings = [_smelter, _sawmill] };
        MatchDefinitions played = shipped.With(modes: [TestMatches.ShortCombat, mode])
            .ReachableBy([TestFactions.Clankers, ShippedElarans.Id, ShippedSnaggletooths.Id], _raw, _shortEconomy);
        played = played.PlayedIn(played.ModeOrDefault(_shortEconomy));

        Assert.All(played.Factions, faction => Assert.True(faction.CanPlace(_sawmill)));
        Assert.False(played.GetFaction(TestFactions.Clankers).CanPlace(_smelter));
        Assert.True(played.GetFaction(ShippedElarans.Id).CanPlace(_smelter));
        Assert.True(played.GetFaction(ShippedSnaggletooths.Id).CanPlace(_smelter));
    }

    [Fact]
    public void AModeCannotOfferABuildingThatDoesNotExist() =>
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(modes: [TestEconomy.Mode with { Buildings = [new DefinitionId("nothing")] }]));

    /// <summary>Nobody may be able to make what a Charter costs, so the Market has to have it, and a Side has to have room for it.</summary>
    [Fact]
    public void EveryShippedCharterCanBeBoughtFromNormalShelves()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        foreach (EconomyRecord economy in shipped.Modes.Select(mode => mode.Economy).OfType<EconomyRecord>())
        {
            Assert.All((economy.Land?.Charters ?? []).SelectMany(charter => charter.Goods), cost =>
                Assert.InRange(cost.Amount, 1, Math.Min(economy.StockpileRoom, shipped.GetGood(cost.Good).NormalShelf)));
        }
    }

    /// <summary>Also for the shared recipes to come: whoever buys the inputs, makes something and sells it, earns by it at normal prices.</summary>
    [Fact]
    public void EveryShippedRecipeOfTradedGoodsEarnsMoreThanItUsesAfterTheFee()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        FactoryRecipeRecord[] traded = [.. shipped.Recipes.Where(recipe => !recipe.Outputs.IsEmpty && recipe.Outputs.Concat(recipe.Inputs).All(amount => shipped.GetGood(amount.Good).IsOnMarket))];

        Assert.NotEmpty(traded);
        foreach (MatchModeRecord mode in shipped.Modes.Where(mode => mode.Economy != null))
        {
            EconomyRecord economy = mode.Economy!;
            Assert.All(traded.Where(recipe => recipe.IsPartOf(mode)), recipe => Assert.True(
                Worth(recipe.Outputs) * (1000 - economy.SaleFeePerMille) > Worth(recipe.Inputs) * 1000, $"{recipe.Id} loses Credits."));
        }

        long Worth(GoodAmounts amounts) => amounts.Sum(amount => (long)shipped.GetGood(amount.Good).Price * amount.Amount);
    }
}

using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>What a home can become, and the Granary that feeds who lives around it.</summary>
public sealed class HomeTests
{
    private static readonly DefinitionId _house = new("house");
    private static readonly DefinitionId _granary = new("granary");
    private static readonly DefinitionId _rations = new("rations");
    private static readonly GoodAmounts _goods = [new(TestColonies.Planks, 40), new(TestColonies.Stone, 40), new(ShippedGoods.Metal, 20), new(_rations, 60)];

    private static (Match Match, EntityId House) Begin(GoodAmounts goods, int tier = LongTiers.Settlement)
    {
        Match match = TestTiers.Begin(goods, tier);
        return (match, match.AddBuilding(SideId.Cyan, _house, new Vector3(-20f, 0f, 9f)));
    }

    [Fact]
    public void HaulersBringAnUpperFloorToAHouseWhichThenSleepsMore()
    {
        (Match match, EntityId house) = Begin(_goods);
        int before = match.UnitCapOf(SideId.Cyan);

        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.UpperFloor)));
        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan)) with { Fog = null };
        Assert.Equal(UpgradeKind.UpperFloor, own.Buildings.Single(building => building.Id == house).Detail!.Home!.Planned);
        Assert.Equal(own, MatchSnapshot.Decode(MatchSnapshot.Encode(own, [])).View);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitCapOf(SideId.Cyan) > before, 120f));

        Assert.Equal(before + match.Mode.People!.HomeUpgradeOf(UpgradeKind.UpperFloor)!.Housing, match.UnitCapOf(SideId.Cyan));
        Assert.Null(match.Stores!.At(house));
        Assert.Null(match.FindGoodsError());
        Assert.Equal(OrderRejection.HomeAlreadyUpgraded, TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.Stove)));
    }

    [Fact]
    public void CallingAHomeUpgradeOffGivesBackWhatWasBrought()
    {
        (Match match, EntityId house) = Begin([new(TestColonies.Stone, 40)]);
        Assert.Equal(OrderRejection.NoHomeUpgradePlanned, TestTiers.Give(match, MatchOrder.CancelHomeUpgrade(SideId.Cyan, house)));
        TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.Stove));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, house, StoreRole.Bill)[TestColonies.Stone] > 0, 60f));

        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.CancelHomeUpgrade(SideId.Cyan, house)));

        Assert.True(TestMatches.RunUntil(match, () => match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, TestColonies.Stone) == 40, 60f));
        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.UpperFloor)));
    }

    /// <summary>What lies at a home far from every Depot stays there: Goods never cross the Map by themselves.</summary>
    [Fact]
    public void WhatWasBroughtToAHomeNoDepotServesLiesThereOnceItIsCalledOff()
    {
        (Match match, _) = Begin([new(TestColonies.Stone, 40)]);
        Vector3 farAway = new(20f, 0f, 9f);
        EntityId house = match.AddBuilding(SideId.Cyan, _house, farAway);
        TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.Stove));
        match.StageGoods(house, StoreRole.Bill, [new(TestColonies.Stone, 3)]);
        int before = TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot)[TestColonies.Stone];

        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.CancelHomeUpgrade(SideId.Cyan, house)));

        GroundPile crate = Assert.Single(match.Piles);
        Assert.Equal((TestColonies.Stone, 3), (crate.Good, crate.Amount));
        Assert.True(Vector3.Distance(farAway, crate.Position) < 3f);
        Assert.Equal(before, TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot)[TestColonies.Stone]);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void AStoveKeepsPeopleSafeAtHomeInAStorm()
    {
        (Match match, EntityId house) = Begin(_goods);
        match.StageWeather(WeatherPhase.Calm);
        TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.Stove));
        int places = match.Mode.People!.HomeUpgradeOf(UpgradeKind.Stove)!.ShelterPlaces;
        Assert.Equal(0, match.ShelterPlacesOf(match.GetBuilding(house)));
        Assert.True(TestMatches.RunUntil(match, () => match.ShelterPlacesOf(match.GetBuilding(house)) == places, 120f));
        TestColonies.WorkerBeside(match, house, new Vector3(3f, 0f, 3f));

        match.StageWeather(WeatherPhase.Omen);
        TestWeather.RingAndWait(match);

        Assert.InRange(match.UnitsInsideOf(house).Count, 1, places);
    }

    [Fact]
    public void OnlyAHomeOfASettlementCanBeUpgraded()
    {
        (Match match, EntityId house) = Begin(_goods, LongTiers.Outpost);

        Assert.Equal(OrderRejection.NeedsTier, TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.Stove)));
        Assert.Equal(OrderRejection.NoSuchHomeUpgrade, TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, TestColonies.HqOf(match), UpgradeKind.Stove)));
        Assert.Equal(OrderRejection.NoSuchHomeUpgrade, TestTiers.Give(match, MatchOrder.UpgradeHome(SideId.Cyan, house, UpgradeKind.Bigger)));
    }

    [Fact]
    public void TheHqWaitsForABedAndAMealForEverybody()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods, fed: false);
        TestTiers.Start(match);
        Assert.False(TestMatches.RunUntil(match, () => TestTiers.IsClosed(match), 90f));
        Assert.Equal([TierNeedKind.Meals], TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!.Upgrade!.Needs.Where(need => !need.IsMet).Select(need => need.Kind));

        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new(_rations, 60)]);

        TestTiers.RunUntilClosed(match);
    }

    [Fact]
    public void HaulersFillAGranaryWithFoodAloneAndItFeedsWhoeverIsNear()
    {
        Match match = TestColonies.Begin(haulers: 2, tier: LongTiers.Settlement, changes: "modes.long_combined.People.MealSeconds=60");
        TestMatches.SetGoods(match, SideId.Cyan, _goods);
        EntityId granary = match.AddBuilding(SideId.Cyan, _granary, new Vector3(-20f, 0f, 9f));

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, granary, StoreRole.Larder)[_rations] > 40, 120f));
        Assert.Equal(TestColonies.In(match, granary, StoreRole.Larder).Total, TestColonies.In(match, granary, StoreRole.Larder)[_rations]);

        EntityId hq = TestColonies.HqOf(match);
        int eaten = match.FoodOf(SideId.Cyan)!.Value.Meals;
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, hq, StoreRole.Depot)[_rations] == 0, 120f));
        TestMatches.RunTicks(match, 120 * TickRate.TicksPerSecond);
        Assert.True(match.FoodOf(SideId.Cyan)!.Value.Meals < eaten);
        Assert.Equal(0, match.FoodOf(SideId.Cyan)!.Value.Hungry);
        Assert.Null(match.FindGoodsError());
    }
}

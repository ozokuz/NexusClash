using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>What people and their HQ cost in Goods: in which Goods a world pays it, and whether it gets there when the HQ is full of other things.</summary>
public sealed class ColonyPricesTests
{
    private static readonly DefinitionId _bricks = new("bricks");
    private static readonly DefinitionId _kits = new("maintenance_kits");

    [Fact]
    public void AWorldSwapsTheGoodsInEveryPriceOfTheMode()
    {
        CostSwap[] swaps = [new(TestColonies.Planks, new DefinitionId("petrified_wood")), new(_bricks, new DefinitionId("salt")), new(_kits, new DefinitionId("sulphur")), new(new DefinitionId("ore"), new DefinitionId("metal"))];
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions defs = new(shipped.Rules, shipped.BotTuning, shipped.Goods, shipped.Units, shipped.Buildings, shipped.Recipes, shipped.Factions, shipped.Modes,
            [.. shipped.Environments.Select(world => world with { Modes = [.. world.Modes.Select(own => own with { CostSwaps = [.. swaps] })] })]);

        foreach (DefinitionId faction in new[] { ShippedElarans.Id, TestFactions.Clankers, ShippedSnaggletooths.Id })
        {
            Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = TestColonies.Mode, Environment = TestColonies.MineralPlanet, Factions = [faction, faction] }, defs, TestMaps.FlatPathfinder(64, 64));

            Assert.NotEqual(PricesIn(shipped, shipped.ModeOrDefault(TestColonies.Mode), faction).Select(Unswapped), PricesIn(shipped, shipped.ModeOrDefault(TestColonies.Mode), faction));
            Assert.Equal(PricesIn(shipped, shipped.ModeOrDefault(TestColonies.Mode), faction).Select(Unswapped), PricesIn(match.Definitions, match.Mode, faction));
        }

        GoodAmount Unswapped(GoodAmount amount) => swaps.Where(swap => swap.Good == amount.Good).Select(swap => amount with { Good = swap.By }).FirstOrDefault(amount);
    }

    /// <summary>Stone comes to it all the time and fills it, so nothing else that is made nearby can wait in it for whoever needs it.</summary>
    [Fact]
    public void WhatIsMadeNearAFullHqGetsToItsBillAndToGranariesShelvesAndStations()
    {
        (Match match, EntityId commons) = TestMoods.Begin(LongTiers.Outpost, haulers: 4);
        match.StageSafeStorms(SideId.Cyan, 1);
        TestMoods.SetRow(match, commons, TestMoods.Bread);
        EntityId granary = match.AddBuilding(SideId.Cyan, new DefinitionId("granary"), new Vector3(-11f, 0f, 3f));
        Assert.Equal(OrderRejection.None, TestTiers.Start(match));
        Fill(match);
        Make(match, TestColonies.Sawmill, new Vector3(-20f, 0f, -9f), TestColonies.Planks);
        Make(match, new DefinitionId("cookhouse"), new Vector3(-13f, 0f, -8f), TestMoods.Rations);
        Make(match, new DefinitionId("bakery"), new Vector3(-13f, 0f, 9f), TestMoods.Bread);

        Assert.True(TestMatches.RunUntil(match, () => TestTiers.Paid(match)[TestColonies.Planks] == TestTiers.FirstLine.Planks.Amount && TestColonies.In(match, granary, StoreRole.Larder)[TestMoods.Rations] > 0
            && TestColonies.In(match, commons, StoreRole.InTray)[TestMoods.Bread] > 0, 120f), $"{TestTiers.Paid(match)}, {TestColonies.In(match, granary, StoreRole.Larder)}, {TestColonies.In(match, commons, StoreRole.InTray)}");

        match = TestColonies.Begin(TestFactions.Clankers, haulers: 4, tier: LongTiers.Settlement);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("charging_station"), new Vector3(-20f, 0f, 9f));
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(-16.5f, 0f, -7f), new Vector3(-16.5f, 0f, 9f)); // Robots carry on roads only.
        Fill(match);
        Make(match, TestMatches.MunitionsFactory, new Vector3(-20f, 0f, -9f), _kits);


        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, station, StoreRole.InTray)[_kits] > 0, 60f), $"{match.WhyStopped(match.GetBuilding(station))}");
    }

    private static void Fill(Match match)
    {
        match.AddBuilding(SideId.Cyan, new DefinitionId("stone_station"), new Vector3(-28f, 0f, -14f));
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(TestColonies.Stone, match.Mode.Stores!.HqRoom)]);
    }

    /// <summary>Puts up <paramref name="factory"/> with 40 of <paramref name="good"/> in its Out-tray.</summary>
    private static void Make(Match match, DefinitionId factory, Vector3 at, DefinitionId good) =>
        match.StageGoods(match.AddBuilding(SideId.Cyan, factory, at), StoreRole.OutTray, [new GoodAmount(good, 40)]);

    /// <summary>Bills, what homes become, what Shelters grow for, gates, Kits and the roads of the Faction, in the order they are listed.</summary>
    private static List<GoodAmount> PricesIn(MatchDefinitions definitions, MatchModeRecord mode, DefinitionId faction) =>
    [
        .. definitions.RightsOf(faction, mode.Id).Tiers.SelectMany(tier => tier.Bill).SelectMany(line => line.Choices),
        .. mode.People!.HomeUpgrades.SelectMany(upgrade => upgrade.Cost),
        .. definitions.GetBuilding(new DefinitionId("shelter")).Shelter!.BiggerCost,
        .. definitions.GetBuilding(new DefinitionId("road_gate")).Cost,
        .. definitions.GetFaction(faction).Needs.Where(need => need.Kind == NeedKind.Care).SelectMany(need => need.Choices),
        .. definitions.GetFaction(faction).Roads?.DirtPrice?.Goods ?? [],
    ];
}

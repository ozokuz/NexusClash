using System;
using System.Linq;
using System.Numerics;
using System.Text;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>
/// A match's definitions hold only what its Sides' Factions can reach, however many Factions the
/// catalogue has (<see cref="MatchDefinitions.ReachableBy"/>).
/// </summary>
public sealed class ReachableDefinitionsTests
{
    private static readonly DefinitionId[] _raw = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];

    private static string[] Ids(MatchDefinitions definitions) =>
    [
        .. definitions.Goods.Select(good => good.Id.Value),
        .. definitions.Units.Select(unit => unit.Id.Value),
        .. definitions.Buildings.Select(building => building.Id.Value),
        .. definitions.Recipes.Select(recipe => recipe.Factory.Value),
        .. definitions.Factions.Select(faction => faction.Id.Value),
    ];

    [Fact]
    public void AClankersMatchHoldsTheirContentAlone()
    {
        Assert.Equal(
            [
                "wood", "ore", "crystal", "metal", "ammo",
                "worker", "combat_robot", "foreman_01", "bulwark",
                "wood_station", "ore_station", "crystal_station", "metal_factory", "robot_factory", "munitions_factory", "turret", "hq",
                "switch_room", "blast_dock", "field_turret",
                "metal_factory", "munitions_factory",
                "clankers",
            ],
            Ids(ShippedDefinitions.Create().ReachableBy([TestFactions.Clankers, TestFactions.Clankers], _raw)));
    }

    [Fact]
    public void AnElaransMatchHoldsThePeopleTheirBuildingsBringRetrainAndHouse()
    {
        Assert.Equal(
            [
                "wood", "ore", "crystal", "metal", "mana",
                "human_worker", "guard", "mage", "maren_vale", "ysolde_tarn",
                "wood_station", "ore_station", "crystal_station",
                "house", "barracks", "smelter", "mana_well", "arcane_tower", "elaran_hq", "captains_quarters", "mana_spire",
                "smelter", "mana_well",
                "elarans",
            ],
            Ids(ShippedDefinitions.Create().ReachableBy([ShippedElarans.Id], _raw)));
    }

    [Fact]
    public void AMatchOfTwoFactionsHoldsBothAndNothingOfAThird()
    {
        MatchDefinitions all = TestFactions.WithSettlers(ShippedDefinitions.Create());

        string[] ids = Ids(all.ReachableBy([ShippedElarans.Id, TestFactions.Settlers], _raw));

        Assert.Contains("mage", ids);
        Assert.Contains(TestFactions.Archer.Value, ids);
        Assert.Contains("ammo", ids);
        Assert.Contains("metal_factory", ids); // Which the Settlers share with the Clankers.
        Assert.DoesNotContain("munitions_factory", ids);
        Assert.DoesNotContain("combat_robot", ids);
        Assert.DoesNotContain("foreman_01", ids);
        Assert.DoesNotContain("clankers", ids);
    }

    [Fact]
    public void TheMapsRawResourcesStayThoughNoFactionUsesThem()
    {
        MatchDefinitions settlers = TestFactions.WithSettlers(TestMatches.Definitions())
            .ReachableBy([TestFactions.Settlers], [ShippedGoods.Crystal]);

        Assert.True(settlers.GetGood(ShippedGoods.Crystal).DepositYield > 0);
    }

    /// <summary>A Worker can gather every Raw resource of every world, but a match holds only those of its own.</summary>
    [Fact]
    public void AWorkerBringsNoRawResourceThatTheMatchHasNoOtherUseFor()
    {
        MatchDefinitions settlers = TestFactions.WithSettlers(TestMatches.Definitions());

        MatchDefinitions held = settlers.ReachableBy([TestFactions.Settlers], [ShippedGoods.Wood, ShippedGoods.Ore]);

        Assert.DoesNotContain(held.Goods, good => good.Id == ShippedGoods.Crystal);
        Assert.Contains(held.Units, unit => unit.Gathering is { } gathering && gathering.Gathers(ShippedGoods.Wood) && !gathering.Gathers(ShippedGoods.Crystal));
    }

    /// <summary>A Raw resource of one world must not show up, or give a building a second recipe, on another.</summary>
    [Fact]
    public void ARecipeForADepositIsOnlyInAMatchWhoseMapHasThatDeposit()
    {
        DefinitionId gas = new("test_gas");
        MatchDefinitions from = TestMatches.Definitions();
        MatchDefinitions all = from.With(
            goods: [.. from.Goods, new GoodRecord { Id = gas, DepositYield = 1 }],
            recipes: [from.Recipes[0] with { Id = new("test_on_gas"), OnDeposit = gas }, .. from.Recipes]);
        DefinitionId factory = from.Recipes[0].Factory;

        MatchDefinitions without = all.ReachableBy([], _raw);
        MatchDefinitions with = all.ReachableBy([], [.. _raw, gas]);

        Assert.DoesNotContain(without.Goods, good => good.Id == gas);
        Assert.Equal(from.RecipesOf(factory), without.RecipesOf(factory));
        Assert.Equal(all.RecipesOf(factory), with.RecipesOf(factory));
    }

    [Fact]
    public void AMatchWithoutNamedFactionsHoldsTheDefaultOne() =>
        Assert.Equal([TestFactions.Clankers], ShippedDefinitions.Create().ReachableBy([], _raw).Factions.Select(faction => faction.Id));

    [Fact]
    public void AnUnknownFactionOrMapGoodIsRefused()
    {
        Assert.Throws<ArgumentException>(() => ShippedDefinitions.Create().ReachableBy([new DefinitionId("nobody")], _raw));
        Assert.Throws<ArgumentException>(() => ShippedDefinitions.Create().ReachableBy([TestFactions.Clankers], [new DefinitionId("nothing")]));
    }

    /// <summary>A Bot skips what its plan names but its Faction can't place; the match need not hold it.</summary>
    [Fact]
    public void ABotPlanDoesNotReachWhatItsFactionCannotPlace()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions mixed = shipped.WithFaction(clankers => clankers with
        {
            BotPlan = clankers.BotPlan with
            {
                Opening = [ShippedElarans.ManaWell, .. clankers.BotPlan.Opening],
                Expansions = [new BotExpansionRecord { Building = ShippedElarans.House, MaxCount = 1 }, .. clankers.BotPlan.Expansions],
                StaffFirst = [ShippedGoods.Mana, .. clankers.BotPlan.StaffFirst],
                ScarceGoods = [new BotScarceGoodRecord { Good = ShippedGoods.Mana }, .. clankers.BotPlan.ScarceGoods],
            },
        });

        MatchDefinitions held = mixed.ReachableBy([TestFactions.Clankers], _raw);

        Assert.Equal(Ids(shipped.ReachableBy([TestFactions.Clankers], _raw)), Ids(held));
        // Short Combat has no roads, so how it treats them goes too.
        Assert.Equal(shipped.Factions[0] with { Roads = null }, held.Factions[0]);
    }

    /// <summary>The state walk and what a LAN Guest is sent don't change when the catalogue gains a Faction nobody plays.</summary>
    [Fact]
    public void AThirdFactionLeavesNoTraceInStockpilesStateOrLanData()
    {
        MatchDefinitions two = ShippedDefinitions.Create();
        MatchDefinitions three = WithWeavers(two);

        Match without = Play(two, TestFactions.Clankers, ShippedElarans.Id);
        Match with = Play(three, TestFactions.Clankers, ShippedElarans.Id);

        Assert.Equal(without.CaptureKeyframe().CopyState(), with.CaptureKeyframe().CopyState());
        Assert.Equal(without.ComputeStateHash(), with.ComputeStateHash());
        Assert.Equal(Sent(without), Sent(with));
        Assert.DoesNotContain(_cloth.Value, Encoding.UTF8.GetString(Sent(with)));
        Assert.Contains(_cloth.Value, Encoding.UTF8.GetString(Sent(Play(three, TestFactions.Clankers, _weavers))));
        Assert.Throws<ArgumentOutOfRangeException>(() => with.Goods.Available(SideId.Cyan, default, _cloth));
    }

    [Fact]
    public void OrdersThatNameWhatNoSideReachesAreRefused()
    {
        Match match = Play(ShippedDefinitions.Create(), TestFactions.Clankers, TestFactions.Clankers);
        EntityId hq = match.StartingHqOf(SideId.Cyan);
        EntityId factory = match.AddBuilding(SideId.Cyan, new DefinitionId("robot_factory"), new Vector3(0f, 0f, 0f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, new DefinitionId("worker"), new Vector3(4f, 0f, 0f));

        OrderRejection Refusal(MatchOrder order) => TestMatches.Order(match, SideId.Cyan, order).Rejection;

        Assert.Equal(OrderRejection.InvalidBuildingType, Refusal(MatchOrder.PlaceBuilding(SideId.Cyan, ShippedElarans.House, default)));
        Assert.Equal(OrderRejection.InvalidUnitType, Refusal(MatchOrder.EnqueueUnit(SideId.Cyan, factory, ShippedElarans.Guard)));
        Assert.Equal(OrderRejection.InvalidUnitType, Refusal(MatchOrder.DebugSpawnUnit(SideId.Cyan, hq, ShippedElarans.Guard)));
        Assert.NotEqual(OrderRejection.None, Refusal(MatchOrder.Retrain(SideId.Cyan, [worker], factory, ShippedElarans.Guard)));
    }

    private static readonly DefinitionId _weavers = new("test_weavers");
    private static readonly DefinitionId _cloth = new("test_cloth");

    /// <summary><paramref name="definitions"/> with a further Faction, the Weavers, who open with a Good of their own.</summary>
    private static MatchDefinitions WithWeavers(MatchDefinitions definitions) => definitions.With(
        goods: [new GoodRecord { Id = _cloth }, .. definitions.Goods],
        factions: [.. definitions.Factions, definitions.Factions[0] with { Id = _weavers, OpeningGoods = [new GoodAmount(_cloth, 5)] }]);

    /// <summary>A 1v1 on flat ground, one second in, on what its Factions reach of <paramref name="catalogue"/>.</summary>
    private static Match Play(MatchDefinitions catalogue, DefinitionId cyan, DefinitionId orange)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(64f, 64f), Factions = [cyan, orange] };
        Match match = new(settings, catalogue.ReachableBy(settings.Factions, _raw), TestMaps.FlatPathfinder(64, 64));
        match.AddBuilding(SideId.Cyan, match.FactionOf(SideId.Cyan).Hq, new Vector3(-28f, 0f, -28f));
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(28f, 0f, 28f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        return match;
    }

    private static byte[] Sent(Match match)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Orange)));
        return writer.ToArray();
    }
}

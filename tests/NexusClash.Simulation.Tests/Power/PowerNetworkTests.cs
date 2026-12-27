using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Power;

/// <summary>What hangs together, who gets power when there is too little, and what is stored.</summary>
public sealed class PowerNetworkTests
{
    /// <summary>Eight Pylons in a square, with a Generator in one corner and a factory in the opposite one.</summary>
    [Fact]
    public void ARingSurvivesOneHoleAndTheSecondMakesAnIslandThatGoesDark()
    {
        Match match = TestPower.Begin();
        EntityId[] ring = [.. ((Vector2[])[new(4, -8), new(12, -8), new(20, -8), new(20, 0), new(20, 8), new(12, 8), new(4, 8), new(4, 0)]).Select(at => TestPower.Add(match, TestPower.Pylon, at.X, at.Y))];
        TestPower.AddGenerator(match, 4f, -11f);
        EntityId factory = TestPower.AddFactory(match, 23f, 11f);
        TestMatches.RunTicks(match, 3);
        Assert.Equal(PowerState.Full, TestPower.ShareOf(match, factory));

        TestPower.Destroy(match, ring[2]);
        Assert.Equal(PowerState.Full, TestPower.ShareOf(match, factory));
        TestPower.Destroy(match, ring[6]);
        Assert.Equal(0, TestPower.ShareOf(match, factory));
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(factory)));
        Assert.True(match.IsCutOff(match.GetBuilding(factory)));
    }

    [Fact]
    public void ANetworkIsWorkedOutAgainOnlyWhenABuildingComesGoesOrStopsCarrying()
    {
        Match match = TestPower.Begin();
        EntityId pylon = TestPower.Add(match, TestPower.Pylon, 4f, 0f);
        TestPower.AddGenerator(match, 4f, 4f);
        EntityId factory = TestPower.AddFactory(match, 7f, 0f);
        TestMatches.RunTicks(match, 2);
        int built = match.PowerNetworksBuilt;
        TestMatches.RunTicks(match, 60);
        Assert.Equal(built, match.PowerNetworksBuilt);

        // Taken apart it carries nothing, though it still stands.
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, pylon).Succeeded);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(built + 1, match.PowerNetworksBuilt);
        Assert.Equal(0, TestPower.ShareOf(match, factory));
    }

    /// <summary>The preview of a Pylon shows what the match then does, counting what is still being built.</summary>
    [Fact]
    public void WhatAPylonWillReachIsWhatItFeedsOnceItStands()
    {
        Match match = TestPower.Begin();
        EntityId west = TestPower.Add(match, TestPower.Pylon, 8f, 0f);
        TestPower.AddGenerator(match, 6f, -5f);
        EntityId near = TestPower.AddFactory(match, 10f, 3f);
        EntityId alone = TestPower.AddFactory(match, 18f, 3f);
        TestPower.AddFactory(match, 24f, 3f);
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, new Vector3(18f, 0f, -3f), underConstruction: true);
        PowerForecast before = Forecast(withSites: true);
        BuildingRecord record = match.Definitions.GetBuilding(TestPower.Pylon);
        PylonReach shown = before.ReachFrom(new Vector3(15.5f, 0f, 0.5f), BuildGrid.FootprintOf(record, BuildRotation.Deg0), record.Power!);
        Assert.Equal([west], shown.Joined.Select(each => each.Id));
        Assert.Equal([alone, site], shown.Fed.Select(each => each.Id));
        Assert.Equal(west, before.PylonFor(match.GetBuilding(near).Position, match.GetBuilding(near).Footprint)?.Id);

        EntityId east = TestPower.Add(match, TestPower.Pylon, 15.5f, 0.5f);
        TestMatches.RunTicks(match, 2);
        Assert.Equal([alone], Forecast(withSites: false).ReachOf(east).Fed.Select(each => each.Id));
        Assert.Equal(PowerState.Full, TestPower.ShareOf(match, alone));

        PowerForecast Forecast(bool withSites) =>
            new(Observer.Observe(match, Viewer.Of(SideId.Cyan)), SideId.Cyan, match.FactionOf(SideId.Cyan), match.Definitions, match.Mode.Glades, withSites);
    }

    /// <summary>Two rows of Pylons with an Accumulator too many for an even split, so that every rounding goes by something.</summary>
    [Fact]
    public void TheSameNetworkBuiltInAnotherOrderWorksTheSame()
    {
        (string Building, float X, float Z)[] plan =
        [
            ("pylon", 2f, 0f), ("pylon", 10f, 0f), ("pylon", 18f, 0f), ("pylon", 10f, 9f), ("generator", 2f, 4f), ("generator", 18f, 4f), ("metal_factory", 13f, 3f),
            ("metal_factory", 13f, -4f), ("turret", 6f, 3f), ("clanker_accumulator", 6f, -3f), ("clanker_accumulator", 18f, -4f), ("clanker_accumulator", 14f, 12f),
        ];

        Assert.Equal(Play(plan), Play([.. plan.Reverse()]));

        static List<(Vector3, int Share, int Charge, bool IsLit)> Play((string Building, float X, float Z)[] plan)
        {
            Match match = TestPower.Begin();
            foreach ((string building, float x, float z) in plan)
            {
                EntityId id = TestPower.Add(match, new DefinitionId(building), x, z);
                if (building == "generator")
                {
                    TestPower.BurnCoal(match, id, fires: 1);
                }
                else if (building == "metal_factory")
                {
                    match.StageGoods(id, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 100), new GoodAmount(ShippedGoods.Ore, 100)]);
                }
            }

            // Longer than the fires, so that the Accumulators fill and give back.
            TestMatches.RunTicks(match, 40 * TickRate.TicksPerSecond);
            return [.. match.Buildings.Where(building => building.Side == SideId.Cyan).OrderBy(building => building.Position.X).ThenBy(building => building.Position.Z)
                .Select(building => (building.Position, building.Power.Share, building.Power.Charge, building.Power.IsLit))];
        }
    }

    /// <summary>One small Generator for a Turret and more factories than it can run.</summary>
    [Fact]
    public void ShortOfPowerRestGoesFirstAndACircuitSlowsDownAsAWhole()
    {
        Match match = TestPower.Begin("modes.long_combined.Power.Machines.Amount=20", "modes.long_combined.Power.Turrets.Amount=10", "buildings.generator.Power.Makes=50");
        TestPower.Add(match, TestPower.Pylon, 10f, 0f);
        TestPower.AddGenerator(match, 10f, 3f);
        EntityId turret = TestPower.Add(match, TestMatches.Turret, 7f, 0f);
        EntityId[] factories = [TestPower.AddFactory(match, 14f, 0f), TestPower.AddFactory(match, 14f, -4f), TestPower.AddFactory(match, 9f, -4f)];
        TestMatches.RunTicks(match, 3);

        // 10 for the Turret on Vital, and 40 of the 60 the others want.
        Assert.Equal(PowerState.Full, TestPower.ShareOf(match, turret));
        Assert.All(factories, factory => Assert.Equal(666, TestPower.ShareOf(match, factory)));
        Assert.Equal(0.666f, match.WorkSpeedOf(match.GetBuilding(factories[0])), 0.001f);

        TestPower.SetCircuit(match, factories[0], PowerCircuit.Rest);
        TestMatches.RunTicks(match, 1);
        Assert.Equal([0, PowerState.Full, PowerState.Full], factories.Select(factory => TestPower.ShareOf(match, factory)));

        // Everything on Vital: a brownout.
        Assert.All(factories, factory => TestPower.SetCircuit(match, factory, PowerCircuit.Vital));
        TestMatches.RunTicks(match, 1);
        Assert.All(factories.Append(turret), building => Assert.Equal(714, TestPower.ShareOf(match, building)));
    }

    [Fact]
    public void AnAccumulatorKeepsWhatIsLeftOverAndRunsAnIslandWithoutAGeneratorOnIt()
    {
        Match match = TestPower.Begin();
        TestPower.Add(match, TestPower.Pylon, 4f, 0f);
        EntityId link = TestPower.Add(match, TestPower.Pylon, 12f, 0f);
        TestPower.Add(match, TestPower.Pylon, 20f, 0f);
        TestPower.AddGenerator(match, 4f, 3f);
        BuildingState store = match.GetBuilding(TestPower.Add(match, TestPower.Accumulator, 20f, -3f));
        EntityId factory = TestPower.AddFactory(match, 23f, 0f);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        int surplus = match.Definitions.GetBuilding(TestPower.Generator).Power!.Makes - match.Mode.Power!.Machines.Amount;
        Assert.InRange(store.Power.Charge, (surplus * TickRate.TicksPerSecond) - (3 * surplus), surplus * TickRate.TicksPerSecond + (3 * surplus));

        TestPower.Destroy(match, link);
        int charge = store.Power.Charge;
        TestMatches.RunTicks(match, 10);
        Assert.Equal(PowerState.Full, TestPower.ShareOf(match, factory));
        Assert.Equal(charge - (10 * match.Mode.Power.Machines.Amount), store.Power.Charge);

        Assert.True(TestMatches.RunUntil(match, () => TestPower.ShareOf(match, factory) == 0, 5f));
        Assert.Equal(0, store.Power.Charge);
    }

    /// <summary>What it does goes by what is in it: an empty one only falls over.</summary>
    [Fact]
    public void AFullAccumulatorHurtsWhatStandsBesideItWhenItIsDestroyed()
    {
        Match match = TestPower.Begin();
        EntityId empty = TestPower.Add(match, TestPower.Accumulator, 0f, 12f);
        EntityId full = TestPower.Add(match, TestPower.Accumulator, 12f, 12f);
        match.GetBuilding(full).Power.Charge = match.Definitions.GetBuilding(TestPower.Accumulator).Power!.Stores * TickRate.TicksPerSecond;
        BuildingState besideEmpty = match.GetBuilding(TestPower.AddFactory(match, 4f, 12f));
        BuildingState besideFull = match.GetBuilding(TestPower.AddFactory(match, 16f, 12f));

        TestPower.Destroy(match, empty);
        TestPower.Destroy(match, full);

        Assert.Equal(besideEmpty.MaxHp, besideEmpty.Hp);
        Assert.Equal(match.Mode.Power!.BurstDamage, besideFull.MaxHp - besideFull.Hp);
    }

    /// <summary>For the living, power stands in for hands: half a crew with power is as fast as a whole one, and a whole one takes none.</summary>
    [Fact]
    public void ALivingCrewWorksWithoutPowerAndHalfOfItIsEnoughWithPower()
    {
        Match match = TestColonies.Begin();
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(12f, 0f, 0f));
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 300)]);
        EntityId[] crew = [.. Enumerable.Range(0, match.Definitions.GetBuilding(TestColonies.Sawmill).Places).Select(i => TestColonies.WorkerBeside(match, mill, new Vector3(3f, 0f, i)))];
        Crew(crew);
        float full = Speed();
        TestCrews.Release(match, mill, [.. crew.Skip((crew.Length + 1) / 2)]);
        float half = Speed();
        Assert.InRange(half, 0.01f, full - 0.01f);

        TestPower.Add(match, TestPower.Pylon, 12f, 5f);
        TestPower.AddGenerator(match, 12f, 8f);
        TestMatches.RunTicks(match, 3);
        Assert.Equal(full, Speed(), 0.001f);
        Assert.True(match.PowerOf(SideId.Cyan).Used > 0);

        Crew([.. crew.Skip((crew.Length + 1) / 2)]);
        TestMatches.RunTicks(match, 3);
        Assert.Equal(full, Speed(), 0.001f);
        Assert.Equal(0, match.PowerOf(SideId.Cyan).Used);

        float Speed() => match.WorkSpeedOf(match.GetBuilding(mill));

        void Crew(EntityId[] units)
        {
            TestOrders.For(match, MatchOrderKind.Crew, units, mill);
            Assert.True(TestMatches.RunUntil(match, () => units.All(unit => !match.Units.Any(outside => outside.Id == unit)), 20f));
        }
    }

    /// <summary>Clankers can't make a thing without power, so each world must give them what a Generator and its Pylons take, and something to burn.</summary>
    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void ClankersCanMakeAndCarryPowerOnEveryWorld(string world)
    {
        Match match = TestColonies.BeginOnMap(new DefinitionId(world), TestFactions.Clankers);
        FactionRecord clankers = match.FactionOf(SideId.Cyan);
        DefinitionId[] power = [TestPower.Generator, new("generator_large"), TestPower.Pylon, new("pylon_high"), TestPower.Accumulator];
        Assert.All(power, building => Assert.True(clankers.CanPlace(building), $"They can't place {building}."));
        Assert.False(clankers.CanPlace(new DefinitionId("accumulator")));

        HashSet<DefinitionId> made = [.. match.Definitions.Recipes.SelectMany(recipe => recipe.Outputs.Select(output => output.Good)), .. match.Deposits.Select(deposit => deposit.Good)];
        Assert.All(power.SelectMany(building => match.Definitions.GetBuilding(building).Cost), cost => Assert.Contains(cost.Good, made));
        Assert.NotEmpty(match.Definitions.RecipesOf(TestPower.Generator));

        // From the first tick the HQ runs what stands beside it.
        BuildingState hq = match.GetBuilding(TestColonies.HqOf(match));
        TestMatches.RunTicks(match, 1);
        Assert.True(match.PowerOf(SideId.Cyan).Made >= match.Mode.Power!.Machines.Amount);
        Assert.NotNull(match.PowerNetworkOf(SideId.Cyan).IslandOf(hq.Id));
    }
}

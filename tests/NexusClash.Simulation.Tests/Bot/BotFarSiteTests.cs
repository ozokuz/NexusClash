using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What a Bot does for its Construction sites where no hauler brings anything.</summary>
public sealed class BotFarSiteTests
{
    /// <summary>The site beside its HQ wants a Good the Bot doesn't have, so that one waits. The other one needn't.</summary>
    [Fact]
    public void ABotCarriesToAFarSiteWhileOneNearItsHqCannotBeFinished()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers).AtTier(SideId.Cyan, LongTiers.Town).WithGoods(SideId.Cyan, [new(TestColonies.Planks, 200), new(TestColonies.Stone, 200)]).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        EntityId near = Place(match, new DefinitionId("market_post"), 8f, 12f, isFar: false);
        EntityId far = Place(match, TestColonies.Depot, 16f, 60f, isFar: true);

        Assert.True(stage.RunUntil(() => TestColonies.In(match, far, StoreRole.Site).Total > 0 || !match.GetBuilding(far).IsUnderConstruction, 120f), "Nobody carries anything there.");
        Assert.True(match.GetBuilding(near).IsUnderConstruction);
    }

    /// <summary>Two of its four Workers stay free to haul and two wait at far sites for Goods: nobody was left for the site that had all it costs, and the colony built nothing more.</summary>
    [Fact]
    public void ABuilderThatWaitsForGoodsFinishesTheSiteThatHasAll()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers).AtTier(SideId.Cyan, LongTiers.Town).WithGoods(SideId.Cyan, [new(TestColonies.Planks, 200), new(TestColonies.Stone, 200), new(new("glass"), 50)]).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        foreach (EntityId worker in TestColonies.WorkersOf(match)[4..])
        {
            TestHeroes.Kill(match, worker);
        }

        EntityId[] workers = TestColonies.WorkersOf(match);
        for (int i = 0; i < 2; i++)
        {
            EntityId far = Place(match, i == 0 ? TestColonies.Depot : new DefinitionId("house"), 16f, 60f, isFar: true);
            Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Cyan, [workers[i]], far)).Succeeded);
        }

        EntityId near = Place(match, new DefinitionId("market_post"), 8f, 12f, isFar: false);

        Assert.True(stage.RunUntil(() => !match.GetBuilding(near).IsUnderConstruction, 120f), $"{TestColonies.In(match, near, StoreRole.Site)} lies there and nobody builds.");
    }

    private static EntityId Place(Match match, DefinitionId building, float from, float to, bool isFar)
    {
        Vector3 hq = match.GetBuilding(TestColonies.HqOf(match)).Position;
        for (float distance = from; distance <= to; distance += 2f)
        {
            for (int turn = 0; turn < 16; turn++)
            {
                Vector3 at = hq + Vector3.Transform(new Vector3(distance, 0f, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn * MathF.PI / 8f));
                if (TestMatches.Place(match, SideId.Cyan, building, at) is { Succeeded: true } placed && match.Stores!.CircleOf(placed.Created) == null == isFar)
                {
                    return placed.Created;
                }
            }
        }

        throw new InvalidOperationException($"There is no room for a {building}.");
    }

    /// <summary>
    /// Clankers carry Goods on roads only, and here the Ore lies where no hauler goes: without a road to each site, with the last Ore in the wrong building, or with nobody to fetch
    /// what the far Station gathers, the first buildings stay sites for good.
    /// </summary>
    [Fact]
    public void ABotThatCarriesOnRoadsOnlyFinishesItsFirstBuildings()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(6).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions(TestFactions.Clankers, ShippedElarans.Id).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        DefinitionId[] opening = [.. match.FactionOf(SideId.Cyan).BotPlan.Opening.Where(id => match.Definitions.GetBuilding(id).StationGood == null)];

        Assert.True(stage.RunUntil(() => opening.All(id => match.Buildings.Any(building => building.Side == SideId.Cyan && building.Definition == id && building.IsOperational)), 480f),
            $"Still not finished: {string.Join(", ", match.Buildings.Where(building => building.Side == SideId.Cyan && building.IsUnderConstruction).Select(building => building.Definition))}.");
    }

    /// <summary>Who lays roads at once needs the ground in sight, and half-way to a far factory nobody stands: no road would ever join it, and it stand still for good.</summary>
    [Fact]
    public void ABotLooksAtTheWayToAFarFactoryToLayItsRoad()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(TestFactions.Clankers, ShippedElarans.Id).WithGoods(SideId.Cyan, [])
            .WithStation(SideId.Cyan, ShippedGoods.Wood, workers: 2).WithStation(SideId.Cyan, ShippedGoods.Ore, workers: 2).WithStation(SideId.Cyan, ShippedGoods.Crystal, workers: 2).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        BuildingState hq = match.GetBuilding(TestColonies.HqOf(match));
        EntityId factory = ScenarioStaging.AddNearHq(match, SideId.Cyan, TestMatches.MetalFactory, finished: true, reach: 90f, from: 65f);
        Vector3 toFactory = match.GetBuilding(factory).Position - hq.Position;
        EntityId[] passers = [.. Enumerable.Range(1, 5).SelectMany(sixth => ScenarioStaging.SpawnNear(match, SideId.Cyan, TestMatches.CombatRobot, 1, hq.Position + (toFactory * sixth / 6f), 0f))];
        stage.Step();
        foreach (EntityId passer in passers)
        {
            TestHeroes.Kill(match, passer);
        }

        // Only now can it pay for a road.
        ScenarioStaging.SetGoods(match, SideId.Cyan, [new(ShippedGoods.Ore, 200)]);

        Assert.True(stage.RunUntil(() => !match.LacksRoad(SideId.Cyan, hq.Id, factory), 240f), "No road leads there.");
    }

    /// <summary>A colony of few hands that fetched a little of everything would leave its factory a site for minutes.</summary>
    [Fact]
    public void ABotGathersFirstWhatItsSiteWaitsFor()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(TestFactions.Clankers, ShippedElarans.Id).WithGoods(SideId.Cyan, [new(ShippedGoods.Wood, 60), new(ShippedGoods.Crystal, 60)])
            .WithStation(SideId.Cyan, ShippedGoods.Wood, workers: 2).WithStation(SideId.Cyan, ShippedGoods.Ore, workers: 1).WithStation(SideId.Cyan, ShippedGoods.Crystal, workers: 3)
            .WithBuilding(SideId.Cyan, TestMatches.MetalFactory, finished: false).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;

        stage.RunFor(20f);

        Assert.True(GatherersOf(ShippedGoods.Ore) > GatherersOf(ShippedGoods.Wood) + GatherersOf(ShippedGoods.Crystal), $"{GatherersOf(ShippedGoods.Ore)} for Ore, {GatherersOf(ShippedGoods.Wood)} for Wood, {GatherersOf(ShippedGoods.Crystal)} for Crystal.");

        int GatherersOf(DefinitionId good) => match.Units.Count(unit => unit is { Side: SideId.Cyan, Gathering: { Phase: not GatheringPhase.Idle } job }
            && match.Definitions.GetBuilding(match.GetBuilding(job.Station).Definition).StationGood == good);
    }

    /// <summary>Half of eight Workers build and wait for Goods, and half are kept to haul: with nothing left to bring they wait for what hardly anybody gathers.</summary>
    [Fact]
    public void AHaulerWithNothingToBringGathersWhatTheSitesWaitFor()
    {
        ScenarioBuilder builder = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(TestFactions.Clankers, ShippedElarans.Id).WithGoods(SideId.Cyan, []).WithStation(SideId.Cyan, ShippedGoods.Wood).WithStation(SideId.Cyan, ShippedGoods.Ore);
        foreach (string site in new[] { "metal_factory", "robot_factory", "munitions_factory", "crystal_station" })
        {
            builder = builder.WithStep(match => ScenarioStaging.AddNearHq(match, SideId.Cyan, new DefinitionId(site), finished: false, reach: 90f, from: 30f));
        }

        StagedMatch stage = builder.WithBot(SideId.Cyan).Build();

        // With those who were free from the start it takes half as long again.
        Assert.True(stage.RunUntil(() => TestMatches.GoodsOf(stage.Match, SideId.Cyan)[ShippedGoods.Ore] >= 30, 55f), $"It has {TestMatches.GoodsOf(stage.Match, SideId.Cyan)[ShippedGoods.Ore]} Ore.");
    }

    /// <summary>
    /// Everything a colony eats on the Mineral Planet is made, in several steps from Goods that lie far apart. A Bot that only builds what its plan says has used up its opening food
    /// long before, and then nobody works or fights any more.
    /// </summary>
    [Fact]
    public void ABotMakesFoodWhereNothingToEatGrows()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(9).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers).WithBot(SideId.Cyan).Build();
        DefinitionId paste = new("paste");

        Assert.True(stage.RunUntil(() => stage.Match.Buildings.Any(building => building.Side == SideId.Cyan
            && (TestColonies.In(stage.Match, building.Id, StoreRole.OutTray)[paste] > 0 || TestColonies.In(stage.Match, building.Id, StoreRole.Depot)[paste] > 0)), 900f), "It makes no food.");
    }

    /// <summary>
    /// Scrap needs Wood there, or a vent, and no Wood grows on the Mineral Planet. A Bot that spends its opening Scrap on homes, or puts the Scrap Workshop where it stands still, never gets a fighter.
    /// </summary>
    [Fact]
    public void ABotBuildsItsFactoryOnAVentWhereItCannotRunElsewhere()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(7).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions(new DefinitionId("snaggletooths"), TestFactions.Clankers).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;

        Assert.True(stage.RunUntil(() => HasStanding("fight_pit") && match.Buildings.Any(building => building.Side == SideId.Cyan && match.ActiveRecipeOf(building)?.Id == new DefinitionId("scrap_workshop_on_vent")), 900f),
            $"Its Fight Pit stands: {HasStanding("fight_pit")}.");

        bool HasStanding(string id) => match.Buildings.Any(building => building.Side == SideId.Cyan && building.Definition == new DefinitionId(id) && building.IsOperational);
    }

    /// <summary>No site can be seen at the vent nearest to this colony. A scout that is sent there again and again takes minutes longer, or never looks at the next.</summary>
    [Fact]
    public void ABotLooksAtTheNextVentWhereTheNearestHasNoSite()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(13, MatchFormat.FreeForAllFour).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet)
            .WithFactions([.. Enumerable.Repeat(new DefinitionId("snaggletooths"), 4)]).WithBot(SideId.Magenta).Build();

        Assert.True(stage.RunUntil(() => stage.Match.Buildings.Any(building => building.Side == SideId.Magenta && building.Definition == new DefinitionId("scrap_workshop")), 200f), "It found no site for its Scrap Workshop.");
    }

    /// <summary>The only Water there comes out of a factory on a foul pool, and without Water nobody makes food.</summary>
    [Fact]
    public void ABotGetsItsWaterOutOfAFoulPool()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(8).InMode(TestColonies.Mode).InWorld(new DefinitionId("breaker_fields"))
            .WithFactions(new DefinitionId("snaggletooths"), TestFactions.Clankers).WithBot(SideId.Cyan).Build();

        Assert.True(stage.RunUntil(() => stage.Match.Buildings.Any(building => building.Side == SideId.Cyan && building.Definition == new DefinitionId("purifier") && building.IsOperational), 600f), "It built no Purifier.");
    }
}

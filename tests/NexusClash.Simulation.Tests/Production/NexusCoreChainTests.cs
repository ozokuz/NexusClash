using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>
/// The longest chain there is, played on each world: Workers gather the Raw resources, others carry them from
/// building to building (ADR 0024), crewed factories turn them into one another, and a Nexus Core comes out.
/// </summary>
public sealed class NexusCoreChainTests
{
    private static readonly DefinitionId _longCombined = new("long_combined");
    private static readonly DefinitionId _nexusCores = new("nexus_cores");

    /// <summary>Two Smelters: the Steelworks alone takes the Metal of one.</summary>
    private static readonly string[] _factories = ["smelter", "smelter", "steelworks", "parts_workshop", "engine_works", "glassworks", "instrument_maker", "mana_well", "core_foundry"];

    [Fact]
    public void OnTheForestWorldRawResourcesBecomeANexusCore()
    {
        Match match = Begin("forest_world");
        Gather(match, "wood", "ore", "coal", "stone", "crystal");
        AddFactories(match);

        AssertMakesANexusCore(match);
    }

    /// <summary>Nothing there burns but Gas and Sulphur, so what burns Coal elsewhere starts on the Gas of a Gas Rig.</summary>
    [Fact]
    public void OnTheMineralPlanetRawResourcesBecomeANexusCore()
    {
        Match match = Begin("mineral_planet");
        Gather(match, "ore", "stone", "crystal");
        Vector3 vent = new(24f, 0f, -20f);
        match.AddDeposit(new DefinitionId("gas"), vent, 500);
        match.AddBuilding(SideId.Cyan, new DefinitionId("gas_rig"), vent);
        AddFactories(match);

        AssertMakesANexusCore(match);
    }

    private static Match Begin(string world)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord played = shipped.EnvironmentOrDefault(new DefinitionId(world)).PlayedIn(_longCombined);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7)
        {
            Mode = _longCombined,
            Environment = played.Id,
            Factions = [ShippedElarans.Id, ShippedElarans.Id],
            FogOfWar = false,
            MapSize = new Vector2(64f, 64f),
        };
        Match match = new(settings, shipped.ReachableBy([ShippedElarans.Id], played.RawResources.Select(raw => raw.Good), _longCombined, played), TestMaps.FlatPathfinder(64, 64));
        match.StageTier(SideId.Cyan, LongTiers.Capital);
        match.AddBuilding(SideId.Cyan, new DefinitionId("depot"), new Vector3(24f, 0f, -4f));
        return match;
    }

    /// <summary>A Resource Station with three Workers beside a Deposit of each of <paramref name="goods"/>.</summary>
    private static void Gather(Match match, params string[] goods)
    {
        for (int i = 0; i < goods.Length; i++)
        {
            DefinitionId good = new(goods[i]);
            Vector3 at = new(-24f + (i * 9f), 0f, -20f);
            match.AddDeposit(good, at + new Vector3(0f, 0f, -4f), 500);
            EntityId station = match.AddBuilding(SideId.Cyan, match.Definitions.Buildings.First(building => building.StationGood == good).Id, at);
            Send(match, MatchOrderKind.AssignWorker, 3, at + new Vector3(3f, 0f, 0f), station);
        }
    }

    /// <summary>Every factory of the chain, crewed by one Worker.</summary>
    private static void AddFactories(Match match)
    {
        for (int i = 0; i < _factories.Length; i++)
        {
            Vector3 at = new(-24f + (i % 5 * 11f), 0f, i < 5 ? 8f : 20f);
            EntityId building = match.AddBuilding(SideId.Cyan, new DefinitionId(_factories[i]), at);
            Send(match, MatchOrderKind.Crew, 1, at + new Vector3(5f, 0f, 0f), building);
        }
    }

    private static void Send(Match match, MatchOrderKind order, int workers, Vector3 from, EntityId building)
    {
        EntityId[] sent = [.. Enumerable.Range(0, workers).Select(i => match.SpawnUnit(SideId.Cyan, new DefinitionId("human_worker"), from + new Vector3(0f, 0f, i - 1f)))];
        OrderOutcome outcome = TestOrders.For(match, order, sent, building);
        Assert.True(outcome.Succeeded, $"{order} at {match.GetBuilding(building).Definition}: {outcome.Rejection}.");
    }

    private static void AssertMakesANexusCore(Match match)
    {
        EntityId[] takers = [.. match.Buildings.Where(building => building.Side == SideId.Cyan && match.Stores!.At(building.Id) is { InTray: not null } or { Depot: not null }).Select(building => building.Id)];
        EntityId[] haulers = [.. Enumerable.Range(0, 12).Select(i => match.SpawnUnit(SideId.Cyan, new DefinitionId("human_worker"), new Vector3(-20f + (3f * i), 0f, 0f)))];
        TestMatches.RunUntil(match, () => Goods(match)[_nexusCores] > 0 || Haul(match, haulers, takers), 400f);

        Assert.True(Goods(match)[_nexusCores] > 0, $"No Nexus Core after 400 s, only {Goods(match)}.");
    }

    private static bool Haul(Match match, EntityId[] haulers, EntityId[] takers)
    {
        TestColonies.SendHaulers(match, haulers, takers);
        return false;
    }

    private static GoodAmounts Goods(Match match) => TestMatches.GoodsOf(match, SideId.Cyan);
}

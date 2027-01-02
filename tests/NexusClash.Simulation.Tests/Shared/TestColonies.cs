using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using Xunit;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in Long Combined, where Goods lie in trays, Depots and Construction sites (ADR 0024), and what a player does with them there.</summary>
internal static class TestColonies
{
    public static readonly DefinitionId Mode = new("long_combined");
    public static readonly DefinitionId ForestWorld = new("forest_world");
    public static readonly DefinitionId MineralPlanet = new("mineral_planet");
    public static readonly DefinitionId LongFrost = new("long_frost");
    public static readonly DefinitionId RestlessDunes = new("restless_dunes");
    public static readonly DefinitionId DrownedMoor = new("drowned_moor");
    public static readonly DefinitionId CinderReach = new("cinder_reach");
    public static readonly DefinitionId OldWanderer = new("old_wanderer");
    public static readonly DefinitionId Depot = new("depot");
    public static readonly DefinitionId Sawmill = new("sawmill");
    public static readonly DefinitionId Planks = new("planks");
    public static readonly DefinitionId Stone = new("stone");
    public static readonly DefinitionId Mana = new("mana");

    /// <summary>
    /// A match on 64 m of flat ground between two of <paramref name="faction"/> (the Elarans by default), without Deposits. Cyan has its HQ
    /// in the west, with four Workers beside it and its opening Goods in it. Nobody hauls by itself
    /// unless <paramref name="haulers"/> says how many do; null leaves the number a new HQ has. Both Sides are at the last Tier,
    /// where everything is open, unless <paramref name="tier"/> says otherwise.
    /// </summary>
    /// <param name="world">Where it is played; the Forest World by default.</param>
    /// <param name="changes">Numbers to change, as <see cref="DefinitionOverrides"/> reads them.</param>
    public static Match Begin(DefinitionId? faction = null, bool fogOfWar = false, int? haulers = 0, int tier = LongTiers.Capital, DefinitionId? world = null, params string[] changes) =>
        BeginWith(whole => whole, faction, fogOfWar, haulers, tier, world, changes);

    /// <summary><see cref="Begin"/> with the whole catalogue changed by <paramref name="edit"/> before the match takes what it needs of it.</summary>
    public static Match BeginWith(System.Func<MatchDefinitions, MatchDefinitions> edit, DefinitionId? faction = null, bool fogOfWar = false, int? haulers = 0, int tier = LongTiers.Capital, DefinitionId? world = null, params string[] changes)
    {
        DefinitionId seat = faction ?? ShippedElarans.Id;
        MatchDefinitions whole = edit(ShippedDefinitions.Create());
        EnvironmentRecord played = whole.EnvironmentOrDefault(world ?? ForestWorld).PlayedIn(Mode);
        MatchStartSettings settings = SettingsOf(played, seat) with { FogOfWar = fogOfWar, MapSize = new Vector2(64f, 64f) };
        Match match = new(settings, DefinitionOverrides.With(DefinitionsOf(played, seat, whole), changes), TestMaps.FlatPathfinder(64, 64));
        StageTier(match, tier);
        EntityId hq = match.AddBuilding(SideId.Cyan, match.FactionOf(SideId.Cyan).Hq, new Vector3(-20f, 0f, 0f));
        match.Stores!.At(hq)!.Haulers = haulers ?? match.Stores.At(hq)!.Haulers;
        for (int i = 0; i < 4; i++)
        {
            WorkerBeside(match, hq, new Vector3(5f, 0f, (i * 1.5f) - 2f));
        }

        return match;
    }

    /// <summary>The start of a match between two of <paramref name="faction"/> on a generated Map of <paramref name="world"/>, at the last Tier unless <paramref name="tier"/> says otherwise.</summary>
    public static Match BeginOnMap(DefinitionId world, DefinitionId faction, int tier = LongTiers.Capital, float depositYield = 1f)
    {
        EnvironmentRecord played = ShippedDefinitions.Create().EnvironmentOrDefault(world);
        MapGenerationRules rules = played.PlayedIn(Mode).ApplyTo(TestMapRules.Shipped());
        GeneratedMap map = TestMaps.Generate(played.Fit(TestMapSettings.Default, Mode), 4242, rules).Map!;
        Match match = new(SettingsOf(played, faction) with { Map = map, DepositYieldMultiplier = depositYield }, DefinitionsOf(played.PlayedIn(Mode), faction), TestMaps.Pathfinder(map.Terrain));
        StageTier(match, tier);
        return match;
    }

    /// <summary><see cref="Begin"/> on <paramref name="map"/>, whose HQs and opening Units are there from the start.</summary>
    public static Match BeginOn(GeneratedMap map, DefinitionId? faction = null, DefinitionId? world = null, params string[] changes)
    {
        return BeginIn(map, PlayedWorld(world ?? ForestWorld), faction, changes);
    }

    /// <summary>The shipped world <paramref name="world"/> as these matches play it.</summary>
    public static EnvironmentRecord PlayedWorld(DefinitionId world) => ShippedDefinitions.Create().EnvironmentOrDefault(world).PlayedIn(Mode);

    /// <summary><see cref="BeginOn"/> in a world a test has changed.</summary>
    public static Match BeginIn(GeneratedMap map, EnvironmentRecord played, DefinitionId? faction = null, params string[] changes)
    {
        DefinitionId seat = faction ?? ShippedElarans.Id;
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions whole = shipped.With(environments: [.. shipped.Environments.Select(world => world.Id == played.Id ? played : world)]);
        Match match = new(SettingsOf(played, seat) with { Map = map }, DefinitionOverrides.With(DefinitionsOf(played, seat, whole), changes), TestMaps.Pathfinder(map.Terrain));
        StageTier(match, LongTiers.Capital);
        match.Stores!.At(HqOf(match))!.Haulers = 0;
        return match;
    }

    /// <summary>The same ground and HQ for Cyan, which plays <paramref name="own"/>, against <paramref name="rival"/>.</summary>
    public static Match BeginBetween(DefinitionId own, DefinitionId rival)
    {
        EnvironmentRecord played = ShippedDefinitions.Create().EnvironmentOrDefault(ForestWorld).PlayedIn(Mode);
        MatchDefinitions definitions = ShippedDefinitions.Create().ReachableBy([own, rival], played.RawResources.Select(raw => raw.Good), Mode, played);
        Match match = new(SettingsOf(played, own) with { Factions = [own, rival], MapSize = new Vector2(64f, 64f) }, definitions, TestMaps.FlatPathfinder(64, 64));
        StageTier(match, LongTiers.Capital);
        match.AddBuilding(SideId.Cyan, match.FactionOf(SideId.Cyan).Hq, new Vector3(-20f, 0f, 0f));
        return match;
    }

    private static void StageTier(Match match, int tier)
    {
        match.StageTier(SideId.Cyan, tier);
        match.StageTier(SideId.Orange, tier);
    }

    private static MatchStartSettings SettingsOf(EnvironmentRecord world, DefinitionId faction) => new(MatchFormat.OneVsOne, 7)
    {
        Mode = Mode,
        Environment = world.Id,
        Factions = [faction, faction],
        FogOfWar = false,
    };

    private static MatchDefinitions DefinitionsOf(EnvironmentRecord world, DefinitionId faction, MatchDefinitions? whole = null) =>
        (whole ?? ShippedDefinitions.Create()).ReachableBy([faction], world.RawResources.Select(raw => raw.Good), Mode, world);

    public static EntityId HqOf(Match match) => match.StartingHqOf(SideId.Cyan);

    public static EntityId[] WorkersOf(Match match) => [.. match.Units.Where(unit => unit.Side == SideId.Cyan && unit.Gathering != null).Select(unit => unit.Id)];

    /// <summary>A Worker of Cyan's Faction standing <paramref name="aside"/> of <paramref name="building"/>'s middle.</summary>
    public static EntityId WorkerBeside(Match match, EntityId building, Vector3 aside)
    {
        return match.SpawnUnit(SideId.Cyan, WorkerOf(match), match.GetBuilding(building).Position + aside);
    }

    /// <summary>Two more Workers stand beside <paramref name="building"/> and go in as its crew.</summary>
    public static EntityId[] Crew(Match match, EntityId building)
    {
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => WorkerBeside(match, building, new Vector3(3.5f, 0f, i)))];
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, crew, building).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => AreInside(match, building, crew), 15f));
        return crew;
    }

    public static bool AreInside(Match match, EntityId building, EntityId[] units) => units.All(match.UnitsInsideOf(building).Select(unit => unit.Id).Contains);

    public static DefinitionId WorkerOf(Match match) => match.Definitions.Units.First(unit => unit.Gathering != null && unit.Hero == null).Id;

    /// <summary>What lies in the <paramref name="role"/> store of <paramref name="building"/>; nothing when it has none.</summary>
    public static GoodAmounts In(Match match, EntityId building, StoreRole role) =>
        match.Stores!.At(building)?[role] is GoodsStore store ? match.Stores.HeldIn(store) : [];

    /// <summary>Uses up everything in the Depot or the Out-tray of <paramref name="building"/>, or all of <paramref name="only"/>.</summary>
    public static void Empty(Match match, EntityId building, DefinitionId? only = null)
    {
        foreach (GoodAmount held in new[] { StoreRole.Depot, StoreRole.OutTray }.SelectMany(role => In(match, building, role)).Where(held => only == null || held.Good == only))
        {
            match.Stores!.Note(GoodsFlow.Used, [held with { Amount = match.Stores.TakeSupply(building, held.Good, held.Amount) }]);
        }
    }

    public static OrderOutcome Carry(Match match, EntityId[] workers, EntityId to, EntityId from = default, DefinitionId? good = null) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Carry(SideId.Cyan, workers, to, from, good));

    /// <summary>Places <paramref name="building"/>, brings it its bill from wherever the Goods lie and builds it with <paramref name="workers"/>; fails when that takes longer than <paramref name="maxSeconds"/>.</summary>
    public static EntityId Construct(Match match, DefinitionId building, Vector3 at, EntityId[] workers, float maxSeconds = 120f)
    {
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, building, at);
        Assert.True(placed.Succeeded, $"{building} was refused: {placed.Rejection}.");
        EntityId site = placed.Created;
        OrderOutcome carried = Carry(match, workers, site);
        Assert.True(carried.Succeeded, $"Nobody carries to {building}: {carried.Rejection}.");
        TestOrders.Queue(match, MatchOrderKind.Build, workers, site);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, maxSeconds),
            $"{building} has only {In(match, site, StoreRole.Site)} and stands at {match.GetBuilding(site).ConstructionElapsed:0.0} s.");
        return site;
    }

    /// <summary>
    /// What Carts will do between Depots one day (#171), done by Orders: <paramref name="haulers"/> without a job carry to the next of
    /// <paramref name="takers"/> that lacks something. Call it now and then while the match runs.
    /// </summary>
    public static void SendHaulers(Match match, IReadOnlyList<EntityId> haulers, IReadOnlyList<EntityId> takers)
    {
        for (int i = 0; i < haulers.Count; i++)
        {
            if (match.IsUnitIdle(haulers[i]))
            {
                match.Submit(SideId.Cyan, MatchOrder.Carry(SideId.Cyan, [haulers[i]], takers[(i + (int)(match.Tick / TickRate.TicksPerSecond)) % takers.Count]));
            }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>A building deep in a wood, and the way its Workers cut to it (<see cref="BuildingState.Way"/>).</summary>
public sealed class SiteWayTests
{
    private const ulong Guest = 2;
    private const float SecondsEach = 5f;

    private static readonly FillRecord _grove = new()
    {
        Id = new DefinitionId("grove"),
        Good = ShippedGoods.Ore,
        FootprintCells = 3,
        Light = new(30, 25),
        Medium = new(45, 25),
        Dense = new(60, 25),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = SecondsEach,
        BlocksSight = true,
        SightDepth = 4f,
    };

    private static readonly Vector3 _deep = new(1f, 0f, 1f);

    /// <summary>One Order is enough, and exactly what the preview marked is felled, on the Host and at a Guest. A Worker who takes over goes on with the same way, after a Keyframe too.</summary>
    [Fact]
    public void WorkersCutTheWayThatThePreviewShows()
    {
        Match match = NewMatch();
        EntityId[] wood = Wood(match);
        EntityId[] workers = [Worker(match, new Vector3(0f, 0f, -15f)), Worker(match, new Vector3(2f, 0f, -15f))];
        TestMatches.RunTicks(match, 1);
        EntityId[] offered = Offered(match, _deep);
        Assert.True(offered.Length is >= 5 and <= 9, string.Join(' ', offered.Select(id => match.GetDeposit(id).Position)));

        BuildingState site = Place(match, _deep);
        Assert.Equal(offered, MarkedFor(match, SideId.Cyan));
        Assert.Empty(MarkedFor(match, SideId.Orange));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [workers[0]], site.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Fallen(match, wood).Length == 2, 60f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, workers[0]));
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        TestKeyframes.AssertPlaysOn(match, () => NewMatch(), each =>
        {
            BuildingState its = each.GetBuilding(site.Id);
            Assert.True(TestOrders.For(each, MatchOrderKind.Build, [workers[1]], its.Id).Succeeded);
            Assert.True(TestMatches.RunUntil(each, () => !its.IsUnderConstruction, 150f));
            Assert.Equal(offered, Fallen(each, wood));
        });
    }

    /// <summary>A piece nobody has seen is in no count and no mark, though it stands on the way. Once the Worker finds it the way is found again, and whatever falls was marked first, and counted at the site.</summary>
    [Fact]
    public void AWayIsFoundAgainAtAPieceNobodyHadSeen()
    {
        Match match = NewMatch(fogOfWar: true, _grove with { SightDepth = 2f });
        EntityId[] wood = Wood(match);
        match.StageCleared(new Vector3(-0.5f, 0f, 1f), new Vector2(3f, 2f));
        EntityId onGround = match.AddFill(_grove.Id, new Vector3(0.5f, 0f, 0.5f), FillDensity.Dense);
        match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-3f, 0f, 1f));
        match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(3.3f, 0f, 1f));
        EntityId worker = Worker(match, new Vector3(0f, 0f, -15f));
        EntityId[] cleared = Fallen(match, wood);
        TestMatches.RunTicks(match, 1);
        EntityId[] offered = Offered(match, _deep);
        Assert.Contains(onGround, offered);
        Assert.All(offered, id => Assert.True(match.Fog.TeamOf(SideId.Cyan).HasDiscoveredDeposit(id)));

        BuildingState site = Place(match, _deep);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site.Id).Succeeded);
        HashSet<EntityId> marked = [];
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            marked.UnionWith(MarkedFor(match, SideId.Cyan));
            if (site.IsUnderConstruction && match.Tick % TickRate.TicksPerSecond == 0)
            {
                Assert.Equal(MarkedFor(match, SideId.Cyan), Offered(match, _deep, isSite: true));
            }

            return !site.IsUnderConstruction;
        }, 240f));
        EntityId[] fallen = [.. Fallen(match, [.. wood, onGround]).Except(cleared)];
        Assert.True(fallen.Length > offered.Length);
        Assert.Subset(marked, fallen.ToHashSet());
    }

    /// <summary>A second site nearby goes by the way of the first as far as it can. When the first is cancelled its own part is left alone, and the second still gets built.</summary>
    [Fact]
    public void SitesShareAWayAndEachKeepsItWhenTheOtherIsCancelled()
    {
        Match match = NewMatch();
        EntityId[] wood = Wood(match);
        EntityId worker = Worker(match, new Vector3(0f, 0f, -15f));
        TestMatches.RunTicks(match, 1);
        BuildingState first = Place(match, _deep);
        Vector3 beside = new(6f, 0f, 1f);
        EntityId[] offered = Offered(match, beside);
        BuildingState second = Place(match, beside);
        Assert.True(first.Way.Count(second.Way.Contains) >= 3);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], first.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Fallen(match, wood).Length == 1, 30f));

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, first.Id).Succeeded);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.True(match.IsUnitIdle(worker));
        Assert.Single(Fallen(match, wood));

        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], second.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !second.IsUnderConstruction, 150f));
        Assert.Equal(offered, Fallen(match, wood));
    }

    /// <summary>Whoever is sent from the far side of the wood begins there. A way that somebody else opens meanwhile is taken, and the rest of the wood stays.</summary>
    [Fact]
    public void AWayBeginsWhereItsWorkersAreAndEndsWhenAnotherIsOpen()
    {
        Match match = NewMatch();
        EntityId[] wood = Wood(match);
        match.StageCleared(new Vector3(-0.5f, 0f, 8.5f), Vector2.One);
        EntityId behind = Worker(match, new Vector3(-0.5f, 0f, 8.5f));
        TestMatches.RunTicks(match, 1);
        BuildingState site = Place(match, _deep);
        int before = Fallen(match, wood).Length;
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [behind], site.Id).Succeeded);
        Assert.NotEmpty(site.Way);
        Assert.All(site.Way, id => Assert.True(match.GetDeposit(id).Position.Z > 0f));

        match.StageCleared(new Vector3(-0.5f, 0f, 5.5f), Vector2.One);
        Assert.True(TestMatches.RunUntil(match, () => site.Way.Count == 0, 5f));
        int onGround = Offered(match, _deep, isSite: true).Length;
        Assert.True(TestMatches.RunUntil(match, () => !site.IsUnderConstruction, 90f));
        Assert.Equal(before + 1 + onGround, Fallen(match, wood).Length);
    }

    /// <summary>The way begins at the HQ for whoever can get to its start. Selected Workers who can't are shown their own before the building is placed, and that one is marked and cut.</summary>
    [Fact]
    public void ThePreviewShowsTheWayOfTheWorkersWhoAreChosen()
    {
        Match match = NewMatch();
        EntityId[] wood = Wood(match);
        Vector3 corner = new(-11.5f, 0f, -11.5f);
        match.StageCleared(corner, new Vector2(8f, 8f));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, corner);
        Vector3 pocket = new(-0.5f, 0f, 8.5f);
        match.StageCleared(pocket, Vector2.One);
        EntityId front = Worker(match, new Vector3(0f, 0f, -15f));
        EntityId behind = Worker(match, pocket);
        EntityId[] cleared = Fallen(match, wood);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        EntityId[] fromHq = Offered(match, _deep);
        Assert.Equal(fromHq, Offered(match, _deep, chosen: [front, behind]));
        EntityId[] offered = Offered(match, _deep, chosen: [behind]);
        Assert.NotEqual(fromHq, offered);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, TestMatches.OreStation, PlacementAt(match, _deep), [behind])).Succeeded);
        BuildingState site = match.Buildings[^1];
        Assert.Equal(offered, MarkedFor(match, SideId.Cyan));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [behind], site.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !site.IsUnderConstruction, 150f));
        Assert.Equal(offered, Fallen(match, wood).Except(cleared));
    }

    /// <summary>No way goes through buildings, so behind a closed ring of them nothing can be placed. When the ring closes later the Workers stop, and only their Side is told.</summary>
    [Fact]
    public void WithoutAnyWayASiteIsRefusedOrItsWorkersStop()
    {
        Match match = NewMatch();
        Wood(match);
        EntityId worker = Worker(match, new Vector3(0f, 0f, -15f));
        TestMatches.RunTicks(match, 1);
        BuildingState site = Place(match, _deep);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site.Id).Succeeded);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        // One metre of rock is left to cut between each two, and nobody cuts through a corner.
        for (int i = -8; i <= 8; i += 2)
        {
            foreach (Vector3 at in new[] { new Vector3(i, 0f, -8f), new Vector3(i, 0f, 8f), new Vector3(-8f, 0f, i), new Vector3(8f, 0f, i) })
            {
                match.StageCleared(at, Vector2.One);
                match.AddBuilding(SideId.Cyan, TestMatches.Turret, at);
            }
        }

        Assert.Equal(PlacementRejection.NoWayThere, AnswerAt(match, new Vector3(1f, 0f, 1f) + new Vector3(0f, 0f, 4f)));
        List<TickEvent> told = [];
        for (int i = 0; i < 30 * TickRate.TicksPerSecond && !match.IsUnitIdle(worker); i++)
        {
            told.AddRange(ScenarioKeyframes.Step(match).Events);
        }

        Assert.True(match.IsUnitIdle(worker));
        Assert.Equal(site.Id, Assert.Single(told.OfType<SiteWayLost>()).Site);
        Assert.True(site.IsUnderConstruction);
    }

    /// <summary>A piece that fell out of sight still stands for the Team: neither its preview nor the answer tells that the way is open. A stake needs an open way, as somebody walks there to set it.</summary>
    [Fact]
    public void WhatFallsOutOfSightStaysOnTheWayUntilSomebodyLooks()
    {
        Match match = NewMatch(fogOfWar: true, _grove with { SightDepth = 2f });
        EntityId[] wood = Wood(match);
        match.StageCleared(Vector3.Zero, new Vector2(7f, 7f));
        match.AddFill(_grove.Id, new Vector3(0.5f, 0f, 0.5f), FillDensity.Dense);
        Worker(match, new Vector3(0f, 0f, -15f));
        EntityId[] scouts = [.. from x in new[] { -5f, 0f, 5f } from z in new[] { -5f, 0f, 5f } where x != 0f || z != 0f select match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(x, 0f, z))];
        TestMatches.RunTicks(match, 1);
        EntityId[] offered = Offered(match, _deep);
        EntityId last = Assert.Single(offered, wood.Contains);
        Assert.Equal(PlacementRejection.NoWayThere, AnswerAt(match, _deep, PlacementPurpose.Stake));

        foreach (EntityId scout in scouts)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, scout));
        }

        TestMatches.RunTicks(match, 1);
        Vector3 gap = match.GetDeposit(last).Position;
        match.StageCleared(gap, Vector2.One);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(offered, Offered(match, _deep));
    }

    /// <summary>On the Maps players get, with their Glades, Cliffs and deposits, whatever a way says is enough: once its pieces are gone Units do walk there, without going through a Glade.</summary>
    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void OnARealMapAWayReallyOpens(string environment)
    {
        MatchDefinitions shipped = FilledMaps.Definitions;
        EnvironmentRecord world = shipped.EnvironmentOrDefault(new DefinitionId(environment));
        EnvironmentRecord played = world.PlayedIn(TestColonies.Mode);
        MatchDefinitions definitions = shipped.ReachableBy([ShippedElarans.Id], played.RawResources.Select(raw => raw.Good), TestColonies.Mode, world);
        GeneratedMap map = TestMaps.Generate(world.Fit(TestMapSettings.Standard(MapShape.Square, 128, 128) with { FillDensity = FillDensity.Dense }, TestColonies.Mode), 4242, definitions.ModeOrDefault(TestColonies.Mode).ApplyTo(played.ApplyTo(TestMapRules.Shipped()))).Map!;
        Match match = new(
            new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = TestColonies.Mode, Environment = world.Id, Factions = [ShippedElarans.Id, ShippedElarans.Id], Map = map, FogOfWar = false },
            definitions,
            TestMaps.Pathfinder(map.Terrain));
        Assert.NotEmpty(match.Glades);
        EntityId walker = match.Units.First(unit => unit.Side == SideId.Cyan && definitions.GetUnit(unit.Definition).CanBuild).Id;
        BuildingRecord station = definitions.Buildings.First(building => building.Id.Value.EndsWith("_station", System.StringComparison.Ordinal));
        TestMatches.RunTicks(match, 1);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        SiteWays known = new();
        List<(NavFootprint Ground, EntityId[] Pieces)> sites = [];
        foreach (DepositState piece in match.Deposits.Where(deposit => deposit.Fill != null))
        {
            BuildPlacement place = match.BuildGrid.Near(station, piece.Position);
            NavFootprint ground = new(match.BuildGrid.CenterOf(station, place), BuildGrid.FootprintOf(station, place.Rotation));
            if (known.WayTo(view, definitions, match.Settings, SideId.Cyan, ground) is { Count: > 0 })
            {
                sites.Add((ground, [.. ClearingPreview.ForBuilding(view, definitions, match.Settings, SideId.Cyan, station.Id, place, known).Pieces.Select(each => each.Id)]));
            }
        }

        // Far apart, so that one doesn't open the way to the next.
        Assert.True(sites.Count >= 6, $"{sites.Count} deep sites");
        for (int i = 0; i < 6; i++)
        {
            (NavFootprint ground, EntityId[] pieces) = sites[i * (sites.Count - 1) / 5];
            Assert.False(match.TryValidateDestination(walker, ground.Center, out _, out _, 0.5f));
            foreach (EntityId piece in pieces)
            {
                match.ExtractFromDeposit(piece, int.MaxValue);
            }

            TestMatches.RunTicks(match, TickRate.TicksPerSecond);
            Assert.True(match.TryValidateDestination(walker, ground.Center, out _, out _, 0.5f), $"No way to {ground.Center}");
        }
    }

    /// <summary>Animals make way for whoever cuts one, in a pocket on it as well as round a Worker who is walled in with them. Those that defend food beside it don't mind: nobody gathers or builds there.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AnimalsStopNobodyWhoCutsAWay(bool defends, bool walledIn)
    {
        WildlifeRecord animal = new()
        {
            Unit = TestWildlife.Strong.Id,
            Habit = defends ? new DefendsFood { Foods = [ShippedGoods.Wood], Radius = 5f, Reach = 9f, EatSeconds = 100f, LeavesShare = 0.9f } : new WaitsForLone { Radius = 0.1f, Reach = 0.1f, TogetherRadius = 1f },
            Count = 4,
        };
        Match match = NewMatch(animal: animal);
        Wood(match);
        Vector3 pocket = new(defends ? 5.5f : -0.5f, 0f, -9.5f);
        match.StageCleared(pocket, Vector2.One);
        if (defends)
        {
            match.AddDeposit(ShippedGoods.Wood, pocket, 100);
        }

        match.StageWildlife(animal.Unit, pocket);
        EntityId worker = Worker(match, walledIn ? pocket + new Vector3(0f, 0f, -1f) : new Vector3(0f, 0f, -15f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        BuildingState site = Place(match, _deep);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site.Id).Succeeded);
        if (defends)
        {
            Assert.Contains(site.Way, id => Vector3.Distance(match.GetDeposit(id).Position, pocket) < 5f);
        }

        Assert.True(TestMatches.RunUntil(match, () => !site.IsUnderConstruction, 150f), "The animals hold it up.");
        Assert.Equal(match.GetUnit(worker).MaxHp, match.GetUnit(worker).Hp);
        Assert.Equal(4, TestWildlife.Animals(match).Length);
    }

    private static PlacementRejection AnswerAt(Match match, Vector3 at, PlacementPurpose purpose = PlacementPurpose.Site)
    {
        BuildPlacement place = PlacementAt(match, at);
        PlacementRejection answer = match.CheckPlacement(SideId.Cyan, TestMatches.OreStation, place, purpose).Rejection;
        Assert.Equal(answer, PlacementPreview.Check(AtGuest(match, SideId.Cyan), match.Definitions, match.Settings, SideId.Cyan, TestMatches.OreStation, place, purpose).Rejection);
        return answer;
    }

    private static BuildPlacement PlacementAt(Match match, Vector3 at) => match.BuildGrid.Near(match.Definitions.GetBuilding(TestMatches.OreStation), at);

    private static BuildingState Place(Match match, Vector3 at)
    {
        Assert.Equal(PlacementRejection.None, AnswerAt(match, at));
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.OreStation, PlacementAt(match, at)).Succeeded);
        return match.Buildings[^1];
    }

    /// <summary>What the preview counts for an Ore Station, in entity-id order; the same at the Host and at a Guest.</summary>
    private static EntityId[] Offered(Match match, Vector3 at, bool isSite = false, EntityId[]? chosen = null)
    {
        EntityId[][] offers = [.. new[] { Observer.Observe(match, Viewer.Of(SideId.Cyan)), AtGuest(match, SideId.Cyan) }.Select(view => Pieces(view).Select(piece => piece.Id).Order().ToArray())];
        Assert.Equal(offers[0], offers[1]);
        return offers[0];

        IReadOnlyList<DepositView> Pieces(MatchView view) => (isSite
            ? ClearingPreview.ForSite(view, match.Definitions, match.Settings, view.Buildings.Single(building => building.IsUnderConstruction == true))
            : ClearingPreview.ForBuilding(view, match.Definitions, match.Settings, SideId.Cyan, TestMatches.OreStation, PlacementAt(match, at), new SiteWays(), chosen)).Pieces;
    }

    private static EntityId[] MarkedFor(Match match, SideId side)
    {
        MatchView view = AtGuest(match, side);
        GroundToClear ground = GroundToClear.Of(view, match.Definitions, match.Settings)!;
        return [.. view.Deposits.Where(piece => !piece.IsDepleted && ground.Holds(piece)).Select(piece => piece.Id).Order()];
    }

    private static MatchView AtGuest(Match match, SideId side)
    {
        SnapshotOutbox host = new();
        host.Begin([Guest]);
        return new SnapshotInbox().Read(host.Next(Guest, Observer.Observe(match, Viewer.Of(side)), [])).View;
    }

    private static EntityId[] Fallen(Match match, EntityId[] wood) => [.. wood.Where(id => match.GetDeposit(id).IsDepleted)];

    private static EntityId Worker(Match match, Vector3 at) => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, at);

    /// <summary>A closed wood of 27 by 27 metres round the middle of the Map.</summary>
    private static EntityId[] Wood(Match match) =>
        [.. from z in Enumerable.Range(0, 9) from x in Enumerable.Range(0, 9) select match.AddFill(_grove.Id, new Vector3(-12.5f + (3f * x), 0f, -12.5f + (3f * z)), FillDensity.Dense)];

    private static Match NewMatch(bool fogOfWar = false, FillRecord? fill = null, WildlifeRecord? animal = null) => TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: TestMatches.Definitions().With(
        units: animal == null ? null : [.. TestMatches.Definitions().Units, TestWildlife.Strong],
        modes: [TestMatches.ShortCombat],
        environments: [TestMatches.Forest with { Fills = [fill ?? _grove], Wildlife = animal == null ? [] : [animal] }]));
}

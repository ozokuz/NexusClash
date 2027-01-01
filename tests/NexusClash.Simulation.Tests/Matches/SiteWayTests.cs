using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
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

    /// <summary>A piece nobody has seen is in no count and no mark, though it stands on the way. Once the Worker finds it the way is found again, and whatever falls was marked first.</summary>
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

    private static PlacementRejection AnswerAt(Match match, Vector3 at)
    {
        PlacementRejection answer = match.CheckPlacement(SideId.Cyan, TestMatches.OreStation, at).Rejection;
        Assert.Equal(answer, PlacementPreview.Check(AtGuest(match, SideId.Cyan), match.Definitions, match.Settings, SideId.Cyan, TestMatches.OreStation, at).Rejection);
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
    private static EntityId[] Offered(Match match, Vector3 at, bool isSite = false)
    {
        EntityId[][] offers = [.. new[] { Observer.Observe(match, Viewer.Of(SideId.Cyan)), AtGuest(match, SideId.Cyan) }.Select(view => Pieces(view).Select(piece => piece.Id).Order().ToArray())];
        Assert.Equal(offers[0], offers[1]);
        return offers[0];

        IReadOnlyList<DepositView> Pieces(MatchView view) => (isSite
            ? ClearingPreview.ForSite(view, match.Definitions, match.Settings, view.Buildings.Single(building => building.IsUnderConstruction == true))
            : ClearingPreview.ForBuilding(view, match.Definitions, match.Settings, SideId.Cyan, TestMatches.OreStation, PlacementAt(match, at), new SiteWays())).Pieces;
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

    private static Match NewMatch(bool fogOfWar = false, FillRecord? fill = null) => TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: TestMatches.Definitions().With(
        modes: [TestMatches.ShortCombat],
        environments: [TestMatches.Forest with { Fills = [fill ?? _grove] }]));
}

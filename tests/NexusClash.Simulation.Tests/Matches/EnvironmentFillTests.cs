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

/// <summary>
/// What an Environment says of its own Deposits: a fill whose pieces have a footprint and rules of their own, whatever is true of the Good they give, and
/// the Yield of the rest. Here a grove gives Ore and grows back, and scree gives nothing, isn't gathered and never comes back.
/// </summary>
public sealed class EnvironmentFillTests
{
    private const ulong Guest = 2;

    private static readonly DefinitionId _shade = new("shade");

    private static readonly FillRecord _grove = new()
    {
        Id = new DefinitionId("grove"),
        Good = ShippedGoods.Ore,
        FootprintCells = 3,
        Light = new(30, 40),
        Medium = new(45, 30),
        Dense = new(60, 30),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = 24f,
        IsGathered = true,
        Returns = FillReturn.GrowsBack,
        Covers = [new CoverRecord { Kind = _shade, Shape = CoverShape.Around, Share = 100, Reach = 3f }],
    };

    private static readonly FillRecord _scree = new()
    {
        Id = new DefinitionId("scree"),
        Good = ShippedGoods.Ore,
        FootprintCells = 3,
        Light = new(25, 5),
        Medium = new(40, 3),
        Dense = new(50, 0),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = 45f,
    };

    // An emptied grove is back after 5 s, but one that is being cleared hardly grows.
    private static readonly DepositGrowthRecord _growth = new() { HealthyShare = 0.25f, RefillSeconds = 3000f, SlowRefillSeconds = 3000f, ReturnSeconds = 5f, ReturnShare = 0.1f, SteadySeconds = 50f };

    // The middle of a cell, where a piece of three by three cells lies: from -1 to 2.
    private static readonly Vector3 _spot = new(0.5f, 0f, 0.5f);

    /// <summary>A piece from -1 to 2 beside an ordinary Deposit from 3 to 5: each closes its own ground, and a 2 by 2 building keeps a cell's gap from either or has the piece cleared for it, in the match and in the preview.</summary>
    [Fact]
    public void APieceClosesItsOwnNineCellsBesideADepositOfFour()
    {
        Match match = NewMatch();
        EntityId piece = match.AddFill(_grove.Id, new Vector3(0.3f, 0f, 0.8f), FillDensity.Dense);
        EntityId ore = match.AddDeposit(ShippedGoods.Ore, new Vector3(4f, 0f, 0f), 50);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 10f));

        Assert.Equal(new NavFootprint(_spot, new Vector2(3f, 3f)), match.Pathfinder.Footprints[piece]);
        Assert.Equal(new NavFootprint(new Vector3(4f, 0f, 0f), new Vector2(2f, 2f)), match.Pathfinder.Footprints[ore]);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        int[] open = [.. Enumerable.Range(-5, 14).Where(x =>
        {
            Vector3 at = new(x, 0f, 0f);
            PlacementRejection answer = match.CheckPlacement(SideId.Cyan, TestMatches.Turret, at).Rejection;
            Assert.Equal(answer, PlacementPreview.Check(view, match.Definitions, match.Settings, SideId.Cyan, TestMatches.Turret, at).Rejection);
            Assert.True(answer is PlacementRejection.None or PlacementRejection.BlockedByDeposit);
            BuildPlacement place = match.BuildGrid.Near(match.Definitions.GetBuilding(TestMatches.Turret), at);
            bool isOnPiece = match.NeedsClearing(SideId.Cyan, TestMatches.Turret, place);
            Assert.Equal(isOnPiece ? [piece] : [], ClearingPreview.ForBuilding(view, match.Definitions, match.Settings, SideId.Cyan, TestMatches.Turret, place, new SiteWays()).Pieces.Select(found => found.Id));
            return answer == PlacementRejection.None && !isOnPiece;
        })];
        Assert.Equal([-5, -4, -3, 7, 8], open);
    }

    /// <summary>A Worker of an Ore Station stands at the edge of the piece, takes its time for 30 Ore in three loads, and passes over the scree nearer by.</summary>
    [Fact]
    public void AStationClearsTheFillThatIsGatheredAtItsPaceAndLeavesTheOtherAlone()
    {
        Match match = NewMatch();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(-8.5f, 0f, 0.5f));
        EntityId scree = match.AddFill(_scree.Id, new Vector3(-4.5f, 0f, 0.5f), FillDensity.Light);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-4f, 0f, 4f));
        Assert.Equal(OrderRejection.NoReachableDeposit, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Rejection);

        EntityId piece = match.AddFill(_grove.Id, _spot, FillDensity.Dense);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        int gathering = 0;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            gathering += match.GetUnit(worker).Gathering!.Phase == GatheringPhase.Gathering ? 1 : 0;
            return match.GetDeposit(piece).IsDepleted;
        }, 90f));

        Assert.Equal(_grove.SecondsToRemove, gathering * TickRate.TickSeconds, 0.5f);
        Assert.Equal(5, match.GetDeposit(scree).RemainingYield);
        Assert.False(match.Pathfinder.Footprints.ContainsKey(piece));
    }

    /// <summary>What holds nothing isn't used up: it stands in the way until somebody removes it, and then stays gone, while the grove beside it comes back.</summary>
    [Fact]
    public void APieceThatGivesNothingStandsUntilItIsRemoved()
    {
        Match match = NewMatch();
        EntityId scree = match.AddFill(_scree.Id, _spot, FillDensity.Dense);
        EntityId grove = match.AddFill(_grove.Id, new Vector3(8.5f, 0f, 0.5f), FillDensity.Dense);
        TestMatches.RunTicks(match, TestRecipes.Ticks(1f));

        Assert.False(match.GetDeposit(scree).IsDepleted);
        BuildPlacement over = match.BuildGrid.Near(match.Definitions.GetBuilding(TestMatches.Turret), Vector3.Zero);
        Assert.True(match.NeedsClearing(SideId.Cyan, TestMatches.Turret, over));

        Assert.Equal(0, match.ExtractFromDeposit(scree, 1));
        match.ExtractFromDeposit(grove, 30);
        TestMatches.RunTicks(match, TestRecipes.Ticks(4f));

        Assert.True(match.GetDeposit(scree).IsDepleted && match.GetDeposit(grove).IsDepleted);
        Assert.False(match.NeedsClearing(SideId.Cyan, TestMatches.Turret, over));

        TestMatches.RunTicks(match, TestRecipes.Ticks(4f));

        Assert.True(match.GetDeposit(scree).IsDepleted);
        Assert.False(match.GetDeposit(grove).IsDepleted);
        Assert.True(match.Pathfinder.Footprints.ContainsKey(grove));
    }

    /// <summary>A restored match and a Guest know which fill a piece is of, its footprint, whether Stations gather it and that an empty-handed one stands, or stood when the Team last looked.</summary>
    [Fact]
    public void AKeyframeAndAGuestKeepWhatAPieceIs()
    {
        Match match = NewMatch(fogOfWar: true);
        EntityId scree = match.AddFill(_scree.Id, _spot, FillDensity.Dense);
        match.AddFill(_grove.Id, new Vector3(4.5f, 0f, 0.5f), FillDensity.Dense);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(0f, 0f, 5f), 50);
        EntityId scout = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-3f, 0f, 3f));
        match.Fog.Refresh();
        SnapshotOutbox host = new();
        SnapshotInbox guest = new();
        MatchView Received(Match from)
        {
            MatchView view = Observer.Observe(from, Viewer.Of(SideId.Cyan));
            host.Begin([Guest]);
            MatchView received = guest.Read(host.Next(Guest, view, [])).View;
            Assert.Equal(view with { Fog = null }, received);
            return received;
        }

        Assert.Equal([_scree.Id, _grove.Id, null], Received(match).Deposits.Select(deposit => deposit.Fill));
        Assert.Equal([3f, 3f, 2f], Received(match).Deposits.Select(deposit => deposit.Footprint.X));
        Assert.Equal([false, true, true], Received(match).Deposits.Select(deposit => deposit.IsForStations));

        // Removed while nobody looks.
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, scout));
        TestMatches.RunTicks(match, TestRecipes.Ticks(2f));
        match.ExtractFromDeposit(scree, 1);
        TestMatches.RunTicks(match, 1);
        Match restored = ScenarioKeyframes.TwinOf(match);

        Assert.Equal(match.Deposits.Select(deposit => (deposit.Fill, deposit.Footprint, deposit.IsDepleted)), restored.Deposits.Select(deposit => (deposit.Fill, deposit.Footprint, deposit.IsDepleted)));
        Assert.False(Received(restored).Deposits[0].IsDepleted);

        restored.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-3f, 0f, 3f));
        restored.Fog.Refresh();
        Assert.True(Received(restored).Deposits[0].IsDepleted);
    }

    [Fact]
    public void APieceGivesTheCoverOfItsFillAndNotOfItsGood()
    {
        Match match = NewMatch();
        match.AddFill(_grove.Id, _spot, FillDensity.Dense);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(-10f, 0f, 0f), 50);
        TestMatches.RunTicks(match, 1);

        // Three metres beyond the edge, which is at 2.
        Assert.True(match.Cover!.IsCovered(_shade, new Vector3(4.5f, 0f, 0.5f), match.TeamOf(SideId.Cyan)));
        Assert.False(match.Cover.IsCovered(_shade, new Vector3(-8.5f, 0f, 0f), match.TeamOf(SideId.Cyan)));
    }

    /// <summary>170 Ore in this world in place of the Good's 200, both before the Deposit yield setting. Wood keeps the Good's.</summary>
    [Fact]
    public void AnEnvironmentSetsTheYieldOfItsOwnDeposits()
    {
        RawResourceRules ore = new() { Good = ShippedGoods.Ore, Deposits = new DepositCountRange(1, 1), ClusterRadius = 1f, Yield = 170 };
        EnvironmentRecord world = TestMatches.Forest with { RawResources = [ore, ore with { Good = ShippedGoods.Wood, Yield = 0 }] };
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, 4242, OpenCountry.MapRules).Map!;
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 4242) { Map = map, DepositYieldMultiplier = 0.5f };

        Match match = new(settings, TestMatches.Definitions().With(environments: [world]), TestMaps.Pathfinder(map.Terrain));

        Assert.All(match.Deposits.Where(deposit => deposit.Good == ShippedGoods.Ore), deposit => Assert.Equal(85, deposit.MaxYield));
        Assert.All(match.Deposits.Where(deposit => deposit.Good == ShippedGoods.Wood), deposit => Assert.Equal(TestMatches.WoodYield / 2, deposit.MaxYield));
    }

    private static Match NewMatch(bool fogOfWar = false) => TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: TestMatches.Definitions().With(
        modes: [TestMatches.ShortCombat with { DepositGrowth = _growth }],
        environments: [TestMatches.Forest with { Fills = [_grove, _scree], Covers = [new CoverKindRecord { Id = _shade }] }]));
}

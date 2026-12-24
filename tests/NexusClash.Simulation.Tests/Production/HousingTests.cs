using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>
/// A Side whose Faction has Housing (<see cref="TestVillagers"/>) gets its Units for free over time, up
/// to the Housing of its finished buildings and its Faction's maximum.
/// </summary>
public sealed class HousingTests
{
    private static readonly Vector3 _hqAt = new(-8f, 0f, 0f);
    private static readonly Vector3 _cottageAt = new(4f, 0f, 0f);
    private static readonly Vector3 _otherCottageAt = new(4f, 0f, 8f);

    [Fact]
    public void AUnitArrivesBesideItsBuildingForFreeEachTimeTheCountdownEnds()
    {
        Match match = TestVillagers.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        GoodAmounts goods = TestMatches.GoodsOf(match, SideId.Cyan);

        TestMatches.RunTicks(match, Ticks(4f) - 1);
        Assert.Empty(match.Units);
        List<UnitProduced> arrived = [.. Run(match, 2).OfType<UnitProduced>()];

        UnitProduced first = Assert.Single(arrived);
        Assert.Equal(hq, first.Factory);
        UnitState unit = Assert.Single(match.Units);
        Assert.Equal((first.Unit, SideId.Cyan, TestVillagers.Villager), (unit.Id, unit.Side, unit.Definition));
        Assert.InRange(Vector3.Distance(unit.Position, match.GetBuilding(hq).Position), 2f, 7f);
        Assert.Equal(goods, TestMatches.GoodsOf(match, SideId.Cyan));

        TestMatches.RunTicks(match, Ticks(4f) + 1);
        Assert.Equal(2, match.Units.Count);
    }

    [Fact]
    public void TheCountdownPausesAtTheCapAndGoesOnFromThereWhenThereIsRoom()
    {
        Match match = TestVillagers.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        TestMatches.RunTicks(match, Ticks(1f));
        List<EntityId> crowd = Spawn(match, 3);

        TestMatches.RunTicks(match, Ticks(20f));
        ArrivalView paused = ArrivalsOf(match, hq);
        Assert.Equal(3, match.Units.Count);
        Assert.True(paused.IsAtUnitCap);
        Assert.Equal(3f, paused.RemainingSeconds, 1);

        TestDamage.Deal(match, crowd[0], 1000);
        TestMatches.RunTicks(match, Ticks(2f));
        Assert.Equal(2, match.Units.Count);
        Assert.False(ArrivalsOf(match, hq).IsAtUnitCap);
        TestMatches.RunTicks(match, Ticks(1.5f));
        Assert.Equal(3, match.Units.Count);
    }

    [Fact]
    public void TheCapIsTheHousingOfTheFinishedBuildings()
    {
        Match match = TestVillagers.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        Assert.Equal(3, match.UnitCapOf(SideId.Cyan));

        EntityId site = match.AddBuilding(SideId.Cyan, TestVillagers.Cottage, _cottageAt, underConstruction: true);
        TestMatches.RunTicks(match, Ticks(1f));
        Assert.Equal(3, match.UnitCapOf(SideId.Cyan));
        Assert.Null(ArrivalOrNull(match, site));

        match.FinishConstruction(site);
        Assert.Equal(5, match.UnitCapOf(SideId.Cyan));
        Assert.NotNull(ArrivalOrNull(match, site));
        Assert.Equal(TestMatches.UnitCap, match.UnitCapOf(SideId.Orange));
    }

    [Fact]
    public void EachBuildingCountsDownOnItsOwn()
    {
        Match match = TestVillagers.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        EntityId cottage = match.AddBuilding(SideId.Cyan, TestVillagers.Cottage, _cottageAt);

        List<EntityId> cameTo = [.. Run(match, Ticks(9f)).OfType<UnitProduced>().Select(arrival => arrival.Factory)];

        Assert.Equal([hq, cottage, hq], cameTo);
    }

    [Fact]
    public void LosingHousingWhileOverTheCapHarmsNobodyAndNobodyArrivesUntilThereIsRoom()
    {
        Match match = TestVillagers.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        EntityId cottage = match.AddBuilding(SideId.Cyan, TestVillagers.Cottage, _cottageAt);
        List<EntityId> crowd = Spawn(match, 5);

        TestDamage.QueueDestroy(match, cottage);
        TestMatches.RunTicks(match, Ticks(10f));
        Assert.Equal(3, match.UnitCapOf(SideId.Cyan));
        Assert.Equal(crowd, OwnUnits(match).Select(unit => unit.Id));
        Assert.All(OwnUnits(match), unit => Assert.Equal(unit.MaxHp, unit.Hp));

        TestDamage.Deal(match, crowd[0], 1000);
        TestDamage.Deal(match, crowd[1], 1000);
        TestMatches.RunTicks(match, Ticks(10f));
        Assert.Equal(3, OwnUnits(match).Count);

        TestDamage.Deal(match, crowd[2], 1000);
        TestMatches.RunTicks(match, Ticks(5f));
        Assert.Equal(3, OwnUnits(match).Count);
        Assert.DoesNotContain(crowd[2], OwnUnits(match).Select(unit => unit.Id));
    }

    [Fact]
    public void ASecondHqAddsItsHousingAndBringsPeopleToo()
    {
        Match match = TestVillagers.OnFlatGround();
        EntityId first = match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        TestMatches.RunTicks(match, Ticks(2f));
        EntityId second = match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _cottageAt);
        Assert.Equal(6, match.UnitCapOf(SideId.Cyan));

        List<EntityId> cameTo = [.. Run(match, Ticks(30f)).OfType<UnitProduced>().Select(arrival => arrival.Factory)];

        Assert.Equal([first, second, first, second, first, second], cameTo);
    }

    [Fact]
    public void TheFactionsMaximumLimitsTheCapAndTheArrivals()
    {
        Match match = TestVillagers.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        foreach (Vector3 at in new[] { _cottageAt, _otherCottageAt, new Vector3(4f, 0f, -8f), new Vector3(12f, 0f, 0f) })
        {
            match.AddBuilding(SideId.Cyan, TestVillagers.Cottage, at);
        }

        Assert.Equal(TestVillagers.MaxUnits, match.UnitCapOf(SideId.Cyan));
        TestMatches.RunTicks(match, Ticks(40f));

        Assert.Equal(TestVillagers.MaxUnits, match.Units.Count);
    }

    [Fact]
    public void ASideWithoutUnitsRecovers()
    {
        Match match = TestVillagers.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        TestDamage.DealAll(match, [.. Spawn(match, 3).Select(unit => (unit, 1000))]);

        Assert.Empty(match.Units);
        TestMatches.RunTicks(match, Ticks(14f));

        Assert.Equal(3, match.Units.Count);
    }

    [Fact]
    public void TwoArrivalsInTheSameTickWithOnePlaceLeftBringOneUnit()
    {
        Match match = TestVillagers.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        EntityId first = match.AddBuilding(SideId.Cyan, TestVillagers.Cottage, _cottageAt);
        EntityId second = match.AddBuilding(SideId.Cyan, TestVillagers.Cottage, _otherCottageAt);
        // The Longhouse brings one after 4 s; both Cottages are due at 6 s with one of the 7 places left.
        Spawn(match, 5);

        List<UnitProduced> arrived = [.. Run(match, Ticks(7f)).OfType<UnitProduced>().Skip(1)];

        Assert.Equal(first, Assert.Single(arrived).Factory);
        Assert.Equal(7, match.Units.Count);
        Assert.True(ArrivalsOf(match, second).IsAtUnitCap);
    }

    [Fact]
    public void NobodyArrivesAtABuildingBeingDeconstructed()
    {
        Match match = TestVillagers.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        EntityId second = match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _cottageAt);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, second).Succeeded);

        List<UnitProduced> arrived = [.. Run(match, Ticks(9f)).OfType<UnitProduced>()];

        Assert.Equal(2, arrived.Count);
        Assert.DoesNotContain(second, arrived.Select(arrival => arrival.Factory));
    }

    [Fact]
    public void AGuestSeesItsOwnCountdownsAndCapAndAnEnemySeesNeither()
    {
        Match match = TestVillagers.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestVillagers.Longhouse, _hqAt);
        TestMatches.RunTicks(match, Ticks(1f));

        MatchView own = Received(match, Viewer.Of(SideId.Cyan));
        Assert.True(own.TryGetBuilding(hq, out BuildingView shown));
        ArrivalView arrivals = shown.Detail!.Arrivals!;
        Assert.Equal((TestVillagers.Villager, false), (arrivals.Unit, arrivals.IsAtUnitCap));
        Assert.Equal(3f, arrivals.RemainingSeconds, 1);
        Assert.Equal(0.25f, arrivals.Progress, 2);
        Assert.Equal(TestVillagers.LonghouseHousing, own.SideOf(SideId.Cyan)!.UnitCap);
        Assert.Equal(TestVillagers.LonghouseHousing, Received(match, Viewer.Spectator).SideOf(SideId.Cyan)!.UnitCap);

        MatchView enemy = Received(match, Viewer.Of(SideId.Orange));
        Assert.True(enemy.TryGetBuilding(hq, out BuildingView seen));
        Assert.Null(seen.Detail);
        Assert.Equal(TestVillagers.MaxUnits, enemy.SideOf(SideId.Cyan)!.UnitCap);
    }

    [Fact]
    public void AReplayWithArrivalsPlaysBackInSyncAndSeeksThroughItsKeyframes()
    {
        Match match = TestVillagers.OnGeneratedMap();
        MatchRunner runner = new(match, []);
        runner.Run(Ticks(10f));
        Assert.Equal(3, match.UnitCountOf(SideId.Cyan));
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, TestVillagers.OnGeneratedMap());
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Equal(match.ComputeStateHash(), playback.Match.ComputeStateHash());

        // Back into the middle of a countdown, through a Keyframe, and on to the same end.
        Assert.True(playback.SeekTo(Ticks(2f)));
        Assert.Equal(2, playback.Match.UnitCountOf(SideId.Cyan));
        playback.PlayToEnd();
        Assert.False(playback.IsOutOfSync);
        Assert.Equal(match.ComputeStateHash(), playback.Match.ComputeStateHash());
    }

    [Fact]
    public void AMatchChecksTheHousingItsDefinitionsAuthor()
    {
        MatchDefinitions valid = TestVillagers.AddTo(TestMatches.Definitions());

        AssertRefused(valid, TestVillagers.Cottage, cottage => cottage with { Housing = -1 });
        AssertRefused(valid, TestVillagers.Cottage, cottage => cottage with { Arrivals = new ArrivalRecord(new DefinitionId("nobody"), 5f) });
        AssertRefused(valid, TestVillagers.Cottage, cottage => cottage with { Arrivals = new ArrivalRecord(TestVillagers.Villager, 0f) });

        // A Side of a Faction with Housing must recover from no Units, so its HQ houses and brings them.
        AssertRefused(valid, TestVillagers.Longhouse, hq => hq with { Housing = 0 });
        AssertRefused(valid, TestVillagers.Longhouse, hq => hq with { Arrivals = null });
    }

    private static void AssertRefused(MatchDefinitions definitions, DefinitionId building, Func<BuildingRecord, BuildingRecord> change) =>
        Assert.Throws<ArgumentException>(() => definitions.With(
            buildings: [.. definitions.Buildings.Select(record => record.Id == building ? change(record) : record)]));

    private static int Ticks(float seconds) => (int)(seconds * TickRate.TicksPerSecond);

    private static List<TickEvent> Run(Match match, int ticks)
    {
        List<TickEvent> events = [];
        for (int i = 0; i < ticks; i++)
        {
            events.AddRange(ScenarioKeyframes.Step(match).Events);
        }

        return events;
    }

    private static List<EntityId> Spawn(Match match, int count) =>
        [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(SideId.Cyan, TestVillagers.Villager, new Vector3(-12f + (2f * i), 0f, 13f)))];

    private static List<UnitState> OwnUnits(Match match) => [.. match.Units.Where(unit => unit.Side == SideId.Cyan)];

    private static MatchView Received(Match match, Viewer viewer) =>
        MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, viewer), [])).View;

    private static ArrivalView? ArrivalOrNull(Match match, EntityId building) =>
        Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(building, out BuildingView view) ? view.Detail!.Arrivals : null;

    private static ArrivalView ArrivalsOf(Match match, EntityId building) =>
        ArrivalOrNull(match, building) ?? throw new InvalidOperationException($"Building {building} brings nobody.");
}

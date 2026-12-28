using System;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>A match is played in the Environment its settings name, and its Replay plays only in that one.</summary>
public sealed class MatchEnvironmentTests
{
    private static readonly EnvironmentRecord _other = TestMatches.Forest with { Id = new DefinitionId("test_world") };

    [Fact]
    public void AMatchIsInTheEnvironmentItNamesAndTheFirstOneWhenItNamesNone()
    {
        Assert.Equal(TestMatches.Forest, Create(null).Environment);
        Assert.Equal(_other, Create(_other.Id).Environment);
        Assert.Throws<ArgumentException>(() => Create(new DefinitionId("gone")));
    }

    [Fact]
    public void AReplayNamesItsEnvironmentAndPlaysOnlyOnAMatchInIt()
    {
        Match match = Create(_other.Id);
        MatchRunner runner = new(match, []);
        runner.Run(TickRate.TicksPerSecond);
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, Create(replay.Header.Environment));
        playback.PlayToEnd();

        Assert.Equal(_other.Id, replay.Header.Environment);
        Assert.False(playback.IsOutOfSync);
        Assert.Throws<InvalidOperationException>(() => new ReplayPlayback(replay, Create(null)));
    }

    [Fact]
    public void WorkersFillUpAtTheSpeedTheEnvironmentGivesTheRawResource()
    {
        float usual = SecondsToFill(1f);

        Assert.Equal(usual * 2f, SecondsToFill(0.5f), 1f);
    }

    [Fact]
    public void AMatchModeMayHaveRawResourcesAndFillsOfItsOwnInAnEnvironment()
    {
        DefinitionId colony = new("test_colony");
        RawResourceRules wood = new() { Good = ShippedGoods.Wood, Deposits = new DepositCountRange(1, 1), ClusterRadius = 1f };
        RawResourceRules slowOre = wood with { Good = ShippedGoods.Ore, GatherSpeed = 0.5f };
        FillRecord trees = new() { Id = new DefinitionId("trees"), Good = ShippedGoods.Wood, FootprintCells = 3, Light = new(30, 40), Medium = new(45, 30), Dense = new(60, 30), UsualDensity = FillDensity.Dense, SecondsToRemove = 24f };
        FillRecord rocks = trees with { Id = new DefinitionId("rocks"), Good = ShippedGoods.Ore };
        EnvironmentRecord world = _other with { RawResources = [wood], Fills = [trees], Modes = [new EnvironmentModeRecord { Mode = colony, RawResources = [slowOre], Fills = [rocks] }] };
        MatchDefinitions both = TestMatches.Definitions().With(modes: [TestMatches.ShortCombat, TestMatches.ShortCombat with { Id = colony }], environments: [world]);

        Match Played(DefinitionId? mode) => new(new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = mode, MapSize = new(32f, 32f) }, both, TestMaps.FlatPathfinder(32, 32));

        Assert.Equal([wood], Played(null).Environment.RawResources);
        Assert.Equal([slowOre], Played(colony).Environment.RawResources);
        Assert.Equal([trees], Played(null).Environment.Fills);
        Assert.Equal([rocks], Played(colony).Environment.Fills);
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(environments: [world]));
    }

    [Fact]
    public void NobodyGathersFromADepositThatIsOnlyAPlaceToBuildOn()
    {
        Match match = WithWoodWorker(0f, out EntityId worker, out EntityId station);

        Assert.Equal(OrderRejection.NoReachableDeposit, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Rejection);
    }

    /// <summary>How long a Worker takes from its first piece of Wood to a full load.</summary>
    private static float SecondsToFill(float gatherSpeed)
    {
        Match match = WithWoodWorker(gatherSpeed, out EntityId worker, out EntityId station);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering!.CargoAmount == 1, 30f));
        long first = match.Tick;
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering!.CargoAmount == 10, 60f));
        return (match.Tick - first) * TickRate.TickSeconds;
    }

    private static Match WithWoodWorker(float gatherSpeed, out EntityId worker, out EntityId station)
    {
        RawResourceRules wood = new() { Good = ShippedGoods.Wood, Deposits = new DepositCountRange(1, 1), ClusterRadius = 1f, GatherSpeed = gatherSpeed };
        Match match = TestMatches.OnFlatGround(definitions: TestMatches.Definitions().With(environments: [_other with { RawResources = [wood] }]));
        station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(0f, 0f, 5f), 100);
        worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(3f, 0f, 3f));
        return match;
    }

    private static Match Create(DefinitionId? environment)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Environment = environment, MapSize = new(32f, 32f) };
        return new Match(settings, TestMatches.Definitions().With(environments: [TestMatches.Forest, _other]), TestMaps.FlatPathfinder(32, 32));
    }
}

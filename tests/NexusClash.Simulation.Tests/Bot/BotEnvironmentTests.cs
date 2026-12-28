using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The Bot plays by what the match's Environment says of its Deposits: it builds a factory on a Deposit its recipe is for,
/// opens without one, and sends more Workers to a Raw resource that gathers slowly.
/// </summary>
public sealed class BotEnvironmentTests
{
    private const int MapSeed = 4242;
    private const float MaxOpeningSeconds = 60f;

    /// <summary>The shipped world with a Deposit that nobody gathers from: a place for a building.</summary>
    private static readonly EnvironmentRecord _world = ShippedDefinitions.Create().Environments.First(world => world.RawResources.Any(raw => raw.SiteCells > 0));
    private static readonly DefinitionId _vent = _world.RawResources.First(raw => raw.SiteCells > 0).Good;

    [Fact]
    public void AFactoryGoesOnTheDepositItsRecipeIsForOnceAWorkerHasFoundIt()
    {
        MatchRunner runner = Play(ShippedDefinitions.Create());
        Match match = runner.Match;
        Assert.DoesNotContain(match.Deposits, deposit => deposit.Good == _vent && match.Fog.IsDepositVisible(SideId.Cyan, deposit.Id));

        Assert.True(RunUntil(runner, () => Factory(match) != null));

        BuildingState factory = Factory(match)!;
        Assert.Contains(match.Deposits, deposit => deposit.Good == _vent && DepositSites.Covers(factory.Position, factory.Footprint * 0.5f, deposit.Position, match.Settings.ClusterDepositFootprint));
    }

    [Fact]
    public void ABotWhoseOpeningNeedsADepositThatIsNowhereNearStillOpens()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions onlyOnVents = shipped.With(
            recipes: [.. shipped.Recipes.Where(recipe => recipe.Factory != TestMatches.MetalFactory || recipe.OnDeposit != null)],
            botTuning: shipped.BotTuning with { DepositSiteMaxDistance = 5f });
        MatchRunner runner = Play(onlyOnVents);
        MatchBot bot = runner.Sources.OfType<MatchBot>().First();

        Assert.True(RunUntil(runner, () => bot.IsOpeningComplete));
        Assert.Null(Factory(runner.Match));
        Assert.Contains(runner.Match.Buildings, building => building.Side == SideId.Cyan && building.Definition == TestMatches.RobotFactory);
    }

    [Theory]
    [InlineData(1f, 1)]
    [InlineData(0.5f, 2)]
    public void ARawResourceThatGathersSlowlyGetsTheNextWorker(float woodSpeed, int woodWorkers)
    {
        RawResourceRules wood = new() { Good = ShippedGoods.Wood, Deposits = new DepositCountRange(1, 1), ClusterRadius = 1f, GatherSpeed = woodSpeed };
        Match match = TestMatches.OnFlatGround(definitions: TestMatches.Definitions().With(environments: [TestMatches.Forest with { RawResources = [wood] }]));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-10f, 0f, 0f));
        EntityId woodStation = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(0f, 0f, -8f));
        match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(0f, 0f, 8f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(5f, 0f, -8f), 100);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(5f, 0f, 8f), 100);

        // The third Worker would go to the Good there is least of.
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 20, ore: 10));
        for (int i = 0; i < 3; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-4f, 0f, (i * 2f) - 2f));
        }

        new MatchRunner(match, [new MatchBot(SideId.Cyan)], record: false).Run(TickRate.TicksPerSecond);

        Assert.Equal(woodWorkers, match.Units.Count(unit => unit.Gathering?.Station == woodStation));
    }

    /// <summary>A Bot whose plan has no time for it goes all in only where something gathers slowly: seven Guards make a wave and a Reserve, but not a wave twice as strong.</summary>
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void WhereARawResourceGathersSlowlyALongMatchTurnsAllIn(bool isSlow, int waves)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchRunner runner = BotMatches.Create(
            MapSeed,
            environment: isSlow ? _world.Id : null,
            catalogue: shipped.With(botTuning: shipped.BotTuning with { SlowAllInAfterSeconds = 0f }),
            factions: [ShippedElarans.Id, ShippedElarans.Id]);
        Match match = runner.Match;
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        for (int i = 0; i < 7; i++)
        {
            match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, hq + (Vector3.Normalize(-hq) * 6f) + new Vector3(i % 3, 0f, i / 3));
        }

        runner.Run(3 * TickRate.TicksPerSecond);

        Assert.Equal(waves, runner.Sources.OfType<MatchBot>().First().LaunchCount);
    }

    /// <summary>A Bot match whose Sides have the Goods for their whole opening, so that only looking for a Deposit and building take time.</summary>
    private static MatchRunner Play(MatchDefinitions catalogue)
    {
        MatchRunner runner = BotMatches.Create(MapSeed, environment: _world.Id, catalogue: catalogue, factions: [TestFactions.Clankers, TestFactions.Clankers]);
        TestMatches.SetGoods(runner.Match, SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        return runner;
    }

    private static BuildingState? Factory(Match match) =>
        match.Buildings.FirstOrDefault(building => building.Side == SideId.Cyan && building.Definition == TestMatches.MetalFactory);

    private static bool RunUntil(MatchRunner runner, System.Func<bool> done)
    {
        for (int tick = 0; tick < MaxOpeningSeconds * TickRate.TicksPerSecond && !done(); tick++)
        {
            runner.Step();
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"{runner.Match.Tick * TickRate.TickSeconds} s");
        return done();
    }
}

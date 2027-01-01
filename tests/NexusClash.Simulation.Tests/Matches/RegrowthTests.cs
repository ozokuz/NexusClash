using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>How the trees of a wood come back where nobody walks, and what a player finds out about that. Stakes, sites and planned roads are in <see cref="ClearingGroundTests"/>.</summary>
public sealed class RegrowthTests
{
    private const float ReturnSeconds = 12f;
    private const float ShootSeconds = 5f;
    private const ulong Guest = 2;

    private static readonly FillRecord _grove = new()
    {
        Id = new DefinitionId("grove"),
        Good = ShippedGoods.Wood,
        FootprintCells = 3,
        Light = new(30, 10),
        Medium = new(45, 10),
        Dense = new(60, 10),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = 5f,
        Returns = FillReturn.GrowsBack,
        BlocksSight = true,
        SightDepth = 4f,
    };

    private static readonly DepositGrowthRecord _growth = new()
    {
        HealthyShare = 0.25f,
        RefillSeconds = 1000f,
        SlowRefillSeconds = 1000f,
        ReturnSeconds = ReturnSeconds,
        ReturnShare = 0.1f,
        SteadySeconds = 50f,
        ShootSeconds = ShootSeconds,
        PathMargin = 1f,
    };

    private static readonly Vector3 _spot = new(0.5f, 0f, 0.5f);

    /// <summary>Whoever walks past, right beside it, starts the time again, also with the shoot up. Where nobody walks a shoot shows first and then the tree is back.</summary>
    [Theory]
    [InlineData(SideId.Cyan)]
    [InlineData(SideId.Orange)]
    [InlineData(SideId.Neutral)]
    public void ATreeComesBackOnlyWhereNobodyWalks(SideId side)
    {
        Match match = NewMatch();
        EntityId used = Stump(match, _spot);
        EntityId unused = Stump(match, _spot + new Vector3(0f, 0f, 9f));
        EntityId walker = match.SpawnUnit(side, TestMatches.Worker, new Vector3(-8f, 0f, -1.75f));

        Run(match, ReturnSeconds - ShootSeconds - 1f);
        Assert.All([used, unused], id => Assert.Equal(DepositYouth.None, match.GetDeposit(id).Youth));
        Run(match, 3f);
        Assert.All([used, unused], id => Assert.Equal(DepositYouth.Shoot, match.GetDeposit(id).Youth));

        for (float x = -8f; x < 8f; x += 5f * TickRate.TickSeconds)
        {
            match.GetUnit(walker).Position = new Vector3(x, 0f, -1.75f);
            TestMatches.RunTicks(match, 1);
        }

        Assert.Equal(DepositYouth.None, match.GetDeposit(used).Youth);
        Assert.True(match.GetDeposit(used).IsDepleted);
        Run(match, ShootSeconds);

        Assert.False(match.GetDeposit(unused).IsDepleted);
        Assert.True(match.GetDeposit(used).IsDepleted);
        Run(match, ReturnSeconds);
        Assert.False(match.GetDeposit(used).IsDepleted);
    }

    /// <summary>Its place stays open however long it is calm. A Storm has it back whole, but not where somebody walks.</summary>
    [Fact]
    public void ADriftComesBackWithAStormOnly()
    {
        FillRecord drift = _grove with { Dense = new(60, 1), Returns = FillReturn.AfterStorm, ReturnSeconds = 6f };
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord forest = shipped.EnvironmentOrDefault(TestColonies.ForestWorld);
        Match match = TestMatches.OnFlatGround(definitions: TestMatches.Definitions().With(
            modes: [TestMatches.ShortCombat with { DepositGrowth = _growth, Weather = shipped.ModeOrDefault(TestColonies.Mode).Weather }],
            environments: [TestMatches.Forest with { Fills = [drift], Storm = forest.Storm, Covers = forest.Covers }]));
        EntityId drifted = Stump(match, _spot);
        EntityId used = Stump(match, _spot + new Vector3(0f, 0f, 9f));
        StumpForecast forecast = StumpForecast.For(match.Definitions, match.Settings)!;

        match.StageWeather(WeatherPhase.Calm, 100f);
        Run(match, ReturnSeconds * 2f);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        forecast.Update(view);
        Assert.True(match.GetDeposit(drifted) is { IsDepleted: true, Youth: DepositYouth.None });
        Assert.True(forecast.Of(view.Deposits.Single(deposit => deposit.Id == drifted), view)!.Value.WaitsForStorm);

        match.StageWeather(WeatherPhase.Storm, 9f);
        EntityId walker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _spot + new Vector3(0f, 0f, 9f));
        for (int second = 0; second < 15; second++)
        {
            match.GetUnit(walker).Position = _spot + new Vector3(0f, 0f, 9f);
            Run(match, 1f);
        }

        Assert.True(match.GetDeposit(drifted) is { RemainingYield: 1, Youth: DepositYouth.None });
        Assert.True(match.GetDeposit(used).IsDepleted);
    }

    [Fact]
    public void NothingComesBackWhereDepositsDoNotGrow()
    {
        Match match = NewMatch(mode: TestMatches.ShortCombat);
        EntityId stump = Stump(match, _spot);

        Run(match, ReturnSeconds * 3f);

        Assert.True(match.GetDeposit(stump).IsDepleted);
        Assert.Equal(DepositYouth.None, match.GetDeposit(stump).Youth);
    }

    /// <summary>A wall of trees across the Map with one gap: it stays while somebody is on either side of it, and no shoot shows. With a second gap one of the two closes. A match restored in between goes on alike.</summary>
    [Fact]
    public void TheLastWayStaysOpen()
    {
        Match match = NewMatch();
        EntityId[] wall = [.. Enumerable.Range(0, 11).Select(i => match.AddFill(_grove.Id, new Vector3(0.5f, 0f, -15.5f + (3f * i) + 1f), FillDensity.Dense))];
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-10f, 0f, 0f));
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(10f, 0f, 0f));
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(12f, 0f, 0f));
        Fell(match, wall[5]);
        for (int second = 0; second < ReturnSeconds * 2f; second++)
        {
            Run(match, 1f);
            Assert.True(match.GetDeposit(wall[5]) is { IsDepleted: true, Youth: DepositYouth.None });
        }

        Fell(match, wall[2]);
        Match twin = ScenarioKeyframes.TwinOf(match);
        for (int second = 0; second < ReturnSeconds * 3f; second++)
        {
            Run(match, 1f);
            Run(twin, 1f);
            Assert.Equal(match.ComputeStateHash(), twin.ComputeStateHash());
        }

        Assert.Single(new[] { wall[2], wall[5] }, id => match.GetDeposit(id).IsDepleted);
    }

    /// <summary>
    /// A stump out of sight, with and without an enemy who walks over it: the Guest is sent the same and told the same time, before and after a shoot or the tree would show.
    /// Once somebody looks it learns what is there, and still not when the enemy came by.
    /// </summary>
    [Fact]
    public void AGuestIsNotToldOfAnEnemyWhoPassesAStumpOutOfSight()
    {
        Watched quiet = new();
        Watched passed = new();
        foreach (Watched each in new[] { quiet, passed })
        {
            each.Run(1f);
            Assert.Equal(ReturnSeconds, each.Outlook!.Value.SecondsAtMost, 1.5f);
            each.Match.GetUnit(each.Scout).Position = new Vector3(-14f, 0f, -14f);
            each.Run(3f);
        }

        EntityId enemy = passed.Match.SpawnUnit(SideId.Orange, TestMatches.Worker, _spot);
        for (int second = 0; second < ReturnSeconds + 3f; second++)
        {
            quiet.Run(1f);
            passed.Run(1f);
            Assert.Equal(quiet.Seen, passed.Seen);
            Assert.Equal(quiet.Outlook, passed.Outlook);
        }

        Assert.Equal((false, true), (quiet.Match.GetDeposit(quiet.Stump).IsDepleted, passed.Match.GetDeposit(passed.Stump).IsDepleted));
        Assert.Equal(new StumpOutlook(StumpKeeper.None, 0f), passed.Outlook);

        passed.Match.GetUnit(enemy).Position = new Vector3(14f, 0f, 14f);
        passed.Run(2f);
        foreach (Watched each in new[] { quiet, passed })
        {
            each.Match.GetUnit(each.Scout).Position = _spot + new Vector3(-4f, 0f, 0f);
            each.Run(0.5f);
        }

        Assert.Null(quiet.Outlook);
        Assert.Equal(ReturnSeconds, passed.Outlook!.Value.SecondsAtMost, 0.6f);
    }

    private static EntityId Stump(Match match, Vector3 at)
    {
        EntityId id = match.AddFill(_grove.Id, at, FillDensity.Dense);
        Fell(match, id);
        return id;
    }

    private static void Fell(Match match, EntityId piece) => match.ExtractFromDeposit(piece, int.MaxValue);

    private static void Run(Match match, float seconds) => TestMatches.RunTicks(match, TestRecipes.Ticks(seconds));

    private static Match NewMatch(bool fogOfWar = false, MatchModeRecord? mode = null) => TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: TestMatches.Definitions().With(
        modes: [mode ?? (TestMatches.ShortCombat with { DepositGrowth = _growth })],
        environments: [TestMatches.Forest with { Fills = [_grove] }]));

    /// <summary>A match in the Fog with one stump, which Cyan's scout stands by at first, and what Cyan's Guest makes of it.</summary>
    private sealed class Watched
    {
        private readonly SnapshotOutbox _host = new();
        private readonly SnapshotInbox _guest = new();
        private readonly StumpForecast _forecast;
        private MatchView? _view;

        public Watched()
        {
            Match = NewMatch(fogOfWar: true);
            Stump = Match.AddFill(_grove.Id, _spot, FillDensity.Dense);
            Scout = Match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _spot + new Vector3(-4f, 0f, 0f));
            _forecast = StumpForecast.For(Match.Definitions, Match.Settings)!;
            Look();
            Fell(Match, Stump);
        }

        public Match Match { get; }

        public EntityId Stump { get; }

        public EntityId Scout { get; }

        public DepositView Seen => _view!.Deposits.Single(deposit => deposit.Id == Stump);

        public StumpOutlook? Outlook => _forecast.Of(Seen, _view!);

        public void Run(float seconds)
        {
            for (int tick = 0; tick < TestRecipes.Ticks(seconds); tick++)
            {
                TestMatches.RunTicks(Match, 1);
                Look();
            }
        }

        private void Look()
        {
            _host.Begin([Guest]);
            _view = _guest.Read(_host.Next(Guest, Observer.Observe(Match, Viewer.Of(SideId.Cyan)), [])).View;
            _forecast.Update(_view);
        }
    }
}

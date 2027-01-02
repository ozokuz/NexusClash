using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What a Bot does about animals that defend a Deposit.</summary>
public sealed class FieldBotHuntTests
{
    private static readonly DefinitionId _berries = new("berries");
    private static readonly DefinitionId _station = new("berries_station");
    private static readonly WildlifeRecord _guards = new()
    {
        Unit = TestWildlife.Strong.Id,
        Habit = new DefendsFood { Foods = [_berries], Radius = 5f, Reach = 9f, EatSeconds = 20f, LeavesShare = 0.9f, Smells = 12f },
        Count = 2,
        Leaves = [new GoodAmount(new("meat"), 30)],
        LeavesSeconds = 300f,
    };

    /// <summary>The guarded Berries are the nearer ones.</summary>
    [Fact]
    public void ItBuildsAtTheDepositNobodyGuards()
    {
        (Match match, MatchRunner runner, _, DepositState guarded, DepositState free) = Begin(fighters: 0);
        TestColonies.Empty(match, TestColonies.HqOf(match));

        // It looks round before it can pay for one.
        runner.Run(2 * TickRate.TicksPerSecond);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(new("ore"), 20)]);

        BuildingState? station = null;
        Assert.True(FieldBotStage.Until(runner, () => (station = match.Buildings.FirstOrDefault(each => each.Side == SideId.Cyan && each.Definition == _station)) != null, 120f), "It built no Station.");

        Assert.True(Vector3.Distance(station!.Position, free.Position) < Vector3.Distance(station.Position, guarded.Position));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(6, true)]
    public void ItHuntsOnlyWithEnoughFighters(int fighters, bool hunts)
    {
        (Match match, MatchRunner runner, ListeningBot bot, _, _) = Begin(fighters);

        FieldBotStage.Until(runner, () => TestWildlife.Animals(match).Length == 0, 90f);

        Assert.Equal(hunts, TestWildlife.Animals(match).Length == 0);
        Assert.Equal(hunts, bot.Gave(MatchOrderKind.Attack));
    }

    [Fact]
    public void ThoseWhoWentInsideDuringAHuntHuntAgainLater()
    {
        (Match match, MatchRunner runner, ListeningBot bot, _, _) = Begin(fighters: 4);
        TestWeather.AddShelter(match, match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(-9f, 0f, 9f));
        Assert.True(FieldBotStage.Until(runner, () => bot.Gave(MatchOrderKind.AttackMove), 60f), "It began no hunt.");
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 900f); // Nobody has to hide before the bell.

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Bell(SideId.Cyan, rings: true));
        Assert.True(FieldBotStage.Until(runner, () => match.UnitsInside.Count(unit => unit.Gathering == null) == 4, 30f), "They didn't go inside.");
        Assert.NotEmpty(TestWildlife.Animals(match));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Bell(SideId.Cyan, rings: false));

        Assert.True(FieldBotStage.Until(runner, () => TestWildlife.Animals(match).Length == 0, 120f), "They never hunted again.");
    }

    private static (Match Match, MatchRunner Runner, ListeningBot Bot, DepositState Guarded, DepositState Free) Begin(int fighters)
    {
        Match match = TestColonies.BeginWith(all => TestWildlife.With(
            all.With(modes: [.. all.Modes.Select(mode => mode.Id != TestColonies.Mode ? mode : mode with { FieldBot = mode.FieldBot! with { FirstSeconds = 5, RestSeconds = 10 } })]), TestWildlife.Strong, _guards));
        Vector3 hq = match.GetBuilding(TestColonies.HqOf(match)).Position;
        DepositState guarded = match.GetDeposit(match.AddDeposit(_berries, hq + new Vector3(16f, 0f, 2f), 200));
        DepositState free = match.GetDeposit(match.AddDeposit(_berries, hq + new Vector3(0f, 0f, -20f), 200));
        match.StageWildlife(_guards.Unit, guarded.Position);
        (MatchRunner runner, ListeningBot bot) = FieldBotStage.Play(match, FieldBotStage.Hard);
        DefinitionId fighter = match.Definitions.Units.First(unit => unit is { Weapon: not null, Gathering: null, Hero: null }).Id;
        for (int i = 0; i < fighters; i++)
        {
            match.SpawnUnit(SideId.Cyan, fighter, hq + new Vector3(4f + i, 0f, 6f));
        }

        return (match, runner, bot, guarded, free);
    }
}

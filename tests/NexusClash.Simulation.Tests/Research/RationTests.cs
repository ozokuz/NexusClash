using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Rations (<see cref="SetRations"/>): less or more for everybody, chosen in the Calm.</summary>
public sealed class RationTests
{
    private const int Short = 0;
    private const int Feast = 2;
    private static readonly DefinitionId _rationCards = new("ration_cards");

    [Fact]
    public void ShortRationsMakeFoodLastTwiceAsLongAndCostAStepOfMood()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Outpost);
        Assert.Equal(OrderRejection.NeedsTechnology, Choose(match, Short));
        match.StageTechnologies(SideId.Cyan, _rationCards);
        int before = match.FoodOf(SideId.Cyan)!.Value.Seconds;
        MoodStep mood = Mood(match);

        Assert.Equal(OrderRejection.None, Choose(match, Short));
        int[] due = DueIn(match);
        TestMatches.RunTicks(match, 60);

        Assert.All(due.Zip(DueIn(match)), pair => Assert.Equal(30, pair.First - pair.Second));
        Assert.InRange(match.FoodOf(SideId.Cyan)!.Value.Seconds, (before * 2) - 1, (before * 2) + 1);
        Assert.Equal(mood - 1, Mood(match));
        Assert.Contains(match.MoodCausesOf(SideId.Cyan), cause => cause.Kind == MoodCauseKind.Rations);
    }

    /// <summary>Whoever promised a Feast keeps it through the Storm, but is thanked for it only before.</summary>
    [Fact]
    public void AFeastLiftsTheMoodOnlyUntilTheOmenAndCannotBeEndedBeforeTheCalm()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Outpost);
        match.StageTechnologies(SideId.Cyan, _rationCards);
        MoodStep usual = Mood(match);
        Assert.Equal(OrderRejection.None, Choose(match, Feast));
        Assert.Equal(usual + 1, Mood(match));

        match.StageWeather(WeatherPhase.Omen);
        Assert.Equal(usual, Mood(match));
        Assert.Equal(OrderRejection.OnlyInTheCalm, Choose(match, Short));
        int[] due = DueIn(match);
        TestMatches.RunTicks(match, 30);
        Assert.All(due.Zip(DueIn(match)), pair => Assert.Equal(60, pair.First - pair.Second));
    }

    [Fact]
    public void BatteriesAreFilledOnlyHalfwayOnShortRations()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        match.StageTechnologies(SideId.Cyan, _rationCards);
        Assert.Equal(OrderRejection.None, Choose(match, Short));
        EntityId robot = TestColonies.WorkersOf(match)[0];
        match.SetBattery(robot, 150);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(robot).Battery!.IsCharging, 20f));
        Assert.True(TestMatches.RunUntil(match, () => !match.GetUnit(robot).Battery!.IsCharging, 120f));
        Assert.InRange(match.GetUnit(robot).Battery!.PerMille, 450, 510);
    }

    private static OrderRejection Choose(Match match, int step) => TestMatches.Order(match, SideId.Cyan, MatchOrder.ChooseRations(SideId.Cyan, step)).Rejection;

    private static int[] DueIn(Match match) => [.. TestColonies.WorkersOf(match).Select(id => match.GetUnit(id).TicksToMeal)];

    private static MoodStep Mood(Match match)
    {
        TestMatches.RunTicks(match, TickRate.TicksPerSecond + 1);
        return match.MoodOf(SideId.Cyan)!.Step;
    }
}

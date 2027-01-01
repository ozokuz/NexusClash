using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>Animals that wait at one place for who passes alone, as the lamp stalkers of a later world will.</summary>
public sealed class WaitsForLoneTests
{
    private static readonly Vector3 _lair = new(10f, 0f, 10f);
    private static readonly WildlifeRecord _stalker = new()
    {
        Unit = TestWildlife.Strong.Id,
        Habit = new WaitsForLone { Radius = 5f, Reach = 8f, TogetherRadius = 3f, MovesWithin = 15f },
        Count = 1,
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void WhoPassesAloneIsTakenAndTwoTogetherAreSafe(int people)
    {
        Match match = TestWildlife.Begin(TestWildlife.Strong, _stalker);
        match.StageWildlife(_stalker.Unit, _lair);
        EntityId[] party = [.. Enumerable.Range(0, people).Select(i => match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _lair + new Vector3(-3f, 0f, i)))];
        TestMatches.RunTicks(match, 100);
        Assert.Equal(people == 1, party.Any(id => match.GetUnit(id).Hp < match.GetUnit(id).MaxHp));

        // With company it lets go.
        match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), match.GetUnit(party[0]).Position + new Vector3(-1f, 0f, 0f));
        TestMatches.RunTicks(match, 20);
        int hp = match.GetUnit(party[0]).Hp;
        TestMatches.RunTicks(match, 100);
        Assert.Equal(hp, match.GetUnit(party[0]).Hp);
    }

    [Fact]
    public void ItOnlyChangesItsPlaceInAStorm()
    {
        Match match = TestWildlife.Begin(TestWildlife.Strong, _stalker);
        match.StageWildlife(_stalker.Unit, _lair);
        TestMatches.RunTicks(match, 20 * 30);
        Assert.Equal(_lair, match.AnimalGroups.Single().Home);
        match.StageWeather(WeatherPhase.Storm);
        TestMatches.RunTicks(match, 20);
        Vector3 next = match.AnimalGroups.Single().Home;
        Assert.InRange(Vector3.Distance(next, _lair), 0.5f, 15f);
        TestMatches.RunTicks(match, 200);
        Assert.Equal(next, match.AnimalGroups.Single().Home);
    }
}

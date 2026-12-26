using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Colony That Was You, and what is so of every Forbidden Glade: everybody hears of it.</summary>
public sealed class LostColonyTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>A rival far off, in the Fog, knows at once that it is open and what is inside, but not how a Camp there gets on.</summary>
    [Fact]
    public void EverybodyHearsThatItIsOpen()
    {
        Match match = TestPerils.Closed("lost_colony", fogOfWar: true);
        Assert.Null(TestGlades.Seen(match, Orange).Content);
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        TestMatches.RunTicks(match, 2);
        TestPerils.Begin(match, "bury", 4);
        GladeView seen = TestGlades.Seen(match, Orange);
        Assert.True(seen.IsOpen);
        Assert.Equal("lost_colony", seen.Content!.Id.Value);
        Assert.Empty(seen.Camps);
    }

    [Fact]
    public void OnlyTheNextStormIsHarder()
    {
        Match match = TestPerils.Closed("lost_colony");
        (int next, int after) = (match.StormAhead(1).Strength, match.StormAhead(2).Strength);
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        Assert.True(match.StormAhead(1).Strength > next);
        Assert.Equal(after, match.StormAhead(2).Strength);
    }

    /// <summary>The second HQ is one like the first, with homes of its own.</summary>
    [Fact]
    public void WhoeverMovesInHasASecondBase()
    {
        Match match = TestPerils.Closed("lost_colony");
        int homes = Homes(match);
        TestGlades.Answer(match, new("move_in"));
        Assert.Equal(2, match.Buildings.Count(building => building.Side == Cyan && building.IsOperational && building.Definition == match.FactionOf(Cyan).Hq));
        Assert.Equal(homes + 2, Homes(match));
    }

    [Fact]
    public void WhileNobodyAnswersAWorkerGoesThereAfterEachStorm()
    {
        Match match = TestPerils.Opened("lost_colony");
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 1f);
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Contains(match.Units, unit => unit.Side == Cyan && match.GladeErrandOf(unit.Id) is { Kind: Simulation.Glades.GladeErrandKind.Called });
    }

    private static int Homes(Match match) => match.Buildings.Count(building => building.Side == Cyan && match.Definitions.GetBuilding(building.Definition) is { Housing: > 0, IsHq: false });
}

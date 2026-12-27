using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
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
    private static readonly DefinitionId _moveIn = new("move_in");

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

    /// <summary>Opened in a Storm, it is the one after that: what is over soon can't get harder.</summary>
    [Fact]
    public void OnlyTheNextStormIsHarder()
    {
        Match match = TestPerils.Closed("lost_colony");
        (int first, int second, int third) = (match.StormAhead(1).Strength, match.StormAhead(2).Strength, match.StormAhead(3).Strength);
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        int harder = match.StormAhead(1).Strength;
        Assert.True(harder > first);
        Assert.Equal(second, match.StormAhead(2).Strength);

        match.StageWeather(WeatherPhase.Storm);
        ((IEventHost)match).HardenStorm(1);
        Assert.Equal((harder, third), (match.StormAhead(1).Strength, match.StormAhead(3).Strength));
        Assert.True(match.StormAhead(2).Strength > second);
    }

    /// <summary>The second HQ is one like the first, with homes of its own. It asks for the Good that its Side had least of when it chose, and goes on asking for that.</summary>
    [Fact]
    public void WhoeverMovesInHasASecondBase()
    {
        Match match = TestPerils.Closed("lost_colony");
        int homes = Homes(match);
        TestGlades.Answer(match, new("move_in"));
        Assert.Equal(2, match.Buildings.Count(building => building.Side == Cyan && building.IsOperational && building.Definition == match.FactionOf(Cyan).Hq));
        Assert.Equal(homes + 2, Homes(match));
    }

    /// <summary>It asks for the Good its Side has least of as it chooses, and stays with that when stocks change.</summary>
    [Fact]
    public void MovingInCostsWhatOneIsShortOf()
    {
        Match match = TestPerils.Opened("lost_colony");
        DefinitionId[] wanted = [.. match.ContentOf(match.Glades[0]).Find(_moveIn)!.Price.SelectMany(price => price.Scarcest).Where(match.Definitions.HasGood)];
        DefinitionId scarce = wanted[^1];
        EntityId hq = TestColonies.HqOf(match);
        match.StageGoods(hq, StoreRole.Depot, [.. wanted[..^1].Select(good => new GoodAmount(good, 5))]);
        TestColonies.Empty(match, hq, scarce);
        Assert.Equal(scarce, Asked(match));
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, _moveIn));
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(scarce, 9)]);
        Assert.Equal(scarce, Asked(match));
    }

    private static DefinitionId Asked(Match match) => TestGlades.Seen(match, Cyan).Content!.Choices.Single(choice => choice.Id == _moveIn).Price[^1].Good;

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

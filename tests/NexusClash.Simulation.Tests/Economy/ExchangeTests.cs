using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The Exchange stands near the middle of the Map, in nobody's way.</summary>
public sealed class ExchangeTests
{
    [Theory]
    [InlineData(1, MatchFormat.OneVsOne)]
    [InlineData(2, MatchFormat.OneVsOne)]
    [InlineData(3, MatchFormat.OneVsOne)]
    [InlineData(5, MatchFormat.TwoVsTwo)]
    [InlineData(6, MatchFormat.FreeForAllFour)]
    public void TheExchangeStandsNearTheMiddleAndClosesNoWay(int seed, MatchFormat format)
    {
        Match match = Staged(seed, format, TestEconomy.Mode.Id);
        Match without = Staged(seed, format, TestMatches.ShortCombat.Id);

        Exchange exchange = Assert.IsType<Exchange>(match.Exchange);
        Vector2 middle = new(exchange.Position.X, exchange.Position.Z);

        Assert.Null(without.Exchange);
        Assert.True(middle.Length() < match.BuildGrid.CellsX * BuildGrid.CellSize * 0.25f, $"It stands {middle.Length()} m from the middle.");
        Assert.Equal(PlacementRejection.BlockedByBuilding, match.CheckPlacement(SideId.Cyan, TestMatches.Station, exchange.Position).Rejection);
        BuildingState home = match.Buildings[0];
        for (int i = 1; i < MatchFormats.Sides(format).Count; i++)
        {
            Assert.True(match.Pathfinder.FindPath(home.Position, match.Buildings[i].Position).IsComplete, $"HQ {i} can't be reached.");
        }
    }

    private static Match Staged(int seed, MatchFormat format, DefinitionId mode) => ScenarioBuilder.OnGeneratedMap(seed, format)
        .WithDefinitions(ShippedDefinitions.For().With(modes: [TestMatches.ShortCombat, TestEconomy.Mode]))
        .InMode(mode)
        .WithoutFogOfWar()
        .Build().Match;
}

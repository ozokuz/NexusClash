using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The landings of a Map lie at a fair distance from every Side, in every Format.</summary>
public sealed class LandingTests
{
    /// <summary>The Pathfinder's own ways are the judge: they are measured quite unlike the ones the landings are chosen by.</summary>
    [Theory]
    [InlineData(MatchFormat.OneVsOne)]
    [InlineData(MatchFormat.TwoVsTwo)]
    [InlineData(MatchFormat.FreeForAllThree)]
    [InlineData(MatchFormat.FreeForAllFour)]
    public void EveryTeamHasAboutAsFarToEveryLanding(MatchFormat format)
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            Match match = Staged(seed, format);

            // With a HQ in every corner only the ground round the middle is fair, which isn't always enough for three.
            Assert.True(match.Landings.Count >= 2, $"Seed {seed} has {match.Landings.Count} landings.");
            foreach (Landing landing in match.Landings)
            {
                float[][] ways = [.. match.Buildings.Where(building => building.Definition == TestMatches.Hq)
                    .GroupBy(hq => MatchFormats.TeamOf(format, hq.Side))
                    .Select(team => team.Select(hq => LengthOf(match, hq.Position, landing.Position)).Order().ToArray())];
                for (int rank = 0; rank < ways[0].Length; rank++)
                {
                    float shortest = ways.Min(team => team[rank]);
                    float longest = ways.Max(team => team[rank]);
                    Assert.True(shortest > longest * 0.7f, $"Seed {seed}: {shortest:F0} m for one Team and {longest:F0} m for another to {landing.Position}.");
                }

                Assert.NotEqual(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, TestMatches.Shed, landing.Position).Rejection);
            }
        }
    }

    private static float LengthOf(Match match, Vector3 from, Vector3 to)
    {
        NavPath path = match.Pathfinder.FindPath(from, to);
        Assert.True(path.IsComplete, $"No way from {from} to {to}.");
        float length = 0f;
        for (int i = 1; i < path.Corners.Count; i++)
        {
            length += Vector3.Distance(path.Corners[i - 1], path.Corners[i]);
        }

        return length;
    }

    private static Match Staged(int seed, MatchFormat format)
    {
        MatchDefinitions shipped = ShippedDefinitions.For();
        MatchModeRecord mode = TestEconomy.Mode with { Economy = TestEconomy.Economy with { Traders = TestDeals.Traders } };
        return ScenarioBuilder.OnGeneratedMap(seed, format).WithDefinitions(shipped.With(modes: [mode])).InMode(mode.Id).WithoutFogOfWar().Build().Match;
    }
}

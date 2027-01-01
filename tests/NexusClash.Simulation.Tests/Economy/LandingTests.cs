using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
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

            AssertFair(match, $"Seed {seed}", least: 2, share: 0.7f);
            Assert.All(match.Landings, landing => Assert.NotEqual(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, TestMatches.Shed, landing.Position).Rejection));
        }
    }

    /// <summary>What covers a Map leaves pockets, and this one would be the fairest place of all.</summary>
    [Fact]
    public void NoneLiesWhereNobodyGetsIn()
    {
        BuildGrid grid = TestColonies.Begin().BuildGrid;
        NavFootprint[][] homes = [[new NavFootprint(new Vector3(-24f, 0f, 0f), new Vector2(4f))], [new NavFootprint(new Vector3(24f, 0f, 0f), new Vector2(4f))]];
        NavFootprint[] wall =
        [
            .. from side in new[] { -11f, 11f } select new NavFootprint(new Vector3(side, 0f, 0f), new Vector2(2f, 24f)),
            .. from side in new[] { -11f, 11f } select new NavFootprint(new Vector3(0f, 0f, side), new Vector2(24f, 2f)),
        ];
        NavFootprint[] blocked = [.. wall, .. homes.SelectMany(home => home)];

        List<Vector3> chosen = EventGrounds.Choose(TestDeals.Traders.Landings, new WalkingGround(new GroundCorners(grid, terrain: null), blocked), grid, null, 0f, homes, blocked);

        Assert.NotEmpty(chosen);
        Assert.All(chosen, spot => Assert.True(MathF.Max(MathF.Abs(spot.X), MathF.Abs(spot.Z)) > 11f, $"{spot} is walled in."));
    }

    /// <summary>Checks the landings of <paramref name="match"/>, called <paramref name="map"/> when they fail: at least <paramref name="least"/>, where the shortest way is more than a <paramref name="share"/> of the longest.</summary>
    internal static void AssertFair(Match match, string map, int least, float share)
    {
        // With a HQ in every corner only the ground round the middle is fair, which isn't always enough for three.
        Assert.True(match.Landings.Count >= least, $"{map} has {match.Landings.Count} landings.");
        foreach (Landing landing in match.Landings)
        {
            float[][] ways = [.. match.Buildings.Where(building => match.Definitions.GetBuilding(building.Definition).IsHq)
                .GroupBy(hq => MatchFormats.TeamOf(match.Settings.Format, hq.Side))
                .Select(team => team.Select(hq => LengthOf(match, hq.Position, landing.Position)).Order().ToArray())];
            for (int rank = 0; rank < ways[0].Length; rank++)
            {
                float shortest = ways.Min(team => team[rank]);
                float longest = ways.Max(team => team[rank]);
                Assert.True(shortest > longest * share, $"{map}: {shortest:F0} m for one Team and {longest:F0} m for another to {landing.Position}.");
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
        return ScenarioBuilder.OnGeneratedMap(seed, format).WithDefinitions(shipped.With(modes: [mode])).InMode(mode.Id).InOpenCountry().WithoutFogOfWar().Build().Match;
    }
}

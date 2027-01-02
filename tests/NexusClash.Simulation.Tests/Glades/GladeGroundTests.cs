using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>The Glades on the Maps of every shipped mode that has them, in every world and Format: matched for all Sides, closed, and never across the last way.</summary>
public sealed class GladeGroundTests
{
    /// <summary>The same as for the grounds of Map events: the Exchange may lengthen the way of one Side.</summary>
    private const float LeastShare = 0.55f;

    /// <summary>On how many Maps of a batch every Side has a Perilous Glade near it. A Map without room for them is still made.</summary>
    private const float LeastPerilousShare = 0.85f;

    /// <summary>On how many a Forbidden Glade lies between the Sides, and on how many at least one people lives where the mode has any. Each is rounded down to whole Maps.</summary>
    private const float LeastForbiddenShare = 0.8f;
    private const float LeastPeopledShare = 0.95f;

    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    public static TheoryData<string, string> ModesAndWorlds() => [.. from mode in _shipped.Modes where mode.Glades != null from world in _shipped.Environments select (mode.Id.Value, world.Id.Value)];

    [Theory]
    [MemberData(nameof(ModesAndWorlds))]
    public void EverySideHasTheSameGladesAsFarAway(string mode, string world) => Check(FilledMaps.InTurn(mode, world, firstSeed: 1, seeds: 1), isBatch: false);

    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(ModesAndWorlds))]
    public void SidesHaveTheSameGladesOnManyMaps(string mode, string world) => Check(FilledMaps.InTurn(mode, world, firstSeed: 200, seeds: 8), isBatch: true);

    /// <summary>Found by looking at a hundred Maps for each Format: the way of one Side was 36 to 54 % as long as another's.</summary>
    [Theory]
    [Trait("Category", "Soak")]
    [InlineData("long_combined", "breaker_fields", "Highlands", MatchFormat.OneVsOne, 207)]
    [InlineData("long_combined", "forest_world", "Maze", MatchFormat.TwoVsTwo, 220)]
    [InlineData("long_combined", "long_frost", "Highlands", MatchFormat.FreeForAllThree, 200)]
    [InlineData("short_economy", "breaker_fields", "Open field", MatchFormat.OneVsOne, 207)]
    [InlineData("short_economy", "forest_world", "Highlands", MatchFormat.FreeForAllThree, 202)]
    public void MapsThatWereUnfairAreFair(string mode, string world, string preset, MatchFormat format, int seed) => Check([FilledMaps.On(mode, world, preset, format, seed)], isBatch: false);

    /// <param name="cases">Maps of one world and mode.</param>
    /// <param name="isBatch">True for enough Maps to ask on how many of them there are Glades of each kind, and people. Else they are Maps that other tests may look at too.</param>
    private static void Check(FilledMaps.Case[] cases, bool isBatch)
    {
        MatchModeRecord mode = _shipped.ModeOrDefault(cases[0].Mode);
        string which = $"{mode.Id}, {cases[0].World.Id}";
        (int Glades, bool HasPerilous, bool HasForbidden, bool HasPeople, string Line)[] found = [.. ParallelWork.Run(cases, c =>
        {
            long start = Stopwatch.GetTimestamp();
            MapGenerationResult made = isBatch ? c.Generate() : TestMaps.Generate(c.Map, c.Seed, c.Rules);
            double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            string name = c.ToString();
            if (made.Map is not GeneratedMap map)
            {
                // A seed that makes no Map makes none without Glades either.
                Assert.Null(MapGenerator.Generate(c.Map, c.Seed, (mode with { Glades = null }).ApplyTo(c.Played.ApplyTo(TestMapRules.Shipped())) with { Format = c.Format }).Map);
                return (0, false, false, false, $"{name}: {made.FailureReason}");
            }

            Match match = new(
                new MatchStartSettings(c.Format, map.Seed) { Mode = mode.Id, Environment = c.World.Id, Map = map, FogOfWar = false, EventSeed = c.Seed },
                _shipped.ReachableBy([], c.Played.RawResources.Select(raw => raw.Good), mode.Id, c.World),
                isBatch ? new DotRecastPathfinder(map.Terrain) : TestMaps.Pathfinder(map.Terrain));

            Assert.All(match.Glades, glade => Assert.False(glade.IsOpen));

            // Nothing that lava takes: no Glade, and with it no Camp, and no ground of an event.
            if (c.Played.TimedGround?.Burn != null)
            {
                Assert.DoesNotContain(map.Reserved, place => map.Terrain.IsAreaClosed(place.Position, place.Size.X * 0.5f, place.Size.Y * 0.5f, int.MaxValue));
            }

            // Nobody just walks into one that has to give its neighbours time to come.
            Assert.DoesNotContain(match.Glades, glade => mode.Glades!.LeastOpenSecondsOf(glade.Danger) > 0 && mode.Glades.GetCover(glade.Cover).CarriesPeople);

            // With every Cover standing, all HQs still have a way to each other.
            BuildingState[] hqs = [.. match.Buildings.Where(building => match.Definitions.GetBuilding(building.Definition).IsHq)];
            Assert.All(hqs, hq => LengthOf(match, hqs[0].Position, hq.Position, name));

            float least = 1f;
            foreach (IGrouping<DefinitionId, ReservedPlace> kind in map.Reserved.Where(place => mode.Glades!.Sets.Any(set => set.Places.Use == place.Use)).GroupBy(place => place.Use))
            {
                foreach (IGrouping<int, ReservedPlace> set in kind.GroupBy(place => place.Set))
                {
                    float share = ShareOf(match, c.Format, set, name);
                    Assert.True(share >= LeastShare, $"{name}: the shortest way to a Glade of {kind.Key} is {share:P0} of the longest.");
                    least = Math.Min(least, share);
                }

                // What is inside is matched too: each Side has the same hand.
                string[] hands = [.. hqs.Select(hq => string.Join(" ", kind.Where(place => place.For.Contains(hq.Side))
                    .Select(place => match.Glades.Single(glade => glade.Position == place.Position)).Select(glade => glade.Content.Value).Order(StringComparer.Ordinal))).Distinct()];
                Assert.Single(hands);
            }

            return (match.Glades.Count, match.Glades.Any(glade => glade.Danger == GladeDanger.Perilous), match.Glades.Any(glade => glade.Danger == GladeDanger.Forbidden), map.Reserved.Any(place => place.Use == mode.Events?.Peoples?.Places.Use), $"{name}: {match.Glades.Count} Glades, grounds {match.GroundsForEvents.GroupBy(ground => ground.Set).Count()}, attempt {map.Attempt}, {least:P0}, {milliseconds:F0} ms");
        })];
        Assert.True(found.Any(each => each.Glades > 0), $"{which}: no Map has a Glade.");
        Assert.True(!isBatch || found.Count(each => each.HasPerilous) >= (int)(found.Length * LeastPerilousShare), $"{which}: only {found.Count(each => each.HasPerilous)} of {found.Length} Maps have a Perilous Glade for every Side.");
        Assert.True(!isBatch || found.Count(each => each.HasForbidden) >= (int)(found.Length * LeastForbiddenShare), $"{which}: only {found.Count(each => each.HasForbidden)} of {found.Length} Maps have a Forbidden Glade.");
        Assert.True(!isBatch || mode.Events?.Peoples == null || found.Count(each => each.HasPeople) >= (int)(found.Length * LeastPeopledShare), $"{which}: only {found.Count(each => each.HasPeople)} of {found.Length} Maps have a people.");
        TestContext.Current.TestOutputHelper?.WriteLine($"{which}: {found.Average(each => each.Glades):F1} Glades a Map, {found.Count(each => each.HasPerilous)} of {found.Length} with Perilous ones, {found.Count(each => each.HasForbidden)} with Forbidden ones\n{string.Join("\n", found.Select(each => each.Line))}");
    }

    /// <summary>The shortest way to the edge of a Glade of <paramref name="set"/>, for those it is for, as a share of the longest. The Pathfinder is the judge: it measures quite unlike the generator.</summary>
    private static float ShareOf(Match match, MatchFormat format, IEnumerable<ReservedPlace> set, string name)
    {
        List<float> ways = [];
        BuildingState[] hqs = [.. match.Buildings.Where(building => match.Definitions.GetBuilding(building.Definition).IsHq)];
        foreach (ReservedPlace place in set)
        {
            float reach = (place.Size.X * 0.5f) + 1f;
            Vector3[] edges = [new(reach, 0f, 0f), new(-reach, 0f, 0f), new(0f, 0f, reach), new(0f, 0f, -reach)];
            foreach (IGrouping<TeamId, BuildingState> team in hqs.Where(hq => place.For.Contains(hq.Side)).GroupBy(hq => MatchFormats.TeamOf(format, hq.Side)))
            {
                ways.Add(team.Min(hq => edges.Min(edge => LengthOf(match, hq.Position, place.Position + edge, name))));
            }
        }

        return ways.Min() / ways.Max();
    }

    private static float LengthOf(Match match, Vector3 from, Vector3 to, string name)
    {
        NavPath path = match.Pathfinder.FindPath(from, to);
        Assert.True(path.IsComplete, $"{name}: no way from {from} to {to}.");
        return path.Corners.Zip(path.Corners.Skip(1), Vector3.Distance).Sum();
    }
}

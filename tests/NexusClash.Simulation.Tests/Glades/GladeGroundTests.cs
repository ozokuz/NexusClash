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

    /// <summary>On how many a Forbidden Glade lies between the Sides, and on how many at least one people lives where the mode has any.</summary>
    private const float LeastForbiddenShare = 0.8f;
    private const float LeastPeopledShare = 0.95f;

    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    public static TheoryData<string, string> ModesAndWorlds() => [.. from mode in _shipped.Modes where mode.Glades != null from world in _shipped.Environments select (mode.Id.Value, world.Id.Value)];

    [Theory]
    [MemberData(nameof(ModesAndWorlds))]
    public void EverySideHasTheSameGladesAsFarAway(string mode, string world) => Check(mode, world, firstSeed: 1, seeds: 1);

    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(ModesAndWorlds))]
    public void SidesHaveTheSameGladesOnManyMaps(string mode, string world) => Check(mode, world, firstSeed: 200, seeds: 8);

    private static void Check(string modeId, string worldId, int firstSeed, int seeds)
    {
        MatchModeRecord mode = _shipped.ModeOrDefault(new DefinitionId(modeId));
        FilledMaps.Case[] cases = FilledMaps.InTurn(modeId, worldId, firstSeed, seeds);
        (int Glades, bool HasPerilous, bool HasForbidden, bool HasPeople, string Line)[] found = [.. ParallelWork.Run(cases, c =>
        {
            long start = Stopwatch.GetTimestamp();
            MapGenerationResult made = seeds == 1 ? TestMaps.Generate(c.Map, c.Seed, c.Rules) : c.Generate();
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
                seeds == 1 ? TestMaps.Pathfinder(map.Terrain) : new DotRecastPathfinder(map.Terrain));

            Assert.All(match.Glades, glade => Assert.False(glade.IsOpen));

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
        Assert.True(found.Any(each => each.Glades > 0), $"{modeId}, {worldId}: no Map has a Glade.");
        Assert.True(seeds == 1 || found.Count(each => each.HasPerilous) >= found.Length * LeastPerilousShare, $"{modeId}, {worldId}: only {found.Count(each => each.HasPerilous)} of {found.Length} Maps have a Perilous Glade for every Side.");
        Assert.True(seeds == 1 || found.Count(each => each.HasForbidden) >= found.Length * LeastForbiddenShare, $"{modeId}, {worldId}: only {found.Count(each => each.HasForbidden)} of {found.Length} Maps have a Forbidden Glade.");
        Assert.True(seeds == 1 || mode.Events?.Peoples == null || found.Count(each => each.HasPeople) >= found.Length * LeastPeopledShare, $"{modeId}, {worldId}: only {found.Count(each => each.HasPeople)} of {found.Length} Maps have a people.");
        TestContext.Current.TestOutputHelper?.WriteLine($"{modeId}, {worldId}: {found.Average(each => each.Glades):F1} Glades a Map, {found.Count(each => each.HasPerilous)} of {found.Length} with Perilous ones, {found.Count(each => each.HasForbidden)} with Forbidden ones\n{string.Join("\n", found.Select(each => each.Line))}");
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

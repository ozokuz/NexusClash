using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Wildlife;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>Where the animals the game ships live on its Maps: none in Short Combat, and no Side better off than another in Long Combined.</summary>
public sealed class WildlifeMapTests(ITestOutputHelper output)
{
    /// <summary>The longest of the Sides' ways to their animals may be so many times the shortest.</summary>
    private const float MostUneven = 2f;

    public static TheoryData<string, MatchFormat> Worlds => [.. from world in new[] { "forest_world", "mineral_planet", "long_frost", "breaker_fields", "restless_dunes" } from format in Enum.GetValues<MatchFormat>() select (world, format)];

    /// <summary>On how many Maps. <c>LAND_SEEDS</c> sets more, for a change to how Maps, animals, places or wrecks are laid.</summary>
    internal static readonly int Seeds = int.Parse(Environment.GetEnvironmentVariable("LAND_SEEDS") ?? "2", CultureInfo.InvariantCulture);

    [Theory]
    [MemberData(nameof(Worlds))]
    [InlineData("drowned_moor", MatchFormat.OneVsOne)]
    [InlineData("drowned_moor", MatchFormat.TwoVsTwo)]
    [InlineData("drowned_moor", MatchFormat.FreeForAllThree)]
    [InlineData("drowned_moor", MatchFormat.FreeForAllFour)]
    public void EverySideHasAsManyAnimalsAtItsFoodAndItsNearestIsFree(string world, MatchFormat format) => Check(world, format, Seeds);

    [Fact]
    public void ShortCombatHasNone()
    {
        foreach (string world in new[] { "forest_world", "mineral_planet", "long_frost", "breaker_fields", "restless_dunes", "drowned_moor", "hollow_below", "broken_sky" })
        {
            Assert.Empty(ShippedDefinitions.Create().EnvironmentOrDefault(new DefinitionId(world)).PlayedIn(TestMatches.ShortCombat.Id).Wildlife);
        }
    }

    private void Check(string world, MatchFormat format, int seeds)
    {
        List<string> problems = [];
        int without = 0;
        for (int seed = 1; seed <= seeds; seed++)
        {
            Match match = Begin(new DefinitionId(world), format, seed * 7919);
            Vector3[] hqs = [.. MatchFormats.Sides(format).Select(side => match.GetBuilding(match.StartingHqOf(side)).Position)];
            foreach (IGrouping<int, AnimalGroup> kind in match.AnimalGroups.GroupBy(group => group.Kind))
            {
                WildlifeRecord animal = match.Environment.Wildlife[kind.Key];
                if (animal.Habit is not DefendsFood)
                {
                    continue;
                }

                // One each, settled Side by Side in Seat order, or fewer: then every Side has the nearest of them.
                AnimalGroup[] groups = [.. kind];
                float[] ways = groups.Length == hqs.Length * animal.Groups
                    ? [.. groups.Select((group, i) => WayTo(match, hqs[i % hqs.Length], group.Home))]
                    : [.. hqs.Select(hq => groups.Min(group => WayTo(match, hq, group.Home)))];
                if (ways.Max() > ways.Min() * MostUneven)
                {
                    problems.Add($"seed {seed}: {animal.Unit} at {string.Join(", ", ways.Select(way => $"{way:0}"))} m");
                }

                if (groups.Any(group => hqs.Any(hq => Vector3.Distance(hq, group.Home) < animal.ClearOfHq)))
                {
                    problems.Add($"seed {seed}: {animal.Unit} at an HQ");
                }
            }

            // In a world where some defend their food, some of those; else any.
            bool isAboutFood = match.Environment.Wildlife.Any(animal => animal.Habit is DefendsFood);
            without += match.AnimalGroups.Any(group => !isAboutFood || match.Environment.Wildlife[group.Kind].Habit is DefendsFood) ? 0 : 1;
            string where = string.Join("; ", match.AnimalGroups.Select(group => $"{match.Environment.Wildlife[group.Kind].Unit} {string.Join("/", hqs.Select(hq => $"{WayTo(match, hq, group.Home):0}"))}"));
            output.WriteLine($"{world} {format} seed {seed}: {where}");
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.True(without * 4 <= seeds, $"{without} of {seeds} Maps have none, or none at their food.");
    }

    /// <summary>A match of Long Combined on a generated Map of <paramref name="world"/>, with <paramref name="whole"/> or the shipped numbers.</summary>
    internal static Match Begin(DefinitionId world, MatchFormat format, int seed, MatchDefinitions? whole = null)
    {
        whole ??= ShippedDefinitions.Create();
        EnvironmentRecord usual = whole.EnvironmentOrDefault(world);
        EnvironmentRecord played = usual.PlayedIn(TestColonies.Mode);
        MapSettings size = MatchFormats.SideCount(format) > 2 ? TestMapSettings.Standard(MapShape.Square, 144, 144) : TestMapSettings.Default;
        MapGenerationRules rules = played.ApplyTo(TestMapRules.Shipped()) with { Format = format };
        GeneratedMap map = TestMaps.Generate(usual.Fit(size, TestColonies.Mode), seed, rules).Map!;
        MatchStartSettings settings = new(format, seed)
        {
            Mode = TestColonies.Mode,
            Environment = world,
            Factions = [.. MatchFormats.Sides(format).Select(_ => ShippedElarans.Id)],
            FogOfWar = false,
            Map = map,
        };
        return new Match(settings, whole.ReachableBy([ShippedElarans.Id], played.RawResources.Select(raw => raw.Good), TestColonies.Mode, played), TestMaps.Pathfinder(map.Terrain));
    }

    internal static float WayTo(Match match, Vector3 from, Vector3 to)
    {
        IReadOnlyList<Vector3> corners = match.Pathfinder.FindPath(from, to).Corners;
        return corners.Skip(1).Select((corner, i) => Vector3.Distance(corner, corners[i])).Sum();
    }
}

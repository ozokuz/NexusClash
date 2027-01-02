using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The grounds for Map events on the Maps of every shipped mode that has events, in every world and Format: there are enough, they are fair, and nobody builds on them.</summary>
public sealed class EventGroundTests
{
    /// <summary>The same as for the landings of Traders (<c>ShippedEconomyMapTests</c>): the Exchange stands on a Map once it is made, and may lengthen the way of one Side.</summary>
    private const float LeastShare = 0.55f;

    /// <summary>Neutral peoples get what ground is left over (<see cref="PlaceSetRules.IsLast"/>), so the Map can only be as fair to them as that allows. Their place is no event: what they want is brought over many cycles.</summary>
    private const float LeastShareToPeoples = 0.3f;

    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    public static TheoryData<string, string> ModesAndWorlds() => [.. from mode in _shipped.Modes where mode.Events != null from world in _shipped.Environments select (mode.Id.Value, world.Id.Value)];

    [Theory]
    [MemberData(nameof(ModesAndWorlds))]
    public void EveryMapHasFairGroundsThatStayFree(string mode, string world) => Check(FilledMaps.InTurn(mode, world, firstSeed: 1, seeds: 2), isShared: true);

    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(ModesAndWorlds))]
    public void ManyMapsHaveFairGrounds(string mode, string world) => Check(FilledMaps.InTurn(mode, world, firstSeed: 100, seeds: 8), isShared: false);

    /// <summary>Found by looking at a hundred Maps for each Format: the way of one Side was 35 % as long as another's.</summary>
    [Fact]
    [Trait("Category", "Soak")]
    public void AMapThatWasUnfairToThreeIsFair()
    {
        EnvironmentRecord world = _shipped.EnvironmentOrDefault(new DefinitionId("mineral_planet"));
        DefinitionId mode = new("short_economy");
        (string Name, MapSettings Map) preset = TestMapSettings.BuiltIn.Single(each => each.Name == "Highlands");
        Check([new FilledMaps.Case(world, mode, preset.Name, world.Fit(preset.Map, mode), MatchFormat.FreeForAllThree, 102)], isShared: false);
    }

    /// <param name="isShared">True for Maps that other tests look at too.</param>
    private static void Check(FilledMaps.Case[] cases, bool isShared)
    {
        (int Sets, string Line)[] found = [.. ParallelWork.Run(cases, c =>
        {
            GeneratedMap map = (isShared ? TestMaps.Generate(c.Map, c.Seed, c.Rules) : c.Generate()).Map!;
            Match match = new(
                new MatchStartSettings(c.Format, map.Seed) { Mode = c.Mode, Environment = c.World.Id, Map = map, FogOfWar = false },
                _shipped.ReachableBy([], c.Played.RawResources.Select(raw => raw.Good), c.Mode, c.World),
                isShared ? TestMaps.Pathfinder(map.Terrain) : new DotRecastPathfinder(map.Terrain));
            string name = c.ToString();
            Assert.True(match.GroundsForEvents.Count > match.Peoples.Count, $"{name} has no ground.");
            int sets = 0;
            float least = 1f;
            foreach (IGrouping<int, ReservedPlace> set in match.GroundsForEvents.GroupBy(ground => ground.Set))
            {
                float share = ShareOf(match, c.Format, set, name);
                bool isOfPeople = match.Peoples.Any(people => ReferenceEquals(match.GroundsForEvents[people.Ground], set.First()));
                Assert.True(share >= (isOfPeople ? LeastShareToPeoples : LeastShare), $"{name}: the shortest way to {(isOfPeople ? "a people" : set.First().Use)} for {set.First().Sharing} is {share:P0} of the longest.");
                least = Math.Min(least, share);
                sets++;
            }

            Assert.All(match.GroundsForEvents, ground => Assert.NotEqual(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, TestMatches.Shed, ground.Position).Rejection));
            return (sets, $"{name}: {string.Join(" ", match.GroundsForEvents.GroupBy(ground => ground.Sharing).Select(kind => $"{kind.Key} {kind.Count()}"))}, attempt {map.Attempt}, {least:P0}, landings {match.Landings.Count}");
        })];
        TestContext.Current.TestOutputHelper?.WriteLine($"{found.Average(each => each.Sets):F1} sets a Map\n{string.Join("\n", found.Select(each => each.Line))}");
    }

    /// <summary>The shortest way to a ground of <paramref name="set"/>, for those it is for, as a share of the longest. The Pathfinder is the judge: it measures quite unlike the generator.</summary>
    private static float ShareOf(Match match, MatchFormat format, IEnumerable<ReservedPlace> set, string name)
    {
        List<float> ways = [];
        BuildingState[] hqs = [.. match.Buildings.Where(building => match.Definitions.GetBuilding(building.Definition).IsHq)];
        foreach (ReservedPlace ground in set)
        {
            foreach (IGrouping<TeamId, BuildingState> team in hqs.Where(hq => ground.For.Contains(hq.Side)).GroupBy(hq => MatchFormats.TeamOf(format, hq.Side)))
            {
                ways.Add(team.Min(hq => EndsOf(match, ground).Min(end => LengthOf(match, hq.Position, end, name))));
            }
        }

        return ways.Min() / ways.Max();
    }

    /// <summary>Where one stands at <paramref name="ground"/>: its middle, or before each end of a Ramp that is closed, as nobody gets into that.</summary>
    private static Vector3[] EndsOf(Match match, ReservedPlace ground)
    {
        MapTerrain terrain = match.Settings.Map!.Terrain;
        terrain.TryWorldToCell(ground.Position, out int x, out int z);
        return terrain.Ramps.FirstOrDefault(each => each.Contains(x, z)) is MapRamp ramp ? [ramp.TopLanding(terrain), ramp.BottomLanding(terrain)] : [ground.Position];
    }

    private static float LengthOf(Match match, Vector3 from, Vector3 to, string name)
    {
        NavPath path = match.Pathfinder.FindPath(from, to);
        Assert.True(path.IsComplete, $"{name}: no way from {from} to {to}.");
        return path.Corners.Zip(path.Corners.Skip(1), Vector3.Distance).Sum();
    }
}

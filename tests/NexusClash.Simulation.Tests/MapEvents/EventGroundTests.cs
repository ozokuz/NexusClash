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

    public static TheoryData<string, string, MatchFormat> ModesWorldsAndFormats()
    {
        TheoryData<string, string, MatchFormat> all = [];
        foreach (MatchModeRecord mode in _shipped.Modes.Where(mode => mode.Events != null))
        {
            foreach (EnvironmentRecord world in _shipped.Environments)
            {
                foreach (MatchFormat format in Enum.GetValues<MatchFormat>())
                {
                    all.Add(mode.Id.Value, world.Id.Value, format);
                }
            }
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(ModesWorldsAndFormats))]
    public void EveryMapHasFairGroundsThatStayFree(string mode, string world, MatchFormat format) => Check(mode, world, format, firstSeed: 1, seeds: 2);

    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(ModesWorldsAndFormats))]
    public void ManyMapsHaveFairGrounds(string mode, string world, MatchFormat format) => Check(mode, world, format, firstSeed: 100, seeds: 25);

    private static void Check(string modeId, string worldId, MatchFormat format, int firstSeed, int seeds)
    {
        MatchModeRecord mode = _shipped.ModeOrDefault(new DefinitionId(modeId));
        EnvironmentRecord world = _shipped.EnvironmentOrDefault(new DefinitionId(worldId));
        (string Preset, MapSettings Map, int Seed)[] cases =
            [.. from preset in TestMapSettings.BuiltIn from seed in Enumerable.Range(firstSeed, seeds) select (preset.Name, world.Fit(preset.Map, mode.Id), seed)];
        (int Sets, string Line)[] found = [.. ParallelWork.Run(cases, c =>
        {
            EnvironmentRecord played = world.PlayedIn(mode.Id);
            GeneratedMap map = MapGenerator.Generate(c.Map, c.Seed, mode.ApplyTo(played.ApplyTo(TestMapRules.Shipped())) with { Format = format }).Map!;
            Match match = new(
                new MatchStartSettings(format, map.Seed) { Mode = mode.Id, Environment = world.Id, Map = map, FogOfWar = false },
                _shipped.ReachableBy([], played.RawResources.Select(raw => raw.Good), mode.Id, world),
                new DotRecastPathfinder(map.Terrain));
            string name = $"{c.Preset}, seed {c.Seed}";
            Assert.True(match.GroundsForEvents.Count > match.Peoples.Count, $"{worldId}, {format}, {name} has no ground.");
            int sets = 0;
            float least = 1f;
            foreach (IGrouping<int, ReservedPlace> set in match.GroundsForEvents.GroupBy(ground => ground.Set))
            {
                float share = ShareOf(match, format, set, name);
                bool isOfPeople = match.Peoples.Any(people => ReferenceEquals(match.GroundsForEvents[people.Ground], set.First()));
                Assert.True(share >= (isOfPeople ? LeastShareToPeoples : LeastShare), $"{worldId}, {format}, {name}: the shortest way to {(isOfPeople ? "a people" : set.First().Use)} for {set.First().Sharing} is {share:P0} of the longest.");
                least = Math.Min(least, share);
                sets++;
            }

            Assert.All(match.GroundsForEvents, ground => Assert.NotEqual(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, TestMatches.Shed, ground.Position).Rejection));
            return (sets, $"{name}: {string.Join(" ", match.GroundsForEvents.GroupBy(ground => ground.Sharing).Select(kind => $"{kind.Key} {kind.Count()}"))}, attempt {map.Attempt}, {least:P0}, landings {match.Landings.Count}");
        })];
        TestContext.Current.TestOutputHelper?.WriteLine($"{worldId}, {format}: {found.Average(each => each.Sets):F1} sets a Map\n{string.Join("\n", found.Select(each => each.Line))}");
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

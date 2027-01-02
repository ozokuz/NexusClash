using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

public sealed class TmpSprings
{
    [Fact]
    public void Measure()
    {
        MatchDefinitions whole = ShippedDefinitions.Create();
        FilledMaps.Case[] cases = [.. FilledMaps.Sample(3).Where(c => c.Played.Places.Any(place => place.ClearsWithin > 0f)).Where((_, i) => i % 4 == 0)];
        List<string> log = [];
        foreach ((int draws, float even) in new[] { (1, 1.2f), (1, 1.2f), (8, 1.2f) })
        {
            Match.MostPlaceDraws = draws;
            Match.EvenPlaces = even;
            string[] made = Array.ConvertAll(cases, c =>
            {
                GeneratedMap map = c.Make(out _)!;
                MatchStartSettings settings = new(c.Format, c.Seed) { Mode = c.Mode, Environment = c.World.Id, Factions = [.. MatchFormats.Sides(c.Format).Select(_ => ShippedElarans.Id)], FogOfWar = false, Map = map };
                MatchDefinitions own = whole.ReachableBy([ShippedElarans.Id], c.Played.RawResources.Select(raw => raw.Good), c.Mode, c.Played);
                var finder = TestMaps.Pathfinder(map.Terrain);
                long start = Stopwatch.GetTimestamp();
                Match match = new(settings, own, finder);
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                Vector3[] hqs = [.. MatchFormats.Sides(c.Format).Select(side => match.GetBuilding(match.StartingHqOf(side)).Position)];
                float[] ways = [.. hqs.Select(hq => match.SpecialPlaces.Select(place => WildlifeMapTests.WayTo(match, hq, place.Position)).DefaultIfEmpty(1f).Min())];
                return FormattableString.Invariant($"{c.Mode}|{match.SpecialPlaces.Count}|{ways.Max() / ways.Min()}|{ms}|{c}");
            });
            foreach (var mode in made.Select(line => line.Split('|')).GroupBy(parts => parts[0]))
            {
                float[] uneven = [.. mode.Select(parts => float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture)).Order()];
                double ms = mode.Average(parts => double.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture));
                log.Add($"DRAWS {draws}/{even} {mode.Key}: {uneven.Length} maps, {mode.Sum(parts => int.Parse(parts[1]))} springs, none on {mode.Count(parts => parts[1] == "0")}, mean {uneven.Average():0.000}, 90% {uneven[uneven.Length * 9 / 10]:0.00}, worst {string.Join(" ", uneven.TakeLast(4).Select(u => $"{u:0.00}"))}, start {ms:0} ms, longest {mode.Max(parts => double.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture)):0}");
            }
        }

        Assert.Fail(string.Join("\n", log));
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Profiler;

/// <summary>Generates the largest Maps of Long Combined in both worlds, flat and raised, and prints how often that works and how long it and the navmesh take.</summary>
internal static class LargeMaps
{
    public static void Run(int seeds)
    {
        MapSettings raised = LargeLongMatch.Map;
        MapSettings flat = raised with { ElevationLevels = 0, ElevationCoverage = 0 };
        Console.WriteLine("| World | Ground | Format | Made | Attempts, most | Generate, median / worst ms | Navmesh, median / worst ms |");
        Console.WriteLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (DefinitionId world in (DefinitionId[])[LargeLongMatch.Forest, LargeLongMatch.MineralPlanet])
        {
            foreach ((string ground, MapSettings settings) in ((string, MapSettings)[])[("flat", flat), ("raised", raised)])
            {
                foreach (MatchFormat format in Enum.GetValues<MatchFormat>())
                {
                    Print(world, ground, settings, format, seeds);
                }
            }
        }
    }

    private static void Print(DefinitionId world, string ground, MapSettings settings, MatchFormat format, int seeds)
    {
        List<double> generated = [];
        List<double> navmesh = [];
        List<string> failures = [];
        int attempts = 0;
        for (int seed = 1; seed <= seeds; seed++)
        {
            long start = Stopwatch.GetTimestamp();
            MapGenerationResult result = LargeLongMatch.GenerateMap(settings, format, seed, world);
            generated.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            attempts = Math.Max(attempts, result.AttemptsUsed);
            if (result.Map == null)
            {
                failures.Add($"seed {seed}: {result.FailureReason}");
                continue;
            }

            start = Stopwatch.GetTimestamp();
            _ = new DotRecastPathfinder(result.Map.Terrain);
            navmesh.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        Console.WriteLine($"| {world} | {ground} | {format} | {navmesh.Count} of {seeds} | {attempts} | {MedianAndWorst(generated)} | {MedianAndWorst(navmesh)} |");
        foreach (string failure in failures)
        {
            Console.Error.WriteLine($"{world}, {ground}, {format}, {failure}");
        }
    }

    private static string MedianAndWorst(List<double> times) =>
        times.Count == 0 ? "-" : $"{times.Order().ElementAt(times.Count / 2):0} / {times.Max():0}";
}

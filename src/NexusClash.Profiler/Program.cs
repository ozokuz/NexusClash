using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Profiler;

/// <summary>Headless CLI entry point that runs simulation benchmark scenarios, or Bot matches for balance (<c>balance jobs.json parallel</c>), and outputs JSON. <c>maps seeds</c> times the generation of the largest Maps, <c>replay file ticks scenario</c> records the large Long match for tools/measure_long_match_drawing.py, and <c>glades</c> and <c>glade-kinds</c> list Glades for tools/list_glades.py.</summary>
public static class Program
{
    private const int ReportSchemaVersion = 1;
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>Runs selected benchmark scenarios and prints or saves the JSON report.</summary>
    public static int Main(string[] args)
    {
        if (args is ["balance", string jobs, string parallel])
        {
            return BalanceMatches.Run(jobs, int.Parse(parallel, CultureInfo.InvariantCulture));
        }

        if (args is ["maps", string seeds, .. string[] worlds])
        {
            LargeMaps.Run(int.Parse(seeds, CultureInfo.InvariantCulture), worlds.Length == 0 ? [LargeLongMatch.Forest, LargeLongMatch.MineralPlanet] : worlds.Select(world => new DefinitionId(world)));
            return 0;
        }

        if (args is ["replay", string path, string length, string longScenario])
        {
            File.WriteAllBytes(path, BuiltInScenarios.RecordLongMatch(int.Parse(length, CultureInfo.InvariantCulture), longScenario));
            return 0;
        }

        if (args is ["glades", string gladeMode, string world, string format, string mapSeed, string eventSeed, string factions])
        {
            return GladeLists.ListMatch(gladeMode, world, format, int.Parse(mapSeed, CultureInfo.InvariantCulture), int.Parse(eventSeed, CultureInfo.InvariantCulture), factions);
        }

        if (args is ["glade-kinds", string countedMode, string matches])
        {
            return GladeLists.CountKinds(countedMode, int.Parse(matches, CultureInfo.InvariantCulture));
        }

        if (!TryParseArgs(args, out CliOptions options, out string? error))
        {
            Console.Error.WriteLine(error);
            return 2;
        }

        if (options.ListOnly)
        {
            var listing = BuiltInScenarios.All.Select(s => new
            {
                name = s.Name,
                description = s.Description,
                defaultTicks = s.DefaultTicks,
                defaultSeed = s.DefaultSeed,
            });
            Console.WriteLine(JsonSerializer.Serialize(listing, _jsonOptions));
            return 0;
        }

        List<ProfileScenario> selected = SelectScenarios(options.Scenarios, out string? unknown);
        if (unknown != null)
        {
            Console.Error.WriteLine(unknown);
            return 2;
        }

        List<ScenarioReport> reports = new(selected.Count);
        foreach (ProfileScenario scenario in selected)
        {
            int ticks = options.TicksOverride ?? scenario.DefaultTicks;
            int seed = options.SeedOverride ?? scenario.DefaultSeed;
            reports.Add(scenario.Run(ticks, options.WarmupTicks, seed));
        }

#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        ProfileReport report = new(
            ReportSchemaVersion,
            SimulationVersion.Current,
            configuration,
            RuntimeInformation.FrameworkDescription,
            options.WarmupTicks,
            reports);

        string json = JsonSerializer.Serialize(report, _jsonOptions);
        if (string.IsNullOrEmpty(options.OutPath))
        {
            Console.WriteLine(json);
        }
        else
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(options.OutPath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(options.OutPath, json + Environment.NewLine);
        }

        return 0;
    }

    private static List<ProfileScenario> SelectScenarios(List<string> requested, out string? error)
    {
        error = null;
        if (requested.Count == 0)
        {
            return [.. BuiltInScenarios.All];
        }

        var byName = BuiltInScenarios.All.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        List<ProfileScenario> result = new(requested.Count);
        foreach (string name in requested)
        {
            if (!byName.TryGetValue(name, out ProfileScenario? scenario))
            {
                string valid = string.Join(", ", BuiltInScenarios.All.Select(s => s.Name));
                error = $"Unknown scenario '{name}'. Available: {valid}";
                return new List<ProfileScenario>();
            }

            result.Add(scenario);
        }

        return result;
    }

    private static bool TryParseArgs(string[] args, out CliOptions options, out string? error)
    {
        error = null;
        bool listOnly = false;
        List<string> scenarios = new();
        int? ticks = null;
        int warmup = 30;
        int? seed = null;
        string? outPath = null;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "--list":
                    listOnly = true;
                    break;
                case "--scenario":
                    if (!TryNext(args, ref i, arg, out string? scenarioArg, out error))
                    {
                        options = default;
                        return false;
                    }

                    foreach (string part in scenarioArg!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        scenarios.Add(part);
                    }

                    break;
                case "--ticks":
                    if (!TryNextInt(args, ref i, arg, min: 1, out int parsedTicks, out error))
                    {
                        options = default;
                        return false;
                    }

                    ticks = parsedTicks;
                    break;
                case "--warmup":
                    if (!TryNextInt(args, ref i, arg, min: 0, out int parsedWarmup, out error))
                    {
                        options = default;
                        return false;
                    }

                    warmup = parsedWarmup;
                    break;
                case "--seed":
                    if (!TryNextInt(args, ref i, arg, min: int.MinValue, out int parsedSeed, out error))
                    {
                        options = default;
                        return false;
                    }

                    seed = parsedSeed;
                    break;
                case "--out":
                    if (!TryNext(args, ref i, arg, out outPath, out error))
                    {
                        options = default;
                        return false;
                    }

                    break;
                default:
                    error = $"Unknown argument: {arg}";
                    options = default;
                    return false;
            }
        }

        options = new CliOptions(listOnly, scenarios, ticks, warmup, seed, outPath);
        return true;
    }

    private static bool TryNext(string[] args, ref int index, string flag, out string? value, out string? error)
    {
        if (index + 1 >= args.Length)
        {
            value = null;
            error = $"Missing value for {flag}.";
            return false;
        }

        value = args[++index];
        error = null;
        return true;
    }

    private static bool TryNextInt(string[] args, ref int index, string flag, int min, out int value, out string? error)
    {
        if (!TryNext(args, ref index, flag, out string? raw, out error))
        {
            value = 0;
            return false;
        }

        if (!int.TryParse(raw, out value) || value < min)
        {
            error = $"Invalid integer for {flag}: '{raw}'.";
            return false;
        }

        return true;
    }

    private readonly record struct CliOptions(
        bool ListOnly,
        List<string> Scenarios,
        int? TicksOverride,
        int WarmupTicks,
        int? SeedOverride,
        string? OutPath);
}

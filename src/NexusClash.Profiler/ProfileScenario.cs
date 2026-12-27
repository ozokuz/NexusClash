using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Profiling;

namespace NexusClash.Profiler;

/// <summary>One named benchmark scenario executed by the headless profiler.</summary>
public sealed record ProfileScenario(
    string Name,
    string Description,
    int DefaultTicks,
    int DefaultSeed,
    Func<int, int, int, ScenarioReport> Run);

/// <summary>JSON report emitted by the headless profiler for one or more scenarios.</summary>
public sealed record ProfileReport(
    int SchemaVersion,
    int SimulationVersion,
    string Configuration,
    string RuntimeVersion,
    int WarmupTicks,
    IReadOnlyList<ScenarioReport> Scenarios);

/// <summary>JSON metrics for a single executed scenario.</summary>
public sealed record ScenarioReport(
    string Name,
    string Description,
    int Seed,
    int WarmupTicks,
    int Ticks,
    double MapGenMs,
    double NavMeshInitMs,
    double TotalTickMs,
    double TotalMeasuredMs,
    double MeanTickMs,
    double P50TickMs,
    double P95TickMs,
    double P99TickMs,
    double MaxTickMs,
    long TotalTickAllocatedBytes,
    long TotalMeasuredAllocatedBytes,
    double AllocatedBytesPerTick,
    int FinalUnits,
    int FinalBuildings,
    string FinalStateHash,
    IReadOnlyList<SectionReport> Sections)
{
    /// <summary>What it costs to copy or send the match as it stands after the last tick.</summary>
    public StateReport? States { get; init; }

    /// <summary>The longest ticks, longest first, each with the time of its sections.</summary>
    public IReadOnlyList<SlowTickReport> SlowestTicks { get; init; } = [];

    /// <summary>What a tick of the slowest 5 % spends on each section, on average.</summary>
    public IReadOnlyDictionary<string, double> SlowestSectionMs { get; init; } = new Dictionary<string, double>();

    /// <summary>Builds a <see cref="ScenarioReport"/> from a <see cref="SimulationProfileSnapshot"/>.</summary>
    public static ScenarioReport FromSnapshot(
        string name,
        string description,
        int seed,
        int warmupTicks,
        double mapGenMs,
        double navMeshInitMs,
        int finalUnits,
        int finalBuildings,
        ulong finalStateHash,
        SimulationProfileSnapshot snapshot)
    {
        var sections = new SectionReport[snapshot.Sections.Count];
        for (int i = 0; i < snapshot.Sections.Count; i++)
        {
            SimulationSectionStats s = snapshot.Sections[i];
            sections[i] = new SectionReport(
                s.Section.ToString(),
                s.TotalMs,
                s.MsPerTick,
                s.PercentOfTotal,
                s.CallCount,
                s.TotalAllocatedBytes,
                s.AllocatedBytesPerTick);
        }

        return new ScenarioReport(
            name,
            description,
            seed,
            warmupTicks,
            snapshot.TickCount,
            mapGenMs,
            navMeshInitMs,
            snapshot.TotalTickMs,
            snapshot.TotalMeasuredMs,
            snapshot.MeanTickMs,
            snapshot.P50TickMs,
            snapshot.P95TickMs,
            snapshot.P99TickMs,
            snapshot.MaxTickMs,
            snapshot.TotalTickAllocatedBytes,
            snapshot.TotalMeasuredAllocatedBytes,
            snapshot.AllocatedBytesPerTick,
            finalUnits,
            finalBuildings,
            $"0x{finalStateHash:x16}",
            sections)
        {
            SlowestSectionMs = snapshot.SlowestSectionMs.Select((ms, section) => (Name: ((SimulationProfileSection)section).ToString(), ms)).ToDictionary(pair => pair.Name, pair => pair.ms),
            SlowestTicks = [.. snapshot.SlowestTicks.Select(slow => new SlowTickReport(
                slow.Tick,
                slow.Ms,
                slow.SectionMs.Select((ms, section) => ((SimulationProfileSection)section, ms)).ToDictionary(pair => pair.Item1.ToString(), pair => pair.ms),
                slow.AllocatedBytes,
                slow.Collections,
                slow.CollectionPauseMs,
                slow.CompileMs))],
        };
    }
}

/// <summary>JSON metrics for one of the longest ticks.</summary>
public sealed record SlowTickReport(long Tick, double Ms, IReadOnlyDictionary<string, double> SectionMs, long AllocatedBytes, int Collections, double CollectionPauseMs, double CompileMs);

/// <summary>
/// What the match as it stands costs to put into a Keyframe (its state hash included), to compress for a file and to restore, and what a
/// LAN Guest's view of it costs to encode; then what a building that goes up or falls costs, in the navmesh and in the tick after. Each time is the median of several.
/// </summary>
public sealed record StateReport(
    double KeyframeMs,
    int KeyframeBytes,
    double CompressMs,
    int CompressedBytes,
    double RestoreMs,
    double EncodeViewMs,
    int ViewBytes,
    double NavmeshChangeMs,
    double TickAfterNavmeshChangeMs);

/// <summary>JSON metrics for a single <see cref="SimulationProfileSection"/>.</summary>
public sealed record SectionReport(
    string Name,
    double TotalMs,
    double MsPerTick,
    double PercentOfTotal,
    long Calls,
    long TotalAllocatedBytes,
    double AllocatedBytesPerTick);

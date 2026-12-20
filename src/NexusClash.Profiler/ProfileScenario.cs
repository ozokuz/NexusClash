using System;
using System.Collections.Generic;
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
    int FinalRobots,
    int FinalBuildings,
    string FinalStateHash,
    IReadOnlyList<SectionReport> Sections)
{
    /// <summary>Builds a <see cref="ScenarioReport"/> from a <see cref="SimulationProfileSnapshot"/>.</summary>
    public static ScenarioReport FromSnapshot(
        string name,
        string description,
        int seed,
        int warmupTicks,
        double mapGenMs,
        double navMeshInitMs,
        int finalRobots,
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
            finalRobots,
            finalBuildings,
            $"0x{finalStateHash:x16}",
            sections);
    }
}

/// <summary>JSON metrics for a single <see cref="SimulationProfileSection"/>.</summary>
public sealed record SectionReport(
    string Name,
    double TotalMs,
    double MsPerTick,
    double PercentOfTotal,
    long Calls,
    long TotalAllocatedBytes,
    double AllocatedBytesPerTick);

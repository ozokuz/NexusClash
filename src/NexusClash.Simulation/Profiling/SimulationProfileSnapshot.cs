using System.Collections.Generic;

namespace NexusClash.Simulation.Profiling;

/// <summary>Aggregated timing and allocation metrics for one <see cref="SimulationProfileSection"/>.</summary>
public sealed record SimulationSectionStats(
    SimulationProfileSection Section,
    double TotalMs,
    double MsPerTick,
    double PercentOfTotal,
    long CallCount,
    long TotalAllocatedBytes,
    double AllocatedBytesPerTick);

/// <summary>One of the longest ticks of a profiled run: the time of each section in it, by its number, the garbage collections that fell in it, and how long it waited for .NET to compile code.</summary>
public sealed record SlowTick(long Tick, double Ms, IReadOnlyList<double> SectionMs, long AllocatedBytes, int Collections, double CollectionPauseMs, double CompileMs);

/// <summary>
/// Immutable summary of a profiled simulation run: per-tick latency percentiles, allocations and
/// exclusive per-subsystem breakdowns. <paramref name="SlowestSectionMs"/> is what a tick of the slowest 5 % spends on each section, by its number.
/// </summary>
public sealed record SimulationProfileSnapshot(
    int TickCount,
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
    IReadOnlyList<SimulationSectionStats> Sections,
    IReadOnlyList<SlowTick> SlowestTicks,
    IReadOnlyList<double> SlowestSectionMs);

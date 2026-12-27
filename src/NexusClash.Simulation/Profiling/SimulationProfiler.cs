using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime;

namespace NexusClash.Simulation.Profiling;

/// <summary>
/// Default <see cref="ISimulationProfiler"/> that records per-tick wall time, thread GC allocations
/// and exclusive per-subsystem breakdowns using a nested section stack.
/// </summary>
public sealed class SimulationProfiler : ISimulationProfiler
{
    private const int SectionCount = (int)SimulationProfileSection.Dealings + 1;

    private const int SlowTickCount = 8;

    private readonly List<long> _tickDurations;
    private readonly List<long> _tickAllocations;

    /// <summary>The time of every section in every tick, <see cref="SectionCount"/> of them for each.</summary>
    private readonly List<long> _tickSections;
    private readonly long[] _sectionStopwatchTicks = new long[SectionCount];
    private readonly long[] _sectionAllocatedBytes = new long[SectionCount];
    private readonly long[] _sectionCalls = new long[SectionCount];
    private readonly long[] _sectionsAtTickStart = new long[SectionCount];
    private readonly List<SlowTick> _slowTicks = new(SlowTickCount + 1);

    private SectionFrame[] _stack = new SectionFrame[16];
    private int _stackDepth;
    private bool _inTick;
    private long _tickStartTimestamp;
    private long _tickStartAllocatedBytes;
    private int _tickStartCollections;
    private double _tickStartPauseMs;
    private TimeSpan _tickStartCompileTime;
    private long _totalTickStopwatchTicks;
    private long _totalTickAllocatedBytes;
    private long _outsideTickStopwatchTicks;
    private long _outsideTickAllocatedBytes;

    /// <summary>Creates a profiler, optionally pre-sizing per-tick buffers for <paramref name="initialTickCapacity"/> ticks.</summary>
    public SimulationProfiler(int initialTickCapacity = 0)
    {
        if (initialTickCapacity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialTickCapacity));
        }

        _tickDurations = new List<long>(initialTickCapacity);
        _tickAllocations = new List<long>(initialTickCapacity);
        _tickSections = new List<long>(initialTickCapacity * SectionCount);
    }

    /// <summary>Clears all recorded ticks and section totals while retaining buffer capacity.</summary>
    public void Reset()
    {
        _tickDurations.Clear();
        _tickAllocations.Clear();
        _tickSections.Clear();
        Array.Clear(_sectionStopwatchTicks);
        Array.Clear(_sectionAllocatedBytes);
        Array.Clear(_sectionCalls);
        _slowTicks.Clear();
        _stackDepth = 0;
        _inTick = false;
        _totalTickStopwatchTicks = 0;
        _totalTickAllocatedBytes = 0;
        _outsideTickStopwatchTicks = 0;
        _outsideTickAllocatedBytes = 0;
    }

    /// <inheritdoc />
    public void BeginTick(long tick)
    {
        _inTick = true;
        _sectionStopwatchTicks.CopyTo(_sectionsAtTickStart, 0);
        _tickStartCollections = GC.CollectionCount(0);
        _tickStartPauseMs = GC.GetTotalPauseDuration().TotalMilliseconds;
        _tickStartCompileTime = JitInfo.GetCompilationTime(currentThread: true);
        _tickStartAllocatedBytes = GC.GetAllocatedBytesForCurrentThread();
        _tickStartTimestamp = Stopwatch.GetTimestamp();
    }

    /// <inheritdoc />
    public void EndTick(long tick)
    {
        long now = Stopwatch.GetTimestamp();
        long allocatedNow = GC.GetAllocatedBytesForCurrentThread();
        if (!_inTick)
        {
            return;
        }

        long elapsed = Math.Max(0L, now - _tickStartTimestamp);
        long allocated = Math.Max(0L, allocatedNow - _tickStartAllocatedBytes);
        _tickDurations.Add(elapsed);
        _tickAllocations.Add(allocated);
        for (int i = 0; i < SectionCount; i++)
        {
            _tickSections.Add(_sectionStopwatchTicks[i] - _sectionsAtTickStart[i]);
        }

        _totalTickStopwatchTicks += elapsed;
        _totalTickAllocatedBytes += allocated;
        _inTick = false;
        NoteSlowTick(tick, elapsed, allocated);
    }

    /// <inheritdoc />
    public void BeginSection(SimulationProfileSection section)
    {
        long now = Stopwatch.GetTimestamp();
        long allocatedNow = GC.GetAllocatedBytesForCurrentThread();
        if (_stackDepth > 0)
        {
            ref SectionFrame parent = ref _stack[_stackDepth - 1];
            Accumulate(parent.Section, now - parent.ResumeTimestamp, allocatedNow - parent.ResumeAllocatedBytes, parent.StartedOutsideTick);
        }

        if (_stackDepth == _stack.Length)
        {
            Array.Resize(ref _stack, _stack.Length * 2);
        }

        _stack[_stackDepth++] = new SectionFrame(section, now, allocatedNow, !_inTick);
    }

    /// <inheritdoc />
    public void EndSection(SimulationProfileSection section)
    {
        long now = Stopwatch.GetTimestamp();
        long allocatedNow = GC.GetAllocatedBytesForCurrentThread();
        if (_stackDepth == 0)
        {
            return;
        }

        SectionFrame frame = _stack[--_stackDepth];
        Accumulate(frame.Section, now - frame.ResumeTimestamp, allocatedNow - frame.ResumeAllocatedBytes, frame.StartedOutsideTick);
        _sectionCalls[(int)frame.Section]++;

        if (_stackDepth > 0)
        {
            ref SectionFrame parent = ref _stack[_stackDepth - 1];
            parent.ResumeTimestamp = now;
            parent.ResumeAllocatedBytes = allocatedNow;
        }
    }

    /// <summary>Computes an immutable summary snapshot from all ticks and sections recorded so far.</summary>
    public SimulationProfileSnapshot Snapshot()
    {
        double msPerStopwatchTick = 1000.0 / Stopwatch.Frequency;
        int tickCount = _tickDurations.Count;
        double totalTickMs = _totalTickStopwatchTicks * msPerStopwatchTick;
        double totalMeasuredMs = (_totalTickStopwatchTicks + _outsideTickStopwatchTicks) * msPerStopwatchTick;
        long totalMeasuredAllocatedBytes = _totalTickAllocatedBytes + _outsideTickAllocatedBytes;

        double meanTickMs = tickCount > 0 ? totalTickMs / tickCount : 0.0;
        double allocatedPerTick = tickCount > 0 ? (double)totalMeasuredAllocatedBytes / tickCount : 0.0;

        double p50 = 0.0;
        double p95 = 0.0;
        double p99 = 0.0;
        double max = 0.0;
        if (tickCount > 0)
        {
            long[] sorted = _tickDurations.ToArray();
            Array.Sort(sorted);
            p50 = Percentile(sorted, 0.50) * msPerStopwatchTick;
            p95 = Percentile(sorted, 0.95) * msPerStopwatchTick;
            p99 = Percentile(sorted, 0.99) * msPerStopwatchTick;
            max = sorted[^1] * msPerStopwatchTick;
        }

        var sections = new SimulationSectionStats[SectionCount];
        for (int i = 0; i < SectionCount; i++)
        {
            double sectionMs = _sectionStopwatchTicks[i] * msPerStopwatchTick;
            double sectionMsPerTick = tickCount > 0 ? sectionMs / tickCount : 0.0;
            double percent = totalMeasuredMs > 0.0 ? (sectionMs / totalMeasuredMs) * 100.0 : 0.0;
            double sectionBytesPerTick = tickCount > 0 ? (double)_sectionAllocatedBytes[i] / tickCount : 0.0;
            sections[i] = new SimulationSectionStats(
                (SimulationProfileSection)i,
                sectionMs,
                sectionMsPerTick,
                percent,
                _sectionCalls[i],
                _sectionAllocatedBytes[i],
                sectionBytesPerTick);
        }

        return new SimulationProfileSnapshot(
            tickCount,
            totalTickMs,
            totalMeasuredMs,
            meanTickMs,
            p50,
            p95,
            p99,
            max,
            _totalTickAllocatedBytes,
            totalMeasuredAllocatedBytes,
            allocatedPerTick,
            sections,
            [.. _slowTicks],
            SlowestSections());
    }

    /// <summary>What a tick of the slowest twentieth spends on each section, in ms on average.</summary>
    private double[] SlowestSections()
    {
        double[] sections = new double[SectionCount];
        int[] slowest = [.. Enumerable.Range(0, _tickDurations.Count).OrderByDescending(tick => _tickDurations[tick]).Take(Math.Max(1, _tickDurations.Count / 20))];
        for (int i = 0; i < SectionCount && _tickDurations.Count > 0; i++)
        {
            sections[i] = slowest.Average(tick => _tickSections[(tick * SectionCount) + i]) * 1000.0 / Stopwatch.Frequency;
        }

        return sections;
    }

    /// <summary>Keeps the longest ticks, with what each spent its time on: a mean hides them.</summary>
    private void NoteSlowTick(long tick, long elapsed, long allocated)
    {
        double msPerStopwatchTick = 1000.0 / Stopwatch.Frequency;
        double ms = elapsed * msPerStopwatchTick;
        if (_slowTicks.Count == SlowTickCount && ms <= _slowTicks[^1].Ms)
        {
            return;
        }

        double[] sections = new double[SectionCount];
        for (int i = 0; i < SectionCount; i++)
        {
            sections[i] = (_sectionStopwatchTicks[i] - _sectionsAtTickStart[i]) * msPerStopwatchTick;
        }

        int at = _slowTicks.FindIndex(slow => slow.Ms < ms);
        double pauseMs = GC.GetTotalPauseDuration().TotalMilliseconds - _tickStartPauseMs;
        double compileMs = (JitInfo.GetCompilationTime(currentThread: true) - _tickStartCompileTime).TotalMilliseconds;
        _slowTicks.Insert(at < 0 ? _slowTicks.Count : at, new SlowTick(tick, ms, sections, allocated, GC.CollectionCount(0) - _tickStartCollections, pauseMs, compileMs));
        if (_slowTicks.Count > SlowTickCount)
        {
            _slowTicks.RemoveAt(SlowTickCount);
        }
    }

    private void Accumulate(SimulationProfileSection section, long elapsedTicks, long allocatedBytes, bool outsideTick)
    {
        long clampedTicks = Math.Max(0L, elapsedTicks);
        long clampedBytes = Math.Max(0L, allocatedBytes);
        int index = (int)section;
        _sectionStopwatchTicks[index] += clampedTicks;
        _sectionAllocatedBytes[index] += clampedBytes;
        if (outsideTick)
        {
            _outsideTickStopwatchTicks += clampedTicks;
            _outsideTickAllocatedBytes += clampedBytes;
        }
    }

    private static double Percentile(long[] sorted, double fraction)
    {
        if (sorted.Length == 1)
        {
            return sorted[0];
        }

        double index = fraction * (sorted.Length - 1);
        int lower = (int)Math.Floor(index);
        int upper = (int)Math.Ceiling(index);
        if (lower == upper)
        {
            return sorted[lower];
        }

        double weight = index - lower;
        return sorted[lower] + ((sorted[upper] - sorted[lower]) * weight);
    }

    private struct SectionFrame(
        SimulationProfileSection section,
        long resumeTimestamp,
        long resumeAllocatedBytes,
        bool startedOutsideTick)
    {
        public SimulationProfileSection Section { get; } = section;
        public long ResumeTimestamp { get; set; } = resumeTimestamp;
        public long ResumeAllocatedBytes { get; set; } = resumeAllocatedBytes;
        public bool StartedOutsideTick { get; } = startedOutsideTick;
    }
}

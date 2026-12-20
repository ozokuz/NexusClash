namespace NexusClash.Simulation.Profiling;

/// <summary>
/// Opt-in hook for measuring simulation tick duration, GC allocations and subsystem breakdown
/// without affecting simulation state, RNG or determinism.
/// </summary>
public interface ISimulationProfiler
{
    /// <summary>Called at the start of a simulation tick.</summary>
    void BeginTick(long tick);

    /// <summary>Called at the end of a simulation tick.</summary>
    void EndTick(long tick);

    /// <summary>Called when entering a profiled subsystem <paramref name="section"/>.</summary>
    void BeginSection(SimulationProfileSection section);

    /// <summary>Called when leaving a profiled subsystem <paramref name="section"/>.</summary>
    void EndSection(SimulationProfileSection section);
}

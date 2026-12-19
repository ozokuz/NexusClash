namespace NexusClash.Simulation;

/// <summary>
/// The version of the simulation's rules. Two builds with the same value play the same match from
/// the same inputs, so Replays and LAN Guests are only compatible within one value (together with
/// the Map generator version). Bump it whenever a change can alter how a match plays out.
/// </summary>
public static class SimulationVersion
{
    /// <summary>The simulation version this build plays.</summary>
    public const int Current = 20;
}

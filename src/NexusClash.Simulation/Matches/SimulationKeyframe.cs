namespace NexusClash.Simulation.Matches;

/// <summary>
/// Everything a <see cref="Match"/> holds between two ticks (ADR 0009), as written by the same walk
/// that folds the state hash: tick, RNG state, next entity id, navigation state and every entity.
/// Immutable; <see cref="Match.RestoreKeyframe"/> puts a match back to it.
/// </summary>
public sealed class SimulationKeyframe
{
    private readonly byte[] _state;

    internal SimulationKeyframe(long tick, ulong stateHash, byte[] state)
    {
        Tick = tick;
        StateHash = stateHash;
        _state = state;
    }

    /// <summary>The tick the keyframe was taken at, before that tick ran.</summary>
    public long Tick { get; }

    /// <summary>The state hash of the match when the keyframe was taken.</summary>
    public ulong StateHash { get; }

    internal byte[] CopyState() => (byte[])_state.Clone();
}

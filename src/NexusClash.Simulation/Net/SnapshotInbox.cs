using System.IO;

namespace NexusClash.Simulation.Net;

/// <summary>
/// A Guest's side of the snapshots (<see cref="SnapshotOutbox"/>): keeps the Deposits of the last one, on which the next one builds. Every snapshot
/// names the one it builds on, so a Guest that missed one notices with the next and never shows a mixture.
/// </summary>
public sealed class SnapshotInbox
{
    private SentDeposits? _last;

    /// <summary>
    /// Reads the next snapshot; throws <see cref="InvalidDataException"/> when it is a bad one or builds on one that never came. Then only one that
    /// needs none before it can be read, for which the Guest has to ask.
    /// </summary>
    public MatchSnapshot Read(byte[] bytes)
    {
        SentDeposits? before = _last;
        _last = null;
        var snapshot = MatchSnapshot.Decode(bytes, before, out SentDeposits after);
        _last = after;
        return snapshot;
    }

    /// <summary>Forgets the last one, for another match.</summary>
    public void Clear() => _last = null;
}

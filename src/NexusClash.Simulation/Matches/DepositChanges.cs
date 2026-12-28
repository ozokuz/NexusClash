using System.Collections.Generic;

namespace NexusClash.Simulation.Matches;

/// <summary>The Deposits that changed since one follower of a <see cref="DepositField"/> last looked, each once and in no order that may decide anything.</summary>
internal sealed class DepositChanges
{
    private readonly HashSet<DepositState> _changed = [];

    /// <summary>True when the match was restored since: none of the Deposits from before is there any more, and all there are now have changed.</summary>
    public bool HasStartedOver { get; private set; }

    public IReadOnlyCollection<DepositState> Changed => _changed;

    public void Note(DepositState deposit) => _changed.Add(deposit);

    public void StartOver()
    {
        _changed.Clear();
        HasStartedOver = true;
    }

    /// <summary>Forgets what the follower has seen to.</summary>
    public void Clear()
    {
        _changed.Clear();
        HasStartedOver = false;
    }
}

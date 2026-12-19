using NexusClash.Data;
using NexusClash.Match;

namespace NexusClash.Entities.Buildings.RobotFactory;

/// <summary>The Robot Factory's production as the match state hash sees it.</summary>
public sealed partial class RobotFactory
{
    /// <summary>Adds the active build, its progress and the waiting queue to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(_isPaused);
        hasher.Add(_hasActiveBuild);
        hasher.Add((int)_activeRobotType);
        hasher.Add(_buildDuration);
        hasher.Add(_buildElapsed);
        hasher.Add(_reservationReleased);
        hasher.Add(_waitingQueue.Count);
        foreach (RobotType queued in _waitingQueue)
        {
            hasher.Add((int)queued);
        }
    }
}

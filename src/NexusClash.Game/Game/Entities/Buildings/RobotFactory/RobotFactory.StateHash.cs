using NexusClash.Data;
using NexusClash.Match;

namespace NexusClash.Entities.Buildings.RobotFactory;

/// <summary>The Robot Factory's production as the match state hash sees it.</summary>
public sealed partial class RobotFactory
{
    /// <summary>Adds the active build, its progress and the waiting queue to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(isPaused);
        hasher.Add(hasActiveBuild);
        hasher.Add((int)activeRobotType);
        hasher.Add(buildDuration);
        hasher.Add(buildElapsed);
        hasher.Add(reservationReleased);
        hasher.Add(waitingQueue.Count);
        foreach (RobotType queued in waitingQueue)
        {
            hasher.Add((int)queued);
        }
    }
}

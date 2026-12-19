using NexusClash.Data;
using NexusClash.Match;

namespace NexusClash.Entities.Buildings.RobotFactory;

public sealed partial class RobotFactory
{
    /// <summary>A Robot Factory's active build and Production queue in a keyframe (ADR 0009).</summary>
    internal sealed record Keyframe(
        RobotType[] WaitingQueue,
        bool HasActiveBuild,
        RobotType ActiveRobotType,
        float BuildDuration,
        float BuildElapsed,
        RobotProductionBlockReason BlockReason,
        string BlockMessage,
        bool ReservationReleased,
        bool IsPaused);

    internal Keyframe CaptureKeyframe() => new(
        waitingQueue.ToArray(),
        hasActiveBuild,
        activeRobotType,
        buildDuration,
        buildElapsed,
        blockReason,
        blockMessage,
        reservationReleased,
        isPaused);

    internal void RestoreKeyframe(Keyframe keyframe)
    {
        waitingQueue.Clear();
        waitingQueue.AddRange(keyframe.WaitingQueue);
        hasActiveBuild = keyframe.HasActiveBuild;
        activeRobotType = keyframe.ActiveRobotType;
        buildDuration = keyframe.BuildDuration;
        buildElapsed = keyframe.BuildElapsed;
        blockReason = keyframe.BlockReason;
        blockMessage = keyframe.BlockMessage;
        reservationReleased = keyframe.ReservationReleased;
        isPaused = keyframe.IsPaused;
        ProductionChanged?.Invoke(this);
    }
}

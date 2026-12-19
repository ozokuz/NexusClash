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
        _waitingQueue.ToArray(),
        _hasActiveBuild,
        _activeRobotType,
        _buildDuration,
        _buildElapsed,
        _blockReason,
        _blockMessage,
        _reservationReleased,
        _isPaused);

    internal void RestoreKeyframe(Keyframe keyframe)
    {
        _waitingQueue.Clear();
        _waitingQueue.AddRange(keyframe.WaitingQueue);
        _hasActiveBuild = keyframe.HasActiveBuild;
        _activeRobotType = keyframe.ActiveRobotType;
        _buildDuration = keyframe.BuildDuration;
        _buildElapsed = keyframe.BuildElapsed;
        _blockReason = keyframe.BlockReason;
        _blockMessage = keyframe.BlockMessage;
        _reservationReleased = keyframe.ReservationReleased;
        _isPaused = keyframe.IsPaused;
        ProductionChanged?.Invoke(this);
    }
}

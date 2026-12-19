namespace NexusClash.Systems.Production;

public sealed partial class AutomaticFactory
{
    /// <summary>An automatic factory's cycle in a keyframe (ADR 0009).</summary>
    internal sealed record Keyframe(bool IsPaused, bool IsProducing, float CycleDuration, float CycleElapsed, string BlockReason);

    internal Keyframe CaptureKeyframe() => new(isPaused, isProducing, cycleDuration, cycleElapsed, blockReason);

    internal void RestoreKeyframe(Keyframe keyframe)
    {
        isPaused = keyframe.IsPaused;
        isProducing = keyframe.IsProducing;
        cycleDuration = keyframe.CycleDuration;
        cycleElapsed = keyframe.CycleElapsed;
        blockReason = keyframe.BlockReason;
        ProductionChanged?.Invoke(this);
    }
}

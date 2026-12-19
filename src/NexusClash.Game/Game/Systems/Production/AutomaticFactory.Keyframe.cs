namespace NexusClash.Systems.Production;

public sealed partial class AutomaticFactory
{
    /// <summary>An automatic factory's cycle in a keyframe (ADR 0009).</summary>
    internal sealed record Keyframe(bool IsPaused, bool IsProducing, float CycleDuration, float CycleElapsed, string BlockReason);

    internal Keyframe CaptureKeyframe() => new(_isPaused, _isProducing, _cycleDuration, _cycleElapsed, _blockReason);

    internal void RestoreKeyframe(Keyframe keyframe)
    {
        _isPaused = keyframe.IsPaused;
        _isProducing = keyframe.IsProducing;
        _cycleDuration = keyframe.CycleDuration;
        _cycleElapsed = keyframe.CycleElapsed;
        _blockReason = keyframe.BlockReason;
        ProductionChanged?.Invoke(this);
    }
}

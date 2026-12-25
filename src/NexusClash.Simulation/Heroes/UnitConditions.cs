using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Heroes;

/// <summary>What Heroes' abilities do to a Unit for a while: how fast it moves and fires, whether it blocks every shot, and who drags it.</summary>
public sealed class UnitConditions
{
    private float _burstSeconds;
    private float _burstMoveFactor = 1f;
    private float _burstFireFactor = 1f;
    private float _tiredSeconds;
    private float _tiredFactor = 1f;
    private float _blockSeconds;
    private float _blockMoveFactor = 1f;
    private int _pulledBy;
    private float _pullSeconds;
    private float _pullSpeed;

    /// <summary>True while it moves and fires faster (<see cref="OverclockBurst"/>).</summary>
    public bool IsOverclocked => _burstSeconds > 0f;

    /// <summary>True while it moves and fires slower after having been faster.</summary>
    public bool IsTired => !IsOverclocked && _tiredSeconds > 0f;

    /// <summary>True while it blocks every shot (<see cref="BlockShots"/>).</summary>
    public bool IsBlocking => _blockSeconds > 0f;

    /// <summary>The Hero dragging it; none when none does.</summary>
    public EntityId PulledBy => new(_pullSeconds > 0f ? _pulledBy : 0);

    internal float PullSpeed => _pullSpeed;

    internal float MoveFactor => (IsOverclocked ? _burstMoveFactor : IsTired ? _tiredFactor : 1f) * (IsBlocking ? _blockMoveFactor : 1f);

    internal float FireFactor => IsOverclocked ? _burstFireFactor : IsTired ? _tiredFactor : 1f;

    internal void Overclock(OverclockBurst burst)
    {
        _burstSeconds = burst.Seconds;
        _burstMoveFactor = burst.MoveFactor;
        _burstFireFactor = burst.FireFactor;
        _tiredSeconds = burst.Seconds;
        _tiredFactor = burst.TiredFactor;
    }

    internal void Block(BlockShots block)
    {
        _blockSeconds = block.Seconds;
        _blockMoveFactor = block.MoveFactor;
    }

    internal void Pull(EntityId hero, MagnetPull pull)
    {
        _pulledBy = hero.Value;
        _pullSeconds = pull.Seconds;
        _pullSpeed = pull.Speed;
    }

    internal void EndPull() => _pullSeconds = 0f;

    internal void Tick(float seconds)
    {
        if (IsOverclocked)
        {
            _burstSeconds = SimMath.Max(0f, _burstSeconds - seconds);
        }
        else
        {
            _tiredSeconds = SimMath.Max(0f, _tiredSeconds - seconds);
        }

        _blockSeconds = SimMath.Max(0f, _blockSeconds - seconds);
        _pullSeconds = SimMath.Max(0f, _pullSeconds - seconds);
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _burstSeconds);
        walker.Walk(ref _burstMoveFactor);
        walker.Walk(ref _burstFireFactor);
        walker.Walk(ref _tiredSeconds);
        walker.Walk(ref _tiredFactor);
        walker.Walk(ref _blockSeconds);
        walker.Walk(ref _blockMoveFactor);
        walker.Walk(ref _pulledBy);
        walker.Walk(ref _pullSeconds);
        walker.Walk(ref _pullSpeed);
    }
}

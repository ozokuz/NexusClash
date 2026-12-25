using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Movement;

/// <summary>How something moves a Unit that isn't its own walk.</summary>
public enum ForcedMoveKind
{
    None = 0,

    /// <summary>Another Unit pulls it towards itself for a while.</summary>
    Drag = 1,

    /// <summary>It is pushed straight one way over a distance.</summary>
    Push = 2,

    /// <summary>It flies to a point over what is in the way, and can't act until it lands.</summary>
    Leap = 3,

    /// <summary>It goes straight for the Unit that taunts it, at its own speed, and stands still where it can strike.</summary>
    Follow = 4,

    /// <summary>A leap on which nothing its enemies do reaches it.</summary>
    Flight = 5,
}

/// <summary>
/// The forced movement a Unit is under, one at a time: a new one takes the place of the last, except
/// that nothing moves a Unit in the middle of a leap. Its own move waits meanwhile.
/// </summary>
public sealed class ForcedMove
{
    /// <summary>What is left of a push below this many seconds is float drift.</summary>
    private const float Drift = 1e-4f;

    private int _kind;
    private int _puller;
    private Vector3 _way;
    private float _speed;
    private float _secondsLeft;

    public ForcedMoveKind Kind => (ForcedMoveKind)_kind;
    public bool IsActive => Kind != ForcedMoveKind.None;
    /// <summary>True for a leap of either kind.</summary>
    public bool IsLeap => Kind is ForcedMoveKind.Leap or ForcedMoveKind.Flight;

    /// <summary>True for a leap on which nothing can hit it.</summary>
    public bool IsFlight => Kind == ForcedMoveKind.Flight;

    /// <summary>The Unit that drags it, or that it follows; none when there is none.</summary>
    internal EntityId Puller => new(Kind is ForcedMoveKind.Drag or ForcedMoveKind.Follow ? _puller : 0);

    /// <summary>The unit heading of a push, or where a leap lands.</summary>
    internal Vector3 Way => _way;

    /// <summary>Metres per second.</summary>
    internal float Speed => _speed;

    /// <summary>True while it goes for a Unit that taunts it.</summary>
    internal bool IsFollowing => Kind == ForcedMoveKind.Follow;

    internal bool IsPushOver => Kind == ForcedMoveKind.Push && _secondsLeft <= Drift;

    internal void Drag(EntityId puller, float speed, float seconds) => Start(ForcedMoveKind.Drag, puller, default, speed, seconds);

    internal void Push(Vector3 heading, float metres, float speed) => Start(ForcedMoveKind.Push, EntityId.None, heading, speed, metres / speed);

    /// <summary>Goes for <paramref name="target"/> at <paramref name="speed"/>, 0 to stand still, until <see cref="End"/>.</summary>
    internal void Follow(EntityId target, float speed) => Start(ForcedMoveKind.Follow, target, default, speed, 0f);

    /// <summary>Lets a leap land at <paramref name="to"/> instead.</summary>
    internal void Redirect(Vector3 to) => _way = to;

    internal void Leap(Vector3 to, float speed) => Start(ForcedMoveKind.Leap, EntityId.None, to, speed, 0f);

    /// <summary>Makes the leap it is on one that nothing can hit it on.</summary>
    internal void Fly() => _kind = (int)ForcedMoveKind.Flight;

    internal void End() => Start(ForcedMoveKind.None, EntityId.None, default, 0f, 0f);

    /// <summary>Takes a tick of <paramref name="seconds"/> off the time left; returns how much of the tick there still was to move in, from 0 to 1.</summary>
    internal float Spend(float seconds)
    {
        float share = SimMath.Clamp(_secondsLeft / seconds, 0f, 1f);
        _secondsLeft -= seconds;
        return share;
    }

    /// <summary>True once the time a drag lasts is up.</summary>
    internal bool IsDragOver => Kind == ForcedMoveKind.Drag && _secondsLeft <= 0f;

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _kind);
        walker.Walk(ref _puller);
        walker.Walk(ref _way);
        walker.Walk(ref _speed);
        walker.Walk(ref _secondsLeft);
    }

    private void Start(ForcedMoveKind kind, EntityId puller, Vector3 way, float speed, float seconds)
    {
        _kind = (int)kind;
        _puller = puller.Value;
        _way = way;
        _speed = speed;
        _secondsLeft = seconds;
    }
}

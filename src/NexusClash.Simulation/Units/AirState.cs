using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>The tank of a Unit in a world without air (<see cref="AirRecord"/>): what is left in it, how far it is back, and its way there once it turned round.</summary>
public sealed class AirState
{
    private readonly int _full;
    private int _left;
    private float _wayBack;
    private Vector3 _from;
    private int _near;
    private int _served;
    private int _phase;
    private int _source;
    private bool _goesOn;
    private bool _holds;
    private int _trouble;
    private int _emptyTicks;

    internal AirState(AirRecord record, Vector3 at)
    {
        _full = record.TankSeconds * TickRate.TicksPerSecond;
        _left = _full;
        _from = at;
    }

    /// <summary>What is left, in ticks outside.</summary>
    internal int Left { get => _left; set => _left = SimMath.Clamp(value, 0, _full); }

    internal int Full => _full;

    public bool IsEmpty => _left == 0;

    /// <summary>For how many more seconds outside it lasts.</summary>
    public float SecondsLeft => TickRate.SecondsOf(_left);

    /// <summary>What is left in thousandths, rounded up so that only an empty tank has 0.</summary>
    public int PerMille => (int)((((long)_left * 1000) + _full - 1) / _full);

    /// <summary>At most how far it is to where it can breathe, in metres: as far as it went since it last knew. <see cref="Unknown"/> when that is no more.</summary>
    internal float WayBack { get => _wayBack; set => _wayBack = value; }

    /// <summary>A <see cref="WayBack"/> that nothing is known of, so that it looks for one at once.</summary>
    internal const float Unknown = float.MaxValue;

    /// <summary>The building <see cref="WayBack"/> leads to the air of; none while it breathes, or when it knows of none.</summary>
    internal EntityId Near { get => new(_near); set => _near = value.Value; }

    /// <summary>The Cart it pulled or the HQ or Depot it hauled for when it left for air, which it goes back to; none for one that did neither.</summary>
    internal EntityId Served { get => new(_served); set => _served = value.Value; }

    /// <summary>Where it stood a tick ago.</summary>
    internal Vector3 From { get => _from; set => _from = value; }

    public AirPhase Phase { get => (AirPhase)_phase; internal set => _phase = (int)value; }

    /// <summary>True while it is on its way to breathe, or stays there until its tank is full.</summary>
    public bool IsAway => Phase != AirPhase.None;

    /// <summary>The building it goes to for air; none unless it goes.</summary>
    public EntityId Source { get => new(_source); internal set => _source = value.Value; }

    /// <summary>True while it was told to go on until its job is done, or to stay where it is, whatever is left.</summary>
    public bool GoesOn { get => _goesOn; internal set => _goesOn = value; }

    /// <summary>True for one that was told so with nothing to do but to stand there: it stays until it gets another Order.</summary>
    internal bool Holds { get => _holds; set => _holds = value; }

    /// <summary>What is wrong with its way back; none while all is well.</summary>
    public AirTrouble Trouble { get => (AirTrouble)_trouble; internal set => _trouble = (int)value; }

    /// <summary>For how many ticks it has been without any.</summary>
    internal int EmptyTicks { get => _emptyTicks; set => _emptyTicks = value; }

    /// <summary>It breathes at <paramref name="place"/>: whatever was wrong is over, and the way back starts anew.</summary>
    internal void Breathe(Vector3 place)
    {
        _wayBack = 0f;
        _near = 0;
        _from = place;
        _trouble = 0;
        _emptyTicks = 0;
    }

    internal void Leave()
    {
        _phase = 0;
        _source = 0;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _left);
        walker.Walk(ref _wayBack);
        walker.Walk(ref _from);
        walker.Walk(ref _near);
        walker.Walk(ref _served);
        walker.Walk(ref _phase);
        walker.Walk(ref _source);
        walker.Walk(ref _goesOn);
        walker.Walk(ref _holds);
        walker.Walk(ref _trouble);
        walker.Walk(ref _emptyTicks);
    }
}

/// <summary>Where a Unit is in getting air.</summary>
public enum AirPhase
{
    None = 0,

    /// <summary>On its way to where it can breathe.</summary>
    GoingBack = 1,

    /// <summary>There, until its tank is full.</summary>
    Filling = 2,
}

/// <summary>What is wrong with a Unit's air. Sent over LAN: append only.</summary>
public enum AirTrouble
{
    None = 0,

    /// <summary>Its Team has no air anywhere.</summary>
    NoSource = 1,

    /// <summary>It finds no way to any.</summary>
    NoWay = 2,

    /// <summary>Its job was farther out than a tank lasts, so it left it.</summary>
    JobTooFar = 3,

    /// <summary>Its tank is empty before it is back.</summary>
    TooLate = 4,
}

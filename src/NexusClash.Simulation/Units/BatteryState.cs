using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// A Unit's battery and its way to a Charging Station: what is left in whole parts, where it charges or waits for it, and what keeps it from
/// doing so. A flat one also counts how long it has been pushed.
/// </summary>
public sealed class BatteryState
{
    private readonly BatteryRecord _record;
    private int _charge;
    private bool _autoCharge = true;
    private bool _goesOn;
    private int _phase;
    private int _station;
    private int _pad = -1;
    private Vector3? _place;
    private bool _isOnPad;
    private long _since;
    private long _lookAgainAt;
    private int _trouble;
    private bool _hasWarned;
    private int _pushed;
    private bool _isAside;
    private int _carrier;
    private int _served;

    internal BatteryState(BatteryRecord record)
    {
        _record = record;
        _charge = record.Full;
    }

    /// <summary>What is left, of <see cref="Full"/>.</summary>
    public int Charge { get => _charge; internal set => _charge = SimMath.Clamp(value, 0, _record.Full); }

    public int Full => _record.Full;

    public bool IsFlat => _charge == 0;

    /// <summary>What is left in thousandths, rounded up so that only a flat one has 0.</summary>
    public int PerMille => (int)((((long)_charge * 1000) + _record.Full - 1) / _record.Full);

    /// <summary>For how many more seconds of work it lasts.</summary>
    public float SecondsLeft => _charge / (float)(WorkDrain * TickRate.TicksPerSecond);

    internal int IdleDrain => _record.WorkSeconds;

    internal int WorkDrain => _record.IdleSeconds;

    /// <summary>Whether it goes to charge by itself.</summary>
    public bool AutoCharge { get => _autoCharge; internal set => _autoCharge = value; }

    /// <summary>True while it was told to go on until its job is done, whatever its battery says.</summary>
    public bool GoesOn { get => _goesOn; internal set => _goesOn = value; }

    public ChargePhase Phase { get => (ChargePhase)_phase; internal set => _phase = (int)value; }

    /// <summary>True while it is on its way to charge, waits for it or does it.</summary>
    public bool IsCharging => Phase != ChargePhase.None;

    /// <summary>The building it charges at or goes to; none without <see cref="IsCharging"/>.</summary>
    public EntityId Station { get => new(_station); internal set => _station = value.Value; }

    /// <summary>The pad it has; -1 for none.</summary>
    internal int Pad { get => _pad; set => _pad = value; }

    /// <summary>Where it waits, the middle of its pad, or where a flat one is pushed to; null without such a place.</summary>
    internal Vector3? Place { get => _place; set => _place = value; }

    /// <summary>True from when it rolls onto a pad inside a building until it is off it again: nobody is in its way there, nor is it in theirs.</summary>
    internal bool IsOnPad { get => _isOnPad; set => _isOnPad = value; }

    /// <summary>Since which tick it has waited: the longest waiting charges first.</summary>
    internal long Since { get => _since; set => _since = value; }

    internal long LookAgainAt { get => _lookAgainAt; set => _lookAgainAt = value; }

    /// <summary>What is wrong with its way to charge; none while all is well.</summary>
    public ChargeTrouble Trouble { get => (ChargeTrouble)_trouble; internal set => _trouble = (int)value; }

    /// <summary>True once its Side was told that it goes flat before it can charge.</summary>
    internal bool HasWarned { get => _hasWarned; set => _hasWarned = value; }

    /// <summary>For how many ticks a flat one has been pushed so far. It never goes down, so it leaves the road for certain once somebody wants to pass.</summary>
    internal int Pushed { get => _pushed; set => _pushed = value; }

    /// <summary>True for a flat one that was pushed aside: it blocks no road any more, wherever it ends up.</summary>
    public bool IsAside { get => _isAside; internal set => _isAside = value; }

    /// <summary>True while it is on its way aside.</summary>
    internal bool IsSliding => _isAside && _carrier == 0 && _place != null;

    /// <summary>The Unit of an enemy that carries a flat one off, with another behind; none while it lies on the ground.</summary>
    public EntityId Carrier { get => new(_carrier); internal set => _carrier = value.Value; }

    /// <summary>The Cart it pulled or the HQ or Depot it hauled for when it left to charge or went flat, which it goes back to; none for one that did neither.</summary>
    internal EntityId Served { get => new(_served); set => _served = value.Value; }

    /// <summary>True when it lasts as long as <paramref name="record"/> says, so that a Unit with another job may keep it.</summary>
    internal bool IsOf(BatteryRecord record) => _record == record;

    /// <summary>It is no longer on its way to charge.</summary>
    internal void Leave()
    {
        Phase = ChargePhase.None;
        _station = 0;
        _pad = -1;
        _place = null;
        _isOnPad = false;
        _since = 0;
    }

    /// <summary>It has some charge again after it was flat, or all of it.</summary>
    internal void StandUp()
    {
        _pushed = 0;
        _isAside = false;
        _carrier = 0;
        _lookAgainAt = 0;
        _hasWarned = false;
        Trouble = ChargeTrouble.None;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _charge);
        walker.Walk(ref _autoCharge);
        walker.Walk(ref _goesOn);
        walker.Walk(ref _phase);
        walker.Walk(ref _station);
        walker.Walk(ref _pad);
        walker.Walk(ref _place);
        walker.Walk(ref _isOnPad);
        walker.Walk(ref _since);
        walker.Walk(ref _lookAgainAt);
        walker.Walk(ref _trouble);
        walker.Walk(ref _hasWarned);
        walker.Walk(ref _pushed);
        walker.Walk(ref _isAside);
        walker.Walk(ref _carrier);
        walker.Walk(ref _served);
    }
}

/// <summary>Where a Unit is in charging its battery.</summary>
public enum ChargePhase
{
    None = 0,

    /// <summary>On its way to the station.</summary>
    Going = 1,

    /// <summary>Beside it, or on the last metres to its place there, until a pad is free. It uses no charge while it stands there.</summary>
    Waiting = 2,

    /// <summary>On its way to the pad it has.</summary>
    PullingIn = 3,

    Charging = 4,

    /// <summary>Full, on its way off the pad.</summary>
    PullingOut = 5,
}

/// <summary>Why a Unit won't get its battery charged in time.</summary>
public enum ChargeTrouble
{
    None = 0,

    /// <summary>Its Side has nothing to charge at.</summary>
    NoStation = 1,

    /// <summary>It finds no way to any of them.</summary>
    NoWay = 2,

    /// <summary>It goes flat on the way to the nearest.</summary>
    TooFar = 3,

    /// <summary>None of those it can reach has power.</summary>
    NoPower = 4,

    /// <summary>It was told not to go by itself.</summary>
    StaysOut = 5,
}

using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A source of one Raw resource in a <see cref="Match"/>. A depleted Deposit stays in the
/// match with zero Yield, so the state hash and every view keep listing it. What happens to its Yield over
/// time goes by its <see cref="Kind"/>.
/// </summary>
public sealed class DepositState
{
    private EntityId _id;
    private DefinitionId _good;
    private Vector3 _position;
    private int _maxYield;
    private int _remainingYield;
    private DepositKind _kind;

    // What has grown but isn't Yield yet; for a Steady Deposit, what it is ready to give.
    private float _growth;
    private float _secondsUntilReturn;
    private DepositYouth _youth;
    private bool _standsEmpty;
    private bool _isBuried;

    // Which fill of the Environment it is a piece of, counted from 1; 0 for none.
    private int _fillNumber;

    // Work towards the next of its Good, or all of it when it gives nothing. Everyone who clears it adds to that.
    private float _clearedSeconds;
    private int _looseGoods;
    private bool _isBeingCleared;

    /// <summary>Where it reports every change; null before the match has it. Not state: the match sets it again after a restore.</summary>
    internal DepositField? Field { get; set; }

    internal DepositState()
    {
    }

    internal DepositState(EntityId id, DefinitionId good, Vector3 position, int maxYield, DepositKind kind, Vector2 footprint, FillRecord? fill = null, int fillNumber = 0)
    {
        Footprint = footprint;
        Fill = fill;
        _fillNumber = fillNumber;
        StandsEmpty = maxYield <= 0;
        _id = id;
        _good = good;
        _position = position;
        _maxYield = maxYield;
        _remainingYield = maxYield;
        _kind = kind;
    }

    public EntityId Id => _id;
    public DefinitionId Good => _good;

    /// <summary>The centre of the Deposit's footprint on the ground.</summary>
    public Vector3 Position => _position;

    /// <summary>The ground it covers, X by Z in metres, which nobody walks or builds on while it stands.</summary>
    public Vector2 Footprint { get; private set; }

    /// <summary>The fill it is a piece of; null for a Deposit of a Cluster, or one that was planted, dug up or put down.</summary>
    public FillRecord? Fill { get; private set; }

    /// <summary>
    /// Its Good for whatever looks for a Deposit of that Good as a place: to build on or beside, or for a Map event. Null for a piece of a fill, which only
    /// stands in the way there.
    /// </summary>
    public DefinitionId? PlaceGood => Fill == null ? _good : null;

    /// <summary>True for a piece of a fill that somebody can clear away.</summary>
    public bool CanBeCleared => Fill is { IsFixed: false };

    /// <summary>True for a piece of what covers the Map, where Deposits stand close and shut each other in.</summary>
    internal bool IsInMapFill => Fill is { CoversMap: true };

    /// <summary>What it holds when it is full; 0 for a piece of a fill that gives nothing.</summary>
    public int MaxYield => _maxYield;

    /// <summary>What can be taken from it now: nothing while it is buried.</summary>
    public int RemainingYield => _isBuried ? 0 : _remainingYield;

    /// <summary>
    /// True while a piece of a fill that moves lies on it (<see cref="MovingFillRecord"/>). To everybody it is as if it weren't there, but it keeps what it holds. The match walks it with those pieces.
    /// </summary>
    public bool IsBuried
    {
        get => _isBuried;
        internal set
        {
            if (_isBuried != value)
            {
                _isBuried = value;
                Field?.NoteChanged(this);
            }
        }
    }

    /// <summary>True when something of it is there, whether or not it is buried.</summary>
    internal bool HoldsSomething => _remainingYield > 0 || _standsEmpty;

    /// <summary>True once nothing of it is left: its place is open.</summary>
    public bool IsDepleted => _isBuried || !HoldsSomething;

    /// <summary>True for one that never held anything and still stands in the way.</summary>
    public bool StandsEmpty
    {
        get => _standsEmpty && !_isBuried;
        private set => _standsEmpty = value;
    }

    public DepositKind Kind => _kind;

    /// <summary>Whether it still has to grow up. The match walks it, only where Deposits do.</summary>
    public DepositYouth Youth
    {
        get => _youth;
        internal set
        {
            if (_youth != value)
            {
                _youth = value;
                Field?.NoteChanged(this);
            }
        }
    }

    /// <summary>True for one that is not grown yet: it gives no cover.</summary>
    public bool IsYoung => _youth is DepositYouth.Regrown or DepositYouth.Planted;

    /// <summary>True for one that Workers take only when they are told to, and Heroes not by themselves: it is young, somebody planted it to have it stand there, or it is a fill that isn't gathered.</summary>
    internal bool IsLeftAlone => _youth != DepositYouth.None || !IsForStations;

    /// <summary>True for the empty place of a piece of a fill that comes back once nobody has passed for long enough. A shoot shows there first. Not one that a pit fell in over: that is lost for good.</summary>
    internal bool IsStump => Fill != null && _kind == DepositKind.Renewable && IsDepleted && !_isBuried && _youth != DepositYouth.FallenIn;

    /// <summary>True for a stump with a shoot that is due to stand again.</summary>
    internal bool IsShootDue => _youth == DepositYouth.Shoot && _secondsUntilReturn <= 0f;

    /// <summary>False for a fill that Stations send nobody to.</summary>
    internal bool IsForStations => Fill?.IsGathered != false;

    /// <summary>False while a Steady Deposit has given all it can for now.</summary>
    internal bool HasSomethingReady => _kind == DepositKind.Steady ? _growth >= 1f : !IsDepleted;

    /// <summary>
    /// How much of the work it takes to clear it, a piece of a fill, is done, in whole percent: what is gone of its Yield, and the time spent on the next of its Good. Never 100
    /// while it stands. 0 for one that nobody has worked on, and for one that grows and has less than it can hold for that reason alone.
    /// </summary>
    internal int ClearedPercent
    {
        get
        {
            if (Fill == null || IsDepleted || (_kind == DepositKind.Renewable && _clearedSeconds <= 0f))
            {
                return 0;
            }

            int units = SimMath.Max(1, _maxYield);
            float left = SimMath.Max(1, _remainingYield) - (_clearedSeconds * units / Fill.SecondsToClear);
            return SimMath.Clamp((int)SimMath.Floor(100f * (1f - (left / units))), 0, 99);
        }
    }

    /// <summary>
    /// Takes up to <paramref name="amount"/> Yield out; returns how much came out. A Steady Deposit gives what is
    /// ready and keeps its Yield. One that <see cref="StandsEmpty"/> is gone after that, and gives nothing.
    /// </summary>
    internal int Extract(int amount, DepositGrowthRecord? growth)
    {
        if (_kind == DepositKind.Steady)
        {
            int given = SimMath.Max(0, SimMath.Min(amount, (int)SimMath.Floor(_growth)));
            _growth -= given;
            Field?.NoteChanged(this);
            return given;
        }

        if (amount <= 0 || IsDepleted)
        {
            return 0;
        }

        int extracted = SimMath.Min(amount, _remainingYield);
        _remainingYield -= extracted;
        StandsEmpty = false;
        if (IsDepleted && _kind == DepositKind.Renewable && growth != null)
        {
            _growth = 0f;
            _secondsUntilReturn = ReturnSecondsIn(growth);
        }

        if (IsDepleted)
        {
            _youth = DepositYouth.None;
        }

        Field?.NoteChanged(this);
        return extracted;
    }

    /// <summary>
    /// Somebody clears it, a piece of a fill, for <paramref name="seconds"/> of one Worker's work. True when the next of its Good comes out of it, or when it falls
    /// in case it gives nothing: then <see cref="Extract"/> is due. It doesn't grow meanwhile.
    /// </summary>
    /// <param name="withCare">True when it is taken apart for its own Good instead of broken up (<see cref="FillRecord.Rough"/>).</param>
    internal bool Clear(float seconds, bool withCare = false)
    {
        _isBeingCleared = true;
        _clearedSeconds += seconds;
        float each = (withCare ? Fill!.SecondsToRemove : Fill!.SecondsToClear) / SimMath.Max(1, _maxYield);
        if (_clearedSeconds < each)
        {
            return false;
        }

        _clearedSeconds -= each;
        return true;
    }

    /// <summary>Leaves <paramref name="amount"/> of what was taken out of it lying at its foot until it falls.</summary>
    internal void PutLoose(int amount) => _looseGoods += amount;

    /// <summary>Takes away what lies at its foot.</summary>
    internal int TakeLoose()
    {
        int loose = _looseGoods;
        _looseGoods = 0;
        return loose;
    }

    /// <summary>Lets it grow for <paramref name="seconds"/>; true while it is empty and due to come back, and for a stump already when a shoot is due and as long as one is up.</summary>
    /// <param name="isStormOn">True during a Storm, the only time that brings some of them back.</param>
    internal bool Tick(DepositGrowthRecord growth, float seconds, bool isStormOn)
    {
        if (_isBeingCleared)
        {
            _isBeingCleared = false;
            return false;
        }

        switch (_kind)
        {
            case var _ when _isBuried || _youth == DepositYouth.FallenIn:
                return false;
            case DepositKind.Steady:
                // It saves up no more than the next one, so nobody finds a stock after a quiet while.
                float ready = _maxYield / growth.SteadySeconds * seconds;
                _growth = SimMath.Min(_growth + ready, 1f + ready);
                return false;
            case DepositKind.Renewable when IsStump && Fill!.Returns == FillReturn.AfterStorm && !isStormOn && _youth != DepositYouth.Shoot:
                return false;
            case DepositKind.Renewable when IsStump:
                // Without a shoot its time stands still just before one shows.
                bool isShoot = _youth == DepositYouth.Shoot;
                float least = isShoot ? 0f : SimMath.Min(growth.ShootSeconds, ReturnSecondsIn(growth));
                _secondsUntilReturn = SimMath.Max(least, _secondsUntilReturn - seconds);
                return isShoot || _secondsUntilReturn <= least;
            case DepositKind.Renewable when IsDepleted:
                _secondsUntilReturn = SimMath.Max(0f, _secondsUntilReturn - seconds);
                return _secondsUntilReturn <= 0f;
            case DepositKind.Renewable when _remainingYield < _maxYield:
                Grow(growth, seconds);
                return false;
            default:
                return false;
        }
    }

    /// <summary>False while <see cref="Tick"/> would change nothing until something else does: a full one, one that never grows, and a Steady one with the next ready.</summary>
    internal bool HasTimeAhead(DepositGrowthRecord growth, float seconds) => !_isBuried && _youth != DepositYouth.FallenIn && _kind switch
    {
        DepositKind.Steady => _growth < 1f + (_maxYield / growth.SteadySeconds * seconds),
        DepositKind.Renewable => IsDepleted || _remainingYield < _maxYield,
        _ => false,
    };

    /// <summary>Gives it back <paramref name="yield"/>, up to what it held at first; an empty one is there again.</summary>
    internal void Refill(int yield)
    {
        _remainingYield = SimMath.Min(_maxYield, _remainingYield + yield);
        StandsEmpty = _maxYield == 0;
        _secondsUntilReturn = !IsDepleted ? 0f : _secondsUntilReturn;
        Field?.NoteChanged(this);
    }

    /// <summary>It is there as new, and holds <paramref name="yield"/> from now on.</summary>
    internal void Renew(int yield)
    {
        (_maxYield, _remainingYield, _clearedSeconds, _secondsUntilReturn) = (yield, yield, 0f, 0f);
        Field?.NoteChanged(this);
    }

    /// <summary>Has an empty Renewable one be due to come back now.</summary>
    internal void HurryReturn() => _secondsUntilReturn = 0f;

    /// <summary>Starts the time of a stump again, as somebody passed it. A shoot there is trodden down.</summary>
    internal void StartReturnAgain(DepositGrowthRecord growth)
    {
        _secondsUntilReturn = ReturnSecondsIn(growth);
        Youth = DepositYouth.None;
    }

    /// <summary>Has a shoot show at a stump.</summary>
    internal void PutOutShoot() => Youth = DepositYouth.Shoot;

    /// <summary>Takes the shoot from a stump whose place is kept free now. It is up again as soon as that ends.</summary>
    internal void LoseShoot(DepositGrowthRecord growth)
    {
        _secondsUntilReturn = SimMath.Min(growth.ShootSeconds, ReturnSecondsIn(growth));
        Youth = DepositYouth.None;
    }

    /// <summary>Puts an empty Deposit back, small.</summary>
    /// <param name="youth">None for one that is grown from the start.</param>
    internal void Return(DepositGrowthRecord growth, DepositYouth youth = DepositYouth.None)
    {
        StandsEmpty = _maxYield == 0;
        _clearedSeconds = 0f;
        _remainingYield = StandsEmpty ? 0 : SimMath.Clamp((int)SimMath.Round(_maxYield * growth.ReturnShare), 1, _maxYield);

        // One that comes back whole has nothing to grow up by.
        _youth = StandsEmpty || (youth == DepositYouth.Regrown && _remainingYield == _maxYield) ? DepositYouth.None : youth;
        Field?.NoteChanged(this);
    }

    private float ReturnSecondsIn(DepositGrowthRecord growth) => Fill?.ReturnSecondsIn(growth) ?? growth.ReturnSeconds;

    private void Grow(DepositGrowthRecord growth, float seconds)
    {
        float healthy = _maxYield * growth.HealthyShare;
        _growth += seconds * (_remainingYield >= healthy ? (_maxYield - healthy) / growth.RefillSeconds : healthy / growth.SlowRefillSeconds);
        int grown = (int)SimMath.Floor(_growth);
        DepositYouth before = _youth;
        _remainingYield = SimMath.Min(_maxYield, _remainingYield + grown);
        _growth = _remainingYield == _maxYield ? 0f : _growth - grown;
        if (IsYoung && _remainingYield >= _maxYield * growth.GrownShare)
        {
            _youth = _youth == DepositYouth.Planted ? DepositYouth.PlantedAndGrown : DepositYouth.None;
        }

        if (grown > 0 || _youth != before)
        {
            Field?.NoteChanged(this);
        }
    }

    /// <summary>Visits every field, for the keyframe and the state hash alike. What only a fill has is there only where the match has <paramref name="fills"/>.</summary>
    /// <param name="usualFootprint">What a Deposit covers that is no piece of a fill.</param>
    internal void Walk(IStateWalker walker, ValueList<FillRecord> fills, Vector2 usualFootprint)
    {
        int id = _id.Value;
        walker.Walk(ref id);
        _id = new EntityId(id);
        walker.Walk(ref _good);
        walker.Walk(ref _position);
        walker.Walk(ref _maxYield);
        walker.Walk(ref _remainingYield);
        int kind = (int)_kind;
        walker.Walk(ref kind);
        _kind = (DepositKind)kind;
        walker.Walk(ref _growth);
        walker.Walk(ref _secondsUntilReturn);
        if (fills.Count > 0)
        {
            walker.Walk(ref _fillNumber);
            bool standsEmpty = _standsEmpty;
            walker.Walk(ref standsEmpty);
            StandsEmpty = standsEmpty;
            walker.Walk(ref _clearedSeconds);
            walker.Walk(ref _looseGoods);
            walker.Walk(ref _isBeingCleared);
        }

        if (walker.IsReading)
        {
            Fill = _fillNumber == 0 ? null : fills[_fillNumber - 1];
            Footprint = Fill?.Footprint ?? usualFootprint;
        }
    }
}

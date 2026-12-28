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

    /// <summary>Where it reports every change; null before the match has it. Not state: the match sets it again after a restore.</summary>
    internal DepositField? Field { get; set; }

    internal DepositState()
    {
    }

    internal DepositState(EntityId id, DefinitionId good, Vector3 position, int maxYield, DepositKind kind)
    {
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

    public int MaxYield => _maxYield;
    public int RemainingYield => _remainingYield;
    public bool IsDepleted => _remainingYield <= 0;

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

    /// <summary>True for one that Workers take only when they are told to, and Heroes not by themselves: it is young, or somebody planted it to have it stand there.</summary>
    internal bool IsLeftAlone => _youth != DepositYouth.None;

    /// <summary>False while a Steady Deposit has given all it can for now.</summary>
    internal bool HasSomethingReady => _kind == DepositKind.Steady ? _growth >= 1f : !IsDepleted;

    /// <summary>
    /// Takes up to <paramref name="amount"/> Yield out; returns how much came out. A Steady Deposit gives what is
    /// ready and keeps its Yield.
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

        if (amount <= 0 || _remainingYield <= 0)
        {
            return 0;
        }

        int extracted = SimMath.Min(amount, _remainingYield);
        _remainingYield -= extracted;
        if (IsDepleted && _kind == DepositKind.Renewable && growth != null)
        {
            _growth = 0f;
            _secondsUntilReturn = growth.ReturnSeconds;
        }

        if (IsDepleted)
        {
            _youth = DepositYouth.None;
        }

        Field?.NoteChanged(this);
        return extracted;
    }

    /// <summary>Lets it grow for <paramref name="seconds"/>; true while it is empty and due to come back.</summary>
    internal bool Tick(DepositGrowthRecord growth, float seconds)
    {
        switch (_kind)
        {
            case var _ when _youth == DepositYouth.FallenIn:
                return false;
            case DepositKind.Steady:
                // It saves up no more than the next one, so nobody finds a stock after a quiet while.
                float ready = _maxYield / growth.SteadySeconds * seconds;
                _growth = SimMath.Min(_growth + ready, 1f + ready);
                return false;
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
    internal bool HasTimeAhead(DepositGrowthRecord growth, float seconds) => _youth != DepositYouth.FallenIn && _kind switch
    {
        DepositKind.Steady => _growth < 1f + (_maxYield / growth.SteadySeconds * seconds),
        DepositKind.Renewable => _remainingYield < _maxYield,
        _ => false,
    };

    /// <summary>Gives it back <paramref name="yield"/>, up to what it held at first; an empty one is there again.</summary>
    internal void Refill(int yield)
    {
        _remainingYield = SimMath.Min(_maxYield, _remainingYield + yield);
        _secondsUntilReturn = _remainingYield > 0 ? 0f : _secondsUntilReturn;
        Field?.NoteChanged(this);
    }

    /// <summary>Has an empty Renewable one be due to come back now.</summary>
    internal void HurryReturn() => _secondsUntilReturn = 0f;

    /// <summary>Puts an empty Deposit back, small.</summary>
    /// <param name="youth">None for one that is grown from the start.</param>
    internal void Return(DepositGrowthRecord growth, DepositYouth youth = DepositYouth.None)
    {
        _youth = youth;
        _remainingYield = SimMath.Clamp((int)SimMath.Round(_maxYield * growth.ReturnShare), 1, _maxYield);
        Field?.NoteChanged(this);
    }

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

    /// <summary>Visits every field, for the keyframe and the state hash alike.</summary>
    internal void Walk(IStateWalker walker)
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
    }
}

using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Links;

/// <summary>Two ends between which Goods move by themselves (<see cref="LinkRecord"/>), and how far what is on its way has come. A load is a <see cref="Haul"/> under the id of the link.</summary>
internal sealed class GoodsLink
{
    private EntityId _id;
    private SideId _side;
    private LinkKind _kind;
    private EntityId _a;
    private EntityId _b;
    private EntityId _hostA;
    private EntityId _hostB;
    private DefinitionId? _good;
    private int _amount;
    private bool _isAtB;
    private bool _isMoving;
    private int _moved;
    private int _hp;
    private int _ticksDown;
    private int _dug;
    private int _toA;
    private int _toB;
    private int _lastToA;
    private int _lastToB;

    internal GoodsLink()
    {
    }

    public GoodsLink(EntityId id, SideId side, LinkRecord rule, EntityId a, EntityId b)
    {
        _id = id;
        _side = side;
        _kind = rule.Kind;
        _a = a;
        _b = b;
        _hp = rule.MaxHp;
    }

    public EntityId Id => _id;
    public SideId Side => _side;
    public LinkKind Kind => _kind;

    /// <summary>The older end: the crane of a hoist.</summary>
    public EntityId A => _a;
    public EntityId B => _b;

    /// <summary>The buildings that a pipe joins, which stand beside its ends; none for any other link.</summary>
    public EntityId HostA { get => _hostA; set => _hostA = value; }
    public EntityId HostB { get => _hostB; set => _hostB = value; }

    /// <summary>What is on its way; for a pipe the one Good it is for. Null for nothing, and for a pipe that nobody chose one for yet.</summary>
    public DefinitionId? Good { get => _good; set => _good = value; }
    public int Amount => _amount;
    public GoodAmount? Load => _good is DefinitionId good && _amount > 0 ? new GoodAmount(good, _amount) : null;

    public void SetLoad(DefinitionId? good, int amount)
    {
        _good = amount > 0 ? good : null;
        _amount = amount;
    }

    /// <summary>Where what carries stands, or where it left.</summary>
    public bool IsAtB { get => _isAtB; set => _isAtB = value; }
    public EntityId Here => _isAtB ? _b : _a;
    public EntityId There => _isAtB ? _a : _b;

    public bool IsMoving { get => _isMoving; set => _isMoving = value; }

    /// <summary>For how long it has been under way, in ticks.</summary>
    public int Moved { get => _moved; set => _moved = value; }

    public int Hp { get => _hp; set => _hp = value; }

    /// <summary>How long until the next balloon flies after one was shot down, in ticks; 0 while there is one.</summary>
    public int TicksDown { get => _ticksDown; set => _ticksDown = value; }

    /// <summary>For how long the trench of a pipe has been dug, in ticks.</summary>
    public int Dug { get => _dug; set => _dug = value; }

    /// <summary>What arrived at each end since this cycle began, and in the last whole one.</summary>
    public (int A, int B) Delivered => (_toA, _toB);
    public (int A, int B) LastDelivered => (_lastToA, _lastToB);

    public EntityId OtherEnd(EntityId end) => end == _a ? _b : end == _b ? _a : EntityId.None;

    public void NoteDelivered(bool atB, int amount) => (_toA, _toB) = atB ? (_toA, _toB + amount) : (_toA + amount, _toB);

    public void BeginCycle() => (_lastToA, _lastToB, _toA, _toB) = (_toA, _toB, 0, 0);

    public void Walk(IStateWalker walker)
    {
        _id = Carts.CartState.WalkId(walker, _id);
        int side = (int)_side;
        walker.Walk(ref side);
        _side = (SideId)side;
        int kind = (int)_kind;
        walker.Walk(ref kind);
        _kind = (LinkKind)kind;
        _a = Carts.CartState.WalkId(walker, _a);
        _b = Carts.CartState.WalkId(walker, _b);
        _hostA = Carts.CartState.WalkId(walker, _hostA);
        _hostB = Carts.CartState.WalkId(walker, _hostB);
        walker.Walk(ref _good);
        walker.Walk(ref _amount);
        walker.Walk(ref _isAtB);
        walker.Walk(ref _isMoving);
        walker.Walk(ref _moved);
        walker.Walk(ref _hp);
        walker.Walk(ref _ticksDown);
        walker.Walk(ref _dug);
        walker.Walk(ref _toA);
        walker.Walk(ref _toB);
        walker.Walk(ref _lastToA);
        walker.Walk(ref _lastToB);
    }
}

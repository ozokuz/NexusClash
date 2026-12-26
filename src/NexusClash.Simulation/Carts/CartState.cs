using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Carts;

/// <summary>
/// One Cart. On the road it is a train of <see cref="Length"/> half cells along its <see cref="Route"/>: <see cref="Front"/> is the foremost it
/// stands on, and it holds every one up to <see cref="Reserved"/> (see <see cref="CartTraffic"/>). What it carries is a
/// <see cref="Haul"/> under its own id, as a Unit's is.
/// </summary>
internal sealed class CartState
{
    /// <summary>How many half cells a Cart and its puller take up: 1.42 m, so 1.5 m of a queue.</summary>
    public const int Length = 3;

    private EntityId _id;
    private SideId _side;
    private int _hp;
    private EntityId _line;
    private EntityId _puller;
    private bool _isHarnessed;
    private Vector3 _position;
    private float _yaw;
    private Vector3 _spot;
    private float _spotYaw;
    private CartPlace _place;
    private EntityId _at;
    private EntityId _goal;
    private int _front = -1;
    private int _reserved = -1;
    private float _progress;
    private bool _needsRoute;
    private int _waited;
    private int _stood;
    private bool _hasTurned;
    private int _waitsAt = -1;
    private DefinitionId? _good;
    private int _amount;
    private float _handling;
    private float _filling;
    private bool _isBroken;
    private bool _isHeldUp;
    private float _breakIn;
    private float _pushed;
    private float _repairLeft;
    private long _lookAgainAt;
    private CartActivity _activity;
    private readonly List<int> _route = [];

    internal CartState()
    {
    }

    public CartState(EntityId id, SideId side, int hp, EntityId at, Vector3 position, float yaw, float breakIn)
    {
        _id = id;
        _side = side;
        _hp = hp;
        _at = at;
        _position = _spot = position;
        _yaw = _spotYaw = yaw;
        _breakIn = breakIn;
    }

    public EntityId Id => _id;

    /// <summary>Whose it is. Only somebody who takes it changes that.</summary>
    public SideId Side { get => _side; set => _side = value; }
    public int Hp { get => _hp; set => _hp = value; }
    public bool IsAlive => _hp > 0;

    /// <summary>The line it drives on; none for a free one.</summary>
    public EntityId Line { get => _line; set => _line = value; }

    /// <summary>The Worker who pulls it or walks to it; none without one.</summary>
    public EntityId Puller { get => _puller; set => _puller = value; }

    /// <summary>True once its puller has the shafts in hand.</summary>
    public bool IsHarnessed { get => _isHarnessed; set => _isHarnessed = value; }

    /// <summary>The middle of its bed, on the ground.</summary>
    public Vector3 Position { get => _position; set => _position = value; }
    public float Yaw { get => _yaw; set => _yaw = value; }

    /// <summary>Where it stands or rolls to while it isn't on the road.</summary>
    public Vector3 Spot { get => _spot; set => _spot = value; }
    public float SpotYaw { get => _spotYaw; set => _spotYaw = value; }

    public CartPlace Place { get => _place; set => _place = value; }

    /// <summary>The building in whose yard it stands; none on the road and beside it.</summary>
    public EntityId At { get => _at; set => _at = value; }

    /// <summary>The building it is on its way to; none when it isn't going anywhere.</summary>
    public EntityId Goal { get => _goal; set => _goal = value; }

    /// <summary>The road cells from where it got on to where it gets off.</summary>
    public List<int> Route => _route;

    /// <summary>The last half cell of its route.</summary>
    public int LastStep => (_route.Count * 2) - 1;

    /// <summary>The foremost half cell of its route it stands on; -1 before its first.</summary>
    public int Front { get => _front; set => _front = value; }

    /// <summary>The last half cell of its route that it holds. It is <see cref="Front"/> while it stands still.</summary>
    public int Reserved { get => _reserved; set => _reserved = value; }

    /// <summary>How much of the way to the next half cell is done, from 0 to 1.</summary>
    public float Progress { get => _progress; set => _progress = value; }

    /// <summary>True when its way has to be looked for first.</summary>
    public bool NeedsRoute { get => _needsRoute; set => _needsRoute = value; }

    /// <summary>For how many ticks it has stood still now although it wants to go on.</summary>
    public int Waited { get => _waited; set => _waited = value; }

    /// <summary>How many ticks it stood in queues since the last crossing.</summary>
    public int Stood { get => _stood; set => _stood = value; }

    /// <summary>True when it already looked for another way since it last arrived somewhere: it doesn't turn round for ever.</summary>
    public bool HasTurned { get => _hasTurned; set => _hasTurned = value; }

    /// <summary>The crossing it waits to enter, by cell; -1 when it waits for none.</summary>
    public int WaitsAt { get => _waitsAt; set => _waitsAt = value; }

    /// <summary>What is on it; null when it is empty.</summary>
    public GoodAmount? Load => _good is DefinitionId good && _amount > 0 ? new GoodAmount(good, _amount) : null;

    public int Amount => _amount;

    public void SetLoad(DefinitionId good, int amount)
    {
        _good = amount > 0 ? good : null;
        _amount = amount;
    }

    /// <summary>Seconds of loading or unloading left.</summary>
    public float Handling { get => _handling; set => _handling = value; }

    /// <summary>For how long it has waited for a full load.</summary>
    public float Filling { get => _filling; set => _filling = value; }

    public bool IsBroken { get => _isBroken; set => _isBroken = value; }

    /// <summary>True while a raider robs it: it doesn't move then.</summary>
    public bool IsHeldUp { get => _isHeldUp; set => _isHeldUp = value; }

    /// <summary>How many metres it still drives until something breaks.</summary>
    public float BreakIn { get => _breakIn; set => _breakIn = value; }

    /// <summary>For how many seconds somebody has pushed it towards the verge.</summary>
    public float Pushed { get => _pushed; set => _pushed = value; }

    /// <summary>Seconds of mending left; 0 while nobody mends it.</summary>
    public float RepairLeft { get => _repairLeft; set => _repairLeft = value; }

    /// <summary>The tick from which it looks again for what it found none of: a way, a puller.</summary>
    public long LookAgainAt { get => _lookAgainAt; set => _lookAgainAt = value; }

    public CartActivity Activity { get => _activity; set => _activity = value; }

    /// <summary>True when somebody pulls it, nothing on it is broken and nobody robs it.</summary>
    public bool CanDrive => _isHarnessed && !_isBroken && !_isHeldUp;

    public bool IsOnRoad => _place == CartPlace.Road;

    /// <summary>True when it blocks the road and won't move by itself.</summary>
    public bool IsStuck => IsOnRoad && !CanDrive;

    /// <summary>Whether somebody behind it helps to push it now. Worked out anew each tick.</summary>
    public bool IsHelped { get; set; }

    /// <summary>How fast it goes on any road at least, as a share of its speed on a Dirt road, and at most, in metres a second: those of a convoy keep together. Worked out anew each tick.</summary>
    public float LeastRoadSpeed { get; set; }
    public float MostSpeed { get; set; } = float.PositiveInfinity;

    /// <summary>What it stands behind: the Cart whose place it needs, none when that is only promised. Worked out anew each tick.</summary>
    public EntityId Behind { get; set; }

    /// <summary>The flat Unit that lies where it wants to drive on. Worked out anew each tick.</summary>
    public EntityId BehindRobot { get; set; }

    /// <summary>True when it found no way on at its last look. Worked out from <see cref="Activity"/>.</summary>
    public bool HasNoWay => _activity == CartActivity.NoRoad;

    /// <summary>Takes it off its route; the traffic has to forget it first.</summary>
    public void DropRoute()
    {
        _route.Clear();
        _front = _reserved = -1;
        _progress = 0f;
        _waitsAt = -1;
    }

    public void Walk(IStateWalker walker)
    {
        _id = WalkId(walker, _id);
        int side = (int)_side;
        walker.Walk(ref side);
        _side = (SideId)side;
        walker.Walk(ref _hp);
        _line = WalkId(walker, _line);
        _puller = WalkId(walker, _puller);
        walker.Walk(ref _isHarnessed);
        walker.Walk(ref _position);
        walker.Walk(ref _yaw);
        walker.Walk(ref _spot);
        walker.Walk(ref _spotYaw);
        int place = (int)_place;
        walker.Walk(ref place);
        _place = (CartPlace)place;
        _at = WalkId(walker, _at);
        _goal = WalkId(walker, _goal);
        WalkRoute(walker);
        walker.Walk(ref _front);
        walker.Walk(ref _reserved);
        walker.Walk(ref _progress);
        walker.Walk(ref _needsRoute);
        walker.Walk(ref _waited);
        walker.Walk(ref _stood);
        walker.Walk(ref _hasTurned);
        walker.Walk(ref _waitsAt);
        walker.Walk(ref _good);
        walker.Walk(ref _amount);
        walker.Walk(ref _handling);
        walker.Walk(ref _filling);
        walker.Walk(ref _isBroken);
        walker.Walk(ref _isHeldUp);
        walker.Walk(ref _breakIn);
        walker.Walk(ref _pushed);
        walker.Walk(ref _repairLeft);
        walker.Walk(ref _lookAgainAt);
        int activity = (int)_activity;
        walker.Walk(ref activity);
        _activity = (CartActivity)activity;
    }

    private void WalkRoute(IStateWalker walker)
    {
        int count = _route.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _route.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            int cell = walker.IsReading ? 0 : _route[i];
            walker.Walk(ref cell);
            if (walker.IsReading)
            {
                _route.Add(cell);
            }
        }
    }

    internal static EntityId WalkId(IStateWalker walker, EntityId id)
    {
        int value = id.Value;
        walker.Walk(ref value);
        return new EntityId(value);
    }
}

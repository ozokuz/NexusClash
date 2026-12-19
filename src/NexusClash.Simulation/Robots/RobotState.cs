using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Robots;

/// <summary>
/// A Robot in a <see cref="Match"/>: its Side, definition, place and facing, HP and recovery at an
/// HQ, its movement, its Order queue and, for a Worker, its <see cref="WorkerJob"/>; for a Combat
/// robot, its <see cref="CombatState"/>.
/// </summary>
public sealed class RobotState
{
    private const float HealRoundingEpsilon = 0.0001f;

    private EntityId _id;
    private SideId _side;
    private DefinitionId _definition;
    private bool _isWorker;
    private Vector3 _position;
    private float _yaw;
    private long _teleportedAtTick;
    private float _speed;
    private float _radius;
    private float _height;
    private int _maxHp;
    private int _hp;
    private float _secondsSinceLastDamage;
    private float _healRemainder;

    internal RobotState()
    {
        Mover = new RobotMover(this);
    }

    internal RobotState(EntityId id, SideId side, RobotRecord record, Vector3 position, float yaw)
        : this()
    {
        _id = id;
        _side = side;
        _definition = record.Id;
        _isWorker = record.IsWorker;
        _position = position;
        _yaw = yaw;
        _speed = SimMath.Max(0.1f, record.Speed);
        _radius = record.Radius;
        _height = record.Height;
        _maxHp = SimMath.Max(1, record.MaxHp);
        _hp = _maxHp;
        Worker = _isWorker ? new WorkerJob() : null;
        Combat = _isWorker ? null : new CombatState(record);
    }

    public EntityId Id => _id;
    public SideId Side => _side;
    public DefinitionId Definition => _definition;

    /// <summary>True for a Worker: it gathers, delivers, builds and fights in melee.</summary>
    public bool IsWorker => _isWorker;

    /// <summary>Where it stands, on the ground.</summary>
    public Vector3 Position { get => _position; set => _position = value; }

    /// <summary>The way it faces: the turn about the vertical axis, in radians (0 faces +z).</summary>
    public float Yaw { get => _yaw; set => _yaw = value; }

    /// <summary>
    /// The tick it was last put somewhere outright rather than walked there (0 if never): a view
    /// draws it there at once instead of sliding it.
    /// </summary>
    public long TeleportedAtTick => _teleportedAtTick;

    internal void Teleport(Vector3 position, float yaw, long tick)
    {
        _position = position;
        _yaw = yaw;
        _teleportedAtTick = tick;
    }

    /// <summary>Metres per second.</summary>
    public float Speed => _speed;

    /// <summary>Its radius for avoidance, picking and reach, in metres.</summary>
    public float Radius => _radius;

    /// <summary>Its height, which sets how far destinations are sampled onto the navmesh.</summary>
    public float Height => _height;

    /// <summary>The radius other entities measure their reach against: at least 0.25 m.</summary>
    public float CollisionRadius => SimMath.Max(0.25f, _radius);

    public int MaxHp => _maxHp;
    public int Hp => _hp;
    public float SecondsSinceLastDamage => _secondsSinceLastDamage;
    public float HealRemainder => _healRemainder;
    public bool IsAlive => _hp > 0;
    public bool IsDamaged => IsAlive && _hp < _maxHp;

    public RobotMover Mover { get; }

    public RobotOrderQueue Queue { get; } = new();

    /// <summary>A Worker's Order and cargo; null for a Combat robot.</summary>
    public WorkerJob? Worker { get; private set; }

    /// <summary>A Combat robot's weapon, Magazine and Orders; null for a Worker.</summary>
    public CombatState? Combat { get; private set; }

    /// <summary>The nearest point of its circle to <paramref name="from"/>, at its own height.</summary>
    public Vector3 ClosestEdgePoint(Vector3 from)
    {
        Vector3 center = _position;
        float dx = from.X - center.X;
        float dz = from.Z - center.Z;
        float radius = CollisionRadius;
        float distanceSquared = dx * dx + dz * dz;
        if (distanceSquared <= radius * radius || distanceSquared < 0.00001f)
        {
            return new Vector3(from.X, center.Y, from.Z);
        }

        float distance = SimMath.Sqrt(distanceSquared);
        return new Vector3(center.X + dx / distance * radius, center.Y, center.Z + dz / distance * radius);
    }

    /// <summary>Takes <paramref name="amount"/> HP. True when this hit killed it.</summary>
    internal bool TakeDamage(int amount)
    {
        if (amount <= 0 || !IsAlive)
        {
            return false;
        }

        _hp = SimMath.Max(0, _hp - amount);
        _secondsSinceLastDamage = 0f;
        _healRemainder = 0f;
        return _hp == 0;
    }

    internal int Heal(int amount)
    {
        if (amount <= 0 || !IsAlive || _hp >= _maxHp)
        {
            return 0;
        }

        int before = _hp;
        _hp = SimMath.Min(_maxHp, _hp + amount);
        if (_hp >= _maxHp)
        {
            _healRemainder = 0f;
        }

        return _hp - before;
    }

    /// <summary>Counts time since the last hit; returns the part of <paramref name="dt"/> past the recovery delay.</summary>
    internal float AdvanceRecoveryTimer(float dt, float delaySeconds)
    {
        if (!IsAlive || dt <= 0f)
        {
            return 0f;
        }

        float previous = _secondsSinceLastDamage;
        _secondsSinceLastDamage += dt;
        float required = SimMath.Max(0f, delaySeconds);
        if (_secondsSinceLastDamage < required)
        {
            _healRemainder = 0f;
            return 0f;
        }

        return previous >= required ? dt : SimMath.Max(0f, _secondsSinceLastDamage - required);
    }

    internal int ApplyFractionalHealing(float hpDelta)
    {
        if (!IsAlive || !IsDamaged || hpDelta <= 0f)
        {
            _healRemainder = 0f;
            return 0;
        }

        _healRemainder += hpDelta;
        int whole = (int)SimMath.Floor(_healRemainder + HealRoundingEpsilon);
        if (whole <= 0)
        {
            return 0;
        }

        _healRemainder = SimMath.Max(0f, _healRemainder - whole);
        return Heal(whole);
    }

    internal void ClearHealRemainder() => _healRemainder = 0f;

    internal void Walk(IStateWalker walker)
    {
        int id = _id.Value;
        walker.Walk(ref id);
        _id = new EntityId(id);
        int side = (int)_side;
        walker.Walk(ref side);
        _side = (SideId)side;
        walker.Walk(ref _definition);
        walker.Walk(ref _isWorker);
        walker.Walk(ref _position);
        walker.Walk(ref _yaw);
        walker.Walk(ref _teleportedAtTick);
        walker.Walk(ref _speed);
        walker.Walk(ref _radius);
        walker.Walk(ref _height);
        walker.Walk(ref _maxHp);
        walker.Walk(ref _hp);
        walker.Walk(ref _secondsSinceLastDamage);
        walker.Walk(ref _healRemainder);
        Mover.Walk(walker);
        Queue.Walk(walker);
        if (walker.IsReading)
        {
            Worker = _isWorker ? new WorkerJob() : null;
            Combat = _isWorker ? null : new CombatState();
        }

        Worker?.Walk(walker);
        Combat?.Walk(walker);
    }
}

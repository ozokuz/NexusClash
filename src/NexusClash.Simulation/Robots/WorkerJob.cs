using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Robots;

/// <summary>
/// A Worker's part of a Robot: its Order (gathering for a Resource Station, a one-off cargo
/// delivery, building a Construction site, or a melee attack), its cargo and timers. Every other
/// entity is named by id; <see cref="Match"/> runs it each tick.
/// </summary>
public sealed class WorkerJob
{
    private WorkerState _state;
    private EntityId _station;
    private EntityId _stationAfterUnload;
    private EntityId _constructionSite;
    private EntityId _deposit;
    private EntityId _attackTarget;
    private DefinitionId? _cargoType;
    private int _cargoAmount;
    private bool _oneTimeDelivery;
    private float _gatherUnitTimer;
    private float _unloadTimer;
    private float _meleeCooldown;
    private float _repathCooldown;

    public WorkerState State { get => _state; internal set => _state = value; }

    /// <summary>The Resource Station it gathers for or delivers to.</summary>
    public EntityId Station { get => _station; internal set => _station = value; }

    /// <summary>The Station it is assigned to once its current cargo is unloaded elsewhere.</summary>
    public EntityId StationAfterUnload { get => _stationAfterUnload; internal set => _stationAfterUnload = value; }

    public EntityId ConstructionSite { get => _constructionSite; internal set => _constructionSite = value; }
    public EntityId Deposit { get => _deposit; internal set => _deposit = value; }
    public EntityId AttackTarget { get => _attackTarget; internal set => _attackTarget = value; }

    /// <summary>The Raw resource it carries, or carried last; null before its first cargo.</summary>
    public DefinitionId? CargoType { get => _cargoType; internal set => _cargoType = value; }
    public int CargoAmount { get => _cargoAmount; internal set => _cargoAmount = value; }
    public bool HasCargo => _cargoAmount > 0;
    public bool IsOneTimeDelivery { get => _oneTimeDelivery; internal set => _oneTimeDelivery = value; }
    public float MeleeCooldown { get => _meleeCooldown; internal set => _meleeCooldown = value; }
    internal float GatherUnitTimer { get => _gatherUnitTimer; set => _gatherUnitTimer = value; }
    internal float UnloadTimer { get => _unloadTimer; set => _unloadTimer = value; }
    internal float RepathCooldown { get => _repathCooldown; set => _repathCooldown = value; }

    /// <summary>True while it works a Station (Assign to Station), an Order that never ends by itself.</summary>
    public bool IsOnLoopingOrder => (!_station.IsNone && !_oneTimeDelivery) || !_stationAfterUnload.IsNone;

    internal void Walk(IStateWalker walker)
    {
        int state = (int)_state;
        walker.Walk(ref state);
        _state = (WorkerState)state;
        WalkId(walker, ref _station);
        WalkId(walker, ref _stationAfterUnload);
        WalkId(walker, ref _constructionSite);
        WalkId(walker, ref _deposit);
        WalkId(walker, ref _attackTarget);
        walker.Walk(ref _cargoType);
        walker.Walk(ref _cargoAmount);
        walker.Walk(ref _oneTimeDelivery);
        walker.Walk(ref _gatherUnitTimer);
        walker.Walk(ref _unloadTimer);
        walker.Walk(ref _meleeCooldown);
        walker.Walk(ref _repathCooldown);
    }

    private static void WalkId(IStateWalker walker, ref EntityId id)
    {
        int value = id.Value;
        walker.Walk(ref value);
        id = new EntityId(value);
    }
}
